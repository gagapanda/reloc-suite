import Foundation
import Combine
import CoreLocation
import UIKit

/// Central state for the iOS preview app. The app itself cannot change system-wide location on
/// a stock device; system-level simulation is done from the Windows console via pymobiledevice3.
final class RelocStore: ObservableObject {
    @Published var latitudeText: String
    @Published var longitudeText: String
    @Published var altitudeText: String
    @Published var datum: GeoDatum
    @Published var favorites: [FavoritePlace]
    @Published var route: [RoutePoint]
    @Published var speedText: String
    @Published var loop: Bool

    @Published var previewActive = false
    @Published var previewLatitude: Double = 39.9087
    @Published var previewLongitude: Double = 116.3975
    @Published var previewMeters: Double = 0
    @Published var playbackState: RoutePlaybackState = .idle

    @Published var message: String?
    @Published var authorizationStatus: CLAuthorizationStatus = .notDetermined
    @Published var realLatitude: Double?
    @Published var realLongitude: Double?

    private let locationManager = CLLocationManager()
    private let locationDelegate = LocationDelegate()
    private var playbackTimer: Timer?
    private var elapsedMeters: Double = 0
    private var lastTick: Date?

    init() {
        let s = PersistStore.shared.loadSettings()
        latitudeText = s.lastLatitude
        longitudeText = s.lastLongitude
        altitudeText = s.lastAltitude
        datum = s.datum
        speedText = String(format: "%.0f", s.speedKmh)
        loop = s.loop
        favorites = PersistStore.shared.loadFavorites()
        route = PersistStore.shared.loadRoute()
        locationDelegate.onAuthorization = { [weak self] status in
            DispatchQueue.main.async { self?.authorizationStatus = status }
        }
        locationDelegate.onLocation = { [weak self] lat, lng in
            DispatchQueue.main.async {
                self?.realLatitude = lat
                self?.realLongitude = lng
            }
        }
        locationManager.delegate = locationDelegate
        authorizationStatus = locationManager.authorizationStatus
    }

    // MARK: - 坐标

    var inputPoint: GeoPoint? {
        guard case .success(let p) = CoordinateParser.parse(latitude: latitudeText, longitude: longitudeText) else { return nil }
        return GeoPoint(latitude: p.latitude, longitude: p.longitude, datum: datum)
    }

    var previewPoint: GeoPoint { GeoPoint(latitude: previewLatitude, longitude: previewLongitude, datum: .wgs84) }
    var routeDistanceMeters: Double {
        var total = 0.0
        for i in 1..<max(route.count, 1) {
            total += Geo.distanceMeters(route[i - 1].point.wgs84, route[i].point.wgs84)
        }
        return total
    }

    func saveInputToSettings() {
        var s = PersistStore.shared.loadSettings()
        s.lastLatitude = latitudeText
        s.lastLongitude = longitudeText
        s.lastAltitude = altitudeText
        s.datum = datum
        s.speedKmh = CoordinateParser.parseSpeed(speedText) ?? 30
        s.loop = loop
        PersistStore.shared.saveSettings(s)
    }

    // MARK: - 预览

    func startPreview() {
        guard let p = inputPoint else { message = CoordinateValidationError.invalidNumber.message; return }
        let wgs = p.wgs84
        previewLatitude = wgs.latitude
        previewLongitude = wgs.longitude
        previewActive = true
        saveInputToSettings()
        message = "本机预览已开始（仅本 App 显示；系统级定位由 Windows 控制台通过 USB 设置）"
    }

    func stopPreview() {
        previewActive = false
        stopRoute()
        message = "已停止本机预览"
    }

    // MARK: - 收藏

    func addFavorite(name: String) {
        guard let p = inputPoint else { message = "坐标无效"; return }
        let trimmed = name.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { message = "请输入收藏名称"; return }
        let fav = FavoritePlace(name: trimmed, latitude: p.latitude, longitude: p.longitude, datum: p.datum)
        favorites.insert(fav, at: 0)
        PersistStore.shared.saveFavorites(favorites)
        message = "已收藏：\(trimmed)"
    }

    func deleteFavorite(_ fav: FavoritePlace) {
        favorites.removeAll { $0.id == fav.id }
        PersistStore.shared.saveFavorites(favorites)
    }

    func loadFavorite(_ fav: FavoritePlace) {
        latitudeText = String(format: "%.6f", fav.latitude)
        longitudeText = String(format: "%.6f", fav.longitude)
        datum = fav.datum
        stopPreview()
        _ = inputPoint
    }

    // MARK: - 路线

    func addCurrentPointToRoute() {
        guard let p = inputPoint else { message = "坐标无效"; return }
        let wgs = p.wgs84
        route.append(RoutePoint(latitude: wgs.latitude, longitude: wgs.longitude, datum: .wgs84))
        PersistStore.shared.saveRoute(route)
        message = "已加入路线点 #\(route.count)"
    }

    func removeLastRoutePoint() {
        guard !route.isEmpty else { return }
        route.removeLast()
        PersistStore.shared.saveRoute(route)
    }

    func clearRoute() {
        stopRoute()
        route.removeAll()
        PersistStore.shared.saveRoute(route)
        message = "路线已清空"
    }

    func saveRouteToSettings() {
        saveInputToSettings()
    }

    func previewPointForProgress(_ meters: Double) -> GeoPoint {
        guard !route.isEmpty else { return previewPoint }
        if route.count == 1 { return route[0].point.wgs84 }
        var remaining = max(0, meters)
        for i in 1..<route.count {
            let a = route[i - 1].point.wgs84
            let b = route[i].point.wgs84
            let seg = Geo.distanceMeters(a, b)
            if remaining <= seg, seg > 0.0001 {
                let t = remaining / seg
                return GeoPoint(latitude: a.latitude + (b.latitude - a.latitude) * t,
                                longitude: a.longitude + (b.longitude - a.longitude) * t,
                                datum: .wgs84)
            }
            remaining -= seg
        }
        return route.last!.point.wgs84
    }

    func startRoute() {
        guard route.count >= 2 else { message = "至少需要 2 个路线点"; return }
        stopRoute()
        playbackState = .playing
        previewActive = true
        elapsedMeters = 0
        lastTick = Date()
        previewMeters = 0
        let p = previewPointForProgress(0)
        previewLatitude = p.latitude; previewLongitude = p.longitude
        playbackTimer = Timer.scheduledTimer(withTimeInterval: 1.0, repeats: true) { [weak self] _ in
            self?.routeTick()
        }
    }

    func pauseRoute() {
        guard playbackState == .playing else { return }
        playbackState = .paused
        lastTick = nil
        playbackTimer?.invalidate(); playbackTimer = nil
    }

    func resumeRoute() {
        guard playbackState == .paused else { return }
        playbackState = .playing
        lastTick = Date()
        playbackTimer = Timer.scheduledTimer(withTimeInterval: 1.0, repeats: true) { [weak self] _ in
            self?.routeTick()
        }
    }

    func stopRoute() {
        playbackTimer?.invalidate(); playbackTimer = nil
        playbackState = .idle
        lastTick = nil
    }

    private func routeTick() {
        guard playbackState == .playing else { return }
        let now = Date()
        let dt = max(0, now.timeIntervalSince(lastTick ?? now))
        lastTick = now
        let speed = CoordinateParser.parseSpeed(speedText) ?? 30
        elapsedMeters += speed / 3.6 * dt
        let total = routeDistanceMeters
        if total > 0, elapsedMeters >= total {
            if loop { elapsedMeters = 0 } else {
                elapsedMeters = total
                previewMeters = elapsedMeters
                let end = previewPointForProgress(elapsedMeters)
                previewLatitude = end.latitude; previewLongitude = end.longitude
                stopRoute()
                message = "路线预览已到达终点"
                return
            }
        }
        previewMeters = elapsedMeters
        let p = previewPointForProgress(elapsedMeters)
        previewLatitude = p.latitude
        previewLongitude = p.longitude
    }

    // MARK: - 导入导出

    func exportGPX() -> URL? {
        guard !route.isEmpty else { message = "路线为空，无法导出 GPX"; return nil }
        let xml = GPX.makeGPX(points: route, routeName: "Reloc Suite Route")
        let url = FileManager.default.temporaryDirectory.appendingPathComponent("reloc-route.gpx")
        do { try xml.data(using: .utf8)?.write(to: url); return url }
        catch { message = "导出 GPX 失败：\(error.localizedDescription)"; return nil }
    }

    func importGPX(data: Data) {
        do {
            let pts = try GPX.parse(data: data)
            guard !pts.isEmpty else { message = "GPX 中没有有效坐标"; return }
            stopRoute()
            route = pts.map { RoutePoint(latitude: $0.latitude, longitude: $0.longitude, datum: .wgs84) }
            PersistStore.shared.saveRoute(route)
            if let first = route.first {
                latitudeText = String(format: "%.6f", first.latitude)
                longitudeText = String(format: "%.6f", first.longitude)
                datum = .wgs84
            }
            message = "已导入 GPX：\(pts.count) 个点"
        } catch {
            message = "GPX 格式无效"
        }
    }

    func exportBackup() -> URL? {
        let payload = BackupPayload(favorites: favorites, route: route, settings: PersistStore.shared.loadSettings())
        let enc = JSONEncoder()
        enc.outputFormatting = [.prettyPrinted, .sortedKeys]
        enc.dateEncodingStrategy = .iso8601
        do {
            let data = try enc.encode(payload)
            let url = FileManager.default.temporaryDirectory.appendingPathComponent("reloc-backup.json")
            try data.write(to: url)
            return url
        } catch { message = "导出备份失败"; return nil }
    }

    func importBackup(data: Data) {
        let dec = JSONDecoder()
        dec.dateDecodingStrategy = .iso8601
        do {
            let payload = try dec.decode(BackupPayload.self, from: data)
            favorites = payload.favorites
            route = payload.route
            PersistStore.shared.saveFavorites(favorites)
            PersistStore.shared.saveRoute(route)
            message = "导入完成：\(favorites.count) 个收藏、\(route.count) 个路线点"
        } catch { message = "备份格式无效" }
    }

    func makeShareLink() -> String? {
        guard let p = inputPoint else { return nil }
        let wgs = p.wgs84
        return String(format: "reloc://set?lat=%.6f&lng=%.6f&datum=wgs84", wgs.latitude, wgs.longitude)
    }

    func handleURL(_ url: URL) {
        guard url.scheme == "reloc" else { return }
        let comps = URLComponents(url: url, resolvingAgainstBaseURL: false)
        let items = comps?.queryItems ?? []
        func value(_ name: String) -> String? { items.first { $0.name == name }?.value }
        if url.host == "set", let lat = value("lat"), let lng = value("lng") {
            latitudeText = lat
            longitudeText = lng
            datum = GeoDatum.fromShortName(value("datum") ?? "wgs84")
            startPreview()
        } else if url.host == "route" {
            startRoute()
        }
    }

    // MARK: - 真实位置

    func requestLocationPermission() {
        locationManager.requestWhenInUseAuthorization()
    }

    func readRealLocationOnce() {
        if authorizationStatus == .authorizedWhenInUse || authorizationStatus == .authorizedAlways {
            locationManager.requestLocation()
        } else {
            locationManager.requestWhenInUseAuthorization()
        }
    }

    func copyToClipboard(_ text: String) {
        UIPasteboard.general.string = text
        message = "已复制到剪贴板"
    }
}

final class LocationDelegate: NSObject, CLLocationManagerDelegate {
    var onAuthorization: ((CLAuthorizationStatus) -> Void)?
    var onLocation: ((Double, Double) -> Void)?

    func locationManagerDidChangeAuthorization(_ manager: CLLocationManager) {
        onAuthorization?(manager.authorizationStatus)
    }

    func locationManager(_ manager: CLLocationManager, didUpdateLocations locations: [CLLocation]) {
        guard let loc = locations.last else { return }
        onLocation?(loc.coordinate.latitude, loc.coordinate.longitude)
    }

    func locationManager(_ manager: CLLocationManager, didFailWithError error: Error) {
        // Silent fail: real location is optional in this preview app.
    }
}

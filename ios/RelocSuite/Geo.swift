import Foundation
import CoreLocation

/// 支持的坐标坐标系。
enum GeoDatum: String, Codable, CaseIterable, Identifiable {
    case wgs84 = "wgs84"
    case gcj02 = "gcj02"
    case bd09 = "bd09"

    var id: String { rawValue }

    var displayName: String {
        switch self {
        case .wgs84: return "WGS-84"
        case .gcj02: return "GCJ-02"
        case .bd09: return "BD-09"
        }
    }

    var shortName: String {
        switch self {
        case .wgs84: return "WGS-84"
        case .gcj02: return "GCJ-02"
        case .bd09: return "BD-09"
        }
    }

    /// URL 参数与持久化使用的短名。
    static func fromShortName(_ value: String) -> GeoDatum {
        switch value.lowercased() {
        case "wgs84", "wgs-84", "wgs": return .wgs84
        case "gcj02", "gcj-02", "gcj": return .gcj02
        case "bd09", "bd-09", "bd": return .bd09
        default: return .wgs84
        }
    }
}

/// 一个带坐标系的坐标点，内部始终保留输入坐标系下的原始值。
struct GeoPoint: Codable, Hashable {
    var latitude: Double
    var longitude: Double
    var datum: GeoDatum

    init(latitude: Double, longitude: Double, datum: GeoDatum = .wgs84) {
        self.latitude = latitude
        self.longitude = longitude
        self.datum = datum
    }

    var wgs84: GeoPoint {
        Geo.convert(self, to: .wgs84)
    }

    var coordinate: CLLocationCoordinate2D {
        CLLocationCoordinate2D(latitude: latitude, longitude: longitude)
    }

    var isValid: Bool {
        Geo.isValid(latitude: latitude, longitude: longitude)
    }

    /// 输入坐标系下的坐标，例如 "39.90870, 116.39750"。
    var formattedLocal: String {
        String(format: "%.5f, %.5f", latitude, longitude)
    }

    /// 转换到 WGS-84 后的坐标。
    var formattedWGS84: String {
        let p = wgs84
        return String(format: "%.5f, %.5f", p.latitude, p.longitude)
    }
}

/// 中国常用的三套坐标系互转。
///
/// - WGS-84  ↔ GCJ-02：火星坐标标准正算 + 迭代反算（GCJ-02 已被非线性偏移，只能数值求解）。
/// - GCJ-02  ↔ BD-09：百度标准算法。
/// - BD-09  → WGS-84：先反算到 GCJ-02，再迭代反算到 WGS-84。
///
/// 所有算法对境外坐标保持恒等（BD-09 除外，百度在境外也使用自己的偏移）。
enum Geo {
    // MARK: 常量

    /// 克拉索夫斯基椭球长半轴。
    private static let a = 6378245.0
    /// 克拉索夫斯基椭球第一偏心率平方。
    private static let ee = 0.00669342162296594323
    /// 百度坐标使用的 π 常量。
    private static let xPi = 3.14159265358979324 * 3000.0 / 180.0
    private static let pi = 3.1415926535897932384626

    // MARK: 校验

    static func isValid(latitude: Double, longitude: Double) -> Bool {
        latitude.isFinite && longitude.isFinite
            && latitude >= -90 && latitude <= 90
            && longitude >= -180 && longitude <= 180
    }

    static func outOfChina(latitude: Double, longitude: Double) -> Bool {
        longitude < 72.004 || longitude > 137.8347 || latitude < 0.8293 || latitude > 55.8271
    }

    private static func transformLat(_ x: Double, _ y: Double) -> Double {
        var ret = -100.0 + 2.0 * x + 3.0 * y + 0.2 * y * y + 0.1 * x * y + 0.2 * sqrt(abs(x))
        ret += (20.0 * sin(6.0 * x * pi) + 20.0 * sin(2.0 * x * pi)) * 2.0 / 3.0
        ret += (20.0 * sin(y * pi) + 40.0 * sin(y / 3.0 * pi)) * 2.0 / 3.0
        ret += (160.0 * sin(y / 12.0 * pi) + 320.0 * sin(y * pi / 30.0)) * 2.0 / 3.0
        return ret
    }

    private static func transformLng(_ x: Double, _ y: Double) -> Double {
        var ret = 300.0 + x + 2.0 * y + 0.1 * x * x + 0.1 * x * y + 0.1 * sqrt(abs(x))
        ret += (20.0 * sin(6.0 * x * pi) + 20.0 * sin(2.0 * x * pi)) * 2.0 / 3.0
        ret += (20.0 * sin(x * pi) + 40.0 * sin(x / 3.0 * pi)) * 2.0 / 3.0
        ret += (150.0 * sin(x / 12.0 * pi) + 300.0 * sin(x / 30.0 * pi)) * 2.0 / 3.0
        return ret
    }

    // MARK: WGS-84 → GCJ-02

    static func wgs84ToGcj02(latitude: Double, longitude: Double) -> (latitude: Double, longitude: Double) {
        if outOfChina(latitude: latitude, longitude: longitude) {
            return (latitude, longitude)
        }
        let lat = latitude
        let lng = longitude
        var dLat = transformLat(lng - 105.0, lat - 35.0)
        var dLng = transformLng(lng - 105.0, lat - 35.0)
        let radLat = lat / 180.0 * pi
        let sinLat = sin(radLat)
        var magic = sinLat * sinLat
        magic = 1 - ee * magic
        let sqrtMagic = sqrt(magic)
        dLat = (dLat * 180.0) / ((a * (1 - ee)) / (magic * sqrtMagic) * pi)
        dLng = (dLng * 180.0) / (a / sqrtMagic * cos(radLat) * pi)
        return (lat + dLat, lng + dLng)
    }

    // MARK: GCJ-02 → WGS-84（迭代反算）

    /// 以 WGS-84 初值反复施加正向偏移，直到正向结果逼近目标 GCJ-02 坐标。
    /// 火星坐标的偏移量很平滑，通常 3~5 次迭代即可收敛到 1e-9 度以内。
    static func gcj02ToWgs84(latitude: Double, longitude: Double, iterations: Int = 10) -> (latitude: Double, longitude: Double) {
        if outOfChina(latitude: latitude, longitude: longitude) {
            return (latitude, longitude)
        }
        let targetLat = latitude
        let targetLng = longitude
        var guessLat = latitude
        var guessLng = longitude
        for _ in 0..<max(1, iterations) {
            let forward = wgs84ToGcj02(latitude: guessLat, longitude: guessLng)
            let diffLat = targetLat - forward.latitude
            let diffLng = targetLng - forward.longitude
            guessLat += diffLat
            guessLng += diffLng
            if abs(diffLat) < 1e-10 && abs(diffLng) < 1e-10 {
                break
            }
        }
        return (guessLat, guessLng)
    }

    // MARK: BD-09 ↔ GCJ-02

    static func gcj02ToBd09(latitude: Double, longitude: Double) -> (latitude: Double, longitude: Double) {
        let z = sqrt(latitude * latitude + longitude * longitude) + 0.00002 * sin(latitude * xPi)
        let theta = atan2(latitude, longitude) + 0.000003 * cos(longitude * xPi)
        return (z * sin(theta) + 0.006, z * cos(theta) + 0.0065)
    }

    static func bd09ToGcj02(latitude: Double, longitude: Double) -> (latitude: Double, longitude: Double) {
        let x = longitude - 0.0065
        let y = latitude - 0.006
        let z = sqrt(x * x + y * y) - 0.00002 * sin(y * xPi)
        let theta = atan2(y, x) - 0.000003 * cos(x * xPi)
        return (z * sin(theta), z * cos(theta))
    }

    // MARK: 统一入口

    /// 把任意坐标系的点转换为目标坐标系。
    static func convert(_ point: GeoPoint, to target: GeoDatum) -> GeoPoint {
        if point.datum == target {
            return point
        }
        let wgs = wgs84(from: point)
        switch target {
        case .wgs84:
            return GeoPoint(latitude: wgs.latitude, longitude: wgs.longitude, datum: .wgs84)
        case .gcj02:
            let g = wgs84ToGcj02(latitude: wgs.latitude, longitude: wgs.longitude)
            return GeoPoint(latitude: g.latitude, longitude: g.longitude, datum: .gcj02)
        case .bd09:
            let g = wgs84ToGcj02(latitude: wgs.latitude, longitude: wgs.longitude)
            let b = gcj02ToBd09(latitude: g.latitude, longitude: g.longitude)
            return GeoPoint(latitude: b.latitude, longitude: b.longitude, datum: .bd09)
        }
    }

    /// 把点转换到 WGS-84；对中国境内坐标总是做反算。
    static func wgs84(from point: GeoPoint) -> (latitude: Double, longitude: Double) {
        switch point.datum {
        case .wgs84:
            return (point.latitude, point.longitude)
        case .gcj02:
            return gcj02ToWgs84(latitude: point.latitude, longitude: point.longitude)
        case .bd09:
            let gcj = bd09ToGcj02(latitude: point.latitude, longitude: point.longitude)
            return gcj02ToWgs84(latitude: gcj.latitude, longitude: gcj.longitude)
        }
    }

    // MARK: 距离

    /// WGS-84 球面距离（Haversine），返回米。输入为任意坐标系的点，内部先统一到 WGS-84。
    static func distanceMeters(_ a: GeoPoint, _ b: GeoPoint) -> Double {
        let p1 = wgs84(from: a)
        let p2 = wgs84(from: b)
        let earthRadius = 6371000.0
        let dLat = (p2.latitude - p1.latitude) * pi / 180.0
        let dLng = (p2.longitude - p1.longitude) * pi / 180.0
        let lat1 = p1.latitude * pi / 180.0
        let lat2 = p2.latitude * pi / 180.0
        let h = sin(dLat / 2) * sin(dLat / 2)
            + cos(lat1) * cos(lat2) * sin(dLng / 2) * sin(dLng / 2)
        // 对跖点附近 h 可能因浮点误差略大于 1，clamp 防止 asin(>1) 得到 NaN。
        let clamped = min(1.0, max(0.0, h))
        return 2.0 * earthRadius * asin(sqrt(clamped))
    }

    static func distanceMeters(_ a: GeoPoint, _ b: GeoPoint, sameDatum datum: GeoDatum) -> Double {
        let da = GeoPoint(latitude: a.latitude, longitude: a.longitude, datum: datum)
        let db = GeoPoint(latitude: b.latitude, longitude: b.longitude, datum: datum)
        return distanceMeters(da, db)
    }

    // MARK: 格式化

    /// 米 → 可读距离："850 米" / "12.34 公里"。
    static func formatDistance(_ meters: Double) -> String {
        guard meters.isFinite else { return "--" }
        if meters < 1000 {
            return String(format: "%.0f 米", meters)
        }
        return String(format: "%.2f 公里", meters / 1000.0)
    }

    /// 按速度与时长给出可读的预计时间。
    static func formatDuration(seconds: Double) -> String {
        guard seconds.isFinite, seconds >= 0 else { return "--" }
        let total = Int(seconds.rounded())
        let hours = total / 3600
        let minutes = (total % 3600) / 60
        let secs = total % 60
        if hours > 0 {
            return String(format: "%d 小时 %d 分", hours, minutes)
        }
        if minutes > 0 {
            return String(format: "%d 分 %d 秒", minutes, secs)
        }
        return String(format: "%d 秒", secs)
    }
}

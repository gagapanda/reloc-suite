import SwiftUI
import UIKit
import UniformTypeIdentifiers

private let bgColor = Color(red: 0.043, green: 0.071, blue: 0.125)
private let cardColor = Color(red: 0.09, green: 0.125, blue: 0.2)
private let accentColor = Color(red: 0.22, green: 0.74, blue: 0.97)
private let mutedColor = Color(red: 0.58, green: 0.64, blue: 0.72)

private struct CardModifier: ViewModifier {
    func body(content: Content) -> some View {
        content
            .padding(16)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(cardColor)
            .cornerRadius(14)
            .overlay(RoundedRectangle(cornerRadius: 14).stroke(Color(red: 0.14, green: 0.19, blue: 0.28), lineWidth: 1))
    }
}

private extension View {
    func card() -> some View { modifier(CardModifier()) }
}

private struct Banner: View {
    let text: String?
    var body: some View {
        if let text = text, !text.isEmpty {
            Text(text)
                .font(.footnote)
                .foregroundColor(Color(red: 0.8, green: 0.9, blue: 1))
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(10)
                .background(Color(red: 0.13, green: 0.2, blue: 0.3))
                .cornerRadius(10)
        }
    }
}

// MARK: - 位置

struct PositionView: View {
    @ObservedObject var store: RelocStore

    var body: some View {
        NavigationView {
            ScrollView {
                VStack(spacing: 14) {
                    Banner(text: store.message)
                    coordinateCard
                    previewCard
                    realLocationCard
                    infoCard
                }
                .padding(16)
            }
            .background(bgColor.ignoresSafeArea())
            .navigationTitle("位置")
            .navigationBarTitleDisplayMode(.inline)
        }
        .navigationViewStyle(StackNavigationViewStyle())
    }

    private var coordinateCard: some View {
        VStack(alignment: .leading, spacing: 10) {
            Text("目标坐标").font(.headline).foregroundColor(accentColor)
            HStack {
                Text("纬度").foregroundColor(mutedColor).frame(width: 52, alignment: .leading)
                TextField("39.908722", text: $store.latitudeText)
                    .keyboardType(.numbersAndPunctuation)
                    .textFieldStyle(RoundedBorderTextFieldStyle())
            }
            HStack {
                Text("经度").foregroundColor(mutedColor).frame(width: 52, alignment: .leading)
                TextField("116.397499", text: $store.longitudeText)
                    .keyboardType(.numbersAndPunctuation)
                    .textFieldStyle(RoundedBorderTextFieldStyle())
            }
            HStack {
                Text("海拔").foregroundColor(mutedColor).frame(width: 52, alignment: .leading)
                TextField("可选", text: $store.altitudeText)
                    .keyboardType(.numbersAndPunctuation)
                    .textFieldStyle(RoundedBorderTextFieldStyle())
            }
            HStack {
                Text("坐标系").foregroundColor(mutedColor).frame(width: 52, alignment: .leading)
                Picker("坐标系", selection: $store.datum) {
                    ForEach(GeoDatum.allCases) { d in
                        Text(d.displayName).tag(d)
                    }
                }
                .pickerStyle(SegmentedPickerStyle())
            }
            HStack(spacing: 10) {
                Button("川师成龙校区") {
                    store.latitudeText = "30.568071"
                    store.longitudeText = "104.199646"
                    store.datum = .wgs84
                    store.startPreview()
                }
                .buttonStyle(SecondaryButtonStyle())
                Button("川师狮子山校区") {
                    store.latitudeText = "30.612683"
                    store.longitudeText = "104.120209"
                    store.datum = .wgs84
                    store.startPreview()
                }
                .buttonStyle(SecondaryButtonStyle())
            }
            if let p = store.inputPoint {
                converted(p)
            } else {
                Text("请输入有效坐标：纬度 -90~90，经度 -180~180")
                    .font(.footnote).foregroundColor(.orange)
            }
            HStack(spacing: 10) {
                Button(action: { store.startPreview() }) {
                    Text("开始模拟").frame(maxWidth: .infinity)
                }
                .buttonStyle(PrimaryButtonStyle())

                Button(action: { store.stopPreview() }) {
                    Text("停止").frame(maxWidth: .infinity)
                }
                .buttonStyle(DangerButtonStyle())
            }
        }
        .card()
    }

    private func converted(_ p: GeoPoint) -> some View {
        let wgs = p.wgs84
        let gcj = Geo.wgs84ToGcj02(latitude: wgs.latitude, longitude: wgs.longitude)
        let bdGcj = Geo.wgs84ToGcj02(latitude: wgs.latitude, longitude: wgs.longitude)
        let bd = Geo.gcj02ToBd09(latitude: bdGcj.latitude, longitude: bdGcj.longitude)
        return VStack(alignment: .leading, spacing: 4) {
            Text(String(format: "WGS-84  %.6f, %.6f", wgs.latitude, wgs.longitude))
            Text(String(format: "GCJ-02  %.6f, %.6f", gcj.latitude, gcj.longitude))
            Text(String(format: "BD-09   %.6f, %.6f", bd.latitude, bd.longitude))
        }
        .font(.system(.footnote, design: .monospaced))
        .foregroundColor(mutedColor)
    }

    private var previewCard: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack {
                Text("当前预览").font(.headline).foregroundColor(accentColor)
                Spacer()
                Text(store.previewActive ? "模拟中" : "未开始")
                    .font(.footnote)
                    .foregroundColor(store.previewActive ? .green : mutedColor)
            }
            Text(String(format: "%.6f, %.6f  (%@)", store.previewLatitude, store.previewLongitude, store.playbackState.label))
                .font(.system(.body, design: .monospaced))
            Text("本 App 的“模拟”仅展示在应用内，不会修改系统级定位。Android 可借助模拟位置接口；iOS 系统级定位由 Windows 控制台通过 USB 开发者定位设置。")
                .font(.footnote).foregroundColor(mutedColor)
            Button(action: { store.addCurrentPointToRoute() }) {
                Text("把当前坐标加入路线").frame(maxWidth: .infinity)
            }
            .buttonStyle(SecondaryButtonStyle())
        }
        .card()
    }

    private var realLocationCard: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text("本机真实定位（只读）").font(.headline).foregroundColor(accentColor)
            if let lat = store.realLatitude, let lng = store.realLongitude {
                Text(String(format: "%.6f, %.6f", lat, lng)).font(.system(.body, design: .monospaced))
            } else {
                Text("尚未读取").foregroundColor(mutedColor).font(.footnote)
            }
            Button(action: { store.readRealLocationOnce() }) {
                Text("读取当前位置").frame(maxWidth: .infinity)
            }
            .buttonStyle(SecondaryButtonStyle())
        }
        .card()
    }

    private var infoCard: some View {
        VStack(alignment: .leading, spacing: 6) {
            Text("说明").font(.headline).foregroundColor(accentColor)
            Text("• 坐标系会先换算到 WGS-84 再用于预览与链接。")
            Text("• 从 Windows 控制台复制的 reloc://set?lat=...&lng=... 可在本 App 打开。")
            Text("• 系统级 USB 定位：在 Windows 上运行 RelocSuite-Setup.exe，连接 iPhone 后点「开始 iOS 开发者定位」。")
        }
        .font(.footnote).foregroundColor(mutedColor)
        .card()
    }
}

// MARK: - 收藏

struct FavoritesView: View {
    @ObservedObject var store: RelocStore
    @State private var newName = ""
    @State private var showAdd = false

    var body: some View {
        NavigationView {
            ScrollView {
                VStack(spacing: 14) {
                    Banner(text: store.message)
                    HStack {
                        TextField("收藏名称", text: $newName).textFieldStyle(RoundedBorderTextFieldStyle())
                        Button("保存") {
                            store.addFavorite(name: newName)
                            newName = ""
                        }
                        .buttonStyle(PrimaryButtonStyle())
                    }
                    ForEach(store.favorites) { fav in
                        HStack(alignment: .top) {
                            VStack(alignment: .leading, spacing: 4) {
                                Text(fav.name).font(.headline)
                                Text("保存坐标 \(fav.formatted(in: fav.datum)) [\(fav.datum.displayName)]")
                                    .font(.system(.footnote, design: .monospaced)).foregroundColor(mutedColor)
                                Text("WGS-84  \(fav.formatted(in: .wgs84))")
                                    .font(.system(.footnote, design: .monospaced)).foregroundColor(mutedColor)
                            }
                            Spacer()
                            Button("载入") {
                                store.loadFavorite(fav)
                            }
                            .buttonStyle(SecondaryButtonStyle())
                            Button("删") {
                                store.deleteFavorite(fav)
                            }
                            .buttonStyle(DangerButtonStyle())
                        }
                        .card()
                    }
                    if store.favorites.isEmpty {
                        Text("暂无收藏。在「位置」页填写坐标后保存。").foregroundColor(mutedColor).font(.footnote)
                    }
                }
                .padding(16)
            }
            .background(bgColor.ignoresSafeArea())
            .navigationTitle("收藏")
            .navigationBarTitleDisplayMode(.inline)
        }
        .navigationViewStyle(StackNavigationViewStyle())
    }
}

// MARK: - 路线

struct RouteView: View {
    @ObservedObject var store: RelocStore

    var body: some View {
        NavigationView {
            ScrollView {
                VStack(spacing: 14) {
                    Banner(text: store.message)
                    VStack(alignment: .leading, spacing: 10) {
                        Text("路线").font(.headline).foregroundColor(accentColor)
                        Text("共 \(store.route.count) 个点 · 总长 \(Geo.formatDistance(store.routeDistanceMeters))")
                            .foregroundColor(mutedColor)
                        HStack {
                            Text("速度 km/h").foregroundColor(mutedColor)
                            TextField("30", text: $store.speedText).keyboardType(.decimalPad).textFieldStyle(RoundedBorderTextFieldStyle())
                            Toggle("循环", isOn: $store.loop)
                                .toggleStyle(SwitchToggleStyle(tint: accentColor))
                        }
                        HStack(spacing: 8) {
                            Button("加入当前点") { store.addCurrentPointToRoute() }.buttonStyle(SecondaryButtonStyle())
                            Button("删最后点") { store.removeLastRoutePoint() }.buttonStyle(SecondaryButtonStyle())
                            Button("清空") { store.clearRoute() }.buttonStyle(DangerButtonStyle())
                        }
                    }
                    .card()

                    VStack(alignment: .leading, spacing: 10) {
                        Text("路线回放预览").font(.headline).foregroundColor(accentColor)
                        Text(String(format: "状态：%@ · 已走 %.0f / %.0f 米", store.playbackState.label, store.previewMeters, store.routeDistanceMeters))
                            .font(.footnote).foregroundColor(mutedColor)
                        HStack(spacing: 8) {
                            Button("开始") { store.startRoute() }.buttonStyle(PrimaryButtonStyle())
                            Button("暂停") { store.pauseRoute() }.buttonStyle(SecondaryButtonStyle())
                            Button("继续") { store.resumeRoute() }.buttonStyle(SecondaryButtonStyle())
                            Button("停止") { store.stopRoute() }.buttonStyle(DangerButtonStyle())
                        }
                    }
                    .card()

                    VStack(alignment: .leading, spacing: 8) {
                        Text("路线点").font(.headline).foregroundColor(accentColor)
                        ForEach(Array(store.route.enumerated()), id: \.element.id) { idx, pt in
                            Text(String(format: "#%02d  %.6f, %.6f", idx + 1, pt.latitude, pt.longitude))
                                .font(.system(.footnote, design: .monospaced)).foregroundColor(mutedColor)
                        }
                        if store.route.isEmpty {
                            Text("暂无路线点。到「位置」页点「把当前坐标加入路线」。").font(.footnote).foregroundColor(mutedColor)
                        }
                    }
                    .card()

                    VStack(alignment: .leading, spacing: 6) {
                        Text("提示").font(.headline).foregroundColor(accentColor)
                        Text("本页路线只做本机预览。真正的系统级路线模拟：Android 在 Windows 控制台点「开始路线」；iOS 用 pymobiledevice3 的 developer dvt simulate-location play。")
                            .font(.footnote).foregroundColor(mutedColor)
                    }
                    .card()
                }
                .padding(16)
            }
            .background(bgColor.ignoresSafeArea())
            .navigationTitle("路线")
            .navigationBarTitleDisplayMode(.inline)
        }
        .navigationViewStyle(StackNavigationViewStyle())
    }
}

// MARK: - 工具

struct ToolsView: View {
    @ObservedObject var store: RelocStore
    @State private var showGpxImporter = false
    @State private var showBackupImporter = false
    @State private var showShare = false
    @State private var shareURL: URL?
    @State private var shareTitle = "分享"
    @State private var showUpdateAlert = false
    @State private var updateMessage = ""
    @State private var updateURL = "https://github.com/gagapanda/reloc-suite/releases/latest"

    var body: some View {
        NavigationView {
            ScrollView {
                VStack(spacing: 14) {
                    Banner(text: store.message)
                    VStack(alignment: .leading, spacing: 10) {
                        Text("GPX 与备份").font(.headline).foregroundColor(accentColor)
                        Button("导入 GPX 轨迹") { showGpxImporter = true }.buttonStyle(SecondaryButtonStyle())
                        Button("导出 GPX（当前路线）") {
                            if let url = store.exportGPX() { shareURL = url; shareTitle = "分享 GPX"; showShare = true }
                        }.buttonStyle(SecondaryButtonStyle())
                        Button("导出 JSON 备份") {
                            if let url = store.exportBackup() { shareURL = url; shareTitle = "分享备份"; showShare = true }
                        }.buttonStyle(SecondaryButtonStyle())
                        Button("导入 JSON 备份") { showBackupImporter = true }.buttonStyle(SecondaryButtonStyle())
                    }
                    .card()

                    VStack(alignment: .leading, spacing: 10) {
                        Text("更新").font(.headline).foregroundColor(accentColor)
                        Button("检查更新") { checkUpdate() }.buttonStyle(SecondaryButtonStyle())
                    }
                    .card()

                    VStack(alignment: .leading, spacing: 10) {
                        Text("链接与 URL Scheme").font(.headline).foregroundColor(accentColor)
                        if let link = store.makeShareLink() {
                            Text(link).font(.system(.footnote, design: .monospaced)).foregroundColor(mutedColor)
                            Button("复制 reloc:// 链接") { store.copyToClipboard(link) }.buttonStyle(SecondaryButtonStyle())
                        } else {
                            Text("坐标无效，无法生成链接").font(.footnote).foregroundColor(.orange)
                        }
                        Button("复制路线启动链接 reloc://route") { store.copyToClipboard("reloc://route") }
                            .buttonStyle(SecondaryButtonStyle())
                        Button("从剪贴板导入 reloc:// 链接") {
                            if let s = UIPasteboard.general.string, let url = URL(string: s), url.scheme == "reloc" {
                                store.handleURL(url)
                            } else {
                                store.message = "剪贴板里没有有效的 reloc:// 链接"
                            }
                        }.buttonStyle(SecondaryButtonStyle())
                    }
                    .card()

                    VStack(alignment: .leading, spacing: 6) {
                        Text("系统级定位说明").font(.headline).foregroundColor(accentColor)
                        Text("iOS 不允许普通 App 修改系统定位（公共 API 层面）。系统级改定位需要在可信电脑上通过 USB 的开发者定位通道注入坐标——本套件的 Windows 控制台集成了 pymobiledevice3 的 developer dvt simulate-location 命令。")
                            .font(.footnote).foregroundColor(mutedColor)
                        Text("参考样本 Reloc 使用了虚拟 MFi 外设 + NMEA 注入，属于私有框架路径；本工程未复刻该路径，因为在未越狱/未签名的普通安装上不可靠。")
                            .font(.footnote).foregroundColor(mutedColor)
                    }
                    .card()
                }
                .padding(16)
            }
            .background(bgColor.ignoresSafeArea())
            .navigationTitle("工具")
            .navigationBarTitleDisplayMode(.inline)
            .fileImporter(isPresented: $showGpxImporter, allowedContentTypes: [UTType(filenameExtension: "gpx") ?? .xml, .xml]) { result in
                switch result {
                case .success(let url):
                    guard url.startAccessingSecurityScopedResource() else { return }
                    defer { url.stopAccessingSecurityScopedResource() }
                    if let data = try? Data(contentsOf: url) { store.importGPX(data: data) }
                case .failure: store.message = "读取 GPX 文件失败"
                }
            }
            .fileImporter(isPresented: $showBackupImporter, allowedContentTypes: [.json]) { result in
                switch result {
                case .success(let url):
                    guard url.startAccessingSecurityScopedResource() else { return }
                    defer { url.stopAccessingSecurityScopedResource() }
                    if let data = try? Data(contentsOf: url) { store.importBackup(data: data) }
                case .failure: store.message = "读取备份文件失败"
                }
            }
            .sheet(isPresented: $showShare) {
                if let url = shareURL {
                    ShareSheet(items: [url])
                }
            }
            .alert("检查更新", isPresented: $showUpdateAlert) {
                Button("打开发布页") {
                    if let url = URL(string: updateURL) { UIApplication.shared.open(url) }
                }
                Button("关闭", role: .cancel) {}
            } message: {
                Text(updateMessage)
            }
        }
        .navigationViewStyle(StackNavigationViewStyle())
    }

    private func checkUpdate() {
        guard let url = URL(string: "https://api.github.com/repos/gagapanda/reloc-suite/releases/latest") else { return }
        var request = URLRequest(url: url)
        request.timeoutInterval = 10
        request.setValue("RelocSuite-iOS", forHTTPHeaderField: "User-Agent")
        URLSession.shared.dataTask(with: request) { data, _, error in
            DispatchQueue.main.async {
                if let data = data,
                   let obj = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
                   let tag = obj["tag_name"] as? String {
                    let current = "1.2.0"
                    if isVersionNewer(tag, than: current) {
                        let notes = (obj["body"] as? String ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
                        updateMessage = "发现新版本 \(tag)\n\n" + (notes.isEmpty ? "点击打开发布页下载。" : String(notes.prefix(500)))
                        updateURL = "https://github.com/gagapanda/reloc-suite/releases/latest"
                    } else {
                        updateMessage = "当前已是最新版本 v\(current)"
                    }
                } else {
                    updateMessage = "检查更新失败：" + (error?.localizedDescription ?? "网络错误")
                }
                showUpdateAlert = true
            }
        }.resume()
    }
}

private func isVersionNewer(_ latest: String, than current: String) -> Bool {
    func parts(_ value: String) -> [Int] {
        value.trimmingCharacters(in: CharacterSet(charactersIn: "vV"))
            .split(whereSeparator: { $0 == "." || $0 == "-" })
            .map { Int($0) ?? 0 }
    }
    let a = parts(latest), b = parts(current)
    for i in 0..<max(a.count, b.count) {
        let va = i < a.count ? a[i] : 0
        let vb = i < b.count ? b[i] : 0
        if va != vb { return va > vb }
    }
    return false
}

// MARK: - 样式与分享

struct PrimaryButtonStyle: ButtonStyle {
    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.subheadline.weight(.semibold))
            .padding(.vertical, 10)
            .padding(.horizontal, 12)
            .background(accentColor.opacity(configuration.isPressed ? 0.7 : 1))
            .foregroundColor(Color(red: 0.03, green: 0.06, blue: 0.12))
            .cornerRadius(10)
    }
}

struct SecondaryButtonStyle: ButtonStyle {
    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.subheadline)
            .padding(.vertical, 10)
            .padding(.horizontal, 12)
            .frame(maxWidth: .infinity)
            .background(Color(red: 0.12, green: 0.16, blue: 0.24).opacity(configuration.isPressed ? 0.6 : 1))
            .foregroundColor(Color(red: 0.9, green: 0.92, blue: 0.95))
            .cornerRadius(10)
    }
}

struct DangerButtonStyle: ButtonStyle {
    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.subheadline)
            .padding(.vertical, 10)
            .padding(.horizontal, 12)
            .frame(maxWidth: .infinity)
            .background(Color(red: 0.5, green: 0.11, blue: 0.11).opacity(configuration.isPressed ? 0.6 : 1))
            .foregroundColor(Color(red: 1, green: 0.89, blue: 0.89))
            .cornerRadius(10)
    }
}

struct ShareSheet: UIViewControllerRepresentable {
    let items: [Any]
    func makeUIViewController(context: Context) -> UIActivityViewController {
        UIActivityViewController(activityItems: items, applicationActivities: nil)
    }
    func updateUIViewController(_ uiViewController: UIActivityViewController, context: Context) {}
}

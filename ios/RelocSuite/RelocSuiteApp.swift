import SwiftUI

@main
struct RelocSuiteApp: App {
    @StateObject private var store = RelocStore()
    @State private var selectedTab = 0
    @State private var showShare = false
    @State private var shareURL: URL?

    var body: some Scene {
        WindowGroup {
            TabView(selection: $selectedTab) {
                PositionView(store: store)
                    .tabItem { Label("位置", systemImage: "location.fill") }
                    .tag(0)
                FavoritesView(store: store)
                    .tabItem { Label("收藏", systemImage: "star.fill") }
                    .tag(1)
                RouteView(store: store)
                    .tabItem { Label("路线", systemImage: "point.topleft.down.curvedto.point.bottomright.up.fill") }
                    .tag(2)
                ToolsView(store: store)
                    .tabItem { Label("工具", systemImage: "wrench.and.screwdriver.fill") }
                    .tag(3)
            }
            .tint(Color(red: 0.13, green: 0.62, blue: 0.93))
            .preferredColorScheme(.dark)
            .onOpenURL { url in store.handleURL(url) }
            .onReceive(store.$message.compactMap { $0 }) { _ in }
        }
    }
}

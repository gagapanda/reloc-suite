import Foundation

/// Simple JSON persistence in Application Support. No external dependencies.
final class PersistStore {
    static let shared = PersistStore()

    private let directory: URL
    private let favoritesKey = "reloc.favorites"
    private let routeKey = "reloc.route"
    private let settingsKey = "reloc.settings"

    private init() {
        let base = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask).first
            ?? FileManager.default.temporaryDirectory
        let dir = base.appendingPathComponent("RelocSuite", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        self.directory = dir
    }

    private var favoritesURL: URL { directory.appendingPathComponent("favorites.json") }
    private var routeURL: URL { directory.appendingPathComponent("route.json") }
    private var settingsURL: URL { directory.appendingPathComponent("settings.json") }

    private static let encoder: JSONEncoder = {
        let e = JSONEncoder()
        e.outputFormatting = [.prettyPrinted, .sortedKeys]
        e.dateEncodingStrategy = .iso8601
        return e
    }()
    private static let decoder: JSONDecoder = {
        let d = JSONDecoder()
        d.dateDecodingStrategy = .iso8601
        return d
    }()

    private func load<T: Decodable>(_ type: T.Type, from url: URL) -> T? {
        guard let data = try? Data(contentsOf: url) else { return nil }
        return try? Self.decoder.decode(type, from: data)
    }

    private func save<T: Encodable>(_ value: T, to url: URL) throws {
        let data = try Self.encoder.encode(value)
        try data.write(to: url, options: .atomic)
    }

    func loadFavorites() -> [FavoritePlace] { load([FavoritePlace].self, from: favoritesURL) ?? [] }
    func saveFavorites(_ items: [FavoritePlace]) { try? save(items, to: favoritesURL) }

    func loadRoute() -> [RoutePoint] { load([RoutePoint].self, from: routeURL) ?? [] }
    func saveRoute(_ items: [RoutePoint]) { try? save(items, to: routeURL) }

    func loadSettings() -> AppSettings { load(AppSettings.self, from: settingsURL) ?? AppSettings() }
    func saveSettings(_ settings: AppSettings) { try? save(settings, to: settingsURL) }
}

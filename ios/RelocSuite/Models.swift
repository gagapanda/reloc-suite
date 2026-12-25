import Foundation

// MARK: - 收藏

/// 收藏的位置。坐标以用户当时选择的坐标系保存，避免损失精度。
struct FavoritePlace: Codable, Identifiable, Hashable {
    var id: UUID
    var name: String
    var latitude: Double
    var longitude: Double
    var datum: GeoDatum
    var note: String
    var createdAt: Date

    init(id: UUID = UUID(),
         name: String,
         latitude: Double,
         longitude: Double,
         datum: GeoDatum,
         note: String = "",
         createdAt: Date = Date()) {
        self.id = id
        self.name = name
        self.latitude = latitude
        self.longitude = longitude
        self.datum = datum
        self.note = note
        self.createdAt = createdAt
    }

    var point: GeoPoint {
        GeoPoint(latitude: latitude, longitude: longitude, datum: datum)
    }

    /// 按任意坐标系显示。
    func formatted(in target: GeoDatum) -> String {
        let p = Geo.convert(point, to: target)
        return String(format: "%.5f, %.5f", p.latitude, p.longitude)
    }
}

// MARK: - 路线

/// 路线中的一个点。datum 为该点坐标所属坐标系；加入路线时统一记录为 WGS-84，
/// 这样不同来源的点不会互相混淆。
struct RoutePoint: Codable, Identifiable, Hashable {
    var id: UUID
    var latitude: Double
    var longitude: Double
    var datum: GeoDatum
    var addedAt: Date

    init(id: UUID = UUID(),
         latitude: Double,
         longitude: Double,
         datum: GeoDatum = .wgs84,
         addedAt: Date = Date()) {
        self.id = id
        self.latitude = latitude
        self.longitude = longitude
        self.datum = datum
        self.addedAt = addedAt
    }

    init(point: GeoPoint) {
        self.init(latitude: point.latitude, longitude: point.longitude, datum: point.datum)
    }

    var point: GeoPoint {
        GeoPoint(latitude: latitude, longitude: longitude, datum: datum)
    }
}

/// 路线预览状态。
enum RoutePlaybackState: Equatable {
    case idle
    case playing
    case paused
    case finished

    var label: String {
        switch self {
        case .idle: return "未开始"
        case .playing: return "播放中"
        case .paused: return "已暂停"
        case .finished: return "已完成"
        }
    }
}

// MARK: - 设置

/// 全部持久化设置。
struct AppSettings: Codable, Equatable {
    /// 位置页最近一次选择的坐标系。
    var datum: GeoDatum = .wgs84
    /// 路线预览速度，单位 km/h。
    var speedKmh: Double = 30
    /// 路线到达终点后是否从头循环。
    var loop: Bool = false
    /// 位置页上次填写的纬度、经度、海拔文本，下次启动时恢复。
    var lastLatitude: String = "39.9087"
    var lastLongitude: String = "116.3975"
    var lastAltitude: String = ""

    init() {}
}

// MARK: - 备份

/// JSON 备份结构（收藏 + 路线 + 设置）。版本号方便日后迁移。
struct BackupPayload: Codable {
    var version: Int = 1
    var exportedAt: Date = Date()
    var favorites: [FavoritePlace]
    var route: [RoutePoint]
    var settings: AppSettings

    init(favorites: [FavoritePlace], route: [RoutePoint], settings: AppSettings) {
        self.favorites = favorites
        self.route = route
        self.settings = settings
    }
}

// MARK: - 表单校验

/// 位置输入表单的校验结果。
enum CoordinateValidationError: Error, Equatable {
    case emptyLatitude
    case emptyLongitude
    case invalidNumber
    case latitudeOutOfRange
    case longitudeOutOfRange

    var message: String {
        switch self {
        case .emptyLatitude: return "请输入纬度"
        case .emptyLongitude: return "请输入经度"
        case .invalidNumber: return "请输入有效的十进制数字"
        case .latitudeOutOfRange: return "纬度需在 -90 到 90 之间"
        case .longitudeOutOfRange: return "经度需在 -180 到 180 之间"
        }
    }
}

enum CoordinateParser {
    /// 校验并解析十进制纬度/经度字符串。支持前导 +/-、空白与小数。
    static func parse(latitude: String, longitude: String) -> Result<GeoPoint, CoordinateValidationError> {
        let latText = latitude.trimmingCharacters(in: .whitespacesAndNewlines)
        let lngText = longitude.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !latText.isEmpty else { return .failure(.emptyLatitude) }
        guard !lngText.isEmpty else { return .failure(.emptyLongitude) }
        guard let lat = parseDecimal(latText), let lng = parseDecimal(lngText) else {
            return .failure(.invalidNumber)
        }
        guard lat >= -90, lat <= 90 else { return .failure(.latitudeOutOfRange) }
        guard lng >= -180, lng <= 180 else { return .failure(.longitudeOutOfRange) }
        return .success(GeoPoint(latitude: lat, longitude: lng, datum: .wgs84))
    }

    /// Decimal 文本解析：拒绝科学计数法以外的异常输入，只接受纯十进制写法，避免 "1,2"、"12abc" 之类被宽松解析。
    static func parseDecimal(_ text: String) -> Double? {
        var body = text
        var seenDigit = false
        var seenDot = false
        if body.hasPrefix("+") || body.hasPrefix("-") {
            body.removeFirst()
        }
        guard !body.isEmpty else { return nil }
        for ch in body {
            if ch >= "0" && ch <= "9" {
                seenDigit = true
            } else if ch == "." {
                guard !seenDot else { return nil }
                seenDot = true
            } else {
                return nil
            }
        }
        guard seenDigit, let value = Double(text), value.isFinite else { return nil }
        return value
    }

    /// 速度输入（km/h）。
    static func parseSpeed(_ text: String) -> Double? {
        let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard let value = parseDecimal(trimmed), value > 0, value <= 2000 else { return nil }
        return value
    }
}

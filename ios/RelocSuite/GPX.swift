import Foundation
import CoreFoundation

/// 从 GPX 解析出的单个点。
struct GPXPoint: Equatable {
    var latitude: Double
    var longitude: Double
    var elevation: Double?
    var name: String?

    var geoPoint: GeoPoint {
        GeoPoint(latitude: latitude, longitude: longitude, datum: .wgs84)
    }
}

enum GPXError: Error, Equatable {
    case invalidXML
    case noPointsFound
    case tooManyPoints(limit: Int)

    var message: String {
        switch self {
        case .invalidXML:
            return "文件不是有效的 GPX/XML 内容"
        case .noPointsFound:
            return "没有在文件中找到有效的 trkpt、rtept 或 wpt 坐标点"
        case .tooManyPoints(let limit):
            return "文件中的坐标点超过 \(limit) 个，请精简后再导入"
        }
    }
}

/// GPX 1.1 读写。GPX 标准规定坐标为 WGS-84，因此解析结果一律标记为 WGS-84。
enum GPX {
    /// 单次导入的点数上限，避免异常文件拖垮界面。
    static let maxPointCount = 20000

    // MARK: - 解析

    /// 解析 GPX 数据中的全部坐标点（trkpt、rtept、wpt 都会被收集，保持文档顺序）。
    /// 坐标取 `lat`/`lon` 属性；这是 GPX 1.1 规范要求的写法。
    static func parse(data: Data) throws -> [GPXPoint] {
        // 先用 UTF-8 解析；失败时尝试常见的中文编码（GB18030 / UTF-16）。
        if let points = try? parseUTF8(data: data) {
            return points
        }
        if let text = decodeFallback(data), let utf8 = text.data(using: .utf8),
           let points = try? parseUTF8(data: utf8) {
            return points
        }
        throw GPXError.invalidXML
    }

    private static func parseUTF8(data: Data) throws -> [GPXPoint] {
        let delegate = GPXParserDelegate()
        let parser = XMLParser(data: data)
        parser.delegate = delegate
        parser.shouldResolveExternalEntities = false
        let finished = parser.parse()
        if let points = try? validated(delegate.points) {
            // 即使 XML 收尾不规范，只要已经读到有效坐标点就容忍。
            return points
        }
        if !finished {
            throw GPXError.invalidXML
        }
        return try validated(delegate.points)
    }

    private static func decodeFallback(_ data: Data) -> String? {
        // 0x0632 = kCFStringEncodingGB_18030_2000；经 CFStringConvertEncodingToNSStringEncoding 映射为 NSStringEncoding。
        let gb18030 = String.Encoding(rawValue: CFStringConvertEncodingToNSStringEncoding(CFStringEncoding(0x0632)))
        if let text = String(data: data, encoding: gb18030) {
            return text
        }
        return String(data: data, encoding: .utf16)
    }

    private static func validated(_ points: [GPXPoint]) throws -> [GPXPoint] {
        guard !points.isEmpty else { throw GPXError.noPointsFound }
        guard points.count <= maxPointCount else { throw GPXError.tooManyPoints(limit: maxPointCount) }
        return points
    }

    // MARK: - 生成

    /// 把路线点（任意坐标系）统一转换到 WGS-84 后写成 GPX 1.1 文本。
    static func makeGPX(points: [RoutePoint], routeName: String, creator: String = "Reloc Suite") -> String {
        let iso = ISO8601DateFormatter()
        iso.formatOptions = [.withInternetDateTime]
        let stamp = iso.string(from: Date())
        var lines: [String] = []
        lines.append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>")
        lines.append("<gpx version=\"1.1\" creator=\"\(escape(creator))\" xmlns=\"http://www.topografix.com/GPX/1/1\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:schemaLocation=\"http://www.topografix.com/GPX/1/1 http://www.topografix.com/GPX/1/1/gpx.xsd\">")
        lines.append("  <metadata>")
        lines.append("    <name>\(escape(routeName))</name>")
        lines.append("    <time>\(stamp)</time>")
        lines.append("  </metadata>")
        lines.append("  <trk>")
        lines.append("    <name>\(escape(routeName))</name>")
        lines.append("    <trkseg>")
        for (index, point) in points.enumerated() {
            let wgs = point.point.wgs84
            lines.append("      <trkpt lat=\"\(formatCoordinate(wgs.latitude))\" lon=\"\(formatCoordinate(wgs.longitude))\">")
            lines.append("        <name>P\(index + 1)</name>")
            lines.append("      </trkpt>")
        }
        lines.append("    </trkseg>")
        lines.append("  </trk>")
        lines.append("</gpx>")
        lines.append("")
        return lines.joined(separator: "\n")
    }

    private static func formatCoordinate(_ value: Double) -> String {
        // 1e-7 度约等于 1 厘米，足以无损表达 GPX 坐标。
        String(format: "%.7f", value)
    }

    private static func escape(_ text: String) -> String {
        var out = text
        out = out.replacingOccurrences(of: "&", with: "&amp;")
        out = out.replacingOccurrences(of: "<", with: "&lt;")
        out = out.replacingOccurrences(of: ">", with: "&gt;")
        out = out.replacingOccurrences(of: "\"", with: "&quot;")
        out = out.replacingOccurrences(of: "'", with: "&apos;")
        return out
    }
}

// MARK: - XMLParser 代理

private final class GPXParserDelegate: NSObject, XMLParserDelegate {
    var points: [GPXPoint] = []

    private var currentPoint: GPXPoint?
    private var currentElement: String = ""
    private var currentName: String = ""

    func parser(_ parser: XMLParser,
                didStartElement elementName: String,
                namespaceURI: String?,
                qualifiedName qName: String?,
                attributes attributeDict: [String: String]) {
        let name = normalize(elementName)
        currentElement = name
        if name == "trkpt" || name == "rtept" || name == "wpt" {
            let latValue = attributeDict["lat"] ?? attributeDict["Lat"] ?? attributeDict["LAT"]
            let lonValue = attributeDict["lon"] ?? attributeDict["lng"] ?? attributeDict["Lon"] ?? attributeDict["LON"]
            let lat = latValue.flatMap { Double($0.trimmingCharacters(in: .whitespaces)) } ?? .nan
            let lon = lonValue.flatMap { Double($0.trimmingCharacters(in: .whitespaces)) } ?? .nan
            currentPoint = GPXPoint(latitude: lat, longitude: lon, elevation: nil, name: nil)
            currentName = ""
        }
    }

    func parser(_ parser: XMLParser, foundCharacters string: String) {
        guard currentPoint != nil else { return }
        let trimmed = string.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !trimmed.isEmpty else { return }
        switch currentElement {
        case "name":
            if currentName.isEmpty {
                currentName = trimmed
            } else {
                currentName += " " + trimmed
            }
        case "ele":
            if currentPoint?.elevation == nil {
                currentPoint?.elevation = Double(trimmed)
            }
        default:
            break
        }
    }

    func parser(_ parser: XMLParser,
                didEndElement elementName: String,
                namespaceURI: String?,
                qualifiedName qName: String?) {
        let name = normalize(elementName)
        if name == "trkpt" || name == "rtept" || name == "wpt" {
            if var point = currentPoint {
                point.name = currentName.isEmpty ? nil : currentName
                if Geo.isValid(latitude: point.latitude, longitude: point.longitude) {
                    points.append(point)
                }
            }
            currentPoint = nil
            currentName = ""
        }
        currentElement = ""
    }

    private func normalize(_ name: String) -> String {
        // 去掉命名空间前缀，如 "gpx:trkpt" → "trkpt"。
        if let range = name.range(of: ":") {
            return String(name[range.upperBound...]).lowercased()
        }
        return name.lowercased()
    }
}

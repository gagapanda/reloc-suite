using System.Text;

namespace RelocSuite;

public static class Gpx
{
    public static string Build(IEnumerable<(double Lat, double Lng, string? Name)> points)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.AppendLine("<gpx version=\"1.1\" creator=\"RelocSuite\" xmlns=\"http://www.topografix.com/GPX/1/1\">");
        sb.AppendLine("  <trk><name>Reloc Suite Route</name><trkseg>");
        foreach (var (lat, lng, name) in points)
        {
            sb.AppendLine($"    <trkpt lat=\"{Geo.Format(lat)}\" lon=\"{Geo.Format(lng)}\"><name>{System.Security.SecurityElement.Escape(name ?? "")}</name></trkpt>");
        }
        sb.AppendLine("  </trkseg></trk>");
        sb.AppendLine("</gpx>");
        return sb.ToString();
    }

    public static List<(double Lat, double Lng, string Name)> Parse(string xml)
    {
        var result = new List<(double, double, string)>();
        try
        {
            var doc = new System.Xml.XmlDocument();
            doc.XmlResolver = null;
            doc.LoadXml(xml);
            var nodes = doc.SelectNodes("//*[local-name()='trkpt' or local-name()='rtept' or local-name()='wpt']");
            if (nodes is null) return result;
            foreach (System.Xml.XmlNode node in nodes)
            {
                var latAttr = node.Attributes?["lat"];
                var lonAttr = node.Attributes?["lon"];
                if (latAttr is null || lonAttr is null) continue;
                if (!double.TryParse(latAttr.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var lat)) continue;
                if (!double.TryParse(lonAttr.Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var lng)) continue;
                if (!Geo.IsValidLatLng(lat, lng)) continue;
                var name = node.SelectSingleNode("*[local-name()='name']")?.InnerText ?? "";
                result.Add((lat, lng, name.Trim()));
            }
        }
        catch { }
        return result;
    }
}

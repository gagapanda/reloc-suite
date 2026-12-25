using RelocSuite;

namespace RelocSuiteTests;

internal static class Program
{
    private static int _failures;

    private static void Check(string name, bool ok, string? detail = null)
    {
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}{(detail is null ? "" : "  " + detail)}");
        if (!ok) _failures++;
    }

    private static void Near(string name, double actual, double expected, double tol)
    {
        var ok = Math.Abs(actual - expected) <= tol;
        Check(name, ok, $"actual={actual:F6} expected={expected:F6} tol={tol}");
    }

    private static int Main()
    {
        AppPaths.OverrideDataDir = Path.Combine(Path.GetTempPath(), "relocsuitetests-" + Guid.NewGuid().ToString("N"));
        try
        {
            return RunAll();
        }
        finally
        {
            try { Directory.Delete(AppPaths.OverrideDataDir, true); } catch { }
        }
    }

    private static int RunAll()
    {
        // Tiananmen: WGS-84 39.908722,116.397499 -> GCJ-02 approx 39.910095,116.403694 (common values)
        var (gLat, gLng) = Geo.Wgs84ToGcj02(39.908722, 116.397499);
        Check("WGS84->GCJ02 offset in range", gLat > 39.909 && gLng > 116.400, $"{gLat:F6},{gLng:F6}");
        var (wLat, wLng) = Geo.Gcj02ToWgs84(gLat, gLng);
        Near("GCJ02 round-trip lat", wLat, 39.908722, 1e-6);
        Near("GCJ02 round-trip lng", wLng, 116.397499, 1e-6);

        var (bLat, bLng) = Geo.Gcj02ToBd09(gLat, gLng);
        var (g2Lat, g2Lng) = Geo.Bd09ToGcj02(bLat, bLng);
        Near("BD09 round-trip lat", g2Lat, gLat, 1e-5);
        Near("BD09 round-trip lng", g2Lng, gLng, 1e-5);
        var (twLat, twLng) = Geo.ToWgs84(bLat, bLng, "BD-09");
        Near("BD09->WGS84 lat", twLat, 39.908722, 1e-5);
        Near("BD09->WGS84 lng", twLng, 116.397499, 1e-5);

        var (oLat, oLng) = Geo.Wgs84ToGcj02(48.8566, 2.3522);
        Near("Out of China unchanged lat", oLat, 48.8566, 1e-12);
        Near("Out of China unchanged lng", oLng, 2.3522, 1e-12);

        Check("Invalid latitude rejected", !Geo.IsValidLatLng(91, 0));
        Check("Invalid longitude rejected", !Geo.IsValidLatLng(0, 181));
        Check("Parse ok", Geo.TryParseLatLng("39.9", "116.4", out var pLat, out var pLng) && pLat == 39.9 && pLng == 116.4);
        Check("Parse rejects garbage", !Geo.TryParseLatLng("abc", "116.4", out _, out _));

        var dist = Geo.DistanceKm(39.908722, 116.397499, 39.918722, 116.397499);
        Near("Distance ~1.112 km per 0.01 deg lat", dist, 1.1119, 0.002);

        var gpx = Gpx.Build(new[] { (39.9, 116.4, "A"), (39.95, 116.45, "B & C") });
        var pts = Gpx.Parse(gpx);
        Check("GPX parse count", pts.Count == 2, pts.Count.ToString());
        Check("GPX parse coords", pts.Count == 2 && Math.Abs(pts[0].Lat - 39.9) < 1e-9 && Math.Abs(pts[1].Lng - 116.45) < 1e-9);
        Check("GPX rejects invalid", Gpx.Parse("<gpx><trkpt lat='95' lon='0'/></gpx>").Count == 0);

        var store = new RelocStore();
        store.Favorites.Add(new Favorite { Name = "家", Lat = 39.9, Lng = 116.4 });
        store.Routes.Add(new SavedRoute { Name = "路线A", Points = new List<RoutePoint> { new() { Lat = 39.9, Lng = 116.4 }, new() { Lat = 39.95, Lng = 116.45 } } });
        var json = System.Text.Json.JsonSerializer.Serialize(new { schema = "reloc-suite/1", favorites = store.Favorites, routes = store.Routes });
        var importer = new RelocStore();
        var msg = importer.ImportBackup(json);
        Check("Backup import", importer.Favorites.Count == 1 && importer.Routes.Count == 1, msg ?? "");
        Check("Backup import rejects garbage", (importer.ImportBackup("not json") ?? "").Contains("无效"));

        Console.WriteLine(_failures == 0 ? "ALL TESTS PASSED" : $"{_failures} TEST(S) FAILED");
        return _failures == 0 ? 0 : 1;
    }
}

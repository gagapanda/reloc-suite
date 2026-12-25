using System.Globalization;
using System.Text;

namespace RelocSuite;

internal static class Program
{
    internal const string AppName = "Reloc Suite";
    internal const string Version = "1.0.0";

    [STAThread]
    private static int Main(string[] args)
    {
        // Headless self-test for CI and for verifying a published build without a desktop session.
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--version")
            {
                File.WriteAllText(args.Length > i + 1 ? args[i + 1] : Path.Combine(AppPaths.DataDir, "version.txt"), $"{AppName} {Version}");
                return 0;
            }
            if (args[i] == "--write-icon" && i + 1 < args.Length)
            {
                IconFactory.WriteIcoFile(args[i + 1]);
                return 0;
            }
            if (args[i] == "--selftest")
            {
                var report = Path.Combine(Path.GetTempPath(), "relocsuite-selftest.txt");
                if (i + 1 < args.Length) report = args[i + 1];
                var ok = SelfTest.Run(report);
                return ok ? 0 : 1;
            }
        }

        ApplicationConfiguration.Initialize();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.Run(new MainForm());
        return 0;
    }
}

internal static class SelfTest
{
    public static bool Run(string reportPath)
    {
        var sb = new StringBuilder();
        var failures = 0;
        void Check(string name, bool ok, string? detail = null)
        {
            sb.AppendLine($"{(ok ? "PASS" : "FAIL")}  {name}{(detail is null ? "" : "  " + detail)}");
            if (!ok) failures++;
        }

        var (gLat, gLng) = Geo.Wgs84ToGcj02(39.908722, 116.397499);
        Check("WGS84->GCJ02", gLat > 39.909 && gLng > 116.400, $"{gLat:F6},{gLng:F6}");
        var (wLat, wLng) = Geo.Gcj02ToWgs84(gLat, gLng);
        Check("GCJ02 round-trip", Math.Abs(wLat - 39.908722) < 1e-6 && Math.Abs(wLng - 116.397499) < 1e-6);
        var (bLat, bLng) = Geo.Gcj02ToBd09(gLat, gLng);
        var (tLat, tLng) = Geo.ToWgs84(bLat, bLng, "BD-09");
        Check("BD09->WGS84", Math.Abs(tLat - 39.908722) < 1e-5 && Math.Abs(tLng - 116.397499) < 1e-5);
        var (oL, oN) = Geo.Wgs84ToGcj02(48.8566, 2.3522);
        Check("Outside China unchanged", oL == 48.8566 && oN == 2.3522);
        Check("LatLng validation", !Geo.IsValidLatLng(91, 0) && !Geo.IsValidLatLng(0, 181) && Geo.IsValidLatLng(0, 0));
        var pts = Gpx.Parse(Gpx.Build(new[] { (39.9, 116.4, (string?)"A"), (39.95, 116.45, (string?)"B") }));
        Check("GPX round-trip", pts.Count == 2 && Math.Abs(pts[1].Lat - 39.95) < 1e-9);
        var d = Geo.DistanceKm(39.908722, 116.397499, 39.918722, 116.397499);
        Check("Haversine distance", Math.Abs(d - 1.1119) < 0.002, d.ToString("F4", CultureInfo.InvariantCulture));
        Check("Android controller finds no crash", new AndroidController().Status() is not null);
        Check("iOS controller finds no crash", new IosController().PythonStatus() is not null);

        sb.AppendLine(failures == 0 ? "ALL TESTS PASSED" : $"{failures} TEST(S) FAILED");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
            File.WriteAllText(reportPath, sb.ToString());
        }
        catch { }
        return failures == 0;
    }
}

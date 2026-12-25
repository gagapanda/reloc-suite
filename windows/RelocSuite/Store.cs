using System.Text.Json;
using System.Text.Json.Nodes;

namespace RelocSuite;

public static class AppPaths
{
    public static string ExeDir => AppContext.BaseDirectory;
    public static string? OverrideDataDir { get; set; }
    public static string DataDir
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(OverrideDataDir))
            {
                Directory.CreateDirectory(OverrideDataDir!);
                return OverrideDataDir!;
            }
            var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(baseDir)) baseDir = Path.GetTempPath();
            var dir = Path.Combine(baseDir, "RelocSuite");
            try { Directory.CreateDirectory(dir); }
            catch
            {
                dir = Path.Combine(Path.GetTempPath(), "RelocSuite");
                Directory.CreateDirectory(dir);
            }
            return dir;
        }
    }
    public static string SettingsFile => Path.Combine(DataDir, "settings.json");
    public static string FavoritesFile => Path.Combine(DataDir, "favorites.json");
    public static string RoutesFile => Path.Combine(DataDir, "routes.json");
    public static string ToolkitDir => Path.Combine(ExeDir, "toolkit");
    public static string LatestLinkDir => Path.Combine(DataDir, "latest");
}

public sealed class Favorite
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public double Lat { get; set; }
    public double Lng { get; set; }
    public string Datum { get; set; } = "WGS-84";
}

public sealed class SavedRoute
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public List<RoutePoint> Points { get; set; } = new();
    public double SpeedKmh { get; set; } = 5.0;
}

public sealed class AppSettings
{
    public string AndroidPackage { get; set; } = "com.relocsuite.android";
    public string LastSerial { get; set; } = "";
    public string AdbPath { get; set; } = "";
    public string PythonPath { get; set; } = "";
    public string LastDatum { get; set; } = "WGS-84";
    public string LastLat { get; set; } = "39.908722";
    public string LastLng { get; set; } = "116.397499";
    public bool AutoRefresh { get; set; } = true;
}

public sealed class RelocStore
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };
    public AppSettings Settings { get; set; } = new();
    public List<Favorite> Favorites { get; set; } = new();
    public List<SavedRoute> Routes { get; set; } = new();

    public static RelocStore Load()
    {
        var s = new RelocStore();
        try { s.Settings = LoadJson<AppSettings>(AppPaths.SettingsFile) ?? new AppSettings(); } catch { s.Settings = new AppSettings(); }
        try { s.Favorites = LoadJson<List<Favorite>>(AppPaths.FavoritesFile) ?? new(); } catch { s.Favorites = new(); }
        try { s.Routes = LoadJson<List<SavedRoute>>(AppPaths.RoutesFile) ?? new(); } catch { s.Routes = new(); }
        return s;
    }

    public void SaveSettings() => SaveJson(AppPaths.SettingsFile, Settings);
    public void SaveFavorites() => SaveJson(AppPaths.FavoritesFile, Favorites);
    public void SaveRoutes() => SaveJson(AppPaths.RoutesFile, Routes);

    private static T? LoadJson<T>(string path)
    {
        if (!File.Exists(path)) return default;
        return JsonSerializer.Deserialize<T>(File.ReadAllText(path), JsonOpts);
    }

    private static void SaveJson<T>(string path, T value)
    {
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, JsonOpts));
        File.Move(tmp, path, true);
    }

    /// <summary>Writes a shareable JSON snapshot (favorites + routes + last position) to a stable folder.</summary>
    public string WriteShareSnapshot()
    {
        Directory.CreateDirectory(AppPaths.LatestLinkDir);
        var obj = new JsonObject
        {
            ["schema"] = "reloc-suite/1",
            ["exportedAt"] = DateTimeOffset.UtcNow.ToString("O"),
            ["favorites"] = JsonSerializer.SerializeToNode(Favorites, JsonOpts),
            ["routes"] = JsonSerializer.SerializeToNode(Routes, JsonOpts),
            ["lastPosition"] = new JsonObject
            {
                ["lat"] = Settings.LastLat,
                ["lng"] = Settings.LastLng,
                ["datum"] = Settings.LastDatum
            }
        };
        var path = Path.Combine(AppPaths.LatestLinkDir, "latest.json");
        File.WriteAllText(path, obj.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    public string? ImportBackup(string json)
    {
        try
        {
            var node = JsonNode.Parse(json);
            if (node is not JsonObject obj) return "备份不是一个 JSON 对象";
            var addedFav = 0; var addedRoute = 0;
            if (obj["favorites"] is JsonArray favs)
            {
                foreach (var f in favs.OfType<JsonObject>())
                {
                    var fav = f.Deserialize<Favorite>();
                    if (fav is null || string.IsNullOrWhiteSpace(fav.Name)) continue;
                    if (Favorites.All(x => x.Id != fav.Id))
                    {
                        Favorites.Add(fav);
                        addedFav++;
                    }
                }
            }
            if (obj["routes"] is JsonArray routes)
            {
                foreach (var r in routes.OfType<JsonObject>())
                {
                    var route = r.Deserialize<SavedRoute>();
                    if (route is null || route.Points.Count == 0) continue;
                    if (Routes.All(x => x.Id != route.Id))
                    {
                        Routes.Add(route);
                        addedRoute++;
                    }
                }
            }
            SaveFavorites(); SaveRoutes();
            return $"导入完成：收藏 +{addedFav}，路线 +{addedRoute}";
        }
        catch (Exception ex) { return "备份格式无效：" + ex.Message; }
    }
}

using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RelocSuite;

public enum ToolState { Ok, Missing, Error }

public sealed record ToolInfo(string Name, string Path, ToolState State, string Detail);

public sealed record AdbDevice(string Serial, string State, string Model, string AndroidVersion);

public sealed class CommandResult
{
    public int ExitCode { get; init; }
    public string StdOut { get; init; } = "";
    public string StdErr { get; init; } = "";
    public bool TimedOut { get; init; }
    public bool Success => ExitCode == 0 && !TimedOut;
    public string Combined => string.Join("\n", new[] { StdOut.Trim(), StdErr.Trim() }.Where(x => x.Length > 0));
}

public static class Proc
{
    public static CommandResult Run(string fileName, IEnumerable<string> args, string? workingDirectory = null,
        int timeoutMs = 15000, CancellationToken ct = default)
    {
        try
        {
            using var p = new Process();
            p.StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                WorkingDirectory = workingDirectory ?? Environment.CurrentDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            foreach (var a in args) p.StartInfo.ArgumentList.Add(a);
            p.Start();
            var outTask = p.StandardOutput.ReadToEndAsync(ct);
            var errTask = p.StandardError.ReadToEndAsync(ct);
            var exited = p.WaitForExit(timeoutMs);
            if (!exited)
            {
                try { p.Kill(true); } catch { }
                return new CommandResult { ExitCode = -1, TimedOut = true, StdOut = outTask.IsCompletedSuccessfully ? outTask.Result : "", StdErr = "命令超时" };
            }
            Task.WaitAll(outTask, errTask);
            return new CommandResult { ExitCode = p.ExitCode, StdOut = outTask.Result, StdErr = errTask.Result };
        }
        catch (Exception ex)
        {
            return new CommandResult { ExitCode = -2, StdErr = ex.Message };
        }
    }

    public static string? FindOnPath(string exe)
    {
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim(), exe);
                if (File.Exists(candidate)) return candidate;
            }
            catch { }
        }
        return null;
    }
}

public sealed class AndroidController
{
    public string? Adb { get; }
    public string ToolkitDir { get; }
    public AndroidController()
    {
        ToolkitDir = AppPaths.ToolkitDir;
        Adb = LocateAdb();
    }

    private string? LocateAdb()
    {
        var env = Environment.GetEnvironmentVariable("RELOC_ADB");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env)) return env;
        foreach (var c in new[]
                 {
                     Path.Combine(ToolkitDir, "adb.exe"),
                     Path.Combine(ToolkitDir, "platform-tools", "adb.exe"),
                     Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Android", "Sdk", "platform-tools", "adb.exe"),
                 })
            if (File.Exists(c)) return c;
        return Proc.FindOnPath("adb.exe") ?? Proc.FindOnPath("adb");
    }

    public ToolInfo Status()
    {
        if (Adb is null) return new ToolInfo("Android Platform Tools (adb)", "", ToolState.Missing, "未找到 adb.exe；安装 Android platform-tools 或放到 toolkit 目录");
        var r = Proc.Run(Adb, new[] { "version" }, timeoutMs: 8000);
        var first = r.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? r.StdErr.Trim();
        return new ToolInfo("Android Platform Tools (adb)", Adb, r.Success ? ToolState.Ok : ToolState.Error, first);
    }

    public List<AdbDevice> ListDevices()
    {
        var list = new List<AdbDevice>();
        if (Adb is null) return list;
        var r = Proc.Run(Adb, new[] { "devices", "-l" }, timeoutMs: 10000);
        if (!r.Success) return list;
        foreach (var raw in r.StdOut.Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("List of devices") || line.StartsWith("*")) continue;
            var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;
            var serial = parts[0];
            var state = parts[1];
            var model = parts.FirstOrDefault(x => x.StartsWith("model:"))?.Substring(6) ?? "";
            list.Add(new AdbDevice(serial, state, model, ""));
        }
        return list;
    }

    public CommandResult RunAdb(string serial, params string[] args)
    {
        if (Adb is null) return new CommandResult { ExitCode = -2, StdErr = "adb 未配置" };
        var all = new List<string> { "-s", serial };
        all.AddRange(args);
        return Proc.Run(Adb, all, timeoutMs: 30000);
    }

    /// <summary>Checks GET / sets the mock-location app-op; newer Android versions refuse adb's set, which is reported clearly.</summary>
    public CommandResult EnsureMockApp(string serial, string package)
    {
        var res = new List<string>();
        var allow = RunAdb(serial, "shell", "appops", "get", package, "android:mock_location");
        res.Add("appops: " + allow.Combined.Trim());
        if (!allow.StdOut.Contains("allow", StringComparison.OrdinalIgnoreCase))
        {
            var set = RunAdb(serial, "shell", "appops", "set", package, "android:mock_location", "allow");
            res.Add("appops set: " + set.Combined.Trim());
            if (!set.Success)
                res.Add("提示：新系统通常禁止 adb 直接授予模拟位置权限，请在手机上打开「开发者选项 → 选择模拟位置信息应用」手动选择 Reloc Suite，或点击「打开开发者选项」。");
        }
        var sec = RunAdb(serial, "shell", "settings", "put", "secure", "mock_location", "1");
        res.Add("settings mock_location: " + sec.Combined.Trim());
        return new CommandResult { ExitCode = 0, StdOut = string.Join("\n", res) };
    }

    public CommandResult StartActivity(string serial, string component, params string[] extras)
    {
        var args = new List<string> { "shell", "am", "start", "-n", component };
        args.AddRange(extras);
        return RunAdb(serial, args.ToArray());
    }

    public CommandResult GrantLocationPermissions(string serial, string package)
    {
        var buf = new StringBuilder();
        foreach (var perm in new[] { "android.permission.ACCESS_FINE_LOCATION", "android.permission.ACCESS_COARSE_LOCATION" })
        {
            var r = RunAdb(serial, "shell", "pm", "grant", package, perm);
            buf.AppendLine($"{perm}: {(r.Success ? "ok" : r.Combined.Trim())}");
        }
        return new CommandResult { ExitCode = 0, StdOut = buf.ToString() };
    }
}

public sealed class IosController
{
    public string? Python { get; }
    public string? Pymo { get; private set; }
    public string ToolkitDir { get; }
    public IosController()
    {
        ToolkitDir = AppPaths.ToolkitDir;
        Python = LocatePython();
        Pymo = LocatePymo();
    }

    private string? LocatePython()
    {
        var env = Environment.GetEnvironmentVariable("RELOC_PYTHON");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env)) return env;
        foreach (var c in new[] { Path.Combine(ToolkitDir, "python.exe"), Path.Combine(ToolkitDir, "python", "python.exe") })
            if (File.Exists(c)) return c;
        return Proc.FindOnPath("python.exe") ?? Proc.FindOnPath("python") ?? Proc.FindOnPath("py.exe");
    }

    private string? LocatePymo()
    {
        if (Python is null) return null;
        var r = Proc.Run(Python, new[] { "-m", "mobiledevice3", "version" }, timeoutMs: 8000);
        return r.ExitCode == 0 ? ProgramName(Python) : null;
    }

    private static string ProgramName(string path) => System.IO.Path.GetFileNameWithoutExtension(path).Equals("py", StringComparison.OrdinalIgnoreCase) ? "py" : "python";

    public ToolInfo PythonStatus()
    {
        if (Python is null) return new ToolInfo("Python 3", "", ToolState.Missing, "未找到 Python；iOS USB 开发者定位需要 Python 3 + pymobiledevice3");
        var r = Proc.Run(Python, new[] { "--version" }, timeoutMs: 8000);
        return new ToolInfo("Python 3", Python, r.Success ? ToolState.Ok : ToolState.Error, r.Combined.Trim());
    }

    public ToolInfo PymoStatus()
    {
        if (Pymo is not null) return new ToolInfo("pymobiledevice3", "python -m mobiledevice3", ToolState.Ok, "已就绪，可通过 USB 连接 iPhone");
        if (Python is not null) return new ToolInfo("pymobiledevice3", "", ToolState.Missing, "未安装；请点击安装或运行 python -m pip install pymobiledevice3");
        return new ToolInfo("pymobiledevice3", "", ToolState.Missing, "需要先安装 Python 3");
    }

    private List<string> BaseArgs()
    {
        if (Pymo is null) return new();
        return new List<string> { "-m", "mobiledevice3" };
    }

    public CommandResult InstallPymo()
    {
        if (Python is null) return new CommandResult { ExitCode = -2, StdErr = "Python 未配置" };
        var r = Proc.Run(Python, new[] { "-m", "pip", "install", "--disable-pip-version-check", "pymobiledevice3" }, timeoutMs: 300000);
        if (r.Success) Pymo = LocatePymo();
        return r;
    }

    public CommandResult ListDevices()
    {
        if (Pymo is null) return new CommandResult { ExitCode = -2, StdErr = "pymobiledevice3 未安装" };
        var args = BaseArgs();
        args.AddRange(new[] { "usbmux", "list" });
        return Proc.Run(Python!, args, timeoutMs: 15000);
    }

    public (Process? Process, string Error) StartSimulate(string lat, string lng, Action<string>? output = null, string datum = "WGS-84")
    {
        if (Pymo is null) return (null, "pymobiledevice3 未安装");
        try
        {
            var args = BaseArgs();
            args.AddRange(new[] { "developer", "dvt", "simulate-location", "set", $"--", lat, lng });
            var p = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = Python!,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                }
            };
            foreach (var a in args) p.StartInfo.ArgumentList.Add(a);
            p.OutputDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) output?.Invoke(e.Data!); };
            p.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) output?.Invoke(e.Data!); };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            return (p, "");
        }
        catch (Exception ex) { return (null, ex.Message); }
    }

    public (Process? Process, string Error) StartSimulateCoordinate(string lat, string lng, Action<string>? output = null)
    {
        if (Pymo is null) return (null, "pymobiledevice3 未安装");
        try
        {
            var args = BaseArgs();
            args.AddRange(new[] { "developer", "dvt", "simulate-location", "set", $"{lat},{lng}" });
            var p = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = Python!,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                }
            };
            foreach (var a in args) p.StartInfo.ArgumentList.Add(a);
            p.OutputDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) output?.Invoke(e.Data!); };
            p.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) output?.Invoke(e.Data!); };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            return (p, "");
        }
        catch (Exception ex) { return (null, ex.Message); }
    }

    public CommandResult ClearSimulate()
    {
        if (Pymo is null) return new CommandResult { ExitCode = -2, StdErr = "pymobiledevice3 未安装" };
        var args = BaseArgs();
        args.AddRange(new[] { "developer", "dvt", "simulate-location", "clear" });
        return Proc.Run(Python!, args, timeoutMs: 20000);
    }

    public (Process? Process, string Error) StartPlayGpx(string gpxFile, Action<string>? output = null)
    {
        if (Pymo is null) return (null, "pymobiledevice3 未安装");
        try
        {
            var args = BaseArgs();
            args.AddRange(new[] { "developer", "dvt", "simulate-location", "play", gpxFile });
            var p = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = Python!,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                }
            };
            foreach (var a in args) p.StartInfo.ArgumentList.Add(a);
            p.OutputDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) output?.Invoke(e.Data!); };
            p.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) output?.Invoke(e.Data!); };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            return (p, "");
        }
        catch (Exception ex) { return (null, ex.Message); }
    }

    /// <summary>iOS 17+ uses the DVT location simulation service; falls back to the legacy command on older iOS.</summary>
    public (Process? Process, string Error) StartSimulateDvt(double lat, double lng, Action<string>? output = null)
    {
        if (Pymo is null) return (null, "pymobiledevice3 未安装");
        try
        {
            var args = BaseArgs();
            args.AddRange(new[] { "developer", "dvt", "simulate-location", "set", "--", lat.ToString("0.000000", System.Globalization.CultureInfo.InvariantCulture), lng.ToString("0.000000", System.Globalization.CultureInfo.InvariantCulture) });
            var p = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = Python!,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                }
            };
            foreach (var a in args) p.StartInfo.ArgumentList.Add(a);
            p.OutputDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) output?.Invoke(e.Data!); };
            p.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) output?.Invoke(e.Data!); };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            return (p, "");
        }
        catch (Exception ex) { return (null, ex.Message); }
    }
}

public sealed class RoutePoint
{
    public double Lat { get; set; }
    public double Lng { get; set; }
    public string Datum { get; set; } = "WGS-84";
}


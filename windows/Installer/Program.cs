using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace RelocSuiteSetup;

internal static class Program
{
    private const string AppName = "Reloc Suite";
    private const string ExeName = "RelocSuite.exe";
    private static readonly string InstallDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "RelocSuite");

    [STAThread]
    private static int Main(string[] args)
    {
        var silent = args.Any(a => a.Equals("--silent", StringComparison.OrdinalIgnoreCase) || a.Equals("/S", StringComparison.OrdinalIgnoreCase));
        var uninstall = args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase));
        var dirArg = args.FirstOrDefault(a => a.StartsWith("--dir=", StringComparison.OrdinalIgnoreCase));
        var targetDir = dirArg is null ? InstallDir : dirArg.Substring("--dir=".Length).Trim('"');
        if (string.IsNullOrWhiteSpace(targetDir)) targetDir = InstallDir;
        try { targetDir = Path.GetFullPath(targetDir); } catch { }

        if (uninstall)
        {
            var code = Uninstall(targetDir, silent);
            return code;
        }

        if (!silent)
        {
            var form = new SetupForm(targetDir);
            Application.Run(form);
            return form.ResultCode;
        }

        return Install(targetDir, null);
    }

    public static int Install(string targetDir, Action<int, string>? progress)
    {
        try
        {
            progress?.Invoke(10, "创建安装目录…");
            Directory.CreateDirectory(targetDir);
            Directory.CreateDirectory(Path.Combine(targetDir, "toolkit"));
            progress?.Invoke(35, "解压主程序…");
            var exePath = Path.Combine(targetDir, ExeName);
            using (var res = Assembly.GetExecutingAssembly().GetManifestResourceStream("RelocSuite.exe"))
            {
                if (res is null) return Fail(progress, "安装包缺少主程序资源");
                using var fs = File.Create(exePath);
                res.CopyTo(fs);
            }
            progress?.Invoke(70, "写入快捷方式与卸载信息…");
            CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk"), exePath, targetDir, "定位工作台");
            var startDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs");
            Directory.CreateDirectory(startDir);
            CreateShortcut(Path.Combine(startDir, AppName + ".lnk"), exePath, targetDir, "定位工作台");
            WriteUninstallInfo(targetDir, exePath);
            progress?.Invoke(100, "安装完成");
            return 0;
        }
        catch (Exception ex)
        {
            progress?.Invoke(0, "安装失败：" + ex.Message);
            return 1;
        }
    }

    private static int Fail(Action<int, string>? progress, string msg)
    {
        progress?.Invoke(0, msg);
        return 1;
    }

    public static int Uninstall(string targetDir, bool silent)
    {
        try
        {
            RemoveShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk"));
            RemoveShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", AppName + ".lnk"));
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\RelocSuite", false); } catch { }
            if (Directory.Exists(targetDir))
            {
                // Preserve user data in %LOCALAPPDATA%\RelocSuite; only remove the program folder.
                foreach (var f in Directory.GetFiles(targetDir)) { try { File.Delete(f); } catch { } }
                foreach (var d in Directory.GetDirectories(targetDir)) { try { Directory.Delete(d, true); } catch { } }
                try { Directory.Delete(targetDir); } catch { }
            }
            return 0;
        }
        catch { return 1; }
    }

    private static void CreateShortcut(string lnkPath, string exePath, string workDir, string description)
    {
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is null) return;
            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic sc = shell.CreateShortcut(lnkPath);
            sc.TargetPath = exePath;
            sc.WorkingDirectory = workDir;
            sc.Description = description;
            sc.IconLocation = exePath + ",0";
            sc.Save();
        }
        catch { }
    }

    private static void RemoveShortcut(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    private static void WriteUninstallInfo(string dir, string exePath)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\RelocSuite");
            key.SetValue("DisplayName", AppName + " 定位工作台");
            key.SetValue("DisplayVersion", "1.0.0");
            key.SetValue("Publisher", "Reloc Suite");
            key.SetValue("InstallLocation", dir);
            key.SetValue("DisplayIcon", exePath);
            key.SetValue("UninstallString", $"\"{Environment.ProcessPath}\" --uninstall --silent --dir=\"{dir}\"");
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            key.SetValue("EstimatedSize", (int)(new FileInfo(exePath).Length / 1024), RegistryValueKind.DWord);
        }
        catch { }
    }
}

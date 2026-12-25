using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace RelocSuiteSetup;

internal sealed class SetupForm : Form
{
    private readonly string _targetDir;
    private readonly Label _status;
    private readonly ProgressBar _bar;
    private readonly Button _install;
    private readonly Button _cancel;
    public int ResultCode { get; private set; } = 1;

    private static readonly Color Bg = Color.FromArgb(11, 18, 32);
    private static readonly Color Card = Color.FromArgb(23, 32, 51);
    private static readonly Color Ink = Color.FromArgb(229, 231, 235);
    private static readonly Color Muted = Color.FromArgb(148, 163, 184);
    private static readonly Color Accent = Color.FromArgb(56, 189, 248);

    public SetupForm(string targetDir)
    {
        _targetDir = targetDir;
        Text = "Reloc Suite 安装程序";
        Size = new Size(520, 330);
        MinimumSize = Size; MaximumSize = Size;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        BackColor = Bg; ForeColor = Ink;
        Font = new Font("Microsoft YaHei UI", 9.5f);
        DoubleBuffered = true;

        var title = new Label { Text = "Reloc Suite", ForeColor = Ink, Font = new Font("Microsoft YaHei UI", 20f, FontStyle.Bold), AutoSize = true, Location = new Point(28, 24) };
        Controls.Add(title);
        var sub = new Label { Text = "三端定位工作台 · Windows 控制台", ForeColor = Muted, AutoSize = true, Location = new Point(31, 68) };
        Controls.Add(sub);

        var dirBox = new TextBox { Text = targetDir, Left = 28, Top = 108, Width = 420, BackColor = Color.FromArgb(15, 23, 42), ForeColor = Ink, BorderStyle = BorderStyle.FixedSingle };
        var browse = new Button { Text = "更改…", Left = 454, Top = 106, Width = 26, Height = 26, FlatStyle = FlatStyle.Flat, BackColor = Card, ForeColor = Ink };
        browse.FlatAppearance.BorderColor = Color.FromArgb(51, 65, 85);
        browse.Width = 40;
        browse.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog { Description = "选择安装目录", SelectedPath = dirBox.Text };
            if (dlg.ShowDialog(this) == DialogResult.OK) dirBox.Text = dlg.SelectedPath;
        };
        Controls.Add(dirBox); Controls.Add(browse);
        var dirLabel = new Label { Text = "安装目录", ForeColor = Muted, AutoSize = true, Location = new Point(28, 86) };
        Controls.Add(dirLabel);

        _bar = new ProgressBar { Left = 28, Top = 158, Width = 464, Height = 14, Style = ProgressBarStyle.Continuous };
        Controls.Add(_bar);
        _status = new Label { Text = "准备就绪。点击「安装」开始。", ForeColor = Muted, AutoSize = false, Left = 28, Top = 180, Width = 464, Height = 22 };
        Controls.Add(_status);

        _install = new Button { Text = "安装", Left = 318, Top = 240, Width = 84, Height = 36, FlatStyle = FlatStyle.Flat, BackColor = Accent, ForeColor = Color.FromArgb(8, 15, 30) };
        _install.FlatAppearance.BorderSize = 0;
        _cancel = new Button { Text = "取消", Left = 408, Top = 240, Width = 84, Height = 36, FlatStyle = FlatStyle.Flat, BackColor = Card, ForeColor = Ink };
        _cancel.FlatAppearance.BorderColor = Color.FromArgb(51, 65, 85);
        _cancel.Click += (_, _) => Close();
        _install.Click += (_, _) => RunInstall(dirBox.Text);
        Controls.Add(_install); Controls.Add(_cancel);
        AcceptButton = _install; CancelButton = _cancel;

        var note = new Label
        {
            Text = "安装到当前用户目录，无需管理员权限。数据保存在 %LOCALAPPDATA%\\RelocSuite，卸载不会删除你的收藏与路线。",
            ForeColor = Muted, AutoSize = false, Left = 28, Top = 210, Width = 464, Height = 26, Font = new Font("Microsoft YaHei UI", 8.5f)
        };
        Controls.Add(note);
    }

    private async void RunInstall(string dir)
    {
        _install.Enabled = false; _cancel.Enabled = false;
        var progress = new Progress<(int pct, string msg)>(v =>
        {
            _bar.Value = Math.Clamp(v.pct, 0, 100);
            _status.Text = v.msg;
        });
        var code = await Task.Run(() => Program.Install(string.IsNullOrWhiteSpace(dir) ? _targetDir : dir.Trim(), (p, m) => ((IProgress<(int, string)>)progress).Report((p, m))));
        ResultCode = code;
        if (code == 0)
        {
            _status.Text = "安装完成，正在启动 Reloc Suite…";
            try { Process.Start(new ProcessStartInfo(Path.Combine(dir.Trim(), "RelocSuite.exe")) { UseShellExecute = true }); } catch { }
            Close();
        }
        else
        {
            _install.Enabled = true; _cancel.Enabled = true;
        }
    }
}




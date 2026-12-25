using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace RelocSuite;

public sealed class MainForm : Form
{
    private static readonly Color Bg = Color.FromArgb(11, 18, 32);
    private static readonly Color PanelBg = Color.FromArgb(17, 24, 39);
    private static readonly Color CardBg = Color.FromArgb(23, 32, 51);
    private static readonly Color BorderCol = Color.FromArgb(36, 48, 71);
    private static readonly Color TextCol = Color.FromArgb(229, 231, 235);
    private static readonly Color MutedCol = Color.FromArgb(148, 163, 184);
    private static readonly Color Accent = Color.FromArgb(56, 189, 248);
    private static readonly Color Good = Color.FromArgb(34, 197, 94);
    private static readonly Color Bad = Color.FromArgb(239, 68, 68);

    private readonly RelocStore _store;
    private AndroidController _android;
    private IosController _ios;
    private readonly List<Panel> _pages = new();
    private readonly List<Button> _navButtons = new();
    private Panel _content = null!;
    private Label _titleLabel = null!;
    private Label _subtitleLabel = null!;

    // 定位
    private TextBox _latBox = null!, _lngBox = null!, _altBox = null!, _convertedBox = null!;
    private ComboBox _datumBox = null!;
    private Label _targetLabel = null!, _androidState = null!, _iosState = null!;

    // 收藏 / 路线
    private ListBox _favoritesList = null!, _routesList = null!, _routePointsList = null!;
    private NumericUpDown _speedBox = null!;
    private CheckBox _loopCheck = null!;
    private Label _routeStatus = null!;

    // 设备
    private ListBox _androidDeviceList = null!, _iosDeviceList = null!;
    private Label _adbState = null!, _pymoState = null!;
    private TextBox _packageBox = null!;

    // 设置日志
    private TextBox _logBox = null!;
    private TextBox _adbPathBox = null!, _pythonPathBox = null!;

    // 运行时状态
    private string? _selectedSerial;
    private Process? _iosProcess;
    private Process? _iosPlayProcess;
    private System.Windows.Forms.Timer? _routeTimer;
    private DateTime _routeStart;
    private bool _routeRunning;
    private double _routeTotalKm;

    public MainForm()
    {
        _store = RelocStore.Load();
        _android = new AndroidController();
        _ios = new IosController();

        Text = "Reloc Suite · 定位工作台";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1080, 700);
        Size = new Size(1220, 790);
        BackColor = Bg;
        ForeColor = TextCol;
        Font = new Font("Microsoft YaHei UI", 9.5f);
        Icon = IconFactory.BuildIcon();
        DoubleBuffered = true;

        BuildShell();
        BuildPositionPage();
        BuildFavoritesPage();
        BuildDevicesPage();
        BuildSettingsPage();
        ShowPage(0);
        Log("Reloc Suite 已启动。数据目录：" + AppPaths.DataDir);
        RefreshAllStatus();
        LoadSettingsIntoUi();
    }

    // ---------- 外壳 ----------

    private void BuildShell()
    {
        var side = new Panel { Dock = DockStyle.Left, Width = 200, BackColor = PanelBg };
        Controls.Add(side);

        var brand = new Label
        {
            Text = "Reloc Suite", ForeColor = TextCol, Font = new Font("Segoe UI Semibold", 15f, FontStyle.Bold),
            AutoSize = false, Height = 56, Dock = DockStyle.Top, TextAlign = ContentAlignment.MiddleCenter
        };
        side.Controls.Add(brand);
        var brandSub = new Label
        {
            Text = "三端定位工作台", ForeColor = MutedCol, Height = 22, Dock = DockStyle.Top, TextAlign = ContentAlignment.TopCenter
        };
        side.Controls.Add(brandSub);
        brandSub.BringToFront();

        var navHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 18, 12, 12) };
        side.Controls.Add(navHost);
        navHost.BringToFront();

        var items = new[] { ("⌖  定位", "定位与坐标"), ("★  收藏", "收藏地点"), ("⛓  设备", "设备与模拟"), ("⚙  设置", "工具与设置") };
        for (var i = 0; i < items.Length; i++)
        {
            var idx = i;
            var btn = new Button
            {
                Text = items[i].Item1, Height = 46, Dock = DockStyle.Top, FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(16, 0, 0, 0),
                BackColor = PanelBg, ForeColor = TextCol, Cursor = Cursors.Hand,
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += (_, _) => ShowPage(idx);
            navHost.Controls.Add(btn);
            btn.Dock = DockStyle.Top;
            _navButtons.Add(btn);
        }
        // nav buttons are added in reverse dock order; fix order by adding a spacer bottom.
        var navBottom = new Label { Text = "v1.0.0 · 仅用于测试与学习", ForeColor = MutedCol, Height = 30, Dock = DockStyle.Bottom, TextAlign = ContentAlignment.MiddleCenter };
        navHost.Controls.Add(navBottom);

        var header = new Panel { Dock = DockStyle.Top, Height = 68, BackColor = Bg, Padding = new Padding(24, 14, 24, 8) };
        Controls.Add(header);
        header.BringToFront();
        _titleLabel = new Label { Text = "定位", ForeColor = TextCol, Font = new Font("Microsoft YaHei UI", 16f, FontStyle.Bold), AutoSize = true };
        _subtitleLabel = new Label { Text = "", ForeColor = MutedCol, AutoSize = true };
        header.Controls.Add(_titleLabel);
        header.Controls.Add(_subtitleLabel);
        _subtitleLabel.Location = new Point(36, 10);

        _content = new Panel { Dock = DockStyle.Fill, BackColor = Bg, Padding = new Padding(24, 8, 24, 20), AutoScroll = true };
        Controls.Add(_content);
        _content.BringToFront();
    }

    private void ShowPage(int index)
    {
        for (var i = 0; i < _pages.Count; i++)
        {
            _pages[i].Visible = i == index;
            _navButtons[i].BackColor = i == index ? CardBg : PanelBg;
            _navButtons[i].ForeColor = i == index ? Accent : TextCol;
        }
        var titles = new[] { "定位与坐标", "收藏地点", "设备与模拟", "工具与设置" };
        var subs = new[]
        {
            "输入坐标、转换坐标系、保存收藏、发送到 Android 或 iOS",
            "常用位置收藏，双击可载入到定位页",
            "通过 adb 控制 Android，通过 pymobiledevice3 控制 iPhone 开发者定位",
            "备份、GPX 导入导出、外部工具路径与日志"
        };
        _titleLabel.Text = titles[index];
        _subtitleLabel.Location = new Point(24, 42);
        _subtitleLabel.Text = subs[index];
    }

    // ---------- UI 辅助 ----------

    private static Label Lbl(string text, Color? color = null, Font? font = null) => new()
    {
        Text = text, ForeColor = color ?? TextCol, AutoSize = true, Font = font ?? new Font("Microsoft YaHei UI", 9.5f)
    };

    private static Button Btn(string text, bool primary = false, Color? bg = null)
    {
        var b = new Button
        {
            Text = text, Height = 34, AutoSize = false, FlatStyle = FlatStyle.Flat,
            BackColor = bg ?? (primary ? Accent : CardBg),
            ForeColor = primary ? Color.FromArgb(8, 15, 30) : TextCol,
            Cursor = Cursors.Hand, Padding = new Padding(10, 0, 10, 0),
            Margin = new Padding(0, 0, 8, 8),
        };
        b.FlatAppearance.BorderColor = BorderCol;
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(125, 211, 252) : Color.FromArgb(30, 41, 59);
        return b;
    }

    private static TextBox Box(string placeholder = "", bool multiline = false)
    {
        var t = new TextBox
        {
            BackColor = Color.FromArgb(15, 23, 42), ForeColor = TextCol, BorderStyle = BorderStyle.FixedSingle,
            PlaceholderText = placeholder, Font = new Font("Consolas", 10f), Margin = new Padding(0, 0, 8, 8),
            Multiline = multiline,
        };
        if (multiline) t.ScrollBars = ScrollBars.Vertical;
        return t;
    }

    private static Panel Card(int height, int padding = 16)
    {
        var p = new Panel
        {
            BackColor = CardBg, Height = height, Dock = DockStyle.Top,
            Padding = new Padding(padding), Margin = new Padding(0, 0, 0, 14),
        };
        p.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderCol);
            e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
        };
        return p;
    }

    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var f = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, BackColor = Color.Transparent, Margin = new Padding(0) };
        f.Controls.AddRange(controls);
        return f;
    }

    // ---------- 定位页 ----------

    private void BuildPositionPage()
    {
        var page = new Panel { Dock = DockStyle.Fill, BackColor = Bg, AutoScroll = true };
        _pages.Add(page);
        _content.Controls.Add(page);

        var coordCard = Card(330);
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 5, BackColor = Color.Transparent };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        foreach (var h in new[] { 42, 42, 62, 44, 44 }) grid.RowStyles.Add(new RowStyle(SizeType.Absolute, h));
        grid.Controls.Add(Lbl("纬度 Lat", MutedCol), 0, 0);
        _latBox = Box("30.568071"); grid.Controls.Add(_latBox, 1, 0);
        grid.Controls.Add(Lbl("经度 Lng", MutedCol), 2, 0);
        _lngBox = Box("104.199646"); grid.Controls.Add(_lngBox, 3, 0);
        grid.Controls.Add(Lbl("坐标系", MutedCol), 0, 1);
        _datumBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Color.FromArgb(15, 23, 42), ForeColor = TextCol, FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 0, 8, 8), Height = 30 };
        _datumBox.Items.AddRange(new object[] { "WGS-84", "GCJ-02", "BD-09" });
        _datumBox.SelectedIndex = 0;
        _datumBox.SelectedIndexChanged += (_, _) => UpdateConverted();
        grid.Controls.Add(_datumBox, 1, 1);
        grid.Controls.Add(Lbl("海拔 Alt(m)", MutedCol), 2, 1);
        _altBox = Box("可选，如 45"); grid.Controls.Add(_altBox, 3, 1);
        grid.Controls.Add(Lbl("WGS-84 结果", MutedCol), 0, 2);
        _convertedBox = Box("", true); _convertedBox.ReadOnly = true; _convertedBox.Height = 54; _convertedBox.Font = new Font("Consolas", 9f);
        grid.SetColumnSpan(_convertedBox, 3); grid.Controls.Add(_convertedBox, 1, 2);

        var actions = Row(
            Btn("转换并刷新", true) is var b1 ? SetClick(b1, () => UpdateConverted(true)) : b1,
            SetClick(Btn("复制 reloc:// 分享链接"), CopyShareLink),
            SetClick(Btn("在 OpenStreetMap 打开"), OpenMap),
            SetClick(Btn("在高德地图打开"), OpenAmap),
            SetClick(Btn("保存为收藏"), SaveFavorite)
        );
        grid.Controls.Add(actions, 0, 3);
        grid.SetColumnSpan(actions, 4);
        var presetRow = Row(
            Lbl("川师快捷点：", MutedCol),
            SetClick(Btn("成龙校区"), () => SetPreset("四川师范大学成龙校区", 30.568071, 104.199646)),
            SetClick(Btn("狮子山校区"), () => SetPreset("四川师范大学狮子山校区", 30.612683, 104.120209))
        );
        grid.Controls.Add(presetRow, 0, 4);
        grid.SetColumnSpan(presetRow, 4);
        coordCard.Controls.Add(grid);
        page.Controls.Add(coordCard);

        var targetCard = Card(182);
        var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, Dock = DockStyle.Fill, BackColor = Color.Transparent, WrapContents = false };
        _targetLabel = Lbl("当前目标：未选择设备", TextCol, new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold));
        stack.Controls.Add(_targetLabel);
        _androidState = Lbl("Android：未连接", MutedCol);
        _iosState = Lbl("iOS：未连接", MutedCol);
        stack.Controls.Add(_androidState);
        stack.Controls.Add(_iosState);
        var targetRow = Row(
            SetClick(Btn("开始 Android 模拟", true), () => StartAndroid()),
            SetClick(Btn("停止 Android 模拟", false, Color.FromArgb(127, 29, 29)), () => StopAndroid()),
            SetClick(Btn("开始 iOS 开发者定位", true), () => StartIos()),
            SetClick(Btn("停止 iOS 定位并清除", false, Color.FromArgb(127, 29, 29)), () => StopIos())
        );
        stack.Controls.Add(targetRow);
        stack.Controls.Add(Lbl("提示：Android 需要先在「开发者选项 → 选择模拟位置信息应用」里选中 Reloc Suite；iOS 需要 USB 连接、信任此电脑，且 iOS 17+ 走 DVT 通道。", MutedCol));
        targetCard.Controls.Add(stack);
        page.Controls.Add(targetCard);

        var guide = Card(112);
        var g = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };
        g.Controls.Add(Lbl("使用流程", TextCol, new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold)));
        g.Controls.Add(Lbl("1. 输入坐标或从收藏/路线载入 → 2. 在「设备」页刷新并选择一台设备 → 3. 点击对应端的开始按钮 → 4. 在手机上打开目标应用验证。", MutedCol, new Font("Microsoft YaHei UI", 9f)));
        g.Controls.Add(Lbl("GCJ-02（高德/腾讯）与 BD-09（百度）会先换算到 WGS-84 再发送，避免坐标系偏差。", MutedCol, new Font("Microsoft YaHei UI", 9f)));
        guide.Controls.Add(g);
        page.Controls.Add(guide);
    }

    private static T SetClick<T>(T c, Action a) where T : Control
    {
        c.Click += (_, _) => a();
        return c;
    }

    private void UpdateConverted(bool log = false)
    {
        if (!TryGetWgs84(out var lat, out var lng))
        {
            _convertedBox.Text = "输入无效：纬度 -90~90，经度 -180~180。";
            if (log) Log("坐标输入无效。");
            return;
        }
        var (gLat, gLng) = Geo.Wgs84ToGcj02(lat, lng);
        var (bLat, bLng) = Geo.Gcj02ToBd09(gLat, gLng);
        _convertedBox.Text = $"WGS-84  {Geo.Format(lat)}, {Geo.Format(lng)}\r\nGCJ-02  {Geo.Format(gLat)}, {Geo.Format(gLng)}\r\nBD-09   {Geo.Format(bLat)}, {Geo.Format(bLng)}";
        _store.Settings.LastLat = lat.ToString("F6", CultureInfo.InvariantCulture);
        _store.Settings.LastLng = lng.ToString("F6", CultureInfo.InvariantCulture);
        _store.Settings.LastDatum = "WGS-84";
        if (log) Log($"坐标已转换：WGS-84 {Geo.Format(lat)}, {Geo.Format(lng)}");
    }

    private bool TryGetWgs84(out double lat, out double lng)
    {
        lat = 0; lng = 0;
        if (!Geo.TryParseLatLng(_latBox.Text, _lngBox.Text, out var rawLat, out var rawLng)) return false;
        var datum = _datumBox.SelectedItem?.ToString() ?? "WGS-84";
        (lat, lng) = Geo.ToWgs84(rawLat, rawLng, datum);
        return Geo.IsValidLatLng(lat, lng);
    }

    private void CopyShareLink()
    {
        if (!TryGetWgs84(out var lat, out var lng)) { Log("坐标无效，无法生成链接。"); return; }
        var link = $"reloc://set?lat={Geo.Format(lat)}&lng={Geo.Format(lng)}&datum=wgs84";
        try { Clipboard.SetText(link); Log("已复制到剪贴板：" + link); }
        catch (Exception ex) { Log("复制失败：" + ex.Message); }
    }

    private void OpenMap()
    {
        if (!TryGetWgs84(out var lat, out var lng)) { Log("坐标无效，无法打开地图。"); return; }
        try
        {
            Process.Start(new ProcessStartInfo($"https://www.openstreetmap.org/?mlat={Geo.Format(lat)}&mlon={Geo.Format(lng)}#map=17/{Geo.Format(lat)}/{Geo.Format(lng)}") { UseShellExecute = true });
        }
        catch (Exception ex) { Log("打开地图失败：" + ex.Message); }
    }

    /// <summary>Opens AMap (Gaode) web/app marker page using GCJ-02 coordinates.</summary>
    private void OpenAmap()
    {
        if (!TryGetWgs84(out var lat, out var lng)) { Log("坐标无效，无法打开地图。"); return; }
        try
        {
            var (gLat, gLng) = Geo.Wgs84ToGcj02(lat, lng);
            var name = Uri.EscapeDataString("Reloc Suite 目标点");
            Process.Start(new ProcessStartInfo($"https://uri.amap.com/marker?position={Geo.Format(gLng)},{Geo.Format(gLat)}&name={name}&coordinate=gaode&callnative=1") { UseShellExecute = true });
        }
        catch (Exception ex) { Log("打开高德地图失败：" + ex.Message); }
    }

    private void SetPreset(string name, double lat, double lng)
    {
        _latBox.Text = Geo.Format(lat);
        _lngBox.Text = Geo.Format(lng);
        _datumBox.SelectedIndex = 0;
        UpdateConverted();
        Log($"已选择常用地点：{name}（WGS-84 {Geo.Format(lat)}, {Geo.Format(lng)}）");
    }

    private void SaveFavorite()
    {
        if (!TryGetWgs84(out var lat, out var lng)) { Log("坐标无效，无法保存。"); return; }
        var name = PromptDialog.Show(this, "保存收藏", "给这个位置起个名字：", $"位置 {DateTime.Now:MM-dd HH:mm}");
        if (string.IsNullOrWhiteSpace(name)) return;
        _store.Favorites.Add(new Favorite { Name = name.Trim(), Lat = lat, Lng = lng, Datum = "WGS-84" });
        _store.SaveFavorites();
        RefreshFavorites();
        Log($"收藏已保存：{name} ({Geo.Format(lat)}, {Geo.Format(lng)})");
    }

    // ---------- 收藏页 ----------

    private void BuildFavoritesPage()
    {
        var page = new Panel { Dock = DockStyle.Fill, BackColor = Bg, AutoScroll = true };
        _pages.Add(page);
        _content.Controls.Add(page);

        var card = Card(540);
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, BackColor = Color.Transparent };
        top.Controls.Add(SetClick(Btn("载入到定位页", true), LoadSelectedFavorite));
        top.Controls.Add(SetClick(Btn("开始 Android 模拟"), () => StartAndroidFavorite()));
        top.Controls.Add(SetClick(Btn("开始 iOS 定位"), () => StartIosFavorite()));
        top.Controls.Add(SetClick(Btn("删除", false, Color.FromArgb(127, 29, 29)), DeleteSelectedFavorite));
        card.Controls.Add(top);
        _favoritesList = new ListBox
        {
            Dock = DockStyle.Fill, BackColor = Color.FromArgb(15, 23, 42), ForeColor = TextCol, BorderStyle = BorderStyle.None,
            Font = new Font("Consolas", 10f), IntegralHeight = false,
        };
        _favoritesList.DoubleClick += (_, _) => LoadSelectedFavorite();
        card.Controls.Add(_favoritesList);
        page.Controls.Add(card);
        RefreshFavorites();
    }

    private void RefreshFavorites()
    {
        _favoritesList.Items.Clear();
        foreach (var f in _store.Favorites)
            _favoritesList.Items.Add($"{f.Name}    {Geo.Format(f.Lat)}, {Geo.Format(f.Lng)} [{f.Datum}]");
        if (_favoritesList.Items.Count == 0) _favoritesList.Items.Add("暂无收藏，可在定位页保存。");
    }

    private void LoadSelectedFavorite()
    {
        var idx = _favoritesList.SelectedIndex;
        if (idx < 0 || idx >= _store.Favorites.Count) return;
        var f = _store.Favorites[idx];
        _latBox.Text = Geo.Format(f.Lat); _lngBox.Text = Geo.Format(f.Lng); _datumBox.SelectedIndex = 0;
        UpdateConverted(); ShowPage(0); Log($"已载入收藏：{f.Name}");
    }

    private void DeleteSelectedFavorite()
    {
        var idx = _favoritesList.SelectedIndex;
        if (idx < 0 || idx >= _store.Favorites.Count) return;
        var f = _store.Favorites[idx];
        _store.Favorites.RemoveAt(idx); _store.SaveFavorites(); RefreshFavorites(); Log($"已删除收藏：{f.Name}");
    }

    private void StartAndroidFavorite()
    {
        var idx = _favoritesList.SelectedIndex;
        if (idx < 0 || idx >= _store.Favorites.Count) return;
        var f = _store.Favorites[idx];
        _latBox.Text = Geo.Format(f.Lat); _lngBox.Text = Geo.Format(f.Lng); _datumBox.SelectedIndex = 0;
        UpdateConverted(); StartAndroid();
    }

    private void StartIosFavorite()
    {
        var idx = _favoritesList.SelectedIndex;
        if (idx < 0 || idx >= _store.Favorites.Count) return;
        var f = _store.Favorites[idx];
        _latBox.Text = Geo.Format(f.Lat); _lngBox.Text = Geo.Format(f.Lng); _datumBox.SelectedIndex = 0;
        UpdateConverted(); StartIos();
    }

    // ---------- 路线页 ----------

    private void BuildRoutePage()
    {
        var page = new Panel { Dock = DockStyle.Fill, BackColor = Bg, AutoScroll = true };
        _pages.Add(page);
        _content.Controls.Add(page);

        var pointsCard = Card(330);
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, BackColor = Color.Transparent };
        top.Controls.Add(SetClick(Btn("添加当前坐标", true), AddToRoute));
        top.Controls.Add(SetClick(Btn("删除选中点"), DeleteSelectedRoutePoint));
        top.Controls.Add(SetClick(Btn("清空当前路线"), ClearRoutePoints));
        top.Controls.Add(SetClick(Btn("保存为路线"), SaveCurrentRoute));
        pointsCard.Controls.Add(top);
        _routePointsList = new ListBox
        {
            Dock = DockStyle.Fill, BackColor = Color.FromArgb(15, 23, 42), ForeColor = TextCol, BorderStyle = BorderStyle.None,
            Font = new Font("Consolas", 10f), IntegralHeight = false,
        };
        pointsCard.Controls.Add(_routePointsList);
        page.Controls.Add(pointsCard);

        var runCard = Card(150);
        var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };
        var runRow = Row(
            Lbl("速度(km/h)"), _speedBox = new NumericUpDown { Width = 80, DecimalPlaces = 2, Minimum = 0.1m, Maximum = 300m, Value = 5m, BackColor = Color.FromArgb(15, 23, 42), ForeColor = TextCol, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 0, 12, 8) },
            _loopCheck = new CheckBox { Text = "循环", Checked = true, ForeColor = TextCol, AutoSize = true, Margin = new Padding(0, 4, 12, 8) },
            SetClick(Btn("开始路线", true), () => StartRoute(false)),
            SetClick(Btn("开始 iOS GPX 路线", true), () => StartRoute(true)),
            SetClick(Btn("停止路线", false, Color.FromArgb(127, 29, 29)), StopRoute)
        );
        stack.Controls.Add(runRow);
        _routeStatus = Lbl("路线未开始", MutedCol);
        stack.Controls.Add(_routeStatus);
        stack.Controls.Add(Lbl("Android：每秒按速度插值并广播位置；iOS：按速度生成带时间戳的 GPX 并交给 pymobiledevice3 play 回放（需 iOS 17+ DVT）。", MutedCol, new Font("Microsoft YaHei UI", 9f)));
        runCard.Controls.Add(stack);
        page.Controls.Add(runCard);

        var savedCard = Card(270);
        var saveTop = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, BackColor = Color.Transparent };
        saveTop.Controls.Add(SetClick(Btn("载入选中路线", true), LoadSelectedRoute));
        saveTop.Controls.Add(SetClick(Btn("删除选中路线", false, Color.FromArgb(127, 29, 29)), DeleteSelectedRoute));
        savedCard.Controls.Add(saveTop);
        _routesList = new ListBox
        {
            Dock = DockStyle.Fill, BackColor = Color.FromArgb(15, 23, 42), ForeColor = TextCol, BorderStyle = BorderStyle.None,
            Font = new Font("Consolas", 10f), IntegralHeight = false,
        };
        savedCard.Controls.Add(_routesList);
        page.Controls.Add(savedCard);
        RefreshRoutes();
    }

    private List<RoutePoint> CurrentRoutePoints => _store.Routes.FirstOrDefault(r => r.Name == "__current__")?.Points ?? _currentRoute;

    private List<RoutePoint> _currentRoute = new();

    private void AddToRoute()
    {
        if (!TryGetWgs84(out var lat, out var lng)) { Log("坐标无效，无法加入路线。"); return; }
        _currentRoute.Add(new RoutePoint { Lat = lat, Lng = lng, Datum = "WGS-84" });
        RefreshRoutePoints();
        Log($"已加入路线点 #{_currentRoute.Count}：{Geo.Format(lat)}, {Geo.Format(lng)}");
    }

    private void RefreshRoutePoints()
    {
        _routePointsList.Items.Clear();
        var total = RouteTotalKm(_currentRoute);
        for (var i = 0; i < _currentRoute.Count; i++)
        {
            var p = _currentRoute[i];
            _routePointsList.Items.Add($"#{i + 1:00}  {Geo.Format(p.Lat)}, {Geo.Format(p.Lng)}");
        }
        if (_currentRoute.Count == 0) _routePointsList.Items.Add("暂无路线点。到定位页点「加入当前路线」。");
        _routeStatus.Text = _currentRoute.Count == 0 ? "路线未开始" : $"{_currentRoute.Count} 个点 · 总长 {total:F2} km · 预计 {(total / Math.Max(0.1, (double)_speedBox.Value) * 60):F1} 分钟";
    }

    private void DeleteSelectedRoutePoint()
    {
        var idx = _routePointsList.SelectedIndex;
        if (idx < 0 || idx >= _currentRoute.Count) return;
        _currentRoute.RemoveAt(idx); RefreshRoutePoints();
    }

    private void ClearRoutePoints()
    {
        _currentRoute.Clear(); RefreshRoutePoints(); Log("当前路线已清空。");
    }

    private void SaveCurrentRoute()
    {
        if (_currentRoute.Count == 0) { Log("当前路线为空，无法保存。"); return; }
        var name = PromptDialog.Show(this, "保存路线", "路线名称：", $"路线 {DateTime.Now:MM-dd HH:mm}");
        if (string.IsNullOrWhiteSpace(name)) return;
        _store.Routes.Add(new SavedRoute { Name = name.Trim(), Points = _currentRoute.Select(p => new RoutePoint { Lat = p.Lat, Lng = p.Lng, Datum = p.Datum }).ToList(), SpeedKmh = (double)_speedBox.Value });
        _store.SaveRoutes(); RefreshRoutes(); Log($"路线已保存：{name}");
    }

    private void RefreshRoutes()
    {
        _routesList.Items.Clear();
        foreach (var r in _store.Routes)
        {
            var d = RouteTotalKm(r.Points);
            _routesList.Items.Add($"{r.Name}    {r.Points.Count} 点 · {d:F2} km · {r.SpeedKmh:F1} km/h");
        }
        if (_routesList.Items.Count == 0) _routesList.Items.Add("暂无保存的路线。");
    }

    private void LoadSelectedRoute()
    {
        var idx = _routesList.SelectedIndex;
        if (idx < 0 || idx >= _store.Routes.Count) return;
        var r = _store.Routes[idx];
        _currentRoute = r.Points.Select(p => new RoutePoint { Lat = p.Lat, Lng = p.Lng, Datum = p.Datum }).ToList();
        _speedBox.Value = Math.Clamp((decimal)r.SpeedKmh, _speedBox.Minimum, _speedBox.Maximum);
        RefreshRoutePoints(); Log($"已载入路线：{r.Name}");
    }

    private void DeleteSelectedRoute()
    {
        var idx = _routesList.SelectedIndex;
        if (idx < 0 || idx >= _store.Routes.Count) return;
        var r = _store.Routes[idx]; _store.Routes.RemoveAt(idx); _store.SaveRoutes(); RefreshRoutes(); Log($"已删除路线：{r.Name}");
    }

    private static double RouteTotalKm(List<RoutePoint> pts)
    {
        double d = 0;
        for (var i = 1; i < pts.Count; i++) d += Geo.DistanceKm(pts[i - 1].Lat, pts[i - 1].Lng, pts[i].Lat, pts[i].Lng);
        return d;
    }

    private (double Lat, double Lng) PointAtDistance(List<RoutePoint> pts, double targetKm)
    {
        if (pts.Count == 0) return (0, 0);
        if (pts.Count == 1) return (pts[0].Lat, pts[0].Lng);
        var remaining = targetKm;
        for (var i = 1; i < pts.Count; i++)
        {
            var seg = Geo.DistanceKm(pts[i - 1].Lat, pts[i - 1].Lng, pts[i].Lat, pts[i].Lng);
            if (remaining <= seg && seg > 0)
            {
                var t = remaining / seg;
                return (pts[i - 1].Lat + (pts[i].Lat - pts[i - 1].Lat) * t, pts[i - 1].Lng + (pts[i].Lng - pts[i - 1].Lng) * t);
            }
            remaining -= seg;
        }
        return (pts[^1].Lat, pts[^1].Lng);
    }

    private void StartRoute(bool ios)
    {
        if (_currentRoute.Count < 2) { Log("至少需要 2 个路线点才能开始。"); return; }
        if (ios) { StartIosGpxRoute(); return; }
        if (string.IsNullOrEmpty(_selectedSerial)) { Log("请先在「设备」页选择一台 Android 设备。"); return; }
        _routeTotalKm = RouteTotalKm(_currentRoute);
        _store.Settings.AndroidPackage = _packageBox.Text.Trim();
        _routeStart = DateTime.Now;
        _routeRunning = true;
        _routeTimer?.Stop();
        _routeTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _routeTimer.Tick += (_, _) => RouteTick();
        _routeTimer.Start();
        Log($"开始 Android 路线模拟：{_routeTotalKm:F2} km，速度 {(double)_speedBox.Value:F1} km/h。");
        RouteTick();
    }

    private void RouteTick()
    {
        if (!_routeRunning) return;
        var speed = (double)_speedBox.Value;
        var elapsed = (DateTime.Now - _routeStart).TotalSeconds;
        var distKm = elapsed * speed / 3600.0;
        if (_routeTotalKm <= 0) { StopRoute(); return; }
        if (distKm >= _routeTotalKm)
        {
            if (_loopCheck.Checked)
            {
                _routeStart = DateTime.Now; distKm = 0;
            }
            else { distKm = _routeTotalKm; }
        }
        var (lat, lng) = PointAtDistance(_currentRoute, distKm);
        SendAndroidSetLocation(lat, lng, "");
        _routeStatus.Text = $"运行中 {distKm:F2}/{_routeTotalKm:F2} km · {(distKm / _routeTotalKm * 100):F0}% · {Geo.Format(lat)}, {Geo.Format(lng)}";
        if (distKm >= _routeTotalKm && !_loopCheck.Checked)
        {
            StopRoute(); Log("路线已到达终点。");
        }
    }

    private void StopRoute()
    {
        _routeRunning = false;
        _routeTimer?.Stop(); _routeTimer?.Dispose(); _routeTimer = null;
        _routeStatus.Text = "路线已停止";
        Log("路线模拟已停止。");
    }

    private void StartIosGpxRoute()
    {
        if (_ios.Pymo is null) { Log("pymobiledevice3 未安装。"); return; }
        if (!TryGetWgs84(out var _, out var _)) { }
        var speed = (double)_speedBox.Value;
        var sb = new StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.AppendLine("<gpx version=\"1.1\" creator=\"RelocSuite\" xmlns=\"http://www.topografix.com/GPX/1/1\">");
        sb.AppendLine("  <trk><name>Reloc Suite Route</name><trkseg>");
        var total = 0.0; var time = DateTimeOffset.UtcNow;
        for (var i = 0; i < _currentRoute.Count; i++)
        {
            if (i > 0)
            {
                var seg = Geo.DistanceKm(_currentRoute[i - 1].Lat, _currentRoute[i - 1].Lng, _currentRoute[i].Lat, _currentRoute[i].Lng);
                total += seg;
                time = time.AddSeconds(seg / Math.Max(0.1, speed) * 3600.0);
            }
            sb.AppendLine($"    <trkpt lat=\"{Geo.Format(_currentRoute[i].Lat)}\" lon=\"{Geo.Format(_currentRoute[i].Lng)}\"><time>{time:yyyy-MM-ddTHH:mm:ssZ}</time></trkpt>");
        }
        sb.AppendLine("  </trkseg></trk>");
        sb.AppendLine("</gpx>");
        var file = Path.Combine(AppPaths.DataDir, "route-sim.gpx");
        File.WriteAllText(file, sb.ToString());
        var (p, err) = _ios.StartPlayGpx(file, s => Log("[iOS] " + s));
        if (p is null) { Log("iOS 路线启动失败：" + err); return; }
        _iosPlayProcess = p;
        _routeStatus.Text = $"iOS GPX 回放中 · {total:F2} km · 速度 {speed:F1} km/h";
        Log($"iOS GPX 路线已启动：{file}");
    }

    // ---------- 设备页 ----------

    private void BuildDevicesPage()
    {
        var page = new Panel { Dock = DockStyle.Fill, BackColor = Bg, AutoScroll = true };
        _pages.Add(page);
        _content.Controls.Add(page);

        var androidCard = Card(268);
        var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };
        stack.Controls.Add(Lbl("Android 设备", TextCol, new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold)));
        _adbState = Lbl("adb：检测中…", MutedCol); stack.Controls.Add(_adbState);
        var row1 = Row(
            SetClick(Btn("刷新设备", true), () => RefreshAllStatus()),
            SetClick(Btn("设为模拟位置应用"), SetMockApp),
            SetClick(Btn("授予定位权限"), GrantLocation),
            SetClick(Btn("打开开发者选项"), OpenDeveloperOptions),
            SetClick(Btn("安装 APK…"), InstallApk)
        );
        stack.Controls.Add(row1);
        _androidDeviceList = new ListBox
        {
            Width = 700, Height = 96, BackColor = Color.FromArgb(15, 23, 42), ForeColor = TextCol, BorderStyle = BorderStyle.None,
            Font = new Font("Consolas", 10f), Margin = new Padding(0, 4, 0, 8)
        };
        _androidDeviceList.SelectedIndexChanged += (_, _) =>
        {
            var i = _androidDeviceList.SelectedIndex;
            var devs = _android.ListDevices();
            _selectedSerial = i >= 0 && i < devs.Count ? devs[i].Serial : null;
            UpdateTargetLabel();
        };
        stack.Controls.Add(_androidDeviceList);
        stack.Controls.Add(Lbl("安装 Reloc Suite.apk 后，在手机上将它设为「模拟位置信息应用」。如果 adb 设置失败，点「打开开发者选项」手动选择。", MutedCol, new Font("Microsoft YaHei UI", 9f)));
        androidCard.Controls.Add(stack);
        page.Controls.Add(androidCard);

        var iosCard = Card(228);
        var iosStack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };
        iosStack.Controls.Add(Lbl("iPhone 开发者定位（USB）", TextCol, new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold)));
        _pymoState = Lbl("pymobiledevice3：检测中…", MutedCol); iosStack.Controls.Add(_pymoState);
        iosStack.Controls.Add(Row(
            SetClick(Btn("刷新 iPhone 列表", true), RefreshAllStatus),
            SetClick(Btn("安装 pymobiledevice3"), InstallPymo),
            SetClick(Btn("开始 iOS 定位", true), StartIos),
            SetClick(Btn("清除 iOS 定位", false, Color.FromArgb(127, 29, 29)), StopIos)
        ));
        _iosDeviceList = new ListBox
        {
            Width = 700, Height = 60, BackColor = Color.FromArgb(15, 23, 42), ForeColor = TextCol, BorderStyle = BorderStyle.None,
            Font = new Font("Consolas", 10f), Margin = new Padding(0, 4, 0, 8)
        };
        iosStack.Controls.Add(_iosDeviceList);
        iosStack.Controls.Add(Lbl("iOS 17+ 走 DVT 通道，iOS 16 及以下自动尝试 developer simulate-location。需要 iPhone 已解锁并信任此电脑；开发者定位依赖 DeveloperDiskImage/开发者模式。", MutedCol, new Font("Microsoft YaHei UI", 9f)));
        iosCard.Controls.Add(iosStack);
        page.Controls.Add(iosCard);

        var packageRow = Row(Lbl("Android 包名"), _packageBox = new TextBox
        {
            Width = 300, BackColor = Color.FromArgb(15, 23, 42), ForeColor = TextCol, BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 10f), Margin = new Padding(0, 0, 8, 8)
        });
        var pkgCard = Card(80);
        pkgCard.Controls.Add(packageRow);
        page.Controls.Add(pkgCard);
    }

    private void RefreshAllStatus()
    {
        var adb = _android.Status();
        _adbState.Text = $"adb：{(adb.State == ToolState.Ok ? "已就绪" : adb.State == ToolState.Missing ? "未找到" : "异常")} · {adb.Detail}";
        _adbState.ForeColor = adb.State == ToolState.Ok ? Good : Bad;
        _androidDeviceList.Items.Clear();
        var devs = _android.ListDevices();
        foreach (var d in devs)
            _androidDeviceList.Items.Add($"{d.Serial}    {d.State}    {d.Model}");
        if (devs.Count == 0) _androidDeviceList.Items.Add(adb.State == ToolState.Ok ? "未检测到 Android 设备（请开启 USB 调试）" : "adb 不可用");
        if (_selectedSerial is not null && devs.All(d => d.Serial != _selectedSerial)) _selectedSerial = null;
        if (_selectedSerial is null && devs.Count > 0 && devs[0].State == "device") _selectedSerial = devs[0].Serial;

        var py = _ios.PythonStatus();
        var pymo = _ios.PymoStatus();
        _pymoState.Text = $"Python：{(py.State == ToolState.Ok ? "已就绪" : "未找到")} · pymobiledevice3：{(pymo.State == ToolState.Ok ? "已就绪" : "未安装/未找到")}";
        _pymoState.ForeColor = py.State == ToolState.Ok ? (pymo.State == ToolState.Ok ? Good : Color.FromArgb(245, 158, 11)) : Bad;
        _iosDeviceList.Items.Clear();
        if (pymo.State == ToolState.Ok)
        {
            var r = _ios.ListDevices();
            if (r.Success && !string.IsNullOrWhiteSpace(r.StdOut)) foreach (var line in r.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries)) _iosDeviceList.Items.Add(line.Trim());
            else _iosDeviceList.Items.Add("未检测到 iPhone，或需要管理员/驱动支持：" + r.Combined.Replace("\n", " ").Trim());
        }
        else _iosDeviceList.Items.Add("请先安装 pymobiledevice3");
        UpdateTargetLabel();
        UpdateConverted();
    }

    private void UpdateTargetLabel()
    {
        var android = string.IsNullOrEmpty(_selectedSerial) ? "未选择" : _selectedSerial;
        _targetLabel.Text = $"当前目标：Android {android} · iOS {(_ios.Pymo is null ? "未就绪" : "已就绪")}";
        _androidState.Text = string.IsNullOrEmpty(_selectedSerial) ? "Android：未选择设备" : "Android：已选择 " + _selectedSerial;
        _androidState.ForeColor = string.IsNullOrEmpty(_selectedSerial) ? MutedCol : Good;
        _iosState.Text = _ios.Pymo is null ? "iOS：pymobiledevice3 未就绪" : "iOS：pymobiledevice3 已就绪（保持 USB 连接）";
        _iosState.ForeColor = _ios.Pymo is null ? MutedCol : Good;
    }

    private void SetMockApp()
    {
        if (string.IsNullOrEmpty(_selectedSerial)) { Log("请先选择 Android 设备。"); return; }
        var pkg = _packageBox.Text.Trim();
        var r = _android.EnsureMockApp(_selectedSerial, pkg);
        Log(r.Combined);
    }

    private void GrantLocation()
    {
        if (string.IsNullOrEmpty(_selectedSerial)) { Log("请先选择 Android 设备。"); return; }
        var r = _android.GrantLocationPermissions(_selectedSerial, _packageBox.Text.Trim());
        Log(r.Combined);
    }

    private void OpenDeveloperOptions()
    {
        if (string.IsNullOrEmpty(_selectedSerial)) { Log("请先选择 Android 设备。"); return; }
        var r = _android.RunAdb(_selectedSerial, "shell", "am", "start", "-a", "android.settings.APPLICATION_DEVELOPMENT_SETTINGS");
        Log(r.Combined);
        Log("如果模拟位置设置入口不在这里，可在系统设置中搜索「模拟位置」或「选择模拟位置信息应用」。");
    }

    private void InstallApk()
    {
        if (string.IsNullOrEmpty(_selectedSerial)) { Log("请先选择 Android 设备。"); return; }
        using var dlg = new OpenFileDialog { Filter = "Android 安装包 (*.apk)|*.apk|所有文件 (*.*)|*.*", Title = "选择 RelocSuite.apk" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var r = _android.RunAdb(_selectedSerial, "install", "-r", dlg.FileName);
        Log(r.Combined);
    }

    private void InstallPymo()
    {
        Log("正在安装 pymobiledevice3，可能需要几十秒…");
        var r = _ios.InstallPymo();
        Log(r.Success ? "pymobiledevice3 安装成功。" : "安装失败：" + r.Combined);
        RefreshAllStatus();
    }

    private void SendAndroidSetLocation(double lat, double lng, string altitude)
    {
        if (string.IsNullOrEmpty(_selectedSerial)) return;
        var pkg = _packageBox.Text.Trim();
        var args = new List<string>
        {
            "shell", "am", "start", "-n", $"{pkg}/.MainActivity",
            "--es", "lat", Geo.Format(lat), "--es", "lng", Geo.Format(lng),
            "--ez", "autostart", "true"
        };
        if (!string.IsNullOrWhiteSpace(altitude)) { args.Add("--es"); args.Add("alt"); args.Add(altitude.Trim()); }
        var r = _android.RunAdb(_selectedSerial, args.ToArray());
    }

    private void StartAndroid()
    {
        if (string.IsNullOrEmpty(_selectedSerial)) { Log("请先在「设备」页选择一台 Android 设备。"); return; }
        if (!TryGetWgs84(out var lat, out var lng)) { Log("坐标输入无效。"); return; }
        _store.Settings.AndroidPackage = _packageBox.Text.Trim(); _store.SaveSettings();
        _store.Settings.LastLat = lat.ToString("F6", CultureInfo.InvariantCulture); _store.Settings.LastLng = lng.ToString("F6", CultureInfo.InvariantCulture); _store.SaveSettings();
        SendAndroidSetLocation(lat, lng, _altBox.Text);
        Log($"已向 Android 设备 {_selectedSerial} 发送定位：{Geo.Format(lat)}, {Geo.Format(lng)}（WGS-84）");
        Log("如果手机端没有反应：确认已安装 RelocSuite.apk、包名正确（当前 " + _packageBox.Text.Trim() + "）、并已设为模拟位置信息应用。");
    }

    private void StopAndroid()
    {
        if (string.IsNullOrEmpty(_selectedSerial)) { Log("请先选择 Android 设备。"); return; }
        var pkg = _packageBox.Text.Trim();
        var r = _android.RunAdb(_selectedSerial, "shell", "am", "start", "-n", $"{pkg}/.MainActivity", "--ez", "stop", "true");
        Log("已停止 Android 模拟：" + r.Combined);
    }

    private void StartIos()
    {
        if (_ios.Pymo is null) { Log("请先在「设备」页安装 pymobiledevice3。"); return; }
        if (!TryGetWgs84(out var lat, out var lng)) { Log("坐标输入无效。"); return; }
        StopIosProcessOnly();
        _store.Settings.LastLat = lat.ToString("F6", CultureInfo.InvariantCulture); _store.Settings.LastLng = lng.ToString("F6", CultureInfo.InvariantCulture); _store.SaveSettings();
        var (p, err) = _ios.StartSimulateDvt(lat, lng, s => Log("[iOS] " + s));
        if (p is null) { Log("启动 iOS 定位失败：" + err); return; }
        _iosProcess = p;
        Log($"iOS 开发者定位已启动：{Geo.Format(lat)}, {Geo.Format(lng)}。保持 USB 连接；点「停止 iOS 定位并清除」恢复真实位置。");
    }

    private void StopIos()
    {
        StopIosProcessOnly();
        var r = _ios.ClearSimulate();
        Log("已清除 iOS 模拟定位：" + (r.Success ? "ok" : r.Combined));
    }

    private void StopIosProcessOnly()
    {
        try
        {
            if (_iosProcess is { HasExited: false })
            {
                _iosProcess.Kill(true);
                _iosProcess.WaitForExit(3000);
            }
            _iosProcess?.Dispose(); _iosProcess = null;
        }
        catch { }
        try
        {
            if (_iosPlayProcess is { HasExited: false }) { _iosPlayProcess.Kill(true); _iosPlayProcess.WaitForExit(3000); }
            _iosPlayProcess?.Dispose(); _iosPlayProcess = null;
        }
        catch { }
    }

    // ---------- 设置/日志页 ----------

    private void BuildSettingsPage()
    {
        var page = new Panel { Dock = DockStyle.Fill, BackColor = Bg, AutoScroll = true };
        _pages.Add(page);
        _content.Controls.Add(page);

        var toolsCard = Card(166);
        var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, Dock = DockStyle.Fill, WrapContents = false, BackColor = Color.Transparent };
        stack.Controls.Add(Lbl("外部工具与数据", TextCol, new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold)));
        stack.Controls.Add(Row(Lbl("adb.exe 路径"), _adbPathBox = new TextBox { Width = 520, BackColor = Color.FromArgb(15, 23, 42), ForeColor = TextCol, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Consolas", 9.5f), Margin = new Padding(0, 0, 8, 8) }, SetClick(Btn("浏览…"), BrowseAdb), SetClick(Btn("应用", true), ApplyToolPaths)));
        stack.Controls.Add(Row(Lbl("python.exe 路径"), _pythonPathBox = new TextBox { Width = 520, BackColor = Color.FromArgb(15, 23, 42), ForeColor = TextCol, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Consolas", 9.5f), Margin = new Padding(0, 0, 8, 8) }, SetClick(Btn("浏览…"), BrowsePython)));
        stack.Controls.Add(Row(
            SetClick(Btn("导出备份 JSON…", true), ExportBackup),
            SetClick(Btn("导入备份 JSON…"), ImportBackup),
            SetClick(Btn("打开数据目录"), () => Process.Start(new ProcessStartInfo(AppPaths.DataDir) { UseShellExecute = true })),
            SetClick(Btn("打开 toolkit 目录"), () => { Directory.CreateDirectory(AppPaths.ToolkitDir); Process.Start(new ProcessStartInfo(AppPaths.ToolkitDir) { UseShellExecute = true }); }),
            SetClick(Btn("检查更新", true), CheckUpdate)
        ));
        stack.Controls.Add(Lbl("数据目录：" + AppPaths.DataDir, MutedCol, new Font("Microsoft YaHei UI", 9f)));
        stack.Controls.Add(Lbl("把 adb.exe、python.exe 或 mobiledevice3.exe 放到 exe 同目录的 toolkit 文件夹即可免配置。", MutedCol, new Font("Microsoft YaHei UI", 9f)));
        toolsCard.Controls.Add(stack);
        page.Controls.Add(toolsCard);

        var logCard = Card(390);
        var logStack = new Panel { Dock = DockStyle.Fill };
        var logHeader = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34, BackColor = Color.Transparent };
        logHeader.Controls.Add(Lbl("运行日志", TextCol, new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold)));
        logHeader.Controls.Add(SetClick(Btn("清空日志"), () => _logBox.Clear()));
        logHeader.Controls.Add(SetClick(Btn("复制全部"), () => { try { Clipboard.SetText(_logBox.Text); } catch { } }));
        logStack.Controls.Add(logHeader);
        _logBox = new TextBox
        {
            Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(8, 13, 24), ForeColor = Color.FromArgb(203, 213, 225), BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 9.5f)
        };
        logStack.Controls.Add(_logBox);
        logCard.Controls.Add(logStack);
        page.Controls.Add(logCard);
    }

    private void LoadSettingsIntoUi()
    {
        _packageBox.Text = _store.Settings.AndroidPackage;
        _latBox.Text = _store.Settings.LastLat;
        _lngBox.Text = _store.Settings.LastLng;
        var di = _datumBox.Items.IndexOf(_store.Settings.LastDatum);
        _datumBox.SelectedIndex = di >= 0 ? di : 0;
        _adbPathBox.Text = _android.Adb ?? "";
        _pythonPathBox.Text = _ios.Python ?? "";
        UpdateConverted();
        RefreshRoutePoints();
    }

    private void BrowseAdb()
    {
        using var dlg = new OpenFileDialog { Filter = "adb.exe|adb.exe|所有文件|*.*", Title = "选择 adb.exe" };
        if (dlg.ShowDialog(this) == DialogResult.OK) _adbPathBox.Text = dlg.FileName;
    }

    private void BrowsePython()
    {
        using var dlg = new OpenFileDialog { Filter = "python.exe|python.exe|所有文件|*.*", Title = "选择 python.exe" };
        if (dlg.ShowDialog(this) == DialogResult.OK) _pythonPathBox.Text = dlg.FileName;
    }

    private void ApplyToolPaths()
    {
        var adb = _adbPathBox.Text.Trim();
        var py = _pythonPathBox.Text.Trim();
        if (adb.Length > 0) Environment.SetEnvironmentVariable("RELOC_ADB", adb);
        if (py.Length > 0) Environment.SetEnvironmentVariable("RELOC_PYTHON", py);
        _android = new AndroidController();
        _ios = new IosController();
        RefreshAllStatus();
        Log("工具路径已应用。");
    }

    private static int CompareVersion(string a, string b)
    {
        var pa = a.TrimStart('v', 'V').Split('.', '-');
        var pb = b.TrimStart('v', 'V').Split('.', '-');
        var n = Math.Max(pa.Length, pb.Length);
        for (var i = 0; i < n; i++)
        {
            int va = 0, vb = 0;
            if (i < pa.Length) int.TryParse(pa[i], out va);
            if (i < pb.Length) int.TryParse(pb[i], out vb);
            if (va != vb) return va > vb ? 1 : -1;
        }
        return 0;
    }

    private async void CheckUpdate()
    {
        Log("正在检查更新…");
        try
        {
            using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(12) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("RelocSuite-Windows");
            var json = await http.GetStringAsync("https://api.github.com/repos/gagapanda/reloc-suite/releases/latest");
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var root = doc.RootElement;
            var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
            var notes = root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";
            var html = root.TryGetProperty("html_url", out var h) ? h.GetString() ?? "" : "https://github.com/gagapanda/reloc-suite/releases/latest";
            if (string.IsNullOrWhiteSpace(tag) || CompareVersion(tag, Program.Version) <= 0)
            {
                Log($"当前已是最新版本 v{Program.Version}");
                MessageBox.Show(this, $"当前已是最新版本 v{Program.Version}", "检查更新", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (notes.Length > 700) notes = notes.Substring(0, 700) + "…";
            Log($"发现新版本 {tag}");
            var setupUrl = "";
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == System.Text.Json.JsonValueKind.Array)
            {
                foreach (var a in assets.EnumerateArray())
                {
                    var n = a.TryGetProperty("name", out var nn) ? nn.GetString() ?? "" : "";
                    if (n.Equals("RelocSuite-Setup.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        setupUrl = a.TryGetProperty("browser_download_url", out var u) ? u.GetString() ?? "" : "";
                        break;
                    }
                }
            }
            var r = MessageBox.Show(this, $"发现新版本 {tag}\n\n{notes}\n\n是否下载并安装更新？", "检查更新", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (r != DialogResult.Yes) return;
            if (string.IsNullOrWhiteSpace(setupUrl))
            {
                Process.Start(new ProcessStartInfo(html) { UseShellExecute = true });
                return;
            }
            Log("正在下载安装包…");
            var path = Path.Combine(Path.GetTempPath(), "RelocSuite-Setup.exe");
            using (var dl = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromMinutes(5) })
            {
                dl.DefaultRequestHeaders.UserAgent.ParseAdd("RelocSuite-Windows");
                using var resp = await dl.GetAsync(setupUrl, System.Net.Http.HttpCompletionOption.ResponseHeadersRead);
                resp.EnsureSuccessStatusCode();
                await using var fs = File.Create(path);
                await resp.Content.CopyToAsync(fs);
            }
            Log($"安装包已下载：{path}");
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            Log("已启动安装程序，按提示完成安装。");
        }
        catch (Exception ex)
        {
            Log("检查更新失败：" + ex.Message);
            MessageBox.Show(this, "检查更新失败：" + ex.Message + "\n请检查网络连接（GitHub 可能需要代理）。", "检查更新", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ExportBackup()
    {
        using var dlg = new SaveFileDialog { Filter = "Reloc 备份 (*.json)|*.json", FileName = $"reloc-suite-backup-{DateTime.Now:yyyyMMdd}.json" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        File.WriteAllText(dlg.FileName, System.Text.Json.JsonSerializer.Serialize(new { schema = "reloc-suite/1", favorites = _store.Favorites, routes = _store.Routes, lastPosition = new { lat = _store.Settings.LastLat, lng = _store.Settings.LastLng, datum = _store.Settings.LastDatum } }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Log("已导出备份：" + dlg.FileName);
    }

    private void ImportBackup()
    {
        using var dlg = new OpenFileDialog { Filter = "Reloc 备份 (*.json)|*.json|所有文件|*.*" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        Log(_store.ImportBackup(File.ReadAllText(dlg.FileName)) ?? "导入失败");
        RefreshFavorites(); RefreshRoutes();
    }

    private void ExportGpx()
    {
        if (_currentRoute.Count == 0) { Log("当前路线为空。"); return; }
        using var dlg = new SaveFileDialog { Filter = "GPX 轨迹 (*.gpx)|*.gpx", FileName = $"reloc-route-{DateTime.Now:yyyyMMdd}.gpx" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        File.WriteAllText(dlg.FileName, Gpx.Build(_currentRoute.Select(p => (p.Lat, p.Lng, (string?)null))));
        Log("已导出 GPX：" + dlg.FileName);
    }

    private void ImportGpx()
    {
        using var dlg = new OpenFileDialog { Filter = "GPX 轨迹 (*.gpx)|*.gpx|所有文件|*.*" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var pts = Gpx.Parse(File.ReadAllText(dlg.FileName));
        if (pts.Count == 0) { Log("GPX 中没有有效坐标点。"); return; }
        _currentRoute = pts.Select(x => new RoutePoint { Lat = x.Lat, Lng = x.Lng, Datum = "WGS-84" }).ToList();
        if (pts.Count > 0) { _latBox.Text = Geo.Format(pts[0].Lat); _lngBox.Text = Geo.Format(pts[0].Lng); _datumBox.SelectedIndex = 0; UpdateConverted(); }
        RefreshRoutePoints(); ShowPage(0);
        Log($"已导入 GPX：{pts.Count} 个点。");
    }

    private void Log(string message)
    {
        if (_logBox is null) return;
        var line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        if (_logBox.InvokeRequired) { _logBox.BeginInvoke(() => AppendLog(line)); return; }
        AppendLog(line);
    }

    private void AppendLog(string line)
    {
        var lines = _logBox.Text.Split('\n');
        var sb = new StringBuilder();
        if (lines.Length > 600) sb.AppendLine(string.Join("\n", lines.Skip(lines.Length - 500)));
        sb.AppendLine(line);
        _logBox.Text = sb.ToString();
        _logBox.SelectionStart = _logBox.TextLength;
        _logBox.ScrollToCaret();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        StopRoute();
        StopIosProcessOnly();
        _store.SaveSettings();
        base.OnFormClosed(e);
    }
}

public static class PromptDialog
{
    public static string Show(IWin32Window? owner, string title, string prompt, string initial)
    {
        using var form = new Form
        {
            Text = title, Size = new Size(430, 170), StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
            BackColor = Color.FromArgb(17, 24, 39), ForeColor = Color.FromArgb(229, 231, 235),
            Font = new Font("Microsoft YaHei UI", 9.5f)
        };
        var lbl = new Label { Text = prompt, Left = 16, Top = 18, Width = 390, Height = 22, ForeColor = Color.FromArgb(229, 231, 235) };
        var box = new TextBox { Text = initial, Left = 16, Top = 48, Width = 390, BackColor = Color.FromArgb(15, 23, 42), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
        var ok = new Button { Text = "确定", Left = 230, Top = 88, Width = 84, Height = 30, DialogResult = DialogResult.OK, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(56, 189, 248), ForeColor = Color.FromArgb(8, 15, 30) };
        ok.FlatAppearance.BorderSize = 0;
        var cancel = new Button { Text = "取消", Left = 322, Top = 88, Width = 84, Height = 30, DialogResult = DialogResult.Cancel, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(23, 32, 51), ForeColor = Color.White };
        cancel.FlatAppearance.BorderColor = Color.FromArgb(36, 48, 71);
        form.Controls.AddRange(new Control[] { lbl, box, ok, cancel });
        form.AcceptButton = ok; form.CancelButton = cancel;
        return form.ShowDialog(owner) == DialogResult.OK ? box.Text : "";
    }
}

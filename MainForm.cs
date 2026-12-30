using System.Drawing.Drawing2D;
using System.Text;
using System.Text.RegularExpressions;

namespace WinSetup;

public sealed class MainForm : Form
{
    private readonly CatalogData _catalog;
    private readonly Dictionary<string, AppItem> _byId = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<AppItem> _order = new(); // порядок очереди
    private readonly HashSet<string> _selected = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _installed = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _installing = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _autostart = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _locations = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _overrides = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<ChipButton> _presetChips = new();
    private readonly List<ChipButton> _categoryChips = new();
    private readonly List<string> _categories = new();
    private readonly ChipButton _tabCatalog = new() { Text = "Каталог", AutoSize = true, Selected = true, Margin = new Padding(0, 0, 6, 6) };
    private readonly ChipButton _tabSummary = new() { Text = "Итог (0)", AutoSize = true, Margin = new Padding(0, 0, 12, 6) };
    private readonly BufferedFlowLayoutPanel _presetGroup = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0), Padding = new Padding(0) };

    // --- итоговый раздел: все выбранные программы с путём и автозагрузкой ---
    private readonly CardPanel _summaryCard = new() { Dock = DockStyle.Fill, Radius = 18f, Padding = new Padding(16, 12, 16, 12), Visible = false };
    private readonly Label _summaryTitle = new() { AutoSize = true, Font = Theme.Display(12.5f, FontStyle.Bold), ForeColor = Theme.TextPrimary, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, 2) };
    private readonly Label _summaryHint = new() { AutoSize = true, Font = Theme.Text(9f), ForeColor = Theme.TextSecondary, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, 8) };
    private readonly BufferedFlowLayoutPanel _summaryList = new() { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.White, Margin = new Padding(0), Padding = new Padding(0, 2, 4, 0) };
    private readonly GradientButton _btnInstallSummary = new() { Dock = DockStyle.Fill, MinimumSize = new Size(0, 40), Margin = new Padding(0, 8, 8, 0) };
    private readonly SoftButton _btnSaveSummary = new() { Text = "Сохранить профиль", Dock = DockStyle.Fill, Margin = new Padding(0, 8, 8, 0) };
    private readonly SoftButton _btnStopSummary = new() { Text = "Стоп", Dock = DockStyle.Fill, Enabled = false, Margin = new Padding(0, 8, 8, 0) };
    private readonly SoftButton _btnBack = new() { Text = "← В каталог", Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 0) };

    // --- экран установки ---
    private readonly CardPanel _installCard = new() { Dock = DockStyle.Fill, Radius = 18f, Padding = new Padding(16, 12, 16, 12), Visible = false };
    private readonly Label _installTitle = new() { Text = "Установка программ", AutoSize = true, Font = Theme.Display(12.5f, FontStyle.Bold), ForeColor = Theme.TextPrimary, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, 2) };
    private readonly Label _installCurrent = new() { Text = "Подготовка…", AutoSize = true, Font = Theme.Text(10f, FontStyle.Bold), ForeColor = Theme.AccentDark, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, 4) };
    private readonly Label _installDetail = new() { Text = "", AutoEllipsis = true, Dock = DockStyle.Fill, Height = 22, Font = Theme.Text(9f), ForeColor = Theme.TextSecondary, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, 6) };
    private readonly ProgressBarEx _installProgress = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 8) };
    private readonly BufferedFlowLayoutPanel _installList = new() { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.White, Margin = new Padding(0), Padding = new Padding(0, 2, 4, 0) };
    private readonly SoftButton _btnStopInstall = new() { Text = "Прервать установку", Size = new Size(210, 36), Font = Theme.Text(9f, FontStyle.Bold), Margin = new Padding(0) };
    private readonly Dictionary<string, Label> _installStatusLabels = new(StringComparer.OrdinalIgnoreCase);
    private bool _installView;
    private int _installCurrentIndex = -1;
    private int _installTotalCount;

    private static readonly Color OkColor = Color.FromArgb(0x15, 0x80, 0x3D);
    private static readonly Color ErrColor = Color.FromArgb(0xB9, 0x1C, 0x1C);
    private static readonly Color WarnColor = Color.FromArgb(0xB4, 0x53, 0x09);

    private enum InstallState { Done, Failed, Skipped, Cancelled }
    private sealed record InstallResult(AppItem App, InstallState State, string Message);

    private readonly CancellationTokenSource _listCts = new();
    private CancellationTokenSource? _installCts;
    private readonly string? _loadError;
    private bool _loading;        // идёт первичная загрузка профиля/фильтров
    private bool _loadingDetails; // поля правой панели заполняются кодом
    private bool _busy;           // идёт установка
    private bool _wingetMissing;
    private bool _summaryView;
    private int _presetIndex = -1;
    private string? _categoryFilter;
    private string? _versionAppId;       // для какой программы заполнен список версий GitHub
    private bool _versionIsGitHub;
    private string _wingetVersion = "";  // версия для winget-программ (у GitHub свой выпадающий список)
    private int _versionRequest;         // отсекает устаревшие ответы GitHub при быстром переключении

    // --- шапка ---
    private readonly CardPanel _header = new() { Dock = DockStyle.Fill, Radius = 20f, Fill = Theme.Accent, FillTo = Theme.Cyan, GradientAngle = 0f, BorderWidth = 0, Circles = true, Margin = new Padding(0, 0, 0, 8) };
    private readonly PictureBox _logo = new() { Size = new Size(46, 46), Location = new Point(24, 20), BackColor = Color.Transparent };
    private readonly Label _title = new() { Text = "WinSetup", AutoSize = true, Font = Theme.Display(22f, FontStyle.Bold), ForeColor = Color.White, BackColor = Color.Transparent, Location = new Point(84, 12) };
    private readonly Label _subtitle = new() { Text = "Установка программ и драйверов в один клик", AutoSize = true, Font = Theme.Text(9.5f), ForeColor = Color.FromArgb(0xDB, 0xEA, 0xFE), BackColor = Color.Transparent, Location = new Point(87, 52) };
    private readonly BufferedFlowLayoutPanel _presetBar = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, BackColor = Color.Transparent, Padding = new Padding(4, 0, 4, 0), Margin = new Padding(0, 0, 0, 4) };
    private readonly CardPanel _searchHost = new() { Size = new Size(290, 38), Radius = 19f, Fill = Color.White, BorderWidth = 0, Padding = new Padding(14, 9, 14, 7) };
    private readonly TextBox _search = new() { BorderStyle = BorderStyle.None, BackColor = Color.White, ForeColor = Theme.TextPrimary, Font = Theme.Text(10f), PlaceholderText = "Поиск программ…", Dock = DockStyle.Fill };

    // --- фильтр категорий ---
    // Высота строки с категориями пересчитывается под перенос чипов (см. UpdateCatBarHeight)
    private readonly BufferedFlowLayoutPanel _catBar = new() { Dock = DockStyle.Fill, AutoSize = false, WrapContents = true, BackColor = Color.Transparent, Padding = new Padding(4, 0, 4, 0), Margin = new Padding(0, 0, 0, 4) };
    private BufferedTableLayoutPanel? _root;

    // --- левая карточка: каталог ---
    private readonly CardPanel _leftCard = new() { Dock = DockStyle.Fill, Radius = 18f, Padding = new Padding(12, 10, 8, 8) };
    private readonly Label _listTitle = new() { Text = "Каталог программ", AutoSize = true, Font = Theme.Display(11.5f, FontStyle.Bold), ForeColor = Theme.TextPrimary, Margin = new Padding(4, 4, 0, 0) };
    private readonly Label _countLabel = new() { AutoSize = true, Font = Theme.Text(9f), ForeColor = Theme.TextSecondary, Margin = new Padding(8, 9, 0, 0) };
    private readonly SoftButton _btnSelectAll = new() { Text = "Выбрать все", AutoSize = true, Font = Theme.Text(8.5f, FontStyle.Bold), Margin = new Padding(0, 2, 6, 2) };
    private readonly SoftButton _btnSelectNone = new() { Text = "Снять все", AutoSize = true, Font = Theme.Text(8.5f, FontStyle.Bold), Margin = new Padding(0, 2, 0, 2) };
    private readonly AppListBox _cards = new() { Dock = DockStyle.Fill, Margin = new Padding(0) };
    private readonly SoftButton _btnUp = new() { Text = "▲ Выше", AutoSize = true, Font = Theme.Text(8.5f, FontStyle.Bold), Margin = new Padding(0, 0, 6, 0) };
    private readonly SoftButton _btnDown = new() { Text = "▼ Ниже", AutoSize = true, Font = Theme.Text(8.5f, FontStyle.Bold), Margin = new Padding(0, 0, 6, 0) };
    private readonly Label _status = new() { AutoSize = true, Text = "Выбрано: 0", Anchor = AnchorStyles.Right, TextAlign = ContentAlignment.MiddleRight, ForeColor = Theme.TextSecondary, Font = Theme.Text(9f), Margin = new Padding(0, 8, 6, 0) };

    // --- правая карточка: выбранная программа и параметры ---
    private readonly CardPanel _rightCard = new() { Dock = DockStyle.Fill, Radius = 18f, Padding = new Padding(16, 14, 16, 14) };
    private readonly BufferedPanel _iconBox = new() { Size = new Size(66, 66), Margin = new Padding(0, 2, 12, 0), BackColor = Color.White };
    private readonly Label _appName = new() { AutoEllipsis = true, Dock = DockStyle.Fill, Height = 28, Font = Theme.Display(13.5f, FontStyle.Bold), ForeColor = Theme.TextPrimary, Text = "Программа не выбрана" };
    private readonly Label _appMeta = new() { AutoEllipsis = true, Dock = DockStyle.Fill, Height = 20, Font = Theme.Text(8.5f, FontStyle.Bold), ForeColor = Theme.AccentDark };
    private readonly Label _appDesc = new() { AutoEllipsis = true, Dock = DockStyle.Fill, Height = 32, Font = Theme.Text(9f), ForeColor = Theme.TextSecondary };
    private readonly TextBox _location = new() { BorderStyle = BorderStyle.None, BackColor = Color.White, ForeColor = Theme.TextPrimary, Font = Theme.Text(9.5f), PlaceholderText = "по умолчанию", Dock = DockStyle.Fill, Margin = new Padding(0) };
    private readonly SoftButton _browseBtn = new() { Text = "…", Size = new Size(30, 26), Font = Theme.Text(10f, FontStyle.Bold), Margin = new Padding(4, 0, 0, 0), Padding = new Padding(0) };
    private readonly TextBox _override = new() { BorderStyle = BorderStyle.None, BackColor = Color.White, ForeColor = Theme.TextPrimary, Font = Theme.Text(9.5f), PlaceholderText = "необязательно", Dock = DockStyle.Fill };
    private readonly ComboBox _arch = new() { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Color.White, ForeColor = Theme.TextPrimary, Font = Theme.Text(9.5f), Dock = DockStyle.Fill };
    private readonly ComboBox _version = new() { DropDownStyle = ComboBoxStyle.DropDown, FlatStyle = FlatStyle.Flat, BackColor = Color.White, ForeColor = Theme.TextPrimary, Font = Theme.Text(9.5f), Dock = DockStyle.Fill };
    private readonly CheckBox _autostartCheck = new() { Text = "Автозагрузка (ярлык в автозапуске)", AutoSize = true, Font = Theme.Text(9f), ForeColor = Theme.TextPrimary, BackColor = Color.Transparent, Margin = new Padding(0, 8, 0, 2) };
    private readonly CheckBox _forceCheck = new() { Text = "Переустанавливать/обновлять уже установленные", AutoSize = true, Font = Theme.Text(9f), ForeColor = Theme.TextPrimary, BackColor = Color.Transparent, Margin = new Padding(0, 2, 0, 2) };
    private readonly GradientButton _btnInstall = new() { Text = "Установить выбранные (0)", Dock = DockStyle.Fill, MinimumSize = new Size(0, 42), Margin = new Padding(0, 6, 0, 4) };
    private readonly SoftButton _btnSave = new() { Text = "Сохранить профиль", Dock = DockStyle.Fill, Margin = new Padding(0, 0, 4, 0) };
    private readonly SoftButton _btnStop = new() { Text = "Стоп", Dock = DockStyle.Fill, Enabled = false, Margin = new Padding(4, 0, 0, 0) };

    // --- журнал ---
    private readonly RichTextBox _log = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, ReadOnly = true, BackColor = Theme.LogBg, ForeColor = Theme.LogText, Font = Theme.Mono(9f), WordWrap = false, DetectUrls = false, ScrollBars = RichTextBoxScrollBars.Vertical };

    // Panel1MinSize/Panel2MinSize задаются в OnLoad: в конструкторе ширина ещё 150 px и SplitContainer бросает исключение
    private readonly BufferedSplitContainer _split = new() { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, FixedPanel = FixedPanel.Panel2, SplitterWidth = 12, BackColor = Theme.Bg, BorderStyle = BorderStyle.None, Margin = new Padding(0, 0, 0, 8) };
    private readonly ToolTip _tip = new();
    private NotifyIcon? _tray;
    private bool _exiting;

    public MainForm()
    {
        CatalogData data;
        try { data = Catalog.LoadApps(); }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось загрузить каталог apps.json:\n" + ex.Message, "Установщик программ", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _catalog = new CatalogData();
            _loadError = ex.Message;
            InitializeUi();
            return;
        }

        _catalog = data;
        foreach (var a in _catalog.Apps)
        {
            if (_byId.TryAdd(a.Id, a)) _order.Add(a);
        }

        InitializeUi();
        PopulateFilters();
        LoadProfileIntoUi();

        IconLoader.Changed += OnIconLoaded;
        FormClosed += (_, _) => { IconLoader.Changed -= OnIconLoaded; _tray?.Dispose(); };

        Shown += async (_, _) =>
        {
            AppendLog($"Каталог: программ — {_byId.Count}, пресетов — {_catalog.Presets.Count}.");
            IconLoader.Prefetch(_catalog.Apps); // недостающие иконки докачиваются в фоне и кэшируются в icons/
            await CheckInstalledAsync();
        };
    }

    // Событие приходит из фонового потока загрузки иконок — перерисовываем список и карточку в UI-потоке
    private void OnIconLoaded()
    {
        if (IsDisposed || !IsHandleCreated) return;
        try
        {
            BeginInvoke((Action)(() =>
            {
                _cards.Invalidate();
                _iconBox.Invalidate();
                _summaryList.Invalidate(true);
            }));
        }
        catch (InvalidOperationException) { } // окно уже закрывается
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (_loadError != null) { Close(); return; }
        int w = _split.ClientSize.Width;
        if (w < 820) return;
        _split.Panel1MinSize = 460;
        _split.Panel2MinSize = 340;
        _split.SplitterDistance = Math.Clamp(w - 370, _split.Panel1MinSize, w - _split.Panel2MinSize - _split.SplitterWidth);
    }

    // ---------- Построение интерфейса ----------

    private void InitializeUi()
    {
        Text = "WinSetup — установщик программ";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1180, 800);
        MinimumSize = new Size(980, 765);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        try
        {
            var ico = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? Application.ExecutablePath);
            if (ico != null) Icon = ico;
        }
        catch { /* иконка не критична */ }

        var menu = new ContextMenuStrip();
        menu.Items.Add("Открыть", null, (_, _) => RestoreFromTray());
        menu.Items.Add("Выйти", null, (_, _) => { _exiting = true; Close(); });
        _tray = new NotifyIcon { Icon = Icon ?? SystemIcons.Application, Text = "WinSetup — установщик программ", ContextMenuStrip = menu, Visible = true };
        _tray.DoubleClick += (_, _) => RestoreFromTray();

        BuildHeader();
        BuildLeftCard();
        BuildRightCard();
        BuildSummaryCard();
        BuildInstallCard();

        _split.Panel1.BackColor = Theme.Bg;
        _split.Panel2.BackColor = Theme.Bg;
        _split.Panel1.Controls.Add(_leftCard);
        _split.Panel2.Controls.Add(_rightCard);

        var root = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(14, 10, 14, 12), BackColor = Theme.Bg };
        _root = root;
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34)); // высота под перенос чипов категорий
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 115)); // 3–4 строки журнала; при минимальном размере окна правая карточка всё ещё помещается целиком
        root.Controls.Add(_header, 0, 0);
        root.Controls.Add(_presetBar, 0, 1);
        root.Controls.Add(_catBar, 0, 2);
        root.Controls.Add(_split, 0, 3);
        root.Controls.Add(_summaryCard, 0, 3);
        root.Controls.Add(_installCard, 0, 3);
        root.Controls.Add(BuildLogCard(), 0, 4);
        Controls.Add(root);
        // Ширину берём у корня, а не у самой панели: при первичной вёрстке её размер ещё не финальный
        root.Resize += (_, _) => UpdateCatBarHeight();

        // --- события ---
        _search.TextChanged += (_, _) => { if (!_loading) RefreshList(); };
        _btnSelectAll.Click += (_, _) => SetVisibleChecked(true);
        _btnSelectNone.Click += (_, _) => SetVisibleChecked(false);
        _btnSave.Click += (_, _) => SaveProfile();
        _btnSaveSummary.Click += (_, _) => SaveProfile();
        _btnStopSummary.Click += (_, _) => _installCts?.Cancel();
        _btnBack.Click += (_, _) => ShowView(false);
        _tabCatalog.Click += (_, _) => { if (!_busy) ShowView(false); };
        _tabSummary.Click += (_, _) => { if (!_busy) ShowView(true); };
        _btnStopInstall.Click += (_, _) => { _installCts?.Cancel(); _btnStopInstall.Enabled = false; _installDetail.Text = "Останавливаю установку…"; };
        _btnUp.Click += (_, _) => MoveSelected(-1);
        _btnDown.Click += (_, _) => MoveSelected(1);
        _cards.IsChecked = a => _selected.Contains(a.Id);
        _cards.IsInstalled = a => _installed.Contains(a.Id);
        _cards.IsInstalling = a => _installing.Contains(a.Id);
        _cards.HasAutostart = a => _autostart.Contains(a.Id);
        _cards.GetIcon = a => IconLoader.Get(a.IconKey);
        _cards.Toggled += OnCardToggled;
        _cards.SelectedIndexChanged += (_, _) => UpdateDetails();
        _location.TextChanged += (_, _) => { if (_loadingDetails || CurrentApp is not { } a) return; _locations[a.Id] = _location.Text.Trim(); };
        _override.TextChanged += (_, _) => { if (_loadingDetails || CurrentApp is not { } a) return; _overrides[a.Id] = _override.Text.Trim(); };
        _version.TextChanged += (_, _) => { if (!_loadingDetails && !_versionIsGitHub) _wingetVersion = _version.Text; };
        _autostartCheck.CheckedChanged += (_, _) =>
        {
            if (_loadingDetails || CurrentApp is not { } a) return;
            SetAutostart(a, _autostartCheck.Checked);
        };
        _browseBtn.Click += (_, _) => BrowseLocation();
        _btnInstall.Click += async (_, _) => await InstallSelectedAsync();
        _btnInstallSummary.Click += async (_, _) => await InstallSelectedAsync();
        _btnStop.Click += (_, _) => _installCts?.Cancel();
        FormClosing += (_, e) =>
        {
            // Крестик прячет окно в трей; реальный выход — только через «Выйти» в меню трея
            if (e.CloseReason == CloseReason.UserClosing && !_exiting && _loadError == null)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            _listCts.Cancel();
            _installCts?.Cancel();
        };
    }

    private void RestoreFromTray()
    {
        if (IsDisposed) return;
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        BringToFront();
    }

    private void BuildHeader()
    {
        _logo.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            var r = new RectangleF(0, 0, _logo.Width - 1, _logo.Height - 1);
            using var bg = Theme.RoundRect(r, 13f);
            using (var b = new SolidBrush(Color.White)) g.FillPath(b, bg);
            var inner = RectangleF.Inflate(r, -11, -11);
            using var brush = new LinearGradientBrush(inner, Theme.Accent, Theme.Cyan, 90f);
            using var pen = new Pen(brush, 3.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            float cx = r.X + r.Width / 2f;
            g.DrawLine(pen, cx, inner.Top, cx, inner.Bottom - 5);
            g.DrawLines(pen, new[] { new PointF(cx - 6, inner.Bottom - 11), new PointF(cx, inner.Bottom - 5), new PointF(cx + 6, inner.Bottom - 11) });
        };

        _searchHost.Controls.Add(_search);
        // Регион по скруглению: углы не закрашиваются и сквозь них виден градиент шапки
        void ApplySearchRegion()
        {
            using var path = Theme.RoundRect(new RectangleF(0, 0, _searchHost.Width, _searchHost.Height), _searchHost.Radius);
            var old = _searchHost.Region;
            _searchHost.Region = new Region(path);
            old?.Dispose();
        }
        _searchHost.Resize += (_, _) => ApplySearchRegion();
        ApplySearchRegion();
        _logo.Location = new Point(24, 18);
        _title.Location = new Point(84, 10);
        _subtitle.Location = new Point(87, 48);
        _header.Controls.Add(_logo);
        _header.Controls.Add(_title);
        _header.Controls.Add(_subtitle);
        _header.Controls.Add(_searchHost);
        _header.Resize += (_, _) => _searchHost.Location = new Point(Math.Max(24, _header.ClientSize.Width - _searchHost.Width - 24), 23);
        _searchHost.Anchor = AnchorStyles.Top | AnchorStyles.Right;
    }

    private void BuildLeftCard()
    {
        var topBar = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 3, RowCount = 1, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, 6) };
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        topBar.Controls.Add(_listTitle, 0, 0);
        topBar.Controls.Add(_countLabel, 1, 0);
        var selectBar = new BufferedFlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0), Anchor = AnchorStyles.Right };
        selectBar.Controls.Add(_btnSelectAll);
        selectBar.Controls.Add(_btnSelectNone);
        topBar.Controls.Add(selectBar, 2, 0);

        var bottomBar = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent, Margin = new Padding(0, 4, 0, 0) };
        bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var moveBar = new BufferedFlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0) };
        moveBar.Controls.Add(_btnUp);
        moveBar.Controls.Add(_btnDown);
        bottomBar.Controls.Add(moveBar, 0, 0);
        bottomBar.Controls.Add(_status, 1, 0);

        var grid = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Color.Transparent, Margin = new Padding(0) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.Controls.Add(topBar, 0, 0);
        grid.Controls.Add(_cards, 0, 1);
        grid.Controls.Add(bottomBar, 0, 2);
        _leftCard.Controls.Add(grid);
    }

    private void BuildRightCard()
    {
        _iconBox.Paint += (_, e) =>
        {
            var app = CurrentApp;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Theme.DrawAppIcon(e.Graphics, new RectangleF(1, 1, 64, 64), app != null ? IconLoader.Get(app.IconKey) : null, app);
        };

        var info = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Color.Transparent, Margin = new Padding(0) };
        info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        info.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        info.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        info.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        info.Controls.Add(_appName, 0, 0);
        info.Controls.Add(_appMeta, 0, 1);
        info.Controls.Add(_appDesc, 0, 2);

        var hero = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent, Margin = new Padding(0) };
        hero.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        hero.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        hero.Controls.Add(_iconBox, 0, 0);
        hero.Controls.Add(info, 1, 0);

        var section = new Label { Text = "Параметры установки", AutoSize = true, Font = Theme.Display(10.5f, FontStyle.Bold), ForeColor = Theme.TextPrimary, BackColor = Color.Transparent, Margin = new Padding(0, 4, 0, 2) };

        var g = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = 6, BackColor = Color.Transparent, Margin = new Padding(0) };
        g.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 6; i++) g.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var locWrap = new CardPanel { Dock = DockStyle.Fill, Radius = 10f, BorderWidth = 1f, Padding = new Padding(9, 2, 4, 2), Height = 30, Margin = new Padding(0, 1, 0, 1) };
        var locGrid = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent, Margin = new Padding(0) };
        locGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        locGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        locGrid.Controls.Add(_location, 0, 0);
        locGrid.Controls.Add(_browseBtn, 1, 0);
        locWrap.Controls.Add(locGrid);
        _location.Enter += (_, _) => { locWrap.BorderColor = Theme.Accent; locWrap.Invalidate(); };
        _location.Leave += (_, _) => { locWrap.BorderColor = Theme.Border; locWrap.Invalidate(); };

        g.Controls.Add(FieldLabel("Папка установки"), 0, 0);
        g.Controls.Add(locWrap, 1, 0);
        g.Controls.Add(FieldLabel("Аргументы (--override)"), 0, 1);
        g.Controls.Add(MakeInput(_override), 1, 1);
        g.Controls.Add(FieldLabel("Архитектура"), 0, 2);
        g.Controls.Add(MakeInput(_arch, 6), 1, 2);
        g.Controls.Add(FieldLabel("Версия"), 0, 3);
        g.Controls.Add(MakeInput(_version), 1, 3);
        g.Controls.Add(_autostartCheck, 0, 4);
        g.SetColumnSpan(_autostartCheck, 2);
        g.Controls.Add(_forceCheck, 0, 5);
        g.SetColumnSpan(_forceCheck, 2);

        var actions = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent, Margin = new Padding(0) };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        actions.Controls.Add(_btnSave, 0, 0);
        actions.Controls.Add(_btnStop, 1, 0);

        // кнопки «Сохранить профиль» и «Стоп» — отдельной строкой под основной кнопкой
        var outer = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, BackColor = Color.Transparent, Margin = new Padding(0) };
        outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        outer.RowStyles.Add(new RowStyle(SizeType.Absolute, 32)); // фиксированная высота кнопок: AutoSize-строка ужималась при нехватке места
        outer.Controls.Add(hero, 0, 0);
        outer.Controls.Add(section, 0, 1);
        outer.Controls.Add(g, 0, 2);
        outer.Controls.Add(new BufferedPanel { BackColor = Color.Transparent, Dock = DockStyle.Fill, Margin = new Padding(0) }, 0, 3);
        outer.Controls.Add(_btnInstall, 0, 4);
        outer.Controls.Add(actions, 0, 5);
        _rightCard.Controls.Add(outer);
    }

    private void BuildSummaryCard()
    {
        _summaryHint.Text = "Для каждой программы укажите свою папку установки (пусто — по умолчанию) и автозагрузку. Порядок — как в очереди установки.";

        var head = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent, Margin = new Padding(0) };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        head.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        head.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        head.Controls.Add(_summaryTitle, 0, 0);
        head.Controls.Add(_summaryHint, 0, 1);

        var footer = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 4, RowCount = 1, BackColor = Color.Transparent, Margin = new Padding(0) };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 14));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18));
        footer.Controls.Add(_btnInstallSummary, 0, 0);
        footer.Controls.Add(_btnSaveSummary, 1, 0);
        footer.Controls.Add(_btnStopSummary, 2, 0);
        footer.Controls.Add(_btnBack, 3, 0);

        var outer = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Color.Transparent, Margin = new Padding(0) };
        outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        outer.Controls.Add(head, 0, 0);
        outer.Controls.Add(_summaryList, 0, 1);
        outer.Controls.Add(footer, 0, 2);
        _summaryCard.Controls.Add(outer);
        _summaryList.Resize += (_, _) => ResizeSummaryRows();
    }

    private void BuildInstallCard()
    {
        var head = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent, Margin = new Padding(0) };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        head.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        head.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        head.Controls.Add(_installTitle, 0, 0);
        head.Controls.Add(_installCurrent, 0, 1);

        var footer = new BufferedFlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0, 8, 0, 0) };
        footer.Controls.Add(_btnStopInstall);

        var outer = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Color.Transparent, Margin = new Padding(0) };
        outer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        outer.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        outer.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        outer.Controls.Add(head, 0, 0);
        outer.Controls.Add(_installProgress, 0, 1);
        outer.Controls.Add(_installDetail, 0, 2);
        outer.Controls.Add(_installList, 0, 3);
        outer.Controls.Add(footer, 0, 4);
        _installCard.Controls.Add(outer);
        _installList.Resize += (_, _) => ResizeFlowRows(_installList);
    }

    private static void ResizeFlowRows(FlowLayoutPanel list)
    {
        if (list.ClientSize.Width <= 0) return;
        int w = list.ClientSize.Width - list.Padding.Horizontal - 2;
        if (list.VerticalScroll.Visible) w -= SystemInformation.VerticalScrollBarWidth;
        w = Math.Max(320, w);
        foreach (Control c in list.Controls) c.Width = w;
    }

    private static Label FieldLabel(string text) => new() { Text = text, AutoSize = true, Font = Theme.Text(9f), ForeColor = Theme.TextSecondary, BackColor = Color.Transparent, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 10, 6) };

    private static CardPanel MakeInput(Control inner, int padLeft = 9)
    {
        var card = new CardPanel { Radius = 10f, BorderWidth = 1f, Padding = new Padding(padLeft, 2, 9, 2), Height = 30, Dock = DockStyle.Fill, Margin = new Padding(0, 1, 0, 1), Cursor = Cursors.IBeam };
        inner.Dock = DockStyle.Fill;
        card.Controls.Add(inner);
        inner.Enter += (_, _) => { card.BorderColor = Theme.Accent; card.Invalidate(); };
        inner.Leave += (_, _) => { card.BorderColor = Theme.Border; card.Invalidate(); };
        return card;
    }

    private Control BuildLogCard()
    {
        var logHost = new CardPanel { Dock = DockStyle.Fill, Radius = 12f, Fill = Theme.LogBg, BorderWidth = 0, Padding = new Padding(10, 8, 6, 8), Margin = new Padding(0) };
        logHost.Controls.Add(_log);

        var grid = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent, Margin = new Padding(0) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.Controls.Add(new Label { Text = "Журнал", AutoSize = true, Font = Theme.Display(9.5f, FontStyle.Bold), ForeColor = Theme.TextSecondary, BackColor = Color.Transparent, Margin = new Padding(4, 0, 0, 6) }, 0, 0);
        grid.Controls.Add(logHost, 0, 1);

        var card = new CardPanel { Dock = DockStyle.Fill, Radius = 18f, Padding = new Padding(12, 8, 12, 12) };
        card.Controls.Add(grid);
        return card;
    }

    private void PopulateFilters()
    {
        _presetBar.Controls.Add(_tabCatalog);
        _presetBar.Controls.Add(_tabSummary);
        _presetBar.Controls.Add(_presetGroup);
        _presetGroup.Controls.Add(new Label { Text = "Пресеты:", AutoSize = true, ForeColor = Theme.TextSecondary, Font = Theme.Text(9f, FontStyle.Bold), BackColor = Color.Transparent, Margin = new Padding(0, 7, 8, 0) });
        for (int i = 0; i < _catalog.Presets.Count; i++)
        {
            int idx = i;
            var chip = new ChipButton { Text = _catalog.Presets[i].Name, AutoSize = true };
            chip.Click += (_, _) =>
            {
                if (_presetIndex == idx)
                {
                    _presetIndex = -1;
                    UpdateChipSelection();
                    _selected.Clear();
                    RefreshList();
                    AppendLog($"Пресет «{_catalog.Presets[idx].Name}» снят: выбрано 0 программ.");
                }
                else ApplyPreset(idx);
            };
            _presetChips.Add(chip);
            _presetGroup.Controls.Add(chip);
        }

        _categories.AddRange(_catalog.Apps.Select(a => a.Category).Where(c => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c));
        AddCategoryChip("Все", null);
        foreach (var c in _categories) AddCategoryChip(c, c);
        UpdateChipSelection();
        UpdateCatBarHeight();

        _arch.Items.AddRange(new object[] { "По умолчанию", "x64", "x86", "arm64" });
        _arch.SelectedIndex = 0;
    }

    private void AddCategoryChip(string text, string? cat)
    {
        var chip = new ChipButton { Text = text, AutoSize = true };
        chip.Click += (_, _) => SelectCategory(cat);
        _categoryChips.Add(chip);
        _catBar.Controls.Add(chip);
    }

    // Строка категорий растёт по высоте, когда чипы не помещаются в ширину окна
    private void UpdateCatBarHeight()
    {
        if (_root == null) return;
        if (_summaryView || _installView)
        {
            if ((int)_root.RowStyles[2].Height != 0) _root.RowStyles[2].Height = 0;
            return;
        }
        int width = _root.ClientSize.Width - _root.Padding.Horizontal;
        if (width <= 0) return;
        int h = Math.Max(34, _catBar.WrappedHeight(width));
        if ((int)_root.RowStyles[2].Height == h) return;
        _root.RowStyles[2].Height = h;
    }

    private void ShowView(bool summary)
    {
        if (_summaryView == summary && !_installView) return;
        _summaryView = summary;
        _installView = false;
        _installCard.Visible = false;
        _tabCatalog.Selected = !summary;
        _tabSummary.Selected = summary;
        _presetGroup.Visible = !summary;
        _catBar.Visible = !summary;
        _split.Visible = !summary;
        _summaryCard.Visible = summary;
        UpdateCatBarHeight();
        if (summary) BuildSummary();
        else UpdateDetails();
        _root?.PerformLayout();
    }

    private void ShowInstallView()
    {
        _installView = true;
        _tabCatalog.Selected = false;
        _tabSummary.Selected = false;
        _presetGroup.Visible = false;
        _catBar.Visible = false;
        _split.Visible = false;
        _summaryCard.Visible = false;
        _installCard.Visible = true;
        UpdateCatBarHeight();
        _root?.PerformLayout();
    }

    private void UpdateChipSelection()
    {
        for (int i = 0; i < _presetChips.Count; i++) _presetChips[i].Selected = i == _presetIndex;
        for (int i = 0; i < _categoryChips.Count; i++)
        {
            bool sel = i == 0 ? _categoryFilter == null : string.Equals(_categories[i - 1], _categoryFilter, StringComparison.OrdinalIgnoreCase);
            _categoryChips[i].Selected = sel;
        }
    }

    private void LoadProfileIntoUi()
    {
        var p = Catalog.LoadProfile();
        _loading = true;
        try
        {
            if (p != null)
            {
                var pending = new Dictionary<string, AppItem>(_byId, StringComparer.OrdinalIgnoreCase);
                _order.Clear();
                foreach (var id in p.Order)
                    if (pending.Remove(id, out var a)) _order.Add(a);
                foreach (var a in _catalog.Apps)
                    if (pending.Remove(a.Id)) _order.Add(a);

                foreach (var id in p.Selected)
                    if (_byId.ContainsKey(id)) _selected.Add(id);
                foreach (var kv in p.Locations)
                    if (_byId.ContainsKey(kv.Key)) _locations[kv.Key] = kv.Value;
                foreach (var kv in p.Overrides)
                    if (_byId.ContainsKey(kv.Key)) _overrides[kv.Key] = kv.Value;
                foreach (var id in p.Autostart)
                    if (_byId.ContainsKey(id)) _autostart.Add(id);
                // Ярлыки, снятые в профиле, удаляем из shell:startup
                foreach (var a in _catalog.Apps)
                    if (!_autostart.Contains(a.Id) && Autostart.Delete(a.Id))
                        AppendLog($"Автозагрузка: ярлык «{a.Name}» удалён (снят в профиле).");

                _forceCheck.Checked = p.ForceReinstall;
                int ai = _arch.Items.IndexOf(p.Architecture ?? "");
                _arch.SelectedIndex = ai >= 0 ? ai : 0;
                _wingetVersion = p.Version ?? "";
                _version.Text = _wingetVersion;
                _categoryFilter = _categories.FirstOrDefault(c => c.Equals(p.Category ?? "", StringComparison.OrdinalIgnoreCase));
                _presetIndex = string.IsNullOrEmpty(p.Preset) ? -1 : _catalog.Presets.FindIndex(x => x.Id.Equals(p.Preset, StringComparison.OrdinalIgnoreCase));
                UpdateChipSelection();
            }
        }
        finally { _loading = false; }
        RefreshList();
    }

    // ---------- Список и фильтры ----------

    private AppItem? CurrentApp => _cards.SelectedItem as AppItem;

    private static bool Matches(AppItem app, string q) =>
        app.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
        app.Id.Contains(q, StringComparison.OrdinalIgnoreCase) ||
        app.Category.Contains(q, StringComparison.OrdinalIgnoreCase) ||
        app.Description.Contains(q, StringComparison.OrdinalIgnoreCase);

    private string StatusText(AppItem app) =>
        _installing.Contains(app.Id) ? "Установка…" : _installed.Contains(app.Id) ? "Установлено" : "";

    private void RefreshList()
    {
        var current = CurrentApp;
        _cards.BeginUpdate();
        try
        {
            _cards.Items.Clear();
            string q = _search.Text.Trim();
            // Установленные — в начале списка (в т.ч. внутри выбранной категории), остальные — в порядке очереди
            foreach (var app in _order.OrderByDescending(a => _installed.Contains(a.Id)))
            {
                if (_categoryFilter != null && !app.Category.Equals(_categoryFilter, StringComparison.OrdinalIgnoreCase)) continue;
                if (q.Length > 0 && !Matches(app, q)) continue;
                _cards.Items.Add(app);
            }
        }
        finally { _cards.EndUpdate(); }

        if (current != null)
        {
            int idx = _cards.Items.IndexOf(current);
            if (idx >= 0)
            {
                _cards.SelectedIndex = idx;
                int top = _cards.TopIndex;
                int visible = Math.Max(1, _cards.ClientSize.Height / Math.Max(1, _cards.ItemHeight));
                if (idx < top) _cards.TopIndex = idx;
                else if (idx >= top + visible) _cards.TopIndex = Math.Max(0, idx - visible + 1);
            }
        }
        _cards.Invalidate();
        UpdateDetails();
        UpdateCounters();
    }

    private void OnCardToggled(AppItem app)
    {
        if (!_selected.Remove(app.Id)) _selected.Add(app.Id);
        _cards.Invalidate();
        UpdateCounters();
    }

    private void SetVisibleChecked(bool on)
    {
        foreach (var a in _cards.Items.Cast<AppItem>())
        {
            if (on) _selected.Add(a.Id); else _selected.Remove(a.Id);
        }
        _cards.Invalidate();
        UpdateCounters();
    }

    private void ApplyPreset(int idx)
    {
        if (idx < 0 || idx >= _catalog.Presets.Count) return;
        var p = _catalog.Presets[idx];
        _presetIndex = idx;
        _categoryFilter = null;
        UpdateChipSelection();
        _loading = true;
        try { _search.Text = ""; }
        finally { _loading = false; }

        _selected.Clear();
        foreach (var id in p.Apps)
            if (_byId.ContainsKey(id)) _selected.Add(id);
        RefreshList();
        AppendLog($"Применён пресет «{p.Name}»: выбрано {_selected.Count} программ.");
    }

    private void SelectCategory(string? cat)
    {
        _categoryFilter = cat;
        UpdateChipSelection();
        RefreshList();
    }

    private void MoveSelected(int dir)
    {
        if (CurrentApp is not { } app) return;
        var visible = _cards.Items.Cast<AppItem>().ToList();
        int i = visible.IndexOf(app), j = i + dir;
        if (i < 0 || j < 0 || j >= visible.Count) return;
        int a = _order.IndexOf(app), b = _order.IndexOf(visible[j]);
        (_order[a], _order[b]) = (_order[b], _order[a]);
        RefreshList();
    }

    private void UpdateCounters()
    {
        _btnInstall.Text = $"Установить выбранные ({_selected.Count})";
        _btnInstallSummary.Text = $"Установить выбранные ({_selected.Count})";
        _tabSummary.Text = $"Итог ({_selected.Count})";
        _countLabel.Text = $"{_cards.Items.Count} из {_byId.Count}";
        if (!_busy) _status.Text = $"Выбрано: {_selected.Count} из {_byId.Count}";
    }

    private void UpdateDetails()
    {
        var app = CurrentApp;
        _loadingDetails = true;
        try
        {
            _appName.Text = app?.Name ?? "Программа не выбрана";
            _appDesc.Text = app?.Description ?? "";
            _appMeta.Text = app == null ? "" : BuildMeta(app);
            bool has = app != null;
            _location.Enabled = has && app!.SupportsLocation;
            _browseBtn.Enabled = _location.Enabled;
            _location.Text = has && _locations.TryGetValue(app!.Id, out var loc) ? loc
                : has && app!.IsGitHub ? Environment.ExpandEnvironmentVariables(app.ExtractTo ?? "")
                : "";
            _override.Enabled = has;
            _override.Text = has ? (_overrides.TryGetValue(app!.Id, out var ovr) ? ovr : app.Override ?? "") : "";
            _autostartCheck.Enabled = has;
            _autostartCheck.Checked = has && _autostart.Contains(app!.Id);
            _tip.SetToolTip(_location, !has ? "" : app!.SupportsLocation
                ? (app.IsGitHub ? "Папка распаковки архива" : "Папка установки (--location)")
                : "Эта программа не поддерживает выбор папки установки");
            _tip.SetToolTip(_autostartCheck, "Создать ярлык в автозагрузке Windows (после установки или сразу, если программа уже установлена)");
            UpdateVersionField(app);
            int idx = _cards.SelectedIndex;
            _btnUp.Enabled = idx > 0;
            _btnDown.Enabled = idx >= 0 && idx < _cards.Items.Count - 1;
        }
        finally { _loadingDetails = false; }
        _iconBox.Invalidate();
    }

    // Для GitHub-программ «Версия» — выпадающий список тегов релизов; для остальных — свободный ввод для winget
    private void UpdateVersionField(AppItem? app)
    {
        bool gh = app?.IsGitHub == true;
        string id = app?.Id ?? "";
        if (id == _versionAppId && gh == _versionIsGitHub) return;
        _versionAppId = id;
        _versionIsGitHub = gh;
        _version.Items.Clear();
        if (gh)
        {
            _version.DropDownStyle = ComboBoxStyle.DropDownList;
            _version.Items.Add("Загрузка версий…");
            _version.SelectedIndex = 0;
            _version.Enabled = false;
            _ = LoadVersionsAsync(app!, ++_versionRequest);
        }
        else
        {
            _version.DropDownStyle = ComboBoxStyle.DropDown;
            _version.Text = app == null ? "" : _wingetVersion;
            _version.Enabled = app != null;
        }
    }

    private async Task LoadVersionsAsync(AppItem app, int request)
    {
        try
        {
            var releases = await Winget.GetReleasesAsync(app.GithubRepo!, _listCts.Token);
            if (IsDisposed || request != _versionRequest || !ReferenceEquals(CurrentApp, app)) return;
            _loadingDetails = true;
            try
            {
                _version.Items.Clear();
                _version.Items.Add("Latest (актуальная)");
                foreach (var r in releases)
                    if (!string.IsNullOrWhiteSpace(r.TagName)) _version.Items.Add(r.TagName);
                _version.SelectedIndex = 0;
                _version.Enabled = true;
            }
            finally { _loadingDetails = false; }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            AppendLog($"GitHub: не удалось получить релизы {app.GithubRepo}: {ex.Message}");
            if (request != _versionRequest || !ReferenceEquals(CurrentApp, app)) return;
            _loadingDetails = true;
            try
            {
                _version.Items.Clear();
                _version.Items.Add("Latest (актуальная)");
                _version.SelectedIndex = 0;
                _version.Enabled = true;
            }
            finally { _loadingDetails = false; }
        }
    }

    private string BuildMeta(AppItem app)
    {
        var parts = new List<string> { app.Category };
        if (app.IsDirect) parts.Add("прямая загрузка");
        if (app.IsGitHub) parts.Add("GitHub Releases");
        if (app.IsDriver)
        {
            parts.Add("Windows Update");
            string devices = Winget.DescribeDevices(app.DriverClasses!);
            if (devices.Length > 0) parts.Add(devices);
        }
        if (_installed.Contains(app.Id)) parts.Add("установлено");
        if (_autostart.Contains(app.Id)) parts.Add("автозагрузка");
        return string.Join("  ·  ", parts.Where(x => x.Length > 0));
    }

    private void BrowseLocation()
    {
        if (CurrentApp is not { SupportsLocation: true } app) return;
        using var dlg = new FolderBrowserDialog { Description = "Куда установить: " + app.Name, UseDescriptionForTitle = true, ShowNewFolderButton = true };
        if (_locations.TryGetValue(app.Id, out var cur) && Directory.Exists(cur)) dlg.SelectedPath = cur;
        if (dlg.ShowDialog(this) == DialogResult.OK) _location.Text = dlg.SelectedPath;
    }

    // ---------- Итоговый раздел ----------

    private static string Plural(int n, string one, string few, string many)
    {
        int m = n % 100;
        if (m is >= 11 and <= 14) return many;
        return (n % 10) switch { 1 => one, 2 or 3 or 4 => few, _ => many };
    }

    private static string DefaultLocation(AppItem app) =>
        app.IsGitHub && !string.IsNullOrWhiteSpace(app.ExtractTo)
            ? Environment.ExpandEnvironmentVariables(app.ExtractTo.Trim())
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinSetup", app.Id);

    private string DefaultLocationHint(AppItem app)
    {
        if (!app.SupportsLocation) return "По умолчанию (недоступно)";
        return app.IsGitHub ? "По умолчанию: " + DefaultLocation(app) : "По умолчанию";
    }

    private void BuildSummary()
    {
        _summaryList.SuspendLayout();
        try
        {
            while (_summaryList.Controls.Count > 0)
            {
                var old = _summaryList.Controls[0];
                _summaryList.Controls.RemoveAt(0);
                old.Dispose();
            }
            var apps = _order.Where(a => _selected.Contains(a.Id)).ToList();
            _summaryTitle.Text = $"Итоговый список: {apps.Count} {Plural(apps.Count, "программа", "программы", "программ")}";
            if (apps.Count == 0)
            {
                _summaryList.Controls.Add(new Label
                {
                    Text = "Пока ничего не выбрано.\r\nВернитесь в каталог и отметьте программы — здесь для каждой появятся путь установки и автозагрузка.",
                    AutoSize = false, Height = 110, TextAlign = ContentAlignment.MiddleCenter,
                    Font = Theme.Text(10f), ForeColor = Theme.TextSecondary, BackColor = Color.Transparent, Margin = new Padding(0),
                });
            }
            else
            {
                foreach (var app in apps) _summaryList.Controls.Add(BuildSummaryRow(app));
            }
        }
        finally { _summaryList.ResumeLayout(); }
        ResizeSummaryRows();
        UpdateCounters();
    }

    private Control BuildSummaryRow(AppItem app)
    {
        var row = new CardPanel
        {
            Radius = 12f, BorderWidth = 1f, BorderColor = Theme.Border, Padding = new Padding(10, 7, 10, 7),
            Height = 60, Margin = new Padding(0, 0, 0, 8), BackColor = Color.White,
        };
        var grid = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, BackColor = Color.Transparent, Margin = new Padding(0) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var icon = new PictureBox { Size = new Size(34, 34), Margin = new Padding(0, 5, 10, 0), BackColor = Color.White };
        icon.Paint += (_, e) =>
        {
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Theme.DrawAppIcon(e.Graphics, new RectangleF(0, 0, 33, 33), IconLoader.Get(app.IconKey), app);
        };

        var info = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent, Margin = new Padding(0, 2, 8, 2) };
        info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        info.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        info.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        info.Controls.Add(new Label
        {
            Text = app.Name, AutoEllipsis = true, Dock = DockStyle.Fill, Font = Theme.Text(9.5f, FontStyle.Bold),
            ForeColor = Theme.TextPrimary, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0),
        }, 0, 0);
        info.Controls.Add(new Label
        {
            Text = string.Join("  ·  ", new[] { app.Category, _installed.Contains(app.Id) ? "установлено" : "" }.Where(x => x.Length > 0)),
            AutoEllipsis = true, Dock = DockStyle.Fill, Font = Theme.Text(8f), ForeColor = Theme.TextSecondary,
            BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0),
        }, 0, 1);

        bool canLoc = app.SupportsLocation;
        var pathWrap = new CardPanel
        {
            Dock = DockStyle.Fill, Radius = 10f, BorderWidth = 1f, Padding = new Padding(8, 2, 3, 2),
            Height = 30, Margin = new Padding(4, 8, 10, 8), BackColor = Color.White,
        };
        var pathGrid = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent, Margin = new Padding(0) };
        pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var pathBox = new TextBox
        {
            BorderStyle = BorderStyle.None, BackColor = Color.White, ForeColor = Theme.TextPrimary, Font = Theme.Text(9f),
            PlaceholderText = DefaultLocationHint(app), Dock = DockStyle.Fill, Margin = new Padding(0), Enabled = canLoc,
            Text = _locations.TryGetValue(app.Id, out var cur) ? cur : "",
        };
        var browse = new SoftButton { Text = "…", Size = new Size(28, 24), Font = Theme.Text(9.5f, FontStyle.Bold), Margin = new Padding(4, 0, 0, 0), Padding = new Padding(0), Enabled = canLoc };
        pathGrid.Controls.Add(pathBox, 0, 0);
        pathGrid.Controls.Add(browse, 1, 0);
        pathWrap.Controls.Add(pathGrid);
        pathBox.Enter += (_, _) => { pathWrap.BorderColor = Theme.Accent; pathWrap.Invalidate(); };
        pathBox.Leave += (_, _) => { pathWrap.BorderColor = Theme.Border; pathWrap.Invalidate(); };
        pathBox.TextChanged += (_, _) =>
        {
            var value = pathBox.Text.Trim();
            if (value.Length == 0) _locations.Remove(app.Id); else _locations[app.Id] = value;
            if (ReferenceEquals(CurrentApp, app))
            {
                _loadingDetails = true;
                try { _location.Text = pathBox.Text; }
                finally { _loadingDetails = false; }
            }
        };
        browse.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog
            {
                Description = (app.IsGitHub ? "Куда распаковать: " : "Куда установить: ") + app.Name,
                UseDescriptionForTitle = true, ShowNewFolderButton = true,
            };
            string start = _locations.TryGetValue(app.Id, out var loc) ? loc : app.IsGitHub ? DefaultLocation(app) : "";
            if (start.Length > 0 && Directory.Exists(start)) dlg.SelectedPath = start;
            if (dlg.ShowDialog(FindForm()) == DialogResult.OK) pathBox.Text = dlg.SelectedPath;
        };
        string pathTip = canLoc
            ? (app.IsGitHub ? "Своя папка распаковки; пусто — по умолчанию (" + DefaultLocation(app) + ")" : "Своя папка установки; пусто — по умолчанию")
            : "Эта программа не поддерживает выбор папки установки — используется путь по умолчанию";
        _tip.SetToolTip(pathBox, pathTip);
        _tip.SetToolTip(pathWrap, pathTip);
        _tip.SetToolTip(browse, pathTip);

        var auto = new CheckBox
        {
            Text = "Автозагрузка", AutoSize = true, Font = Theme.Text(9f), ForeColor = Theme.TextPrimary, BackColor = Color.Transparent,
            Checked = _autostart.Contains(app.Id), Anchor = AnchorStyles.Left, Margin = new Padding(4, 0, 0, 0), Cursor = Cursors.Hand,
        };
        auto.CheckedChanged += (_, _) => SetAutostart(app, auto.Checked);
        _tip.SetToolTip(auto, "Создать ярлык в автозагрузке Windows (после установки или сразу, если программа уже установлена)");

        var remove = new SoftButton
        {
            Text = "✕", Size = new Size(30, 28), Font = Theme.Text(9f, FontStyle.Bold),
            Margin = new Padding(8, 7, 0, 0), Padding = new Padding(0),
        };
        remove.Click += (_, _) =>
        {
            _selected.Remove(app.Id);
            _cards.Invalidate();
            UpdateDetails();
            AppendLog($"Убрано из итогового списка: {app.Name}.");
            // Перестраиваем после выхода из обработчика клика, чтобы не удалять кнопку, по которой кликнули
            BeginInvoke((Action)BuildSummary);
        };
        _tip.SetToolTip(remove, "Убрать программу из итогового списка (снять галочку в каталоге)");

        grid.Controls.Add(icon, 0, 0);
        grid.Controls.Add(info, 1, 0);
        grid.Controls.Add(pathWrap, 2, 0);
        grid.Controls.Add(auto, 3, 0);
        grid.Controls.Add(remove, 4, 0);
        row.Controls.Add(grid);
        return row;
    }

    private void ResizeSummaryRows() => ResizeFlowRows(_summaryList);

    private void SetAutostart(AppItem app, bool on)
    {
        if (on)
        {
            _autostart.Add(app.Id);
            // Для уже установленной программы ярлык создаём сразу, не дожидаясь кнопки «Установить»
            if (_installed.Contains(app.Id)) TryAutostart(app);
        }
        else
        {
            _autostart.Remove(app.Id);
            if (Autostart.Delete(app.Id)) AppendLog($"Автозагрузка: ярлык «{app.Name}» удалён.");
        }
        SetRowInfo(app);
    }

    // ---------- Профиль ----------

    private void SaveProfile()
    {
        try
        {
            var p = new Profile
            {
                Order = _order.Select(a => a.Id).ToList(),
                Selected = _order.Where(a => _selected.Contains(a.Id)).Select(a => a.Id).ToList(),
                Locations = new Dictionary<string, string>(_locations),
                Overrides = new Dictionary<string, string>(_overrides),
                Autostart = _order.Where(a => _autostart.Contains(a.Id)).Select(a => a.Id).ToList(),
                Architecture = _arch.SelectedIndex > 0 ? _arch.SelectedItem as string ?? "" : "",
                Version = _versionIsGitHub ? "" : _wingetVersion.Trim(),
                Category = _categoryFilter ?? "",
                Preset = _presetIndex >= 0 && _presetIndex < _catalog.Presets.Count ? _catalog.Presets[_presetIndex].Id : "",
                ForceReinstall = _forceCheck.Checked,
            };
            Catalog.SaveProfile(p);
            AppendLog($"Профиль сохранён: выбрано {p.Selected.Count} программ.");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось сохранить профиль:\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // ---------- Установка ----------

    private async Task CheckInstalledAsync()
    {
        var ct = _listCts.Token;
        try
        {
            if (!await Winget.IsAvailableAsync(ct))
            {
                _wingetMissing = true;
                AppendLog("winget не найден — программы из winget установить не получится (прямые ссылки работают). Установите «App Installer» из Microsoft Store.");
                return;
            }
            AppendLog("Проверка установленных программ (winget list)…");
            var ids = await Winget.GetInstalledAsync(ct);
            if (ct.IsCancellationRequested) return;
            _installed.Clear();
            var names = Winget.GetInstalledNames();
            foreach (var a in _catalog.Apps)
            {
                if (a.IsDriver) continue; // драйверы каждый раз проверяются через Windows Update при установке
                if ((a.EffectiveWingetId.Length > 0 && ids.Contains(a.EffectiveWingetId))
                    || (a.Name.Trim().Length > 0 && names.Contains(a.Name.Trim())))
                    _installed.Add(a.Id);
            }
            AppendLog($"Из каталога уже установлено: {_installed.Count}.");
            RefreshList();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { AppendLog("Проверка установленных: " + ex.Message); }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        _btnInstall.Enabled = !busy;
        _btnInstallSummary.Enabled = !busy;
        _btnStop.Enabled = busy;
        _btnStopSummary.Enabled = busy;
        _btnStopInstall.Enabled = busy;
        _tabCatalog.Enabled = !busy;
        _tabSummary.Enabled = !busy;
    }

    private void SetRowInfo(AppItem app)
    {
        _cards.Invalidate();
        if (ReferenceEquals(CurrentApp, app)) UpdateDetails();
    }

    // 3010/1641 — установка прошла, но требуется перезагрузка
    private static bool IsSuccess(int code) => code is 0 or 3010 or 1641;

    private void TryAutostart(AppItem app)
    {
        if (!_autostart.Contains(app.Id))
        {
            // Галочка снята — убираем ярлык, если он остался от прошлой установки
            if (Autostart.Delete(app.Id)) AppendLog($"Автозагрузка: ярлык «{app.Name}» удалён.");
            return;
        }
        string? location = app.SupportsLocation && _locations.TryGetValue(app.Id, out var loc) ? loc : null;
        var target = Autostart.ResolveTarget(app, location);
        if (target is null)
        {
            string hint = app.SupportsLocation ? " Укажите папку установки в итоговом списке и повторите." : " Запустите программу один раз и повторите попытку.";
            AppendLog($"Автозагрузка: {app.Name} — не удалось найти исполняемый файл, ярлык не создан.{hint}");
            return;
        }
        AppendLog(Autostart.Create(app.Id, app.Name, target)
            ? $"Автозагрузка: ярлык для {app.Name} создан."
            : $"Автозагрузка: не удалось создать ярлык для {app.Name}.");
    }

    private void BeginInstallView(IReadOnlyList<AppItem> queue)
    {
        _installStatusLabels.Clear();
        _installList.SuspendLayout();
        try
        {
            while (_installList.Controls.Count > 0)
            {
                var old = _installList.Controls[0];
                _installList.Controls.RemoveAt(0);
                old.Dispose();
            }
            foreach (var app in queue) _installList.Controls.Add(BuildInstallRow(app));
        }
        finally { _installList.ResumeLayout(); }
        ResizeFlowRows(_installList);

        _installTitle.Text = $"Установка программ: {queue.Count} {Plural(queue.Count, "программа", "программы", "программ")}";
        _installCurrent.Text = "Подготовка…";
        _installDetail.Text = "";
        _installProgress.Value = 0;
        _btnStopInstall.Text = "Прервать установку";
        _btnStopInstall.Enabled = true;
        _installCurrentIndex = -1;
        _installTotalCount = queue.Count;
        ShowInstallView();
    }

    private Control BuildInstallRow(AppItem app)
    {
        var row = new CardPanel
        {
            Radius = 10f, BorderWidth = 1f, BorderColor = Theme.Border, Padding = new Padding(10, 6, 10, 6),
            Height = 40, Margin = new Padding(0, 0, 0, 6), BackColor = Color.White,
        };
        var grid = new BufferedTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.Transparent, Margin = new Padding(0) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.Controls.Add(new Label
        {
            Text = app.Name, AutoEllipsis = true, Dock = DockStyle.Fill, Font = Theme.Text(9.5f, FontStyle.Bold),
            ForeColor = Theme.TextPrimary, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0),
        }, 0, 0);
        var status = new Label
        {
            Text = "Ожидает", AutoEllipsis = true, Dock = DockStyle.Fill, Font = Theme.Text(8.5f, FontStyle.Bold),
            ForeColor = Theme.TextMuted, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleRight, Margin = new Padding(8, 0, 0, 0),
        };
        grid.Controls.Add(status, 1, 0);
        row.Controls.Add(grid);
        _installStatusLabels[app.Id] = status;
        return row;
    }

    private void SetInstallStatus(AppItem app, string text, Color color)
    {
        if (!_installStatusLabels.TryGetValue(app.Id, out var lbl)) return;
        lbl.Text = text;
        lbl.ForeColor = color;
        _tip.SetToolTip(lbl, text);
    }

    private void UpdateInstallProgress(int completed, int total, double fraction)
    {
        if (total <= 0) return;
        _installProgress.Value = Math.Clamp((completed + fraction) / total, 0, 1);
    }

    // Строки winget/загрузчика идут в журнал и одновременно обновляют экран установки (из фонового потока)
    private void HandleInstallLine(string line)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try { BeginInvoke((Action)(() => HandleInstallLine(line))); }
            catch (InvalidOperationException) { }
            return;
        }
        AppendLog(line);
        string d = line.Trim();
        if (d.Length == 0) return;
        if (_installCurrentIndex >= 0 && _installTotalCount > 0)
        {
            var m = Regex.Match(d, @"Прогресс:\s*(\d+)\s*%");
            if (m.Success && int.TryParse(m.Groups[1].Value, out int pct))
                UpdateInstallProgress(_installCurrentIndex, _installTotalCount, pct / 100.0);
        }
        _installDetail.Text = d.Length > 130 ? d[..130] + "…" : d;
    }

    // Драйверы под конкретные устройства: ищем в Windows Update обновления нужных классов и ставим по одному
    private async Task<(InstallState State, string Message)> InstallDriverAppAsync(AppItem app, CancellationToken ct)
    {
        SetInstallStatus(app, "Поиск обновлений…", Theme.Accent);
        _installDetail.Text = "Поиск драйверов в Windows Update…";
        AppendLog("Поиск обновлений драйверов в Windows Update…");
        var found = await Task.Run(() => Winget.SearchDriverUpdates(app.DriverClasses!, ct), ct);
        if (ct.IsCancellationRequested) return (InstallState.Cancelled, "установка прервана");
        if (found.Count == 0)
        {
            _installDetail.Text = "Обновлений драйверов нет — уже актуально.";
            return (InstallState.Done, "обновлений нет — драйверы актуальны");
        }
        AppendLog($"Найдено драйверных обновлений: {found.Count}.");
        int ok = 0, fail = 0;
        bool reboot = false;
        for (int j = 0; j < found.Count; j++)
        {
            if (ct.IsCancellationRequested) return (InstallState.Cancelled, "установка прервана");
            string title = Winget.UpdateTitle(found[j]);
            _installDetail.Text = $"[{j + 1}/{found.Count}] {title}";
            SetInstallStatus(app, $"Драйвер {j + 1}/{found.Count}…", Theme.Accent);
            AppendLog($">>> [{j + 1}/{found.Count}] {title}");
            try
            {
                var r = await Task.Run(() => Winget.DownloadAndInstallDriver(found[j], ct, HandleInstallLine), ct);
                if (r.Success)
                {
                    ok++;
                    reboot |= r.RebootRequired;
                    AppendLog($"<<< {title}: установлено{(r.RebootRequired ? " (нужна перезагрузка)" : "")}.");
                }
                else
                {
                    fail++;
                    AppendLog($"<<< {title}: {r.Message}.");
                }
            }
            catch (OperationCanceledException) { return (InstallState.Cancelled, "установка прервана"); }
            catch (Exception ex) { fail++; AppendLog($"<<< {title}: {ex.Message}"); }
            UpdateInstallProgress(_installCurrentIndex, _installTotalCount, (j + 1) / (double)found.Count);
        }
        string msg = fail == 0
            ? $"обновлено драйверов: {ok}{(reboot ? " (нужна перезагрузка)" : "")}"
            : $"обновлено {ok}, ошибок {fail}";
        return (fail == 0 ? InstallState.Done : InstallState.Failed, msg);
    }

    private async Task InstallSelectedAsync()
    {
        var queue = _order.Where(a => _selected.Contains(a.Id)).ToList();
        if (queue.Count == 0)
        {
            MessageBox.Show(this, "Отметьте хотя бы одну программу.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (_busy) return;

        _installCts?.Dispose();
        _installCts = new CancellationTokenSource();
        var ct = _installCts.Token;
        SetBusy(true);
        BeginInstallView(queue);

        string arch = _arch.SelectedIndex > 0 ? _arch.SelectedItem as string ?? "" : "";
        string wingetVersion = _wingetVersion.Trim();
        string githubVersion = _versionIsGitHub ? _version.Text.Trim() : "";
        bool force = _forceCheck.Checked;
        var results = new List<InstallResult>();
        AppendLog($"=== Установка: {queue.Count} программ{(force ? " (с переустановкой/обновлением установленных)" : "")} ===");
        try
        {
            for (int i = 0; i < queue.Count; i++)
            {
                var app = queue[i];
                if (ct.IsCancellationRequested) break;

                bool installed = !app.IsDirect && !app.IsGitHub && !app.IsDriver && _installed.Contains(app.Id);
                if (installed && !force)
                {
                    results.Add(new(app, InstallState.Skipped, "уже установлено"));
                    SetInstallStatus(app, "Пропущено — уже установлено", Theme.TextSecondary);
                    UpdateInstallProgress(i + 1, queue.Count, 0);
                    AppendLog($"— Пропуск {app.Name}: уже установлено (включите «Переустанавливать/обновлять», чтобы обновить).");
                    TryAutostart(app);
                    continue;
                }
                if (!app.IsDirect && !app.IsGitHub && !app.IsDriver && _wingetMissing)
                {
                    results.Add(new(app, InstallState.Failed, "winget не найден"));
                    SetInstallStatus(app, "Ошибка — winget не найден", ErrColor);
                    UpdateInstallProgress(i + 1, queue.Count, 0);
                    AppendLog($"<<< {app.Name}: winget не найден — пропуск.");
                    continue;
                }

                _installing.Add(app.Id);
                SetRowInfo(app);
                _installCurrentIndex = i;
                _installCurrent.Text = $"Установка {i + 1} из {queue.Count}: {app.Name}";
                _installDetail.Text = "Запуск…";
                UpdateInstallProgress(i, queue.Count, 0);
                SetInstallStatus(app, "Установка…", Theme.Accent);
                _status.Text = $"Установка {i + 1}/{queue.Count}: {app.Name}";
                AppendLog(app.IsDriver
                    ? $">>> [{i + 1}/{queue.Count}] {app.Name} (драйверы, Windows Update)"
                    : app.IsGitHub
                    ? $">>> [{i + 1}/{queue.Count}] {app.Name} (GitHub: {app.GithubRepo})"
                    : app.IsDirect
                    ? $">>> [{i + 1}/{queue.Count}] {app.Name} (прямая ссылка)"
                    : $">>> [{i + 1}/{queue.Count}] {app.Name} ({app.EffectiveWingetId}){(installed ? " [обновление/переустановка]" : "")}");
                var opts = new InstallOptions
                {
                    Location = app.SupportsLocation && _locations.TryGetValue(app.Id, out var loc) ? loc : "",
                    Override = _overrides.TryGetValue(app.Id, out var ovr) && !string.IsNullOrWhiteSpace(ovr) ? ovr : app.Override ?? "",
                    Architecture = arch,
                    Version = app.IsGitHub ? githubVersion : wingetVersion,
                    Force = force && installed,
                };
                try
                {
                    if (app.IsDriver)
                    {
                        var dr = await InstallDriverAppAsync(app, ct);
                        results.Add(new(app, dr.State, dr.Message));
                        SetInstallStatus(app, dr.State switch
                        {
                            InstallState.Done => dr.Message.Contains("актуальны") ? "Уже актуально" : "Готово",
                            InstallState.Cancelled => "Отменено",
                            _ => "Ошибка — " + dr.Message,
                        }, dr.State switch
                        {
                            InstallState.Done => OkColor,
                            InstallState.Cancelled => WarnColor,
                            _ => ErrColor,
                        });
                        AppendLog($"<<< {app.Name}: {dr.Message}.");
                        if (dr.State == InstallState.Cancelled) break;
                        continue;
                    }
                    int code = app.IsGitHub
                        ? await Winget.InstallGitHubAsync(app, opts, HandleInstallLine, ct)
                        : app.IsDirect
                        ? await Winget.InstallDirectAsync(app, HandleInstallLine, ct)
                        : await Winget.InstallAsync(app, opts, HandleInstallLine, ct);
                    if (ct.IsCancellationRequested)
                    {
                        AppendLog("!!! Установка прервана.");
                        results.Add(new(app, InstallState.Cancelled, "установка прервана"));
                        SetInstallStatus(app, "Отменено", WarnColor);
                        break;
                    }
                    if (IsSuccess(code))
                    {
                        _installed.Add(app.Id);
                        string msg = code == 0 ? "готово" : $"готово (код {code} — может потребоваться перезагрузка)";
                        results.Add(new(app, InstallState.Done, msg));
                        SetInstallStatus(app, code == 0 ? "Готово" : "Готово — нужна перезагрузка", OkColor);
                        AppendLog(code == 0 ? $"<<< {app.Name}: готово." : $"<<< {app.Name}: готово (код {code} — может потребоваться перезагрузка).");
                        TryAutostart(app);
                    }
                    else
                    {
                        string err = $"ошибка, код {(code < 0 ? code.ToString() : "0x" + code.ToString("X"))}";
                        results.Add(new(app, InstallState.Failed, err));
                        SetInstallStatus(app, "Ошибка — " + err, ErrColor);
                        AppendLog($"<<< {app.Name}: {err}.");
                    }
                }
                catch (OperationCanceledException)
                {
                    AppendLog("!!! Установка прервана.");
                    results.Add(new(app, InstallState.Cancelled, "установка прервана"));
                    SetInstallStatus(app, "Отменено", WarnColor);
                    break;
                }
                catch (Exception ex)
                {
                    results.Add(new(app, InstallState.Failed, ex.Message));
                    SetInstallStatus(app, "Ошибка — " + ex.Message, ErrColor);
                    AppendLog($"<<< {app.Name}: {ex.Message}");
                }
                finally
                {
                    _installing.Remove(app.Id);
                    SetRowInfo(app);
                    UpdateInstallProgress(i + 1, queue.Count, 0);
                }
            }
        }
        catch (Exception ex)
        {
            AppendLog("Ошибка установки: " + ex.Message);
        }
        finally
        {
            // Всё, до чего очередь не дошла, помечаем отменённым
            foreach (var app in queue)
                if (!results.Any(r => ReferenceEquals(r.App, app)))
                {
                    results.Add(new(app, InstallState.Cancelled, "установка прервана"));
                    SetInstallStatus(app, "Отменено", WarnColor);
                }

            _installCurrentIndex = -1;
            _installCurrent.Text = ct.IsCancellationRequested ? "Установка прервана" : "Установка завершена";
            _installDetail.Text = "";
            if (!ct.IsCancellationRequested) _installProgress.Value = 1;

            SetBusy(false);
            RefreshList(); // только что установленные переезжают в начало
            if (_summaryView) BuildSummary(); // обновляем отметки «установлено» в итоговом списке
            int ok = results.Count(r => r.State == InstallState.Done);
            int fail = results.Count(r => r.State == InstallState.Failed);
            int skipped = results.Count(r => r.State == InstallState.Skipped);
            AppendLog($"=== Итог: установлено {ok}, ошибок {fail}, пропущено {skipped}{(ct.IsCancellationRequested ? ", отменено" : "")} ===");
        }

        ShowInstallResult(results);
        ShowView(_summaryView);
    }

    private void ShowInstallResult(IReadOnlyList<InstallResult> results)
    {
        var done = results.Where(r => r.State == InstallState.Done).ToList();
        var failed = results.Where(r => r.State == InstallState.Failed).ToList();
        var skipped = results.Where(r => r.State == InstallState.Skipped).ToList();
        var cancelled = results.Where(r => r.State == InstallState.Cancelled).ToList();
        bool allGood = failed.Count == 0 && cancelled.Count == 0;

        var sb = new StringBuilder();
        sb.AppendLine(allGood ? "Все программы установлены." : "Установка завершена.");
        sb.AppendLine($"Установлено: {done.Count} из {results.Count}.");
        if (done.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Установлены:");
            foreach (var r in done)
                sb.AppendLine("  + " + r.App.Name + (r.Message == "готово" ? "" : " — " + r.Message));
        }
        if (failed.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Не установлены (проблемы):");
            foreach (var r in failed) sb.AppendLine("  - " + r.App.Name + " — " + r.Message);
        }
        if (skipped.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Пропущены (уже были установлены):");
            foreach (var r in skipped) sb.AppendLine("  - " + r.App.Name);
        }
        if (cancelled.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Отменены (не устанавливались):");
            foreach (var r in cancelled) sb.AppendLine("  - " + r.App.Name);
        }

        using var dlg = new Form
        {
            Text = allGood ? "Готово" : "Установка завершена",
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(580, 400),
            MinimumSize = new Size(420, 280),
            BackColor = Theme.Bg,
            Font = Theme.Text(9.5f),
            ShowInTaskbar = false,
            MinimizeBox = false,
            MaximizeBox = false,
        };
        var card = new CardPanel { Dock = DockStyle.Fill, Radius = 12f, BorderWidth = 1f, Padding = new Padding(12, 10, 12, 10) };
        card.Controls.Add(new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None, BackColor = Color.White, ForeColor = Theme.TextPrimary,
            Font = Theme.Text(10f), Text = sb.ToString(),
        });
        var okBtn = new GradientButton { Text = "Закрыть", Dock = DockStyle.Right, Width = 170, MinimumSize = new Size(0, 40) };
        okBtn.Click += (_, _) => dlg.Close();
        dlg.AcceptButton = okBtn;
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 62, Padding = new Padding(16, 10, 16, 12), BackColor = Theme.Bg };
        bottom.Controls.Add(okBtn);
        var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 14, 16, 6), BackColor = Theme.Bg };
        host.Controls.Add(card);
        dlg.Controls.Add(host);
        dlg.Controls.Add(bottom);
        dlg.ShowDialog(this);
    }

    // ---------- Журнал ----------

    private void AppendLog(string line)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try { BeginInvoke((Action)(() => AppendLog(line))); }
            catch (InvalidOperationException) { } // окно уже закрывается (ObjectDisposedException — его подкласс)
            return;
        }
        if (_log.TextLength > 300_000) _log.Clear(); // не даём журналу расти бесконечно
        Color c = line.StartsWith(">>>") ? Color.FromArgb(0x67, 0xE8, 0xF9)
            : line.StartsWith("<<<") ? (line.Contains("ошибка") ? Color.FromArgb(0xFB, 0x71, 0x85) : Color.FromArgb(0x86, 0xEF, 0xAC))
            : line.StartsWith("===") ? Color.FromArgb(0x93, 0xC5, 0xFD)
            : line.StartsWith("!!!") || line.StartsWith("—") ? Color.FromArgb(0xFD, 0xBA, 0x74)
            : line.StartsWith("Автозагрузка") ? Color.FromArgb(0x67, 0xE8, 0xF9)
            : Theme.LogText;
        _log.SelectionStart = _log.TextLength;
        _log.SelectionLength = 0;
        _log.SelectionColor = c;
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {line}{Environment.NewLine}");
        _log.SelectionStart = _log.TextLength;
        _log.ScrollToCaret();
    }
}

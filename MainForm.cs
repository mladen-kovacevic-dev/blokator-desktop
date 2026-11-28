using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

public sealed class MainForm : Form
{
    private readonly SystemProtection _system = new();
    private readonly List<ThemePalette> _themes;
    private readonly Label _status = new();
    private readonly Label _dnsStats = new();
    private readonly TextBox _log = new();
    private readonly ComboBox _themeSelector = new();
    private readonly CyberButton _protectionButton = new();
    private readonly CyberButton _reelsButton = new();
    private readonly CyberButton _blackFilterButton = new();
    private readonly CyberButton _adBlockButton = new();
    private readonly CyberButton _restoreButton = new();
    private ThemePalette _theme;
    private bool _dnsProtectionOn;

    public MainForm()
    {
        _themes = ThemePalette.CreateDefaults();
        _theme = _themes[0];

        Text = "Blokator Desktop";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1280, 680);
        Size = new Size(1380, 760);
        BackColor = _theme.BackgroundTop;
        ForeColor = Color.White;
        DoubleBuffered = true;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(26),
            RowCount = 4,
            ColumnCount = 1,
            BackColor = _theme.BackgroundTop
        };
        root.Paint += PaintBackdrop;
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 124));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 210));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

        root.Controls.Add(BuildHeader(), 0, 0);
        root.Controls.Add(BuildActions(), 0, 1);
        root.Controls.Add(BuildLog(), 0, 2);
        root.Controls.Add(BuildFooter(), 0, 3);
        Controls.Add(root);

        ApplyTheme();
        _dnsProtectionOn = _system.IsDnsProtectionEnabled();
        RefreshState();
    }

    private Control BuildHeader()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = _theme.BackgroundTop };
        panel.Paint += PaintHeaderFrame;
        var title = new Label
        {
            Text = "BLOKATOR",
            Font = new Font("Segoe UI Semibold", 38, FontStyle.Bold),
            ForeColor = _theme.TextPrimary,
            Dock = DockStyle.Left,
            Width = 380,
            TextAlign = ContentAlignment.MiddleLeft,
            Tag = "Title"
        };
        var subtitle = new Label
        {
            Text = _theme.Subtitle,
            Font = new Font("Segoe UI", 10, FontStyle.Bold),
            ForeColor = _theme.Accent,
            Dock = DockStyle.Bottom,
            Height = 30,
            Tag = "Subtitle"
        };
        var rightPanel = new Panel
        {
            Dock = DockStyle.Right,
            Width = 430,
            BackColor = _theme.BackgroundTop
        };
        var themeRow = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 36,
            BackColor = _theme.BackgroundTop
        };
        var themeLabel = new Label
        {
            Text = "TEMA",
            Dock = DockStyle.Left,
            Width = 74,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI Semibold", 9, FontStyle.Bold),
            ForeColor = _theme.Accent,
            Tag = "Accent"
        };
        _themeSelector.Dock = DockStyle.Right;
        _themeSelector.Width = 260;
        _themeSelector.DropDownStyle = ComboBoxStyle.DropDownList;
        _themeSelector.FlatStyle = FlatStyle.Flat;
        _themeSelector.Font = new Font("Segoe UI", 10, FontStyle.Regular);
        foreach (var theme in _themes)
        {
            _themeSelector.Items.Add(theme.Name);
        }
        _themeSelector.SelectedIndex = 0;
        _themeSelector.SelectedIndexChanged += (_, _) =>
        {
            if (_themeSelector.SelectedIndex < 0 || _themeSelector.SelectedIndex >= _themes.Count)
            {
                return;
            }

            _theme = _themes[_themeSelector.SelectedIndex];
            ApplyTheme();
        };

        _status.Dock = DockStyle.Top;
        _status.Height = 58;
        _status.TextAlign = ContentAlignment.MiddleRight;
        _status.Font = new Font("Segoe UI Semibold", 15, FontStyle.Bold);
        _status.Tag = "Status";

        panel.Controls.Add(subtitle);
        themeRow.Controls.Add(_themeSelector);
        themeRow.Controls.Add(themeLabel);
        rightPanel.Controls.Add(themeRow);
        rightPanel.Controls.Add(_status);
        panel.Controls.Add(rightPanel);
        panel.Controls.Add(title);
        return panel;
    }

    private Control BuildActions()
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            BackColor = _theme.BackgroundTop
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));

        ConfigureButton(_protectionButton, "UKLJUCI ZASTITU", "Family DNS adult + SafeSearch", _theme.ProtectionAccent);
        ConfigureButton(_reelsButton, "SAMO REELS/SHORTS", "Homepage redirect za kratke feedove", _theme.ReelsAccent);
        ConfigureButton(_blackFilterButton, "CRNI FILTER", "Prekriva slike/video", _theme.BlackFilterAccent);
        ConfigureButton(_adBlockButton, "REKLAME", "Block ads + auto skip/reload", _theme.AdAccent);
        ConfigureButton(_restoreButton, "VRATI INTERNET", "Emergency restore DNS + policies", _theme.RestoreAccent);

        _protectionButton.Click += async (_, _) => await ToggleDnsProtectionAsync();
        _reelsButton.Click += (_, _) => ToggleReelsPolicies();
        _blackFilterButton.Click += (_, _) => ToggleBlackFilterPolicies();
        _adBlockButton.Click += (_, _) => ToggleAdBlockPolicies();
        _restoreButton.Click += async (_, _) => await EmergencyRestoreAsync();

        grid.Controls.Add(Wrap(_protectionButton), 0, 0);
        grid.Controls.Add(Wrap(_reelsButton), 1, 0);
        grid.Controls.Add(Wrap(_blackFilterButton), 2, 0);
        grid.Controls.Add(Wrap(_adBlockButton), 3, 0);
        grid.Controls.Add(Wrap(_restoreButton), 4, 0);
        return grid;
    }

    private Control BuildLog()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18, 46, 18, 18),
            BackColor = _theme.BackgroundTop
        };
        panel.Paint += PaintLogFrame;

        var label = new Label
        {
            Text = "SECURITY ACTIVITY",
            Dock = DockStyle.Top,
            Height = 34,
            Padding = new Padding(18, 0, 0, 0),
            Font = new Font("Segoe UI Semibold", 10, FontStyle.Bold),
            ForeColor = _theme.Accent,
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent,
            Tag = "Accent"
        };

        _log.Dock = DockStyle.Fill;
        _log.Multiline = true;
        _log.ReadOnly = true;
        _log.ScrollBars = ScrollBars.Vertical;
        _log.BackColor = _theme.LogBack;
        _log.ForeColor = _theme.LogText;
        _log.BorderStyle = BorderStyle.None;
        _log.Font = new Font("Cascadia Mono", 10);
        panel.Controls.Add(_log);
        panel.Controls.Add(label);
        return panel;
    }

    private Control BuildFooter()
    {
        _dnsStats.Dock = DockStyle.Fill;
        _dnsStats.ForeColor = _theme.TextSecondary;
        _dnsStats.Font = new Font("Segoe UI", 9);
        _dnsStats.TextAlign = ContentAlignment.MiddleLeft;
        _dnsStats.Tag = "Footer";
        return _dnsStats;
    }

    private Panel Wrap(Control control)
    {
        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8), BackColor = _theme.BackgroundTop };
        panel.Controls.Add(control);
        return panel;
    }

    private void ConfigureButton(CyberButton button, string text, string hint, Color accent)
    {
        button.Dock = DockStyle.Fill;
        button.ApplyTheme(_theme, accent);
        button.SetCopy(text, hint);
    }

    private void PaintBackdrop(object? sender, PaintEventArgs e)
    {
        var rect = e.ClipRectangle;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var background = new LinearGradientBrush(rect, _theme.BackgroundTop, _theme.BackgroundBottom, 32f);
        e.Graphics.FillRectangle(background, rect);

        using var grid = new Pen(_theme.Grid, 1);
        if (_theme.DiagonalGrid)
        {
            for (var x = -rect.Height; x < rect.Width + rect.Height; x += 46)
            {
                e.Graphics.DrawLine(grid, x, rect.Bottom, x + rect.Height, rect.Top);
            }
        }
        else
        {
            for (var x = 0; x < rect.Width; x += 54)
            {
                e.Graphics.DrawLine(grid, x, rect.Top, x, rect.Bottom);
            }
        }

        using var scan = new Pen(_theme.ScanLine, 1);
        for (var y = 42; y < rect.Height; y += 50)
        {
            e.Graphics.DrawLine(scan, 0, y, rect.Width, y);
        }

        using var topLine = new Pen(Color.FromArgb(55, _theme.Accent), 2);
        e.Graphics.DrawLine(topLine, 26, 22, rect.Width - 26, 22);
    }

    private void PaintHeaderFrame(object? sender, PaintEventArgs e)
    {
        if (sender is not Control control)
        {
            return;
        }

        var rect = new Rectangle(0, 8, control.Width - 1, control.Height - 18);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var accent = new Pen(Color.FromArgb(150, _theme.Accent), 2);
        using var faint = new Pen(Color.FromArgb(46, _theme.TextPrimary), 1);
        e.Graphics.DrawLine(accent, rect.Left, rect.Bottom, rect.Width / 2, rect.Bottom);
        e.Graphics.DrawLine(faint, rect.Width / 2 + 24, rect.Bottom, rect.Right, rect.Bottom);
        e.Graphics.DrawLine(accent, rect.Right - 170, rect.Top + 8, rect.Right, rect.Top + 8);
    }

    private void PaintLogFrame(object? sender, PaintEventArgs e)
    {
        if (sender is not Control control)
        {
            return;
        }

        var rect = new Rectangle(8, 18, Math.Max(1, control.Width - 17), Math.Max(1, control.Height - 27));
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RoundedRectangle(rect, 8);
        using var fill = new LinearGradientBrush(rect, _theme.PanelTop, _theme.PanelBottom, 90f);
        using var border = new Pen(Color.FromArgb(120, _theme.Accent), 1.4f);
        using var glow = new Pen(Color.FromArgb(38, _theme.Accent), 6f);
        e.Graphics.FillPath(fill, path);
        e.Graphics.DrawPath(glow, path);
        e.Graphics.DrawPath(border, path);
        using var line = new Pen(Color.FromArgb(135, _theme.Accent), 2);
        e.Graphics.DrawLine(line, rect.Left + 16, rect.Top + 34, rect.Right - 16, rect.Top + 34);
    }

    private static GraphicsPath RoundedRectangle(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        var size = Math.Max(2, radius * 2);
        var arc = new Rectangle(rect.Location, new Size(size, size));
        path.AddArc(arc, 180, 90);
        arc.X = rect.Right - size;
        path.AddArc(arc, 270, 90);
        arc.Y = rect.Bottom - size;
        path.AddArc(arc, 0, 90);
        arc.X = rect.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    private void ApplyTheme()
    {
        BackColor = _theme.BackgroundTop;
        ForeColor = _theme.TextPrimary;
        ApplyThemeToControls(this);
        ApplyButtonThemes();
        RefreshState();
        Invalidate(true);
    }

    private void ApplyThemeToControls(Control control)
    {
        foreach (Control child in control.Controls)
        {
            if (child is CyberButton)
            {
                continue;
            }

            if (child is TextBox textBox)
            {
                textBox.BackColor = _theme.LogBack;
                textBox.ForeColor = _theme.LogText;
            }
            else if (child is ComboBox comboBox)
            {
                comboBox.BackColor = _theme.PanelTop;
                comboBox.ForeColor = _theme.TextPrimary;
            }
            else
            {
                child.BackColor = _theme.BackgroundTop;
            }

            if (child is Label label)
            {
                label.ForeColor = (label.Tag as string) switch
                {
                    "Title" => _theme.TextPrimary,
                    "Subtitle" => _theme.Accent,
                    "Accent" => _theme.Accent,
                    "Footer" => _theme.TextSecondary,
                    "Status" => _dnsProtectionOn ? _theme.Success : _theme.Danger,
                    _ => _theme.TextPrimary
                };
                if ((label.Tag as string) == "Subtitle")
                {
                    label.Text = _theme.Subtitle;
                }
            }

            ApplyThemeToControls(child);
        }
    }

    private void ApplyButtonThemes()
    {
        _protectionButton.ApplyTheme(_theme, _theme.ProtectionAccent);
        _reelsButton.ApplyTheme(_theme, _theme.ReelsAccent);
        _blackFilterButton.ApplyTheme(_theme, _theme.BlackFilterAccent);
        _adBlockButton.ApplyTheme(_theme, _theme.AdAccent);
        _restoreButton.ApplyTheme(_theme, _theme.RestoreAccent);
    }

    private sealed class ThemePalette
    {
        public string Name { get; init; } = "";
        public string Subtitle { get; init; } = "";
        public Color BackgroundTop { get; init; }
        public Color BackgroundBottom { get; init; }
        public Color PanelTop { get; init; }
        public Color PanelBottom { get; init; }
        public Color TextPrimary { get; init; }
        public Color TextSecondary { get; init; }
        public Color Accent { get; init; }
        public Color Success { get; init; }
        public Color Danger { get; init; }
        public Color Grid { get; init; }
        public Color ScanLine { get; init; }
        public Color LogBack { get; init; }
        public Color LogText { get; init; }
        public Color ProtectionAccent { get; init; }
        public Color ReelsAccent { get; init; }
        public Color BlackFilterAccent { get; init; }
        public Color AdAccent { get; init; }
        public Color RestoreAccent { get; init; }
        public bool DiagonalGrid { get; init; }

        public static List<ThemePalette> CreateDefaults()
        {
            return
            [
                new ThemePalette
                {
                    Name = "Cyber Neon",
                    Subtitle = "CONTROL CENTER  //  DNS SHIELD  //  REELS REDIRECT  //  BLACK FILTER  //  AD GUARD",
                    BackgroundTop = Color.FromArgb(4, 7, 13),
                    BackgroundBottom = Color.FromArgb(13, 22, 34),
                    PanelTop = Color.FromArgb(10, 17, 30),
                    PanelBottom = Color.FromArgb(5, 9, 17),
                    TextPrimary = Color.White,
                    TextSecondary = Color.FromArgb(145, 160, 178),
                    Accent = Color.FromArgb(84, 224, 255),
                    Success = Color.FromArgb(80, 240, 160),
                    Danger = Color.FromArgb(255, 100, 100),
                    Grid = Color.FromArgb(28, 80, 220, 255),
                    ScanLine = Color.FromArgb(42, 255, 255, 255),
                    LogBack = Color.FromArgb(6, 12, 22),
                    LogText = Color.FromArgb(206, 243, 255),
                    ProtectionAccent = Color.FromArgb(28, 228, 146),
                    ReelsAccent = Color.FromArgb(255, 190, 74),
                    BlackFilterAccent = Color.FromArgb(145, 126, 255),
                    AdAccent = Color.FromArgb(62, 213, 255),
                    RestoreAccent = Color.FromArgb(255, 78, 92),
                    DiagonalGrid = true
                },
                new ThemePalette
                {
                    Name = "Mint Shield",
                    Subtitle = "CALM SHIELD  //  DNS FILTER  //  REELS GUARD  //  BLACK FILTER  //  AD CLEANUP",
                    BackgroundTop = Color.FromArgb(5, 14, 10),
                    BackgroundBottom = Color.FromArgb(13, 31, 21),
                    PanelTop = Color.FromArgb(10, 28, 19),
                    PanelBottom = Color.FromArgb(5, 15, 10),
                    TextPrimary = Color.FromArgb(240, 255, 246),
                    TextSecondary = Color.FromArgb(143, 173, 154),
                    Accent = Color.FromArgb(144, 246, 184),
                    Success = Color.FromArgb(144, 246, 184),
                    Danger = Color.FromArgb(242, 113, 103),
                    Grid = Color.FromArgb(24, 130, 238, 175),
                    ScanLine = Color.FromArgb(22, 225, 255, 230),
                    LogBack = Color.FromArgb(7, 20, 14),
                    LogText = Color.FromArgb(220, 250, 230),
                    ProtectionAccent = Color.FromArgb(142, 247, 185),
                    ReelsAccent = Color.FromArgb(233, 197, 108),
                    BlackFilterAccent = Color.FromArgb(119, 218, 154),
                    AdAccent = Color.FromArgb(101, 224, 186),
                    RestoreAccent = Color.FromArgb(242, 113, 103)
                },
                new ThemePalette
                {
                    Name = "Graphite Lime",
                    Subtitle = "FOCUS MODE  //  CLEAN DNS  //  SHORT-FEED BLOCK  //  LOW NOISE",
                    BackgroundTop = Color.FromArgb(10, 12, 11),
                    BackgroundBottom = Color.FromArgb(22, 28, 24),
                    PanelTop = Color.FromArgb(20, 25, 22),
                    PanelBottom = Color.FromArgb(9, 12, 10),
                    TextPrimary = Color.FromArgb(244, 248, 242),
                    TextSecondary = Color.FromArgb(160, 174, 164),
                    Accent = Color.FromArgb(181, 255, 102),
                    Success = Color.FromArgb(181, 255, 102),
                    Danger = Color.FromArgb(255, 110, 98),
                    Grid = Color.FromArgb(18, 181, 255, 102),
                    ScanLine = Color.FromArgb(24, 255, 255, 255),
                    LogBack = Color.FromArgb(11, 15, 12),
                    LogText = Color.FromArgb(228, 246, 220),
                    ProtectionAccent = Color.FromArgb(181, 255, 102),
                    ReelsAccent = Color.FromArgb(255, 208, 93),
                    BlackFilterAccent = Color.FromArgb(116, 235, 166),
                    AdAccent = Color.FromArgb(140, 231, 255),
                    RestoreAccent = Color.FromArgb(255, 110, 98)
                },
                new ThemePalette
                {
                    Name = "Night Ops",
                    Subtitle = "NIGHT OPS  //  QUIET PROTECTION  //  CLEAN BROWSING",
                    BackgroundTop = Color.FromArgb(7, 10, 18),
                    BackgroundBottom = Color.FromArgb(18, 24, 38),
                    PanelTop = Color.FromArgb(14, 20, 34),
                    PanelBottom = Color.FromArgb(7, 10, 18),
                    TextPrimary = Color.FromArgb(238, 244, 255),
                    TextSecondary = Color.FromArgb(142, 156, 181),
                    Accent = Color.FromArgb(116, 172, 255),
                    Success = Color.FromArgb(112, 240, 178),
                    Danger = Color.FromArgb(255, 108, 122),
                    Grid = Color.FromArgb(22, 116, 172, 255),
                    ScanLine = Color.FromArgb(30, 255, 255, 255),
                    LogBack = Color.FromArgb(8, 12, 22),
                    LogText = Color.FromArgb(215, 231, 255),
                    ProtectionAccent = Color.FromArgb(112, 240, 178),
                    ReelsAccent = Color.FromArgb(255, 198, 99),
                    BlackFilterAccent = Color.FromArgb(152, 143, 255),
                    AdAccent = Color.FromArgb(116, 172, 255),
                    RestoreAccent = Color.FromArgb(255, 108, 122)
                },
                new ThemePalette
                {
                    Name = "Ember Guard",
                    Subtitle = "EMBER GUARD  //  RESTORE READY  //  BROWSER CONTROL",
                    BackgroundTop = Color.FromArgb(17, 10, 8),
                    BackgroundBottom = Color.FromArgb(35, 22, 14),
                    PanelTop = Color.FromArgb(32, 20, 15),
                    PanelBottom = Color.FromArgb(14, 8, 6),
                    TextPrimary = Color.FromArgb(255, 247, 238),
                    TextSecondary = Color.FromArgb(190, 162, 145),
                    Accent = Color.FromArgb(255, 174, 96),
                    Success = Color.FromArgb(142, 241, 165),
                    Danger = Color.FromArgb(255, 96, 86),
                    Grid = Color.FromArgb(20, 255, 174, 96),
                    ScanLine = Color.FromArgb(24, 255, 238, 220),
                    LogBack = Color.FromArgb(18, 10, 8),
                    LogText = Color.FromArgb(255, 226, 204),
                    ProtectionAccent = Color.FromArgb(142, 241, 165),
                    ReelsAccent = Color.FromArgb(255, 191, 86),
                    BlackFilterAccent = Color.FromArgb(255, 137, 109),
                    AdAccent = Color.FromArgb(255, 174, 96),
                    RestoreAccent = Color.FromArgb(255, 96, 86)
                }
            ];
        }
    }

    private sealed class CyberButton : Button
    {
        private string _title = "";
        private string _hint = "";
        private string _statusText = "OFF";
        private bool _active;
        private bool _hover;
        private bool _pressed;
        private Color _surfaceTop = Color.FromArgb(13, 20, 34);
        private Color _surfaceBottom = Color.FromArgb(6, 11, 20);
        private Color _surfaceHover = Color.FromArgb(24, 36, 55);
        private Color _surfacePressed = Color.FromArgb(7, 12, 20);
        private Color _textPrimary = Color.White;
        private Color _textSecondary = Color.FromArgb(178, 205, 220);
        private Color _textDisabled = Color.FromArgb(130, 140, 150);
        private Color _statusOffFill = Color.FromArgb(36, 125, 138, 150);
        private Color _statusOffBorder = Color.FromArgb(100, 125, 138, 150);

        public CyberButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.FromArgb(4, 7, 13);
            ForeColor = Color.White;
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        public Color Accent { get; set; } = Color.FromArgb(144, 246, 184);

        public void ApplyTheme(ThemePalette theme, Color accent)
        {
            Accent = accent;
            BackColor = theme.BackgroundTop;
            _surfaceTop = theme.PanelTop;
            _surfaceBottom = theme.PanelBottom;
            _surfaceHover = Blend(theme.PanelTop, theme.Accent, 0.13f);
            _surfacePressed = Blend(theme.PanelBottom, Color.Black, 0.25f);
            _textPrimary = theme.TextPrimary;
            _textSecondary = theme.TextSecondary;
            _textDisabled = Blend(theme.TextSecondary, Color.Black, 0.32f);
            _statusOffFill = Blend(theme.PanelTop, theme.TextSecondary, 0.16f);
            _statusOffBorder = Blend(theme.PanelTop, theme.TextSecondary, 0.38f);
            Invalidate();
        }

        public bool Active
        {
            get => _active;
            set
            {
                if (_active == value)
                {
                    return;
                }

                _active = value;
                Invalidate();
            }
        }

        public string StatusText
        {
            get => _statusText;
            set
            {
                _statusText = value;
                Invalidate();
            }
        }

        public void SetCopy(string title, string hint)
        {
            _title = title;
            _hint = hint;
            Text = title + Environment.NewLine + hint;
            AccessibleName = title;
            AccessibleDescription = hint;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            _pressed = true;
            Invalidate();
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var rect = new Rectangle(3, 3, Math.Max(1, Width - 7), Math.Max(1, Height - 7));
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            var topColor = Enabled
                ? (_hover ? _surfaceHover : _surfaceTop)
                : Blend(_surfaceTop, Color.Black, 0.35f);
            var bottomColor = Enabled
                ? (_pressed ? _surfacePressed : _surfaceBottom)
                : Blend(_surfaceBottom, Color.Black, 0.35f);

            using var path = RoundedRectangle(rect, 8);
            using var fill = new LinearGradientBrush(rect, topColor, bottomColor, 90f);
            using var glow = new Pen(Color.FromArgb(_hover ? 90 : 42, Accent), _hover ? 7f : 5f);
            using var border = new Pen(Color.FromArgb(Enabled ? 185 : 70, Accent), 1.4f);
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(glow, path);
            e.Graphics.DrawPath(border, path);

            DrawAccentRails(e.Graphics, rect);
            DrawStatus(e.Graphics, rect);
            DrawCopy(e.Graphics, rect);

            if (Focused)
            {
                using var focus = new Pen(Color.FromArgb(180, Color.White), 1);
                var focusRect = new Rectangle(rect.Left + 5, rect.Top + 5, rect.Width - 10, rect.Height - 10);
                using var focusPath = RoundedRectangle(focusRect, 6);
                e.Graphics.DrawPath(focus, focusPath);
            }
        }

        private void DrawAccentRails(Graphics graphics, Rectangle rect)
        {
            using var line = new Pen(Color.FromArgb(220, Accent), 3f);
            using var faint = new Pen(Color.FromArgb(60, Accent), 1f);
            graphics.DrawLine(line, rect.Left + 14, rect.Bottom - 13, rect.Right - 14, rect.Bottom - 13);
            graphics.DrawLine(faint, rect.Left + 14, rect.Top + 14, rect.Right - 88, rect.Top + 14);
            graphics.DrawLine(faint, rect.Right - 28, rect.Top + 18, rect.Right - 14, rect.Top + 32);
            graphics.DrawLine(faint, rect.Right - 14, rect.Top + 32, rect.Right - 14, rect.Bottom - 24);
        }

        private void DrawStatus(Graphics graphics, Rectangle rect)
        {
            var statusRect = new Rectangle(rect.Right - 80, rect.Top + 17, 62, 24);
            using var pill = RoundedRectangle(statusRect, 8);
            var statusFill = Active
                ? Color.FromArgb(48, Accent)
                : _statusOffFill;
            var statusBorder = Active
                ? Color.FromArgb(190, Accent)
                : _statusOffBorder;
            using var fill = new SolidBrush(statusFill);
            using var border = new Pen(statusBorder, 1f);
            graphics.FillPath(fill, pill);
            graphics.DrawPath(border, pill);

            using var font = new Font("Segoe UI Semibold", 8.5f, FontStyle.Bold);
            TextRenderer.DrawText(
                graphics,
                StatusText,
                font,
                statusRect,
                Active ? _textPrimary : _textSecondary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private void DrawCopy(Graphics graphics, Rectangle rect)
        {
            var titleRect = new Rectangle(rect.Left + 18, rect.Top + 44, rect.Width - 36, 42);
            var hintRect = new Rectangle(rect.Left + 18, rect.Top + 88, rect.Width - 36, 38);
            using var titleFont = new Font("Segoe UI Semibold", 12.4f, FontStyle.Bold);
            using var hintFont = new Font("Segoe UI", 9.2f, FontStyle.Regular);

            TextRenderer.DrawText(
                graphics,
                _title,
                titleFont,
                titleRect,
                Enabled ? _textPrimary : _textDisabled,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(
                graphics,
                _hint,
                hintFont,
                hintRect,
                Enabled ? _textSecondary : _textDisabled,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private static Color Blend(Color baseColor, Color overlay, float amount)
        {
            amount = Math.Clamp(amount, 0f, 1f);
            return Color.FromArgb(
                255,
                (int)(baseColor.R + ((overlay.R - baseColor.R) * amount)),
                (int)(baseColor.G + ((overlay.G - baseColor.G) * amount)),
                (int)(baseColor.B + ((overlay.B - baseColor.B) * amount)));
        }
    }

    private async Task ToggleDnsProtectionAsync()
    {
        SetBusy(true);
        try
        {
            if (_dnsProtectionOn)
            {
                await StopDnsProtectionAsync();
                return;
            }

            Append("Testing and applying family DNS filter...");
            await _system.SetDnsToFamilyFilterAsync();
            _dnsProtectionOn = true;
            Append("Protection enabled. Internet stays usable even if the app is closed.");
        }
        catch (Exception ex)
        {
            Append("ERROR: " + ex.Message);
            try { await _system.RestoreDnsAsync(); } catch { }
            MessageBox.Show(this, ex.Message, "Blokator", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
            RefreshState();
        }
    }

    private async Task StopDnsProtectionAsync()
    {
        Append("Restoring DNS...");
        await _system.RestoreDnsAsync();
        _dnsProtectionOn = false;
        Append("Protection disabled and DNS restored.");
    }

    private void ToggleReelsPolicies()
    {
        try
        {
            if (_system.AreReelsPoliciesEnabled() && _system.IsReelsRedirectEnabled())
            {
                _system.RemoveReelsPolicies();
                Append("Reels/Shorts browser policies removed. Restart browser.");
            }
            else
            {
                _system.InstallReelsPolicies();
                Append("Reels/Shorts redirect policies installed or repaired.");
            }

            PromptBrowserPolicyReload();
        }
        catch (Exception ex)
        {
            Append("ERROR: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Blokator", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            RefreshState();
        }
    }

    private void ToggleBlackFilterPolicies()
    {
        try
        {
            if (_system.IsBlackFilterEnabled())
            {
                _system.RemoveBlackFilterPolicies();
                Append("Black filter removed. Restart browser.");
            }
            else
            {
                _system.InstallBlackFilterPolicies();
                Append("Black filter installed. Suspicious media will be covered in browser.");
            }

            PromptBrowserPolicyReload();
        }
        catch (Exception ex)
        {
            Append("ERROR: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Blokator", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            RefreshState();
        }
    }

    private void ToggleAdBlockPolicies()
    {
        try
        {
            if (_system.IsAdBlockEnabled())
            {
                _system.RemoveAdBlockPolicies();
                Append("Ad blocker removed. Restart browser.");
            }
            else
            {
                _system.InstallAdBlockPolicies();
                Append("Ad blocker installed. Ads and trackers will be blocked in browser.");
            }

            PromptBrowserPolicyReload();
        }
        catch (Exception ex)
        {
            Append("ERROR: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Blokator", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            RefreshState();
        }
    }

    private async Task EmergencyRestoreAsync()
    {
        SetBusy(true);
        try
        {
            Append("Emergency restore started...");
            _dnsProtectionOn = false;
            await _system.EmergencyRestoreAsync();
            Append("Emergency restore complete. Restart browser if needed.");
        }
        catch (Exception ex)
        {
            Append("ERROR: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Blokator", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
            RefreshState();
        }
    }

    private void RefreshState()
    {
        _dnsProtectionOn = _system.IsDnsProtectionEnabled();
        _status.Text = _dnsProtectionOn ? "DNS SHIELD: ON" : "DNS SHIELD: OFF";
        _status.ForeColor = _dnsProtectionOn ? _theme.Success : _theme.Danger;
        _protectionButton.SetCopy(_dnsProtectionOn ? "ISKLJUCI ZASTITU" : "UKLJUCI ZASTITU", "Family DNS adult + SafeSearch");
        _protectionButton.Active = _dnsProtectionOn;
        _protectionButton.StatusText = _dnsProtectionOn ? "ON" : "OFF";

        var reelsActive = _system.AreReelsPoliciesEnabled() && _system.IsReelsRedirectEnabled();
        var reelsText = _system.AreReelsPoliciesEnabled()
            ? (_system.IsReelsRedirectEnabled() ? "ISKLJUCI REELS/SHORTS" : "POPRAVI REELS/SHORTS")
            : "SAMO REELS/SHORTS";
        _reelsButton.SetCopy(reelsText, "Redirect to homepage");
        _reelsButton.Active = reelsActive;
        _reelsButton.StatusText = reelsActive ? "ON" : "OFF";

        var blackFilterActive = _system.IsBlackFilterEnabled();
        _blackFilterButton.SetCopy(blackFilterActive ? "ISKLJUCI CRNI FILTER" : "CRNI FILTER", "Cover risky media");
        _blackFilterButton.Active = blackFilterActive;
        _blackFilterButton.StatusText = blackFilterActive ? "ON" : "OFF";

        var adBlockActive = _system.IsAdBlockEnabled();
        _adBlockButton.SetCopy(adBlockActive ? "ISKLJUCI REKLAME" : "REKLAME", "Block + auto skip/reload");
        _adBlockButton.Active = adBlockActive;
        _adBlockButton.StatusText = adBlockActive ? "ON" : "OFF";

        _restoreButton.Active = false;
        _restoreButton.StatusText = "READY";
        _dnsStats.Text = $"DNS protection: {(_dnsProtectionOn ? "family filter active" : "off")}    |    {_system.GetStatusSummary()}";
    }

    private void SetBusy(bool busy)
    {
        _protectionButton.Enabled = !busy;
        _reelsButton.Enabled = !busy;
        _blackFilterButton.Enabled = !busy;
        _adBlockButton.Enabled = !busy;
        _restoreButton.Enabled = !busy;
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
    }

    private void Append(string message)
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => Append(message)));
            return;
        }

        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
    }

    private void PromptBrowserPolicyReload()
    {
        var result = MessageBox.Show(
            this,
            "Da bi browser zastita proradila odmah, Chrome/Edge/Firefox moraju skroz da se zatvore. Da zatvorim otvorene browser prozore sada?",
            "Blokator",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (result != DialogResult.Yes)
        {
            Append("Restart browser manually to apply policy.");
            return;
        }

        var closed = 0;
        foreach (var processName in new[] { "chrome", "msedge", "firefox" })
        {
            foreach (var process in Process.GetProcessesByName(processName))
            {
                try
                {
                    if (process.MainWindowHandle != IntPtr.Zero && process.CloseMainWindow())
                    {
                        closed++;
                    }
                }
                catch
                {
                }
            }
        }

        Append(closed > 0
            ? $"Asked {closed} browser window(s) to close. Open browser again after they close."
            : "No open browser windows found. Open browser again to load policy.");
    }
}

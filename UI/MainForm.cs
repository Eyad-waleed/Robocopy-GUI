using System.Diagnostics;
using System.Drawing;
using RobocopyGUI.Core;

namespace RobocopyGUI.UI;

public sealed class MainForm : Form
{
    private enum NavPage
    {
        QuickRun,
        CopyOptions,
        Filters,
        PerformanceLogs,
        PresetsMenu
    }

    private RobocopySettings _settings;
    private NavPage _activePage = NavPage.QuickRun;
    private string _sourcePath = string.Empty;
    private string _destPath = string.Empty;
    private bool _showLegacyWarningBanner;
    private bool _suppressUiEvents;

    private readonly ToolTip _toolTip = new() { AutoPopDelay = 12000, InitialDelay = 350, ReshowDelay = 150 };

    // Shared Chrome Controls
    private StatusBadge _headerBadge = null!;
    private ModernButton _btnThemeToggle = null!;
    private Panel _legacyBanner = null!;
    private Panel _contentHost = null!;
    private TextBox _txtCommandPreview = null!;
    private ModernButton _btnCopyCmd = null!;
    private ModernButton _btnPreviewDryRun = null!;
    private ModernButton _btnSaveDefault = null!;
    private ModernButton _btnRunTransfer = null!;
    private readonly Dictionary<NavPage, ModernButton> _navButtons = new();
    private readonly Dictionary<NavPage, Panel> _pages = new();

    // Quick Run Controls
    private TextBox _txtSource = null!;
    private TextBox _txtDest = null!;
    private CheckBox _chkPasteSubfolderQuick = null!;
    private Label _lblResolvedDestQuick = null!;
    private ModeCard _cardSafeCopy = null!;
    private ModeCard _cardSafeSync = null!;
    private ModeCard _cardMirror = null!;
    private ModeCard _cardMove = null!;
    private CardPanel _quickSafetyCard = null!;
    private RichTextBox _rtbQuickSafety = null!;

    // Copy Options Controls
    private CheckBox _chkSubdirs = null!;
    private CheckBox _chkSubdirsEmpty = null!;
    private CheckBox _chkRestartable = null!;
    private CheckBox _chkBackup = null!;
    private CheckBox _chkRestartableBackup = null!;
    private CheckBox _chkUnbuffered = null!;
    private CheckBox _chkSymLinks = null!;
    private CheckBox _chkPurge = null!;
    private CheckBox _chkMirror = null!;
    private CheckBox _chkMoveFiles = null!;
    private CheckBox _chkMoveFilesAndDirs = null!;
    private CheckBox _chkCopyAll = null!;
    private CheckBox _chkSecFix = null!;
    private CheckBox _chkTimFix = null!;
    private CheckBox _chkUseCustomCopy = null!;
    private TextBox _txtCopyFlags = null!;
    private TextBox _txtDirCopyFlags = null!;
    private Label _lblCopyFlagsErr = null!;

    // Filter Controls
    private CheckBox _chkExcludeChanged = null!;
    private CheckBox _chkExcludeNewer = null!;
    private CheckBox _chkExcludeOlder = null!;
    private CheckBox _chkExcludeExtra = null!;
    private CheckBox _chkExcludeLonely = null!;
    private CheckBox _chkIncludeSame = null!;
    private CheckBox _chkIncludeTweaked = null!;
    private CheckBox _chkExcludeJunctions = null!;
    private TextBox _txtExcludeFiles = null!;
    private TextBox _txtExcludeDirs = null!;

    // Performance & Logs Controls
    private CheckBox _chkMultiThread = null!;
    private NumericUpDown _numThreads = null!;
    private NumericUpDown _numRetries = null!;
    private NumericUpDown _numWait = null!;
    private CheckBox _chkWaitShare = null!;
    private CheckBox _chkListOnly = null!;
    private CheckBox _chkVerbose = null!;
    private CheckBox _chkTimestamps = null!;
    private CheckBox _chkFullPath = null!;
    private CheckBox _chkBytes = null!;
    private CheckBox _chkNoSize = null!;
    private CheckBox _chkNoClass = null!;
    private CheckBox _chkNoFileList = null!;
    private CheckBox _chkNoDirList = null!;
    private CheckBox _chkNoProgress = null!;
    private CheckBox _chkShowEta = null!;
    private CheckBox _chkNoHeader = null!;
    private CheckBox _chkNoSummary = null!;
    private TextBox _txtLogFile = null!;
    private CheckBox _chkLogAppend = null!;
    private CheckBox _chkUnicodeLog = null!;
    private CheckBox _chkTee = null!;

    // Presets & Context Menu Controls
    private ListBox _lstNamedPresets = null!;
    private CheckBox _chkPrefSubfolder = null!;
    private CheckBox _chkPrefAlwaysConfirm = null!;
    private CheckBox _chkPrefConfirmDestructive = null!;
    private Label _lblMenuStatus = null!;

    public MainForm(string? initialSource = null, string? initialDest = null, RobocopySettings? initialSettings = null)
    {
        if (initialSettings != null)
        {
            _settings = initialSettings.Clone();
            _showLegacyWarningBanner = _settings.HasDestructiveFlags;
        }
        else
        {
            var load = PresetStore.LoadDefault();
            _settings = load.Settings;
            _showLegacyWarningBanner = load.WasLegacyDestructive;
            if (!string.IsNullOrEmpty(load.ErrorMessage))
            {
                // Non-blocking note handled after load if needed
            }
        }

        _sourcePath = RobocopyCommandBuilder.NormalizeIncomingPath(initialSource);
        _destPath = RobocopyCommandBuilder.NormalizeIncomingPath(initialDest);

        AppTheme.Current = _settings.DarkMode ? AppTheme.Dark : AppTheme.Light;

        Icon = AppIconProvider.GetAppIcon();
        Text = "Robocopy GUI — Safe File Copy Utility";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(940, 650);
        Size = new Size(1100, 790);
        Font = AppTheme.FontBody;

        BuildUi();
        SyncControlsFromSettings();
        RefreshAllEvaluations();
        Shown += (_, _) =>
        {
            if (_pages[_activePage].Tag is Action layout) layout();
            _txtSource.SelectionStart = 0; _txtSource.SelectionLength = 0;
            _txtDest.SelectionStart = 0; _txtDest.SelectionLength = 0;
            ActiveControl = null;
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        AppTheme.ApplyWindowChrome(this, AppTheme.Current.IsDark);
    }

    private void RebuildTheme()
    {
        AppTheme.Current = _settings.DarkMode ? AppTheme.Dark : AppTheme.Light;
        SuspendLayout();
        Controls.Clear();
        _navButtons.Clear();
        _pages.Clear();
        BuildUi();
        AppTheme.ApplyWindowChrome(this, AppTheme.Current.IsDark);
        SyncControlsFromSettings();
        SwitchPage(_activePage);
        RefreshAllEvaluations();
        ResumeLayout(true);
    }

    private void BuildUi()
    {
        var t = AppTheme.Current;
        BackColor = t.WindowBg;
        ForeColor = t.TextPrimary;

        var topStripe = new GradientBar { Dock = DockStyle.Top };

        // --- Header Bar ---
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 68,
            BackColor = t.HeaderBg,
            Padding = new Padding(18, 0, 18, 0)
        };
        header.Paint += (_, e) =>
        {
            using var pen = new Pen(t.Border, 1f);
            e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };

        var headerLeft = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            WrapContents = false,
            Padding = new Padding(0, 13, 0, 0),
            BackColor = t.HeaderBg
        };
        var logo = new PictureBox
        {
            Image = AppIconProvider.GetLogoImage(),
            SizeMode = PictureBoxSizeMode.Zoom,
            Size = new Size(38, 38),
            Margin = new Padding(0, 0, 12, 0)
        };
        var titleStack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true,
            WrapContents = false,
            Margin = new Padding(0, 0, 0, 0),
            BackColor = t.HeaderBg
        };
        titleStack.Controls.Add(new Label
        {
            Text = "Robocopy GUI",
            Font = AppTheme.FontTitle,
            ForeColor = t.TextPrimary,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0)
        });
        titleStack.Controls.Add(new Label
        {
            Text = "Safe transfers, dry-run previews & Explorer integration",
            Font = AppTheme.FontSmall,
            ForeColor = t.TextMuted,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0)
        });
        headerLeft.Controls.AddRange([logo, titleStack]);

        var headerRight = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 18, 0, 0),
            BackColor = t.HeaderBg
        };

        _btnThemeToggle = new ModernButton
        {
            Text = t.IsDark ? "Light Theme" : "Dark Theme",
            Size = new Size(98, 30),
            CornerRadius = 6,
            Font = AppTheme.FontSmallBold,
            Style = ModernButtonStyle.Secondary,
            Margin = new Padding(8, 1, 0, 0)
        };
        _btnThemeToggle.Click += (_, _) =>
        {
            _settings.DarkMode = !_settings.DarkMode;
            RebuildTheme();
        };

        var btnResetSafe = new ModernButton
        {
            Text = "Reset Safe",
            Size = new Size(88, 30),
            CornerRadius = 6,
            Font = AppTheme.FontSmallBold,
            Style = ModernButtonStyle.Secondary,
            Margin = new Padding(8, 1, 0, 0)
        };
        _toolTip.SetToolTip(btnResetSafe, "Reset all options to safe copy defaults (no deletion, /E /XJ /MT:8 /R:2 /W:3).");
        btnResetSafe.Click += (_, _) => ApplySafeDefaults();

        _headerBadge = new StatusBadge
        {
            Size = new Size(276, 30),
            Margin = new Padding(0, 1, 0, 0)
        };

        headerRight.Controls.AddRange([_btnThemeToggle, btnResetSafe, _headerBadge]);
        header.Controls.Add(headerRight);
        header.Controls.Add(headerLeft);

        // --- Legacy Warning Banner ---
        _legacyBanner = new Panel
        {
            Dock = DockStyle.Top,
            Height = 46,
            Visible = _showLegacyWarningBanner,
            BackColor = t.DangerBg,
            Padding = new Padding(18, 0, 18, 0)
        };
        _legacyBanner.Paint += (_, e) =>
        {
            using var pen = new Pen(t.DangerBorder, 1f);
            e.Graphics.DrawLine(pen, 0, _legacyBanner.Height - 1, _legacyBanner.Width, _legacyBanner.Height - 1);
        };
        var lblLegacy = new Label
        {
            Text = "Heads up: Your saved default preset currently has a destructive flag (/MIR, /PURGE, /MOV, or /MOVE) enabled — this can delete files!",
            Font = AppTheme.FontSmallBold,
            ForeColor = t.DangerFg,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var bannerBtns = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0),
            BackColor = t.DangerBg
        };
        var btnFixDefault = new ModernButton
        {
            Text = "Switch to Safe Copy & Save",
            Size = new Size(184, 28),
            CornerRadius = 6,
            Font = AppTheme.FontSmallBold,
            Style = ModernButtonStyle.Success,
            Margin = new Padding(0, 0, 6, 0)
        };
        btnFixDefault.Click += (_, _) =>
        {
            ApplySafeDefaults();
            PresetStore.SaveDefault(_settings);
            _showLegacyWarningBanner = false;
            _legacyBanner.Visible = false;
            MessageBox.Show(this, "Default preset switched to Safe Copy (/E /XJ) and saved!", "Safe Defaults Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
        };
        var btnDismissBanner = new ModernButton
        {
            Text = "Dismiss",
            Size = new Size(68, 28),
            CornerRadius = 6,
            Font = AppTheme.FontSmallBold,
            Style = ModernButtonStyle.Ghost
        };
        btnDismissBanner.Click += (_, _) =>
        {
            _showLegacyWarningBanner = false;
            _legacyBanner.Visible = false;
        };
        bannerBtns.Controls.AddRange([btnFixDefault, btnDismissBanner]);
        _legacyBanner.Controls.Add(lblLegacy);
        _legacyBanner.Controls.Add(bannerBtns);

        // --- Bottom Sticky Action Bar ---
        var bottomBar = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 96,
            BackColor = t.HeaderBg,
            Padding = new Padding(16, 10, 16, 10)
        };
        bottomBar.Paint += (_, e) =>
        {
            using var pen = new Pen(t.Border, 1f);
            e.Graphics.DrawLine(pen, 0, 0, bottomBar.Width, 0);
        };

        var cmdRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 32,
            ColumnCount = 3,
            BackColor = t.HeaderBg,
            Margin = new Padding(0)
        };
        cmdRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        cmdRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        cmdRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        cmdRow.Controls.Add(new Label
        {
            Text = "COMMAND",
            Font = AppTheme.FontSmallBold,
            ForeColor = t.TextMuted,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, 10, 0)
        }, 0, 0);

        _txtCommandPreview = new TextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            Font = AppTheme.FontMono,
            BackColor = t.CodeBg,
            ForeColor = t.CodeText,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 3, 8, 0)
        };
        cmdRow.Controls.Add(_txtCommandPreview, 1, 0);

        _btnCopyCmd = new ModernButton
        {
            Text = "Copy Cmd",
            Size = new Size(86, 28),
            CornerRadius = 6,
            Font = AppTheme.FontSmallBold,
            Style = ModernButtonStyle.Secondary,
            Margin = new Padding(0, 1, 0, 0)
        };
        _btnCopyCmd.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(_txtCommandPreview.Text))
            {
                Clipboard.SetText(_txtCommandPreview.Text);
                _btnCopyCmd.Text = "Copied!";
                var tm = new System.Windows.Forms.Timer { Interval = 1300 };
                tm.Tick += (_, _) => { _btnCopyCmd.Text = "Copy Cmd"; tm.Stop(); tm.Dispose(); };
                tm.Start();
            }
        };
        cmdRow.Controls.Add(_btnCopyCmd, 2, 0);

        var actionRow = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 40,
            BackColor = t.HeaderBg
        };

        var leftActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            WrapContents = false,
            Padding = new Padding(0, 4, 0, 0),
            BackColor = t.HeaderBg
        };
        _btnSaveDefault = new ModernButton
        {
            Text = "Save As Default Preset",
            Size = new Size(176, 34),
            Style = ModernButtonStyle.Secondary,
            Margin = new Padding(0, 0, 8, 0)
        };
        _btnSaveDefault.Click += (_, _) => SaveDefaultWithConfirmation();
        leftActions.Controls.Add(_btnSaveDefault);

        var rightActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 4, 0, 0),
            BackColor = t.HeaderBg
        };

        _btnRunTransfer = new ModernButton
        {
            Text = "Start Safe Copy",
            Size = new Size(168, 34),
            Style = ModernButtonStyle.Primary,
            Margin = new Padding(8, 0, 0, 0)
        };
        _btnRunTransfer.Click += (_, _) => LaunchTransferFromGui(dryRun: false);

        _btnPreviewDryRun = new ModernButton
        {
            Text = "Dry Run (Preview /L)",
            Size = new Size(162, 34),
            Style = ModernButtonStyle.Secondary,
            Margin = new Padding(0)
        };
        _btnPreviewDryRun.Click += (_, _) => LaunchTransferFromGui(dryRun: true);

        rightActions.Controls.AddRange([_btnRunTransfer, _btnPreviewDryRun]);
        actionRow.Controls.Add(leftActions);
        actionRow.Controls.Add(rightActions);

        bottomBar.Controls.Add(actionRow);
        bottomBar.Controls.Add(cmdRow);

        // --- Sidebar ---
        var sidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 204,
            BackColor = t.SidebarBg,
            Padding = new Padding(10, 14, 10, 14)
        };
        sidebar.Paint += (_, e) =>
        {
            using var pen = new Pen(t.Border, 1f);
            e.Graphics.DrawLine(pen, sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height);
        };

        var navItems = new (NavPage Page, string Label)[]
        {
            (NavPage.QuickRun, "Quick Run"),
            (NavPage.CopyOptions, "Copy Options"),
            (NavPage.Filters, "Filters & Exclusions"),
            (NavPage.PerformanceLogs, "Performance & Logs"),
            (NavPage.PresetsMenu, "Presets & Menu")
        };

        int navY = 14;
        foreach (var (page, label) in navItems)
        {
            var btn = new ModernButton
            {
                Text = label,
                Style = ModernButtonStyle.Nav,
                Location = new Point(10, navY),
                Size = new Size(184, 38),
                CornerRadius = 7
            };
            var captured = page;
            btn.Click += (_, _) => SwitchPage(captured);
            _navButtons[page] = btn;
            sidebar.Controls.Add(btn);
            navY += 44;
        }

        var sideTip = new Label
        {
            Text = "Tip: Drag & drop files or folders onto Source / Destination.\n\nDry Run (/L) previews every change without modifying any files.",
            Font = AppTheme.FontSmall,
            ForeColor = t.TextMuted,
            UseMnemonic = false,
            Dock = DockStyle.Bottom,
            Height = 104,
            Padding = new Padding(6, 0, 6, 6)
        };
        sidebar.Controls.Add(sideTip);

        // --- Content Host ---
        _contentHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = t.WindowBg
        };

        _pages[NavPage.QuickRun] = BuildQuickRunPage();
        _pages[NavPage.CopyOptions] = BuildCopyOptionsPage();
        _pages[NavPage.Filters] = BuildFiltersPage();
        _pages[NavPage.PerformanceLogs] = BuildPerformanceLogsPage();
        _pages[NavPage.PresetsMenu] = BuildPresetsMenuPage();

        foreach (var p in _pages.Values)
        {
            p.Dock = DockStyle.Fill;
            p.Visible = false;
            _contentHost.Controls.Add(p);
        }

        Controls.Add(_contentHost);
        Controls.Add(sidebar);
        Controls.Add(bottomBar);
        Controls.Add(_legacyBanner);
        Controls.Add(header);
        Controls.Add(topStripe);

        SwitchPage(_activePage);
    }

    private Panel CreateScrollPage(string title, string subtitle, out FlowLayoutPanel body)
    {
        var t = AppTheme.Current;
        var page = new Panel
        {
            AutoScroll = true,
            BackColor = t.WindowBg,
            Padding = new Padding(20, 16, 20, 18)
        };

        body = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Location = new Point(20, 16),
            BackColor = t.WindowBg,
            Padding = new Padding(0, 0, 0, 16)
        };

        var capturedBody = body;
        void LayoutCards()
        {
            int scrollReserve = page.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth + 4 : 4;
            int available = page.ClientSize.Width - 40 - scrollReserve;
            if (available < 520) available = Math.Max(520, ClientSize.Width - 260);

            capturedBody.SuspendLayout();
            capturedBody.Width = available;
            foreach (Control c in capturedBody.Controls)
            {
                if (c is CardPanel card && card.Tag as string == "stretch")
                {
                    ResizeCardToWidth(card, available);
                }
            }
            capturedBody.ResumeLayout(true);
        }

        page.Tag = (Action)LayoutCards;
        page.Resize += (_, _) => LayoutCards();
        page.VisibleChanged += (_, _) => { if (page.Visible) LayoutCards(); };

        body.Controls.Add(new Label
        {
            Text = title,
            Font = AppTheme.FontHeading,
            ForeColor = t.TextPrimary,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 2)
        });

        body.Controls.Add(new Label
        {
            Text = subtitle,
            Font = AppTheme.FontSmall,
            ForeColor = t.TextSecondary,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, 14)
        });

        page.Controls.Add(body);
        return page;
    }

    private static void ResizeCardToWidth(CardPanel card, int width)
    {
        card.Width = width;
        if (card.Controls["Inner"] is FlowLayoutPanel inner)
        {
            int innerW = Math.Max(200, width - card.Padding.Left - card.Padding.Right);
            inner.Location = new Point(card.Padding.Left, card.Padding.Top);
            inner.Width = innerW;
            inner.MaximumSize = new Size(innerW, 0);
            inner.MinimumSize = new Size(innerW, 0);

            // Resize any wide child control explicitly inside the card
            foreach (Control child in inner.Controls)
            {
                if (child is TableLayoutPanel tbl)
                {
                    tbl.Width = innerW;
                }
                else if (child is RichTextBox rtb)
                {
                    rtb.Width = innerW;
                }
                else if (child is TextBox tb)
                {
                    tb.Width = innerW;
                }
                else if (child is ListBox lb)
                {
                    lb.Width = innerW;
                }
                else if (child is Label lbl && lbl.MaximumSize.Width > 0)
                {
                    lbl.MaximumSize = new Size(innerW, 0);
                }
            }

            inner.PerformLayout();
            int innerH = inner.GetPreferredSize(new Size(innerW, 0)).Height;
            inner.Height = innerH;
            card.Height = innerH + card.Padding.Top + card.Padding.Bottom;
        }
    }

    private CardPanel CreateCard(string title, string? subtitle = null, Color? accentLeft = null, Color? customFill = null, Color? customBorder = null)
    {
        var t = AppTheme.Current;
        int initialW = 760;
        var card = new CardPanel
        {
            Tag = "stretch",
            Size = new Size(initialW, 120),
            AutoSize = false,
            Padding = new Padding(16, 12, 16, 14),
            Margin = new Padding(0, 0, 0, 12),
            LeftAccentColor = accentLeft,
            CustomFill = customFill,
            CustomBorder = customBorder
        };

        var inner = new FlowLayoutPanel
        {
            Name = "Inner",
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Location = new Point(card.Padding.Left, card.Padding.Top),
            Width = initialW - card.Padding.Horizontal,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Color.Transparent
        };

        inner.Controls.Add(new Label
        {
            Text = title,
            Font = AppTheme.FontCardTitle,
            ForeColor = accentLeft == t.DangerFg ? t.DangerFg : t.TextPrimary,
            AutoSize = true,
            UseMnemonic = false,
            Margin = new Padding(0, 0, 0, subtitle != null ? 2 : 8),
            BackColor = Color.Transparent
        });

        if (!string.IsNullOrEmpty(subtitle))
        {
            inner.Controls.Add(new Label
            {
                Text = subtitle,
                Font = AppTheme.FontSmall,
                ForeColor = accentLeft == t.DangerFg ? t.DangerFg : t.TextMuted,
                AutoSize = true,
                UseMnemonic = false,
                MaximumSize = new Size(720, 0),
                Margin = new Padding(0, 0, 0, 8),
                BackColor = Color.Transparent
            });
        }

        card.Controls.Add(inner);
        return card;
    }

    private static FlowLayoutPanel GetCardInner(CardPanel card)
        => (FlowLayoutPanel)card.Controls["Inner"]!;

    // ==================== PAGE 1: QUICK RUN ====================
    private Panel BuildQuickRunPage()
    {
        var t = AppTheme.Current;
        var page = CreateScrollPage(
            "Quick Run",
            "Pick a source and destination (or right-click in Explorer) to preview or run a safe transfer.",
            out var body);

        // Paths Card
        var pathsCard = CreateCard("1. Source & Destination", "Supports both single files and folders. You can also drag & drop directly onto the boxes.", t.Accent);
        var pathGrid = new TableLayoutPanel
        {
            ColumnCount = 4,
            RowCount = 3,
            Width = 710,
            AutoSize = true,
            BackColor = Color.Transparent,
            Margin = new Padding(0)
        };
        pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88));
        pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));

        pathsCard.Resize += (_, _) => { pathGrid.Width = Math.Max(460, pathsCard.Width - 36); };

        pathGrid.Controls.Add(MakeFieldLabel("Source"), 0, 0);
        _txtSource = MakePathTextBox(_sourcePath, allowDrop: true);
        _txtSource.TextChanged += (_, _) => { if (!_suppressUiEvents) { _sourcePath = _txtSource.Text; RefreshAllEvaluations(); } };
        pathGrid.Controls.Add(_txtSource, 1, 0);

        var btnBrowseSrcFolder = new ModernButton { Text = "Folder...", Size = new Size(80, 29), CornerRadius = 6, Font = AppTheme.FontSmallBold, Style = ModernButtonStyle.Secondary, Margin = new Padding(6, 2, 0, 4) };
        btnBrowseSrcFolder.Click += (_, _) => BrowseFolder(p => { _sourcePath = p; _txtSource.Text = p; });
        var btnBrowseSrcFile = new ModernButton { Text = "File...", Size = new Size(72, 29), CornerRadius = 6, Font = AppTheme.FontSmallBold, Style = ModernButtonStyle.Secondary, Margin = new Padding(6, 2, 0, 4) };
        btnBrowseSrcFile.Click += (_, _) => BrowseFile(p => { _sourcePath = p; _txtSource.Text = p; });
        pathGrid.Controls.Add(btnBrowseSrcFolder, 2, 0);
        pathGrid.Controls.Add(btnBrowseSrcFile, 3, 0);

        pathGrid.Controls.Add(MakeFieldLabel("Destination"), 0, 1);
        _txtDest = MakePathTextBox(_destPath, allowDrop: true);
        _txtDest.TextChanged += (_, _) => { if (!_suppressUiEvents) { _destPath = _txtDest.Text; RefreshAllEvaluations(); } };
        pathGrid.Controls.Add(_txtDest, 1, 1);

        var btnBrowseDest = new ModernButton { Text = "Folder...", Size = new Size(80, 29), CornerRadius = 6, Font = AppTheme.FontSmallBold, Style = ModernButtonStyle.Secondary, Margin = new Padding(6, 2, 0, 4) };
        btnBrowseDest.Click += (_, _) => BrowseFolder(p => { _destPath = p; _txtDest.Text = p; });
        var btnSwap = new ModernButton { Text = "Swap", Size = new Size(72, 29), CornerRadius = 6, Font = AppTheme.FontSmallBold, Style = ModernButtonStyle.Ghost, Margin = new Padding(6, 2, 0, 4) };
        btnSwap.Click += (_, _) =>
        {
            (_sourcePath, _destPath) = (_destPath, _sourcePath);
            _txtSource.Text = _sourcePath;
            _txtDest.Text = _destPath;
        };
        pathGrid.Controls.Add(btnBrowseDest, 2, 1);
        pathGrid.Controls.Add(btnSwap, 3, 1);

        var subPanel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Margin = new Padding(0, 6, 0, 0), BackColor = Color.Transparent };
        _chkPasteSubfolderQuick = new CheckBox
        {
            Text = "Create source folder inside destination (RECOMMENDED — keeps unrelated files safe)",
            AutoSize = true,
            Font = AppTheme.FontSmallBold,
            ForeColor = t.TextPrimary,
            BackColor = Color.Transparent
        };
        _chkPasteSubfolderQuick.CheckedChanged += (_, _) =>
        {
            if (_suppressUiEvents) return;
            _settings.PasteIntoSubfolder = _chkPasteSubfolderQuick.Checked;
            if (_chkPrefSubfolder != null) _chkPrefSubfolder.Checked = _settings.PasteIntoSubfolder;
            RefreshAllEvaluations();
        };
        _lblResolvedDestQuick = new Label
        {
            Text = "",
            Font = AppTheme.FontSmall,
            ForeColor = t.Accent,
            AutoSize = true,
            Margin = new Padding(20, 2, 0, 0),
            BackColor = Color.Transparent
        };
        subPanel.Controls.AddRange([_chkPasteSubfolderQuick, _lblResolvedDestQuick]);
        pathGrid.Controls.Add(subPanel, 0, 2);
        pathGrid.SetColumnSpan(subPanel, 4);

        GetCardInner(pathsCard).Controls.Add(pathGrid);
        body.Controls.Add(pathsCard);

        // Mode Card Picker
        var modeCard = CreateCard("2. Transfer Mode", "Choose a quick preset. Destructive modes are marked in red and always require confirmation.");
        var modeGrid = new TableLayoutPanel
        {
            ColumnCount = 4,
            RowCount = 1,
            Width = 710,
            Height = 104,
            Margin = new Padding(0),
            BackColor = Color.Transparent
        };
        for (int i = 0; i < 4; i++)
        {
            modeGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        }
        modeCard.Resize += (_, _) => { modeGrid.Width = Math.Max(460, modeCard.Width - 36); };

        _cardSafeCopy = new ModeCard
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 8, 0),
            Title = "Safe Copy",
            FlagTag = "/E  /XJ",
            Description = "Copies all folders & files. Never deletes anything.",
            IsDangerous = false
        };
        _cardSafeCopy.Click += (_, _) => ApplyPresetAndRefresh(RobocopySettings.CreateSafeCopyPreset());

        _cardSafeSync = new ModeCard
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 8, 0),
            Title = "Safe Update",
            FlagTag = "/E  /XO  /XJ",
            Description = "Copies missing or newer files only. Keeps newer dest files.",
            IsDangerous = false
        };
        _cardSafeSync.Click += (_, _) => ApplyPresetAndRefresh(RobocopySettings.CreateSafeSyncPreset());

        _cardMirror = new ModeCard
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 8, 0),
            Title = "Mirror (Deletes!)",
            FlagTag = "/MIR  /XJ",
            Description = "Exact copy. PERMANENTLY deletes extra dest files!",
            IsDangerous = true
        };
        _cardMirror.Click += (_, _) => ApplyPresetAndRefresh(RobocopySettings.CreateBackupMirrorPreset());

        _cardMove = new ModeCard
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
            Title = "Move (Deletes!)",
            FlagTag = "/MOVE  /E",
            Description = "Copies then deletes files & folders from source!",
            IsDangerous = true
        };
        _cardMove.Click += (_, _) => ApplyPresetAndRefresh(RobocopySettings.CreateMovePreset());

        modeGrid.Controls.Add(_cardSafeCopy, 0, 0);
        modeGrid.Controls.Add(_cardSafeSync, 1, 0);
        modeGrid.Controls.Add(_cardMirror, 2, 0);
        modeGrid.Controls.Add(_cardMove, 3, 0);

        GetCardInner(modeCard).Controls.Add(modeGrid);
        body.Controls.Add(modeCard);

        // Live Safety Summary Card
        _quickSafetyCard = CreateCard("3. Safety Check", "Real-time analysis of your current options and paths.");
        _rtbQuickSafety = new RichTextBox
        {
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            Height = 104,
            Width = 710,
            Font = AppTheme.FontBody,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            DetectUrls = false
        };
        _quickSafetyCard.Resize += (_, _) => { _rtbQuickSafety.Width = Math.Max(460, _quickSafetyCard.Width - 36); };
        GetCardInner(_quickSafetyCard).Controls.Add(_rtbQuickSafety);
        body.Controls.Add(_quickSafetyCard);

        return page;
    }

    // ==================== PAGE 2: COPY OPTIONS ====================
    private Panel BuildCopyOptionsPage()
    {
        var t = AppTheme.Current;
        var page = CreateScrollPage(
            "Copy Options",
            "Fine-tune folder traversal, resilience, attributes, and destructive flags.",
            out var body);

        // Safe Traversal Card
        var traversal = CreateCard("Folders & Traversal");
        var travGrid = MakeTwoColumnPanel(traversal);
        _chkSubdirs = AddFlagCheck(travGrid, 0, 0, "Copy subdirectories (non-empty)", "/S", false, "Copies subfolders, skipping completely empty folders.");
        _chkSubdirsEmpty = AddFlagCheck(travGrid, 1, 0, "Copy subdirectories incl. empty", "/E", false, "Copies all subfolders, including empty ones (recommended).");
        _chkSymLinks = AddFlagCheck(travGrid, 0, 1, "Copy symbolic links as links", "/SL", false, "Copies the symlink itself instead of the target file/folder it points to.");
        _chkUnbuffered = AddFlagCheck(travGrid, 1, 1, "Unbuffered I/O (large files)", "/J", false, "Bypasses system cache — useful for very large files (multi-GB ISOs/videos).");
        GetCardInner(traversal).Controls.Add(travGrid);
        body.Controls.Add(traversal);

        // Destructive Card (clearly separated in red!)
        var destructive = CreateCard(
            "Destructive Options (CAN DELETE FILES)",
            "WARNING: Robocopy deletions are PERMANENT and do NOT go to the Recycle Bin. Always run a Dry Run (/L) first.",
            t.DangerFg,
            t.DangerBg,
            t.DangerBorder);
        var destGrid = MakeTwoColumnPanel(destructive);
        _chkPurge = AddFlagCheck(destGrid, 0, 0, "Purge extra destination items", "/PURGE", true, "Deletes destination files and folders that no longer exist in the source.");
        _chkMirror = AddFlagCheck(destGrid, 1, 0, "Mirror directory tree (/E + /PURGE)", "/MIR", true, "Exact mirror — PERMANENTLY deletes any extra files/folders in the destination!");
        _chkMoveFiles = AddFlagCheck(destGrid, 0, 1, "Move files (delete from source)", "/MOV", true, "Deletes source files after they are copied to the destination.");
        _chkMoveFilesAndDirs = AddFlagCheck(destGrid, 1, 1, "Move files & folders (delete source)", "/MOVE", true, "Deletes source files AND directories after copying.");
        GetCardInner(destructive).Controls.Add(destGrid);
        body.Controls.Add(destructive);

        // Resilience Card
        var res = CreateCard("Reliability & Transfer Mode");
        var resGrid = MakeTwoColumnPanel(res);
        _chkRestartable = AddFlagCheck(resGrid, 0, 0, "Restartable mode", "/Z", false, "Allows resuming interrupted transfers (slightly slower, great over flaky networks).");
        _chkBackup = AddFlagCheck(resGrid, 1, 0, "Backup mode (Admin)", "/B", false, "Uses SeBackupPrivilege to bypass file ACLs. Requires Administrator rights.");
        _chkRestartableBackup = AddFlagCheck(resGrid, 0, 1, "Restartable, then Backup (Admin)", "/ZB", false, "Tries /Z first; falls back to /B on Access Denied.");
        GetCardInner(res).Controls.Add(resGrid);
        body.Controls.Add(res);

        // Attributes & Custom Flags
        var attrs = CreateCard("Attributes, Security & Custom Flags");
        var attrGrid = MakeTwoColumnPanel(attrs);
        _chkCopyAll = AddFlagCheck(attrGrid, 0, 0, "Copy ALL info (Admin)", "/COPYALL", false, "Equivalent to /COPY:DATSOU — Data, Attributes, Timestamps, Security, Owner, Auditing.");
        _chkSecFix = AddFlagCheck(attrGrid, 1, 0, "Fix security on all files", "/SECFIX", false, "Updates NTFS security info on all files, including skipped ones.");
        _chkTimFix = AddFlagCheck(attrGrid, 0, 1, "Fix timestamps on all files", "/TIMFIX", false, "Updates timestamps on all files, including skipped ones.");
        _chkUseCustomCopy = AddFlagCheck(attrGrid, 1, 1, "Use custom /COPY & /DCOPY flags", "/COPY:", false, "Override default DAT / DA copy flags manually.");
        GetCardInner(attrs).Controls.Add(attrGrid);

        var flagsRow = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = new Padding(0, 8, 0, 0), BackColor = Color.Transparent };
        var lblF = new Label { Text = "File /COPY:", Font = AppTheme.FontSmallBold, ForeColor = t.TextSecondary, AutoSize = true, Margin = new Padding(0, 6, 6, 0), BackColor = Color.Transparent };
        _txtCopyFlags = new TextBox { Width = 96, Font = AppTheme.FontMono, BackColor = t.InputBg, ForeColor = t.TextPrimary, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 2, 16, 0) };
        _txtCopyFlags.TextChanged += (_, _) => OnCopyFlagsChanged();
        _toolTip.SetToolTip(_txtCopyFlags, "Allowed letters: D (Data), A (Attributes), T (Timestamps), S (Security/ACLs), O (Owner), U (Auditing), X (Skip alt data streams).");

        var lblD = new Label { Text = "Folder /DCOPY:", Font = AppTheme.FontSmallBold, ForeColor = t.TextSecondary, AutoSize = true, Margin = new Padding(4, 6, 6, 0), BackColor = Color.Transparent };
        _txtDirCopyFlags = new TextBox { Width = 96, Font = AppTheme.FontMono, BackColor = t.InputBg, ForeColor = t.TextPrimary, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 2, 0, 0) };
        _txtDirCopyFlags.TextChanged += (_, _) => OnCopyFlagsChanged();
        _toolTip.SetToolTip(_txtDirCopyFlags, "Allowed letters: D (Data), A (Attributes), T (Timestamps), E (Extended attributes), X (Skip alt data streams).");

        flagsRow.Controls.AddRange([lblF, _txtCopyFlags, lblD, _txtDirCopyFlags]);

        _lblCopyFlagsErr = new Label { Text = "", Font = AppTheme.FontSmallBold, ForeColor = t.DangerFg, AutoSize = true, Margin = new Padding(0, 4, 0, 0), BackColor = Color.Transparent };

        GetCardInner(attrs).Controls.Add(flagsRow);
        GetCardInner(attrs).Controls.Add(_lblCopyFlagsErr);
        body.Controls.Add(attrs);

        // Wire option events
        WireCopyCheckEvents();
        return page;
    }

    // ==================== PAGE 3: FILTERS ====================
    private Panel BuildFiltersPage()
    {
        var t = AppTheme.Current;
        var page = CreateScrollPage(
            "Filters & Exclusions",
            "Control which files and folders are copied, skipped, or ignored.",
            out var body);

        var selCard = CreateCard("File Selection Rules", "Keep Exclude Junctions (/XJ) ON to avoid infinite loops on Windows shortcut/junction folders.");
        var selGrid = MakeTwoColumnPanel(selCard);
        _chkExcludeJunctions = AddFlagCheck(selGrid, 0, 0, "Exclude junction points & symlinks", "/XJ", false, "Strongly recommended! Prevents infinite copy loops inside Windows folders.");
        _chkExcludeOlder = AddFlagCheck(selGrid, 1, 0, "Exclude older files", "/XO", false, "Skips source files older than existing destination files.");
        _chkExcludeNewer = AddFlagCheck(selGrid, 0, 1, "Exclude newer files", "/XN", false, "Skips source files newer than existing destination files (preserves newer dest!).");
        _chkExcludeChanged = AddFlagCheck(selGrid, 1, 1, "Exclude changed files", "/XC", false, "Skips files with the same name & timestamp but different sizes.");
        _chkExcludeExtra = AddFlagCheck(selGrid, 0, 2, "Exclude extra files & folders", "/XX", false, "Ignores items that only exist in the destination.");
        _chkExcludeLonely = AddFlagCheck(selGrid, 1, 2, "Exclude lonely files & folders", "/XL", false, "Only copies items that already exist in the destination (update-only).");
        _chkIncludeSame = AddFlagCheck(selGrid, 0, 3, "Include same files", "/IS", false, "Overwrites even identical files.");
        _chkIncludeTweaked = AddFlagCheck(selGrid, 1, 3, "Include tweaked files", "/IT", false, "Includes files with same name/size/time but different attributes.");
        GetCardInner(selCard).Controls.Add(selGrid);
        body.Controls.Add(selCard);

        var exclCard = CreateCard("Exclude Patterns & Names", "Separate multiple entries with spaces. Wrap names containing spaces in \"double quotes\".");

        var exclInner = GetCardInner(exclCard);
        exclInner.Controls.Add(new Label { Text = "Exclude Files (/XF) — e.g. *.tmp *.bak \"My Notes.txt\"", Font = AppTheme.FontSmallBold, ForeColor = t.TextSecondary, AutoSize = true, Margin = new Padding(0, 0, 0, 4), BackColor = Color.Transparent });
        _txtExcludeFiles = new TextBox { Width = 690, Font = AppTheme.FontMono, BackColor = t.InputBg, ForeColor = t.TextPrimary, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 0, 0, 6) };
        _txtExcludeFiles.TextChanged += (_, _) => { if (!_suppressUiEvents) { _settings.ExcludeFiles = _txtExcludeFiles.Text; RefreshAllEvaluations(); } };
        exclCard.Resize += (_, _) => { _txtExcludeFiles.Width = Math.Max(420, exclCard.Width - 40); };
        exclInner.Controls.Add(_txtExcludeFiles);

        var fileChips = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 12), BackColor = Color.Transparent };
        fileChips.Controls.Add(MakeQuickChip("+ *.tmp *.bak", () => AppendExcludeToken(_txtExcludeFiles, "*.tmp *.bak")));
        fileChips.Controls.Add(MakeQuickChip("+ Thumbs.db desktop.ini", () => AppendExcludeToken(_txtExcludeFiles, "Thumbs.db desktop.ini")));
        fileChips.Controls.Add(MakeQuickChip("+ *.log", () => AppendExcludeToken(_txtExcludeFiles, "*.log")));
        fileChips.Controls.Add(MakeQuickChip("Clear", () => _txtExcludeFiles.Text = ""));
        exclInner.Controls.Add(fileChips);

        exclInner.Controls.Add(new Label { Text = "Exclude Directories (/XD) — e.g. node_modules .git \"Temp Folder\"", Font = AppTheme.FontSmallBold, ForeColor = t.TextSecondary, AutoSize = true, Margin = new Padding(0, 0, 0, 4), BackColor = Color.Transparent });
        _txtExcludeDirs = new TextBox { Width = 690, Font = AppTheme.FontMono, BackColor = t.InputBg, ForeColor = t.TextPrimary, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 0, 0, 6) };
        _txtExcludeDirs.TextChanged += (_, _) => { if (!_suppressUiEvents) { _settings.ExcludeDirectories = _txtExcludeDirs.Text; RefreshAllEvaluations(); } };
        exclCard.Resize += (_, _) => { _txtExcludeDirs.Width = Math.Max(420, exclCard.Width - 40); };
        exclInner.Controls.Add(_txtExcludeDirs);

        var dirChips = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0), BackColor = Color.Transparent };
        dirChips.Controls.Add(MakeQuickChip("+ node_modules", () => AppendExcludeToken(_txtExcludeDirs, "node_modules")));
        dirChips.Controls.Add(MakeQuickChip("+ bin obj", () => AppendExcludeToken(_txtExcludeDirs, "bin obj")));
        dirChips.Controls.Add(MakeQuickChip("+ .git", () => AppendExcludeToken(_txtExcludeDirs, ".git")));
        dirChips.Controls.Add(MakeQuickChip("Clear", () => _txtExcludeDirs.Text = ""));
        exclInner.Controls.Add(dirChips);

        body.Controls.Add(exclCard);

        WireFilterCheckEvents();
        return page;
    }

    // ==================== PAGE 4: PERFORMANCE & LOGS ====================
    private Panel BuildPerformanceLogsPage()
    {
        var t = AppTheme.Current;
        var page = CreateScrollPage(
            "Performance & Logs",
            "Configure multi-threading speed, retry limits, console output, and log files.",
            out var body);

        // Threading Card
        var perfCard = CreateCard("Multi-Threading (/MT)", "8 threads is a fast, balanced default for SSDs and USB drives.");
        var perfRow = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Color.Transparent };
        _chkMultiThread = new CheckBox { Text = "Enable multi-threaded copying (/MT)", AutoSize = true, Font = AppTheme.FontBodyBold, ForeColor = t.TextPrimary, Margin = new Padding(0, 4, 16, 0), BackColor = Color.Transparent };
        _chkMultiThread.CheckedChanged += (_, _) =>
        {
            if (_suppressUiEvents) return;
            _settings.MultiThreaded = _chkMultiThread.Checked;
            _numThreads.Enabled = _chkMultiThread.Checked;
            RefreshAllEvaluations();
        };
        _numThreads = new NumericUpDown { Minimum = 1, Maximum = 128, Value = 8, Width = 72, BackColor = t.InputBg, ForeColor = t.TextPrimary, Margin = new Padding(6, 2, 0, 0) };
        _numThreads.ValueChanged += (_, _) => { if (!_suppressUiEvents) { _settings.ThreadCount = (int)_numThreads.Value; RefreshAllEvaluations(); } };
        perfRow.Controls.AddRange([
            _chkMultiThread,
            new Label { Text = "Threads (1–128):", Font = AppTheme.FontSmallBold, ForeColor = t.TextSecondary, AutoSize = true, Margin = new Padding(0, 6, 0, 0), BackColor = Color.Transparent },
            _numThreads
        ]);
        GetCardInner(perfCard).Controls.Add(perfRow);
        body.Controls.Add(perfCard);

        // Retries Card
        var retryCard = CreateCard("Retry Behavior", "Robocopy's own default is 1,000,000 retries! 2 retries / 3 seconds avoids hanging on locked files.");
        var retryRow = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Color.Transparent };
        _numRetries = new NumericUpDown { Minimum = 0, Maximum = 1_000_000, Value = 2, Width = 84, BackColor = t.InputBg, ForeColor = t.TextPrimary, Margin = new Padding(6, 2, 16, 0) };
        _numRetries.ValueChanged += (_, _) => { if (!_suppressUiEvents) { _settings.RetryCount = (int)_numRetries.Value; RefreshAllEvaluations(); } };
        _numWait = new NumericUpDown { Minimum = 0, Maximum = 3600, Value = 3, Width = 74, BackColor = t.InputBg, ForeColor = t.TextPrimary, Margin = new Padding(6, 2, 18, 0) };
        _numWait.ValueChanged += (_, _) => { if (!_suppressUiEvents) { _settings.WaitTimeSeconds = (int)_numWait.Value; RefreshAllEvaluations(); } };
        _chkWaitShare = new CheckBox { Text = "Wait for share names (/TBD)", AutoSize = true, ForeColor = t.TextPrimary, Margin = new Padding(0, 4, 0, 0), BackColor = Color.Transparent };
        _chkWaitShare.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.WaitForShareNames = _chkWaitShare.Checked; RefreshAllEvaluations(); } };

        retryRow.Controls.AddRange([
            new Label { Text = "Retries (/R):", Font = AppTheme.FontSmallBold, ForeColor = t.TextSecondary, AutoSize = true, Margin = new Padding(0, 6, 0, 0), BackColor = Color.Transparent },
            _numRetries,
            new Label { Text = "Wait sec (/W):", Font = AppTheme.FontSmallBold, ForeColor = t.TextSecondary, AutoSize = true, Margin = new Padding(0, 6, 0, 0), BackColor = Color.Transparent },
            _numWait,
            _chkWaitShare
        ]);
        GetCardInner(retryCard).Controls.Add(retryRow);
        body.Controls.Add(retryCard);

        // Output Flags Card
        var outCard = CreateCard("Output & Simulation Options");
        var outGrid = MakeTwoColumnPanel(outCard);
        _chkListOnly = AddFlagCheck(outGrid, 0, 0, "List Only (Dry Run — changes nothing)", "/L", false, "Simulates the operation and lists what would happen without touching files.");
        _chkVerbose = AddFlagCheck(outGrid, 1, 0, "Verbose output (show skipped files)", "/V", false, "Shows skipped and extra files in greater detail.");
        _chkTimestamps = AddFlagCheck(outGrid, 0, 1, "Include source timestamps", "/TS", false, "Prints timestamps for each file.");
        _chkFullPath = AddFlagCheck(outGrid, 1, 1, "Print full file paths", "/FP", false, "Displays full pathnames in output.");
        _chkBytes = AddFlagCheck(outGrid, 0, 2, "Print sizes in bytes", "/BYTES", false, "Shows exact byte sizes.");
        _chkShowEta = AddFlagCheck(outGrid, 1, 2, "Show ETA for copied files", "/ETA", false, "Displays estimated time remaining per file.");
        _chkNoSize = AddFlagCheck(outGrid, 0, 3, "Hide file sizes", "/NS", false, "Omits file sizes from output.");
        _chkNoClass = AddFlagCheck(outGrid, 1, 3, "Hide file classes", "/NC", false, "Omits labels like 'New File' or 'Newer'.");
        _chkNoFileList = AddFlagCheck(outGrid, 0, 4, "Hide file list (faster on huge trees)", "/NFL", false, "Suppresses printing each filename (Dry Run overrides this so you can inspect files).");
        _chkNoDirList = AddFlagCheck(outGrid, 1, 4, "Hide folder list", "/NDL", false, "Suppresses printing folder names (Dry Run overrides this).");
        _chkNoProgress = AddFlagCheck(outGrid, 0, 5, "Hide progress percentages", "/NP", false, "Cleaner log files without 0%–100% spam.");
        _chkNoHeader = AddFlagCheck(outGrid, 1, 5, "Hide job header", "/NJH", false, "Omits the Robocopy header block.");
        _chkNoSummary = AddFlagCheck(outGrid, 0, 6, "Hide job summary", "/NJS", false, "Omits the summary table at the end.");
        GetCardInner(outCard).Controls.Add(outGrid);
        body.Controls.Add(outCard);

        // Log File Card
        var logCard = CreateCard("Log File", "Optionally write a persistent copy log outside the destination folder.");
        var logGrid = new TableLayoutPanel
        {
            ColumnCount = 2,
            RowCount = 1,
            Width = 700,
            AutoSize = true,
            BackColor = Color.Transparent
        };
        logGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        logGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        logCard.Resize += (_, _) => { logGrid.Width = Math.Max(420, logCard.Width - 40); };

        _txtLogFile = new TextBox { Dock = DockStyle.Fill, Font = AppTheme.FontMono, BackColor = t.InputBg, ForeColor = t.TextPrimary, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 4, 8, 0) };
        _txtLogFile.TextChanged += (_, _) =>
        {
            if (_suppressUiEvents) return;
            _settings.LogFile = _txtLogFile.Text;
            UpdateLogDependentEnabled();
            RefreshAllEvaluations();
        };
        var btnBrowseLog = new ModernButton { Text = "Browse...", Size = new Size(88, 29), CornerRadius = 6, Font = AppTheme.FontSmallBold, Style = ModernButtonStyle.Secondary, Margin = new Padding(0, 2, 0, 0) };
        btnBrowseLog.Click += (_, _) =>
        {
            using var sfd = new SaveFileDialog
            {
                Title = "Select Robocopy Log File",
                Filter = "Log files (*.log;*.txt)|*.log;*.txt|All files (*.*)|*.*",
                FileName = "robocopy.log"
            };
            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                _txtLogFile.Text = sfd.FileName;
            }
        };
        logGrid.Controls.Add(_txtLogFile, 0, 0);
        logGrid.Controls.Add(btnBrowseLog, 1, 0);

        var logOpts = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = new Padding(0, 8, 0, 0), BackColor = Color.Transparent };
        _chkLogAppend = new CheckBox { Text = "Append to log (+)", AutoSize = true, ForeColor = t.TextPrimary, Margin = new Padding(0, 0, 16, 0), BackColor = Color.Transparent };
        _chkUnicodeLog = new CheckBox { Text = "Unicode (/UNILOG)", AutoSize = true, ForeColor = t.TextPrimary, Margin = new Padding(0, 0, 16, 0), BackColor = Color.Transparent };
        _chkTee = new CheckBox { Text = "Show in window & log (/TEE)", AutoSize = true, ForeColor = t.TextPrimary, Margin = new Padding(0), BackColor = Color.Transparent };
        _chkLogAppend.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.LogAppend = _chkLogAppend.Checked; RefreshAllEvaluations(); } };
        _chkUnicodeLog.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.UnicodeLog = _chkUnicodeLog.Checked; RefreshAllEvaluations(); } };
        _chkTee.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.TeeToConsole = _chkTee.Checked; RefreshAllEvaluations(); } };
        logOpts.Controls.AddRange([_chkLogAppend, _chkUnicodeLog, _chkTee]);

        GetCardInner(logCard).Controls.Add(logGrid);
        GetCardInner(logCard).Controls.Add(logOpts);
        body.Controls.Add(logCard);

        WireOutputCheckEvents();
        return page;
    }

    // ==================== PAGE 5: PRESETS & EXPLORER MENU ====================
    private Panel BuildPresetsMenuPage()
    {
        var t = AppTheme.Current;
        var page = CreateScrollPage(
            "Presets & Explorer Menu",
            "Manage saved presets, safety guardrails, and Windows Explorer right-click integration.",
            out var body);

        // Safety Preferences Card
        var guardCard = CreateCard("Safety Guardrails", "Protections applied whenever you copy/paste via Explorer or this app.", t.SafeFg);
        var guardInner = GetCardInner(guardCard);

        _chkPrefSubfolder = new CheckBox { Text = "Default to creating a subfolder inside destination when pasting folders (prevents accidental mass deletion)", AutoSize = true, Font = AppTheme.FontBodyBold, ForeColor = t.TextPrimary, Margin = new Padding(0, 0, 0, 6), BackColor = Color.Transparent };
        _chkPrefAlwaysConfirm = new CheckBox { Text = "Always show the Review & Confirm dialog when clicking 'Paste with Robocopy' in Explorer", UseMnemonic = false, AutoSize = true, ForeColor = t.TextPrimary, Margin = new Padding(0, 0, 0, 6), BackColor = Color.Transparent };
        _chkPrefConfirmDestructive = new CheckBox { Text = "Require explicit confirmation checkbox before any destructive op (/MIR, /PURGE, /MOV, /MOVE)", AutoSize = true, ForeColor = t.TextPrimary, Margin = new Padding(0), BackColor = Color.Transparent };

        _chkPrefSubfolder.CheckedChanged += (_, _) =>
        {
            if (_suppressUiEvents) return;
            _settings.PasteIntoSubfolder = _chkPrefSubfolder.Checked;
            _chkPasteSubfolderQuick.Checked = _settings.PasteIntoSubfolder;
            RefreshAllEvaluations();
        };
        _chkPrefAlwaysConfirm.CheckedChanged += (_, _) => { if (!_suppressUiEvents) _settings.AlwaysConfirmPaste = _chkPrefAlwaysConfirm.Checked; };
        _chkPrefConfirmDestructive.CheckedChanged += (_, _) => { if (!_suppressUiEvents) _settings.ConfirmDestructive = _chkPrefConfirmDestructive.Checked; };

        guardInner.Controls.AddRange([_chkPrefSubfolder, _chkPrefAlwaysConfirm, _chkPrefConfirmDestructive]);
        body.Controls.Add(guardCard);

        // Presets Card
        var presetCard = CreateCard("Saved Presets", $"Default preset path: {PresetStore.DefaultPresetPath}");
        var presetRow = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 8), BackColor = Color.Transparent };

        var btnSaveJson = new ModernButton { Text = "Save Preset As...", Size = new Size(138, 32), Style = ModernButtonStyle.Secondary, Margin = new Padding(0, 0, 8, 0) };
        btnSaveJson.Click += (_, _) => SavePresetDialog();
        var btnLoadJson = new ModernButton { Text = "Load Preset...", Size = new Size(124, 32), Style = ModernButtonStyle.Secondary, Margin = new Padding(0, 0, 8, 0) };
        btnLoadJson.Click += (_, _) => LoadPresetDialog();
        var btnResetSafe = new ModernButton { Text = "Reset to Safe Defaults", Size = new Size(164, 32), Style = ModernButtonStyle.Success, Margin = new Padding(0, 0, 8, 0) };
        btnResetSafe.Click += (_, _) => ApplySafeDefaults();
        var btnOpenPresetsDir = new ModernButton { Text = "Open Folder", Size = new Size(106, 32), Style = ModernButtonStyle.Ghost };
        btnOpenPresetsDir.Click += (_, _) =>
        {
            PresetStore.EnsureDirectories();
            Process.Start(new ProcessStartInfo { FileName = PresetStore.AppDataDirectory, UseShellExecute = true });
        };

        presetRow.Controls.AddRange([btnSaveJson, btnLoadJson, btnResetSafe, btnOpenPresetsDir]);

        _lstNamedPresets = new ListBox
        {
            Width = 680,
            Height = 96,
            BackColor = t.InputBg,
            ForeColor = t.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Font = AppTheme.FontBody
        };
        presetCard.Resize += (_, _) => { _lstNamedPresets.Width = Math.Max(420, presetCard.Width - 40); };
        _lstNamedPresets.DoubleClick += (_, _) => LoadSelectedNamedPreset();

        var namedBtns = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 6, 0, 0), BackColor = Color.Transparent };
        var btnLoadSelected = new ModernButton { Text = "Load Selected", Size = new Size(118, 28), CornerRadius = 6, Font = AppTheme.FontSmallBold, Style = ModernButtonStyle.Secondary, Margin = new Padding(0, 0, 8, 0) };
        btnLoadSelected.Click += (_, _) => LoadSelectedNamedPreset();
        var btnRefreshPresets = new ModernButton { Text = "Refresh List", Size = new Size(106, 28), CornerRadius = 6, Font = AppTheme.FontSmallBold, Style = ModernButtonStyle.Ghost };
        btnRefreshPresets.Click += (_, _) => RefreshNamedPresetsList();
        namedBtns.Controls.AddRange([btnLoadSelected, btnRefreshPresets]);

        GetCardInner(presetCard).Controls.AddRange([presetRow, _lstNamedPresets, namedBtns]);
        body.Controls.Add(presetCard);
        RefreshNamedPresetsList();

        // Explorer Context Menu Card
        var menuCard = CreateCard("Windows Explorer Context Menu", "Add 'Copy with Robocopy' and 'Paste with Robocopy' directly to right-click menus. Uses safe \\. suffixes to prevent drive-root quote bugs.");
        _lblMenuStatus = new Label
        {
            Text = "",
            Font = AppTheme.FontSmall,
            ForeColor = t.TextPrimary,
            AutoSize = true,
            MaximumSize = new Size(690, 0),
            Margin = new Padding(0, 0, 0, 10),
            BackColor = Color.Transparent
        };

        var menuBtns = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Color.Transparent };
        var btnInstallUser = new ModernButton { Text = "Install (Current User — No Admin)", Size = new Size(224, 34), Style = ModernButtonStyle.Primary, Margin = new Padding(0, 0, 8, 6) };
        btnInstallUser.Click += (_, _) =>
        {
            try
            {
                ContextMenuManager.InstallPerUser();
                RefreshContextMenuStatus();
                MessageBox.Show(this, "Context menu installed for the current user!\n\nRight-click any file or folder in Explorer to see 'Copy with Robocopy' and 'Paste with Robocopy'.", "Installed", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to install per-user context menu:\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };

        var btnUninstallUser = new ModernButton { Text = "Remove (Current User)", Size = new Size(164, 34), Style = ModernButtonStyle.Secondary, Margin = new Padding(0, 0, 8, 6) };
        btnUninstallUser.Click += (_, _) =>
        {
            try
            {
                ContextMenuManager.UninstallPerUser();
                RefreshContextMenuStatus();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to remove per-user context menu:\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };

        var btnInstallAll = new ModernButton { Text = "Install (All Users — Admin)", Size = new Size(192, 34), Style = ModernButtonStyle.Secondary, Margin = new Padding(0, 0, 8, 6) };
        btnInstallAll.Click += (_, _) =>
        {
            string reg = ContextMenuManager.GenerateRegScript(ContextMenuManager.GetCurrentExePath(), perUser: false);
            if (ContextMenuManager.RunElevatedRegScript(reg, out string? err))
            {
                RefreshContextMenuStatus();
                MessageBox.Show(this, "All-Users context menu updated!", "Installed", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else if (!string.IsNullOrEmpty(err))
            {
                MessageBox.Show(this, $"All-Users install was cancelled or failed:\n{err}", "Not Installed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };

        var btnRemoveAll = new ModernButton { Text = "Remove All Users (Admin)", Size = new Size(182, 34), Style = ModernButtonStyle.Ghost, Margin = new Padding(0, 0, 0, 6) };
        btnRemoveAll.Click += (_, _) =>
        {
            string reg = ContextMenuManager.GenerateUninstallRegScript(perUser: false);
            if (ContextMenuManager.RunElevatedRegScript(reg, out string? err))
            {
                RefreshContextMenuStatus();
            }
            else if (!string.IsNullOrEmpty(err))
            {
                MessageBox.Show(this, $"Removal was cancelled or failed:\n{err}", "Not Removed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };

        menuBtns.Controls.AddRange([btnInstallUser, btnUninstallUser, btnInstallAll, btnRemoveAll]);
        GetCardInner(menuCard).Controls.AddRange([_lblMenuStatus, menuBtns]);
        body.Controls.Add(menuCard);
        RefreshContextMenuStatus();

        return page;
    }

    // ==================== HELPERS ====================
    private Label MakeFieldLabel(string text) => new()
    {
        Text = text,
        Font = AppTheme.FontBodyBold,
        ForeColor = AppTheme.Current.TextSecondary,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(0, 2, 6, 4),
        BackColor = Color.Transparent
    };

    private TextBox MakePathTextBox(string initial, bool allowDrop)
    {
        var t = AppTheme.Current;
        var tb = new TextBox
        {
            Text = initial,
            Dock = DockStyle.Fill,
            Font = AppTheme.FontMono,
            BackColor = t.InputBg,
            ForeColor = t.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 4, 0, 4),
            AllowDrop = allowDrop
        };

        if (allowDrop)
        {
            tb.DragEnter += (_, e) =>
            {
                if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
                {
                    e.Effect = DragDropEffects.Copy;
                }
            };
            tb.DragDrop += (_, e) =>
            {
                if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
                {
                    tb.Text = files[0];
                }
            };
        }

        return tb;
    }

    private TableLayoutPanel MakeTwoColumnPanel(CardPanel parentCard)
    {
        var grid = new TableLayoutPanel
        {
            ColumnCount = 2,
            AutoSize = true,
            Width = 700,
            Margin = new Padding(0),
            BackColor = Color.Transparent
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        parentCard.Resize += (_, _) => { grid.Width = Math.Max(460, parentCard.Width - 36); };
        return grid;
    }

    private CheckBox AddFlagCheck(TableLayoutPanel grid, int col, int row, string label, string flag, bool isDanger, string tooltip)
    {
        var t = AppTheme.Current;
        var chk = new CheckBox
        {
            Text = $"{label}  [{flag}]",
            AutoSize = true,
            UseMnemonic = false,
            Font = isDanger ? AppTheme.FontBodyBold : AppTheme.FontBody,
            ForeColor = isDanger ? t.DangerFg : t.TextPrimary,
            Margin = new Padding(0, 3, 12, 5),
            BackColor = Color.Transparent
        };
        _toolTip.SetToolTip(chk, tooltip);
        if (row >= grid.RowCount)
        {
            grid.RowCount = row + 1;
        }
        grid.Controls.Add(chk, col, row);
        return chk;
    }

    private ModernButton MakeQuickChip(string text, Action onClick)
    {
        var btn = new ModernButton
        {
            Text = text,
            Size = new Size(Math.Max(56, text.Length * 7 + 18), 25),
            CornerRadius = 12,
            Font = AppTheme.FontSmall,
            Style = ModernButtonStyle.Secondary,
            Margin = new Padding(0, 0, 6, 0)
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static void AppendExcludeToken(TextBox target, string token)
    {
        string current = target.Text.Trim();
        if (current.Contains(token, StringComparison.OrdinalIgnoreCase)) return;
        target.Text = string.IsNullOrEmpty(current) ? token : $"{current} {token}";
    }

    private void WireCopyCheckEvents()
    {
        _chkSubdirs.CheckedChanged += (_, _) =>
        {
            if (_suppressUiEvents) return;
            _settings.CopySubdirectories = _chkSubdirs.Checked;
            if (_chkSubdirs.Checked)
            {
                _suppressUiEvents = true;
                _settings.CopySubdirectoriesIncludingEmpty = false; _chkSubdirsEmpty.Checked = false;
                _settings.Mirror = false; _chkMirror.Checked = false;
                _suppressUiEvents = false;
            }
            RefreshAllEvaluations();
        };

        _chkSubdirsEmpty.CheckedChanged += (_, _) =>
        {
            if (_suppressUiEvents) return;
            _settings.CopySubdirectoriesIncludingEmpty = _chkSubdirsEmpty.Checked;
            if (_chkSubdirsEmpty.Checked)
            {
                _suppressUiEvents = true;
                _settings.CopySubdirectories = false; _chkSubdirs.Checked = false;
                _suppressUiEvents = false;
            }
            RefreshAllEvaluations();
        };

        _chkMirror.CheckedChanged += (_, _) =>
        {
            if (_suppressUiEvents) return;
            _settings.Mirror = _chkMirror.Checked;
            if (_chkMirror.Checked)
            {
                _suppressUiEvents = true;
                _settings.CopySubdirectories = false; _chkSubdirs.Checked = false;
                _settings.CopySubdirectoriesIncludingEmpty = false; _chkSubdirsEmpty.Checked = false;
                _settings.Purge = false; _chkPurge.Checked = false;
                _suppressUiEvents = false;
            }
            RefreshAllEvaluations();
        };

        _chkPurge.CheckedChanged += (_, _) =>
        {
            if (_suppressUiEvents) return;
            _settings.Purge = _chkPurge.Checked;
            RefreshAllEvaluations();
        };

        _chkMoveFiles.CheckedChanged += (_, _) =>
        {
            if (_suppressUiEvents) return;
            _settings.MoveFiles = _chkMoveFiles.Checked;
            if (_chkMoveFiles.Checked)
            {
                _suppressUiEvents = true;
                _settings.MoveFilesAndDirs = false; _chkMoveFilesAndDirs.Checked = false;
                _suppressUiEvents = false;
            }
            RefreshAllEvaluations();
        };

        _chkMoveFilesAndDirs.CheckedChanged += (_, _) =>
        {
            if (_suppressUiEvents) return;
            _settings.MoveFilesAndDirs = _chkMoveFilesAndDirs.Checked;
            if (_chkMoveFilesAndDirs.Checked)
            {
                _suppressUiEvents = true;
                _settings.MoveFiles = false; _chkMoveFiles.Checked = false;
                _suppressUiEvents = false;
            }
            RefreshAllEvaluations();
        };

        _chkRestartable.CheckedChanged += (_, _) =>
        {
            if (_suppressUiEvents) return;
            _settings.RestartableMode = _chkRestartable.Checked;
            if (_chkRestartable.Checked) { _suppressUiEvents = true; _settings.RestartableThenBackup = false; _chkRestartableBackup.Checked = false; _suppressUiEvents = false; }
            RefreshAllEvaluations();
        };

        _chkBackup.CheckedChanged += (_, _) =>
        {
            if (_suppressUiEvents) return;
            _settings.BackupMode = _chkBackup.Checked;
            if (_chkBackup.Checked) { _suppressUiEvents = true; _settings.RestartableThenBackup = false; _chkRestartableBackup.Checked = false; _suppressUiEvents = false; }
            RefreshAllEvaluations();
        };

        _chkRestartableBackup.CheckedChanged += (_, _) =>
        {
            if (_suppressUiEvents) return;
            _settings.RestartableThenBackup = _chkRestartableBackup.Checked;
            if (_chkRestartableBackup.Checked)
            {
                _suppressUiEvents = true;
                _settings.RestartableMode = false; _chkRestartable.Checked = false;
                _settings.BackupMode = false; _chkBackup.Checked = false;
                _suppressUiEvents = false;
            }
            RefreshAllEvaluations();
        };

        _chkUnbuffered.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.UnbufferedIO = _chkUnbuffered.Checked; RefreshAllEvaluations(); } };
        _chkSymLinks.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.CopySymbolicLink = _chkSymLinks.Checked; RefreshAllEvaluations(); } };
        _chkCopyAll.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.CopyAll = _chkCopyAll.Checked; RefreshAllEvaluations(); } };
        _chkSecFix.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.SecurityFix = _chkSecFix.Checked; RefreshAllEvaluations(); } };
        _chkTimFix.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.TimingFix = _chkTimFix.Checked; RefreshAllEvaluations(); } };
        _chkUseCustomCopy.CheckedChanged += (_, _) =>
        {
            if (_suppressUiEvents) return;
            _settings.UseCustomCopyFlags = _chkUseCustomCopy.Checked;
            if (_settings.UseCustomCopyFlags)
            {
                _suppressUiEvents = true;
                _settings.CopyAll = false;
                _chkCopyAll.Checked = false;
                _suppressUiEvents = false;
            }
            UpdateCustomCopyEnabled();
            RefreshAllEvaluations();
        };
    }

    private void WireFilterCheckEvents()
    {
        _chkExcludeChanged.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.ExcludeChanged = _chkExcludeChanged.Checked; RefreshAllEvaluations(); } };
        _chkExcludeNewer.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.ExcludeNewer = _chkExcludeNewer.Checked; RefreshAllEvaluations(); } };
        _chkExcludeOlder.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.ExcludeOlder = _chkExcludeOlder.Checked; RefreshAllEvaluations(); } };
        _chkExcludeExtra.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.ExcludeExtra = _chkExcludeExtra.Checked; RefreshAllEvaluations(); } };
        _chkExcludeLonely.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.ExcludeLonely = _chkExcludeLonely.Checked; RefreshAllEvaluations(); } };
        _chkIncludeSame.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.IncludeSame = _chkIncludeSame.Checked; RefreshAllEvaluations(); } };
        _chkIncludeTweaked.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.IncludeTweaked = _chkIncludeTweaked.Checked; RefreshAllEvaluations(); } };
        _chkExcludeJunctions.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.ExcludeJunctions = _chkExcludeJunctions.Checked; RefreshAllEvaluations(); } };
    }

    private void WireOutputCheckEvents()
    {
        _chkListOnly.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.ListOnly = _chkListOnly.Checked; RefreshAllEvaluations(); } };
        _chkVerbose.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.Verbose = _chkVerbose.Checked; RefreshAllEvaluations(); } };
        _chkTimestamps.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.IncludeTimestamps = _chkTimestamps.Checked; RefreshAllEvaluations(); } };
        _chkFullPath.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.FullPath = _chkFullPath.Checked; RefreshAllEvaluations(); } };
        _chkBytes.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.PrintSizesAsBytes = _chkBytes.Checked; RefreshAllEvaluations(); } };
        _chkNoSize.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.NoSize = _chkNoSize.Checked; RefreshAllEvaluations(); } };
        _chkNoClass.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.NoClass = _chkNoClass.Checked; RefreshAllEvaluations(); } };
        _chkNoFileList.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.NoFileList = _chkNoFileList.Checked; RefreshAllEvaluations(); } };
        _chkNoDirList.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.NoDirectoryList = _chkNoDirList.Checked; RefreshAllEvaluations(); } };
        _chkNoProgress.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.NoProgress = _chkNoProgress.Checked; RefreshAllEvaluations(); } };
        _chkShowEta.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.ShowEta = _chkShowEta.Checked; RefreshAllEvaluations(); } };
        _chkNoHeader.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.NoJobHeader = _chkNoHeader.Checked; RefreshAllEvaluations(); } };
        _chkNoSummary.CheckedChanged += (_, _) => { if (!_suppressUiEvents) { _settings.NoJobSummary = _chkNoSummary.Checked; RefreshAllEvaluations(); } };
    }

    private void OnCopyFlagsChanged()
    {
        if (_suppressUiEvents) return;
        _settings.CopyFlags = _txtCopyFlags.Text.Trim().ToUpperInvariant();
        _settings.DirCopyFlags = _txtDirCopyFlags.Text.Trim().ToUpperInvariant();
        RefreshAllEvaluations();
    }

    private void UpdateCustomCopyEnabled()
    {
        bool useCustom = _settings.UseCustomCopyFlags;
        _txtCopyFlags.Enabled = useCustom;
        _txtDirCopyFlags.Enabled = useCustom;
        _chkCopyAll.Enabled = !useCustom;
    }

    private void UpdateLogDependentEnabled()
    {
        bool hasLog = !string.IsNullOrWhiteSpace(_settings.LogFile);
        _chkLogAppend.Enabled = hasLog;
        _chkUnicodeLog.Enabled = hasLog;
        _chkTee.Enabled = hasLog;
    }

    private void SyncControlsFromSettings()
    {
        _suppressUiEvents = true;
        try
        {
            _txtSource.Text = _sourcePath;
            _txtDest.Text = _destPath;
            _chkPasteSubfolderQuick.Checked = _settings.PasteIntoSubfolder;

            _chkSubdirs.Checked = _settings.CopySubdirectories;
            _chkSubdirsEmpty.Checked = _settings.CopySubdirectoriesIncludingEmpty;
            _chkRestartable.Checked = _settings.RestartableMode;
            _chkBackup.Checked = _settings.BackupMode;
            _chkRestartableBackup.Checked = _settings.RestartableThenBackup;
            _chkUnbuffered.Checked = _settings.UnbufferedIO;
            _chkSymLinks.Checked = _settings.CopySymbolicLink;
            _chkPurge.Checked = _settings.Purge;
            _chkMirror.Checked = _settings.Mirror;
            _chkMoveFiles.Checked = _settings.MoveFiles;
            _chkMoveFilesAndDirs.Checked = _settings.MoveFilesAndDirs;
            _chkCopyAll.Checked = _settings.CopyAll;
            _chkSecFix.Checked = _settings.SecurityFix;
            _chkTimFix.Checked = _settings.TimingFix;
            _chkUseCustomCopy.Checked = _settings.UseCustomCopyFlags;
            _txtCopyFlags.Text = _settings.CopyFlags;
            _txtDirCopyFlags.Text = _settings.DirCopyFlags;

            _chkExcludeChanged.Checked = _settings.ExcludeChanged;
            _chkExcludeNewer.Checked = _settings.ExcludeNewer;
            _chkExcludeOlder.Checked = _settings.ExcludeOlder;
            _chkExcludeExtra.Checked = _settings.ExcludeExtra;
            _chkExcludeLonely.Checked = _settings.ExcludeLonely;
            _chkIncludeSame.Checked = _settings.IncludeSame;
            _chkIncludeTweaked.Checked = _settings.IncludeTweaked;
            _chkExcludeJunctions.Checked = _settings.ExcludeJunctions;
            _txtExcludeFiles.Text = _settings.ExcludeFiles;
            _txtExcludeDirs.Text = _settings.ExcludeDirectories;

            _chkMultiThread.Checked = _settings.MultiThreaded;
            _numThreads.Value = Math.Clamp(_settings.ThreadCount, 1, 128);
            _numThreads.Enabled = _settings.MultiThreaded;

            _numRetries.Value = Math.Clamp(_settings.RetryCount, 0, 1_000_000);
            _numWait.Value = Math.Clamp(_settings.WaitTimeSeconds, 0, 3600);
            _chkWaitShare.Checked = _settings.WaitForShareNames;

            _chkListOnly.Checked = _settings.ListOnly;
            _chkVerbose.Checked = _settings.Verbose;
            _chkTimestamps.Checked = _settings.IncludeTimestamps;
            _chkFullPath.Checked = _settings.FullPath;
            _chkBytes.Checked = _settings.PrintSizesAsBytes;
            _chkNoSize.Checked = _settings.NoSize;
            _chkNoClass.Checked = _settings.NoClass;
            _chkNoFileList.Checked = _settings.NoFileList;
            _chkNoDirList.Checked = _settings.NoDirectoryList;
            _chkNoProgress.Checked = _settings.NoProgress;
            _chkShowEta.Checked = _settings.ShowEta;
            _chkNoHeader.Checked = _settings.NoJobHeader;
            _chkNoSummary.Checked = _settings.NoJobSummary;
            _txtLogFile.Text = _settings.LogFile;
            _chkLogAppend.Checked = _settings.LogAppend;
            _chkUnicodeLog.Checked = _settings.UnicodeLog;
            _chkTee.Checked = _settings.TeeToConsole;

            _chkPrefSubfolder.Checked = _settings.PasteIntoSubfolder;
            _chkPrefAlwaysConfirm.Checked = _settings.AlwaysConfirmPaste;
            _chkPrefConfirmDestructive.Checked = _settings.ConfirmDestructive;

            UpdateCustomCopyEnabled();
            UpdateLogDependentEnabled();
        }
        finally
        {
            _suppressUiEvents = false;
        }
    }

    private void SwitchPage(NavPage page)
    {
        _activePage = page;
        foreach (var (key, panel) in _pages)
        {
            panel.Visible = key == page;
            if (key == page && panel.Tag is Action layout)
            {
                layout();
            }
        }

        foreach (var (key, btn) in _navButtons)
        {
            btn.IsActiveNav = key == page;
            btn.Invalidate();
        }
    }

    private void ApplyPresetAndRefresh(RobocopySettings preset)
    {
        preset.DarkMode = _settings.DarkMode;
        preset.PasteIntoSubfolder = _settings.PasteIntoSubfolder;
        preset.AlwaysConfirmPaste = _settings.AlwaysConfirmPaste;
        preset.ConfirmDestructive = _settings.ConfirmDestructive;
        _settings = preset;
        SyncControlsFromSettings();
        RefreshAllEvaluations();
    }

    private void ApplySafeDefaults()
    {
        var safe = RobocopySettings.CreateSafeCopyPreset();
        safe.DarkMode = _settings.DarkMode;
        _settings = safe;
        SyncControlsFromSettings();
        RefreshAllEvaluations();
    }

    private void RefreshAllEvaluations()
    {
        var t = AppTheme.Current;

        bool hasRealSrc = !string.IsNullOrWhiteSpace(_sourcePath);
        bool hasRealDst = !string.IsNullOrWhiteSpace(_destPath);
        bool hasBoth = hasRealSrc && hasRealDst;

        string previewSrc = hasRealSrc ? _sourcePath : @"C:\Source";
        string previewRawDst = hasRealDst ? _destPath : @"D:\Destination";
        bool isSingleFile = hasRealSrc && File.Exists(RobocopyCommandBuilder.NormalizeIncomingPath(_sourcePath));

        string resolvedDst = RobocopyCommandBuilder.ResolveEffectiveDestination(
            previewSrc,
            previewRawDst,
            _settings.PasteIntoSubfolder,
            isSingleFile);

        _chkPasteSubfolderQuick.Enabled = !isSingleFile;
        _lblResolvedDestQuick.Text = isSingleFile
            ? $"Target file: {Path.Combine(previewRawDst, Path.GetFileName(RobocopyCommandBuilder.NormalizeIncomingPath(previewSrc)))}"
            : $"Target folder: {resolvedDst}";

        var inv = RobocopyCommandBuilder.Build(previewSrc, resolvedDst, _settings, forceListOnly: false);
        _txtCommandPreview.Text = inv.DisplayCommand;

        var report = SafetyAnalyzer.Analyze(
            previewSrc,
            resolvedDst,
            _settings,
            isDryRun: _settings.ListOnly,
            requirePathsExist: hasBoth,
            pasteIntoSubfolder: _settings.PasteIntoSubfolder || isSingleFile);

        _headerBadge.SetState(
            report.Headline,
            t.ForLevelBg(report.Level),
            t.ForLevelFg(report.Level),
            t.ForLevelBorder(report.Level));

        // Update Quick Run Mode Cards selection
        _cardSafeCopy.IsSelected = !_settings.Mirror && !_settings.Purge && !_settings.MoveFiles && !_settings.MoveFilesAndDirs
                                   && _settings.CopySubdirectoriesIncludingEmpty && !_settings.ExcludeNewer && !_settings.ExcludeOlder;
        _cardSafeSync.IsSelected = !_settings.Mirror && !_settings.Purge && !_settings.MoveFiles && !_settings.MoveFilesAndDirs
                                   && _settings.CopySubdirectoriesIncludingEmpty && _settings.ExcludeNewer;
        _cardMirror.IsSelected = _settings.Mirror && !_settings.MoveFiles && !_settings.MoveFilesAndDirs;
        _cardMove.IsSelected = (_settings.MoveFiles || _settings.MoveFilesAndDirs) && !_settings.Mirror;
        _cardSafeCopy.Invalidate();
        _cardSafeSync.Invalidate();
        _cardMirror.Invalidate();
        _cardMove.Invalidate();

        // Inline custom copy flags validation
        if (_settings.UseCustomCopyFlags)
        {
            var errs = new List<string>();
            if (!RobocopyCommandBuilder.ValidateCopyFlags(_settings.CopyFlags, false, out string e1)) errs.Add(e1);
            if (!RobocopyCommandBuilder.ValidateCopyFlags(_settings.DirCopyFlags, true, out string e2)) errs.Add(e2);
            _lblCopyFlagsErr.Text = string.Join("  ", errs);
        }
        else
        {
            _lblCopyFlagsErr.Text = "";
        }

        // Quick Run Safety Summary Card
        Color cardBg = t.ForLevelBg(report.Level);
        _quickSafetyCard.CustomFill = cardBg;
        _quickSafetyCard.CustomBorder = t.ForLevelBorder(report.Level);
        _quickSafetyCard.LeftAccentColor = t.ForLevelFg(report.Level);
        _quickSafetyCard.Invalidate();

        _rtbQuickSafety.BackColor = cardBg;
        _rtbQuickSafety.Clear();
        if (report.Findings.Count == 0)
        {
            AppendQuickFinding(t.SafeFg, "SAFE", "No destructive flags or path issues detected.");
        }
        else
        {
            foreach (var f in report.Findings.OrderByDescending(x => x.Level))
            {
                string tag = f.Level switch
                {
                    SafetyLevel.Blocked => "BLOCKED",
                    SafetyLevel.Destructive => "DANGER",
                    SafetyLevel.Caution => "NOTE",
                    _ => "INFO"
                };
                AppendQuickFinding(t.ForLevelFg(f.Level), $"{tag}: {f.Title}", f.Detail);
            }
        }

        // Primary action button styling
        if (hasBoth && report.IsBlocked)
        {
            _btnRunTransfer.Style = ModernButtonStyle.Secondary;
            _btnRunTransfer.Text = "Blocked (Fix Issue)";
        }
        else if (report.DeletesDestination)
        {
            _btnRunTransfer.Style = ModernButtonStyle.Danger;
            _btnRunTransfer.Text = _settings.Mirror ? "Start Mirror..." : "Start Purge...";
        }
        else if (report.DeletesSource)
        {
            _btnRunTransfer.Style = ModernButtonStyle.Danger;
            _btnRunTransfer.Text = "Start Move...";
        }
        else
        {
            _btnRunTransfer.Style = ModernButtonStyle.Primary;
            _btnRunTransfer.Text = _settings.ListOnly ? "Run Dry Run (/L)" : "Start Safe Copy";
        }
        _btnRunTransfer.Invalidate();
    }

    private void AppendQuickFinding(Color color, string title, string detail)
    {
        var t = AppTheme.Current;
        _rtbQuickSafety.SelectionStart = _rtbQuickSafety.TextLength;
        _rtbQuickSafety.SelectionFont = AppTheme.FontBodyBold;
        _rtbQuickSafety.SelectionColor = color;
        _rtbQuickSafety.AppendText($"• {title}\n");
        _rtbQuickSafety.SelectionStart = _rtbQuickSafety.TextLength;
        _rtbQuickSafety.SelectionFont = AppTheme.FontSmall;
        _rtbQuickSafety.SelectionColor = t.TextPrimary;
        _rtbQuickSafety.AppendText($"  {detail}\n\n");
    }

    private void LaunchTransferFromGui(bool dryRun)
    {
        string src = RobocopyCommandBuilder.NormalizeIncomingPath(_sourcePath);
        string rawDst = RobocopyCommandBuilder.NormalizeIncomingPath(_destPath);

        if (string.IsNullOrEmpty(src) || string.IsNullOrEmpty(rawDst))
        {
            SwitchPage(NavPage.QuickRun);
            MessageBox.Show(this, "Please select both a Source and a Destination on the Quick Run page first.", "Paths Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        bool isSingleFile = File.Exists(src);
        string resolvedDst = RobocopyCommandBuilder.ResolveEffectiveDestination(src, rawDst, _settings.PasteIntoSubfolder, isSingleFile);

        var checkReport = SafetyAnalyzer.Analyze(
            src,
            resolvedDst,
            _settings,
            isDryRun: dryRun,
            requirePathsExist: true,
            pasteIntoSubfolder: _settings.PasteIntoSubfolder || isSingleFile);

        if (checkReport.IsBlocked)
        {
            string msgs = string.Join("\n\n", checkReport.Findings.Where(f => f.Level == SafetyLevel.Blocked).Select(f => $"• {f.Title}\n  {f.Detail}"));
            MessageBox.Show(this, msgs, "Operation Blocked for Safety", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (dryRun)
        {
            var inv = RobocopyCommandBuilder.Build(src, resolvedDst, _settings, forceListOnly: true, ensureVerboseListForPreview: true);
            using var preview = new TransferForm(inv, _settings, src, rawDst, _settings.PasteIntoSubfolder);
            preview.ShowDialog(this);
            return;
        }

        // Always confirm before real transfers so users see exact resolved destination & any warnings.
        using var confirm = new PasteConfirmForm(src, rawDst, _settings, _settings.PasteIntoSubfolder, isFromDryRun: false);
        var result = confirm.ShowDialog(this);
        if (result == DialogResult.OK)
        {
            var inv = RobocopyCommandBuilder.Build(
                src,
                confirm.ResolvedDestination,
                confirm.SelectedSettings,
                forceListOnly: confirm.RunAsDryRun,
                ensureVerboseListForPreview: confirm.RunAsDryRun);

            using var transfer = new TransferForm(inv, confirm.SelectedSettings, src, rawDst, confirm.PasteIntoSubfolder);
            transfer.ShowDialog(this);
        }
    }

    private void SaveDefaultWithConfirmation()
    {
        if (_settings.HasDestructiveFlags)
        {
            var res = MessageBox.Show(
                this,
                "Your current settings include a DESTRUCTIVE flag (/MIR, /PURGE, /MOV, or /MOVE) that can permanently delete files!\n\nAre you sure you want to save this as your default Explorer paste preset?\n(You will still get a safety confirmation prompt before any deletion runs.)",
                "Warning: Destructive Default Preset",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);

            if (res != DialogResult.Yes) return;
        }

        try
        {
            PresetStore.SaveDefault(_settings);
            _showLegacyWarningBanner = false;
            _legacyBanner.Visible = false;
            MessageBox.Show(this, "Default preset saved!", "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to save default preset:\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void SavePresetDialog()
    {
        PresetStore.EnsureDirectories();
        using var sfd = new SaveFileDialog
        {
            Title = "Save Robocopy Preset",
            Filter = "JSON files (*.json)|*.json",
            FileName = "my-preset.json",
            InitialDirectory = PresetStore.PresetsDirectory
        };
        if (sfd.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                PresetStore.SaveToFile(sfd.FileName, _settings);
                RefreshNamedPresetsList();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to save preset:\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private void LoadPresetDialog()
    {
        PresetStore.EnsureDirectories();
        using var ofd = new OpenFileDialog
        {
            Title = "Load Robocopy Preset",
            Filter = "JSON files (*.json)|*.json",
            InitialDirectory = PresetStore.PresetsDirectory
        };
        if (ofd.ShowDialog(this) == DialogResult.OK)
        {
            LoadPresetFromPath(ofd.FileName);
        }
    }

    private void LoadSelectedNamedPreset()
    {
        if (_lstNamedPresets.SelectedItem is PresetItem item)
        {
            LoadPresetFromPath(item.FullPath);
        }
    }

    private void LoadPresetFromPath(string path)
    {
        var load = PresetStore.LoadFromFile(path);
        if (!string.IsNullOrEmpty(load.ErrorMessage))
        {
            MessageBox.Show(this, $"Failed to load preset:\n{load.ErrorMessage}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        _settings = load.Settings;
        bool themeChanged = _settings.DarkMode != AppTheme.Current.IsDark;
        if (themeChanged)
        {
            RebuildTheme();
        }
        else
        {
            SyncControlsFromSettings();
            RefreshAllEvaluations();
        }
    }

    private void RefreshNamedPresetsList()
    {
        if (_lstNamedPresets == null) return;
        _lstNamedPresets.Items.Clear();
        foreach (string file in PresetStore.ListNamedPresets())
        {
            _lstNamedPresets.Items.Add(new PresetItem(Path.GetFileNameWithoutExtension(file), file));
        }
    }

    private void RefreshContextMenuStatus()
    {
        if (_lblMenuStatus == null) return;
        var s = ContextMenuManager.GetStatus();
        string userState = s.PerUserInstalled
            ? (s.PerUserMatchesCurrent ? "Installed (matches this exe)" : $"Installed (points to: {s.PerUserExePath})")
            : "Not installed";
        string allState = s.AllUsersInstalled
            ? (s.AllUsersMatchesCurrent ? "Installed (matches this exe)" : $"Installed (points to: {s.AllUsersExePath})")
            : "Not installed";

        _lblMenuStatus.Text =
            $"Current exe: {s.CurrentExePath}\n" +
            $"• Current User (HKCU): {userState}\n" +
            $"• All Users (HKLM):    {allState}";
    }

    private void BrowseFolder(Action<string> onSelected)
    {
        using var fbd = new FolderBrowserDialog { UseDescriptionForTitle = true, Description = "Select Folder" };
        if (fbd.ShowDialog(this) == DialogResult.OK)
        {
            onSelected(fbd.SelectedPath);
        }
    }

    private void BrowseFile(Action<string> onSelected)
    {
        using var ofd = new OpenFileDialog { Title = "Select Source File" };
        if (ofd.ShowDialog(this) == DialogResult.OK)
        {
            onSelected(ofd.FileName);
        }
    }

    private sealed record PresetItem(string Name, string FullPath)
    {
        public override string ToString() => Name;
    }
}

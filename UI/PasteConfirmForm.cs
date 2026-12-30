using System.Drawing;
using RobocopyGUI.Core;

namespace RobocopyGUI.UI;

public sealed class PasteConfirmForm : Form
{
    private readonly string _sourcePath;
    private readonly string _rawDestination;
    private readonly RobocopySettings _savedSettings;
    private readonly bool _isFromDryRun;

    private RobocopySettings _activeSettings;
    private bool _pasteIntoSubfolder;
    private bool _isSingleFile;
    private SafetyReport _currentReport = null!;
    private RobocopyInvocation _currentInvocation = null!;

    private StatusBadge _badge = null!;
    private Label _lblResolvedDest = null!;
    private CheckBox _chkSubfolder = null!;
    private ModernButton _btnModeSafe = null!;
    private ModernButton _btnModeSaved = null!;
    private CardPanel _findingsCard = null!;
    private RichTextBox _rtbFindings = null!;
    private TextBox _txtCommand = null!;
    private CheckBox _chkAck = null!;
    private ModernButton _btnExecute = null!;
    private ModernButton _btnDryRun = null!;
    private ModernButton _btnEditFull = null!;

    public RobocopySettings SelectedSettings => _activeSettings.Clone();
    public string ResolvedDestination { get; private set; } = string.Empty;
    public bool PasteIntoSubfolder => _pasteIntoSubfolder;
    public bool RunAsDryRun { get; private set; }

    public PasteConfirmForm(
        string sourcePath,
        string rawDestination,
        RobocopySettings settings,
        bool initialPasteIntoSubfolder = true,
        bool isFromDryRun = false)
    {
        _sourcePath = RobocopyCommandBuilder.NormalizeIncomingPath(sourcePath);
        _rawDestination = RobocopyCommandBuilder.NormalizeIncomingPath(rawDestination);
        _savedSettings = settings.Clone();
        _activeSettings = settings.Clone();
        _isSingleFile = File.Exists(_sourcePath);
        _pasteIntoSubfolder = !_isSingleFile && initialPasteIntoSubfolder;
        _isFromDryRun = isFromDryRun;

        InitializeUi();
        RefreshEvaluation();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        AppTheme.ApplyWindowChrome(this, AppTheme.Current.IsDark);
    }

    private void InitializeUi()
    {
        var t = AppTheme.Current;

        Text = _isFromDryRun ? "Confirm Real Transfer — Robocopy GUI" : "Confirm Robocopy Operation";
        Icon = AppIconProvider.GetAppIcon();
        BackColor = t.WindowBg;
        ForeColor = t.TextPrimary;
        Font = AppTheme.FontBody;
        StartPosition = FormStartPosition.CenterScreen;
        MinimizeBox = false;
        MaximizeBox = false;
        MinimumSize = new Size(700, 560);
        Size = new Size(780, 650);

        var gradient = new GradientBar { Dock = DockStyle.Top };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            Padding = new Padding(18, 12, 18, 14),
            BackColor = t.WindowBg
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Header
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Paths card
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Mode switch bar
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // Safety findings
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Command + ack
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48)); // Buttons

        // --- Header ---
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 10),
            BackColor = t.WindowBg
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var titleStack = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, BackColor = t.WindowBg };
        var pic = new PictureBox { Image = AppIconProvider.GetLogoImage(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(34, 34), Margin = new Padding(0, 2, 10, 0) };
        var textCol = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, BackColor = t.WindowBg };
        textCol.Controls.Add(new Label
        {
            Text = _isFromDryRun ? "Ready to run this transfer for real?" : "Review before running Robocopy",
            Font = AppTheme.FontHeading,
            ForeColor = t.TextPrimary,
            AutoSize = true,
            Margin = new Padding(0)
        });
        textCol.Controls.Add(new Label
        {
            Text = "Check the exact source, destination, and safety warnings below.",
            Font = AppTheme.FontSmall,
            ForeColor = t.TextSecondary,
            AutoSize = true,
            Margin = new Padding(0, 2, 0, 0)
        });
        titleStack.Controls.AddRange([pic, textCol]);

        _badge = new StatusBadge { Size = new Size(270, 30), Anchor = AnchorStyles.Right, Margin = new Padding(8, 4, 0, 0) };
        header.Controls.Add(titleStack, 0, 0);
        header.Controls.Add(_badge, 1, 0);

        // --- Paths Card ---
        var pathsCard = new CardPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14, 12, 14, 12),
            Margin = new Padding(0, 0, 0, 10),
            LeftAccentColor = t.Accent
        };

        var pathsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 3,
            BackColor = Color.Transparent
        };
        pathsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        pathsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        pathsLayout.Controls.Add(new Label
        {
            Text = _isSingleFile ? "FROM (File)" : "FROM (Folder)",
            Font = AppTheme.FontSmallBold,
            ForeColor = t.TextMuted,
            AutoSize = true,
            Margin = new Padding(0, 2, 8, 6),
            BackColor = Color.Transparent
        }, 0, 0);
        pathsLayout.Controls.Add(new Label
        {
            Text = string.IsNullOrEmpty(_sourcePath) ? "(none)" : _sourcePath,
            Font = AppTheme.FontBodyBold,
            ForeColor = t.TextPrimary,
            AutoSize = true,
            MaximumSize = new Size(590, 0),
            Margin = new Padding(0, 0, 0, 6),
            BackColor = Color.Transparent
        }, 1, 0);

        pathsLayout.Controls.Add(new Label
        {
            Text = "TO (Exact)",
            Font = AppTheme.FontSmallBold,
            ForeColor = t.TextMuted,
            AutoSize = true,
            Margin = new Padding(0, 2, 8, 4),
            BackColor = Color.Transparent
        }, 0, 1);

        _lblResolvedDest = new Label
        {
            Text = _rawDestination,
            Font = AppTheme.FontBodyBold,
            ForeColor = t.Accent,
            AutoSize = true,
            MaximumSize = new Size(590, 0),
            Margin = new Padding(0, 0, 0, 4),
            BackColor = Color.Transparent
        };
        pathsLayout.Controls.Add(_lblResolvedDest, 1, 1);

        string folderName = RobocopyCommandBuilder.GetFolderDisplayName(_sourcePath);
        _chkSubfolder = new CheckBox
        {
            Text = _isSingleFile
                ? "Single file copy — file will be placed inside the destination folder (sibling files are never touched)."
                : $"Create subfolder \"{folderName}\" inside destination (RECOMMENDED — prevents overwriting or deleting unrelated files)",
            Checked = _pasteIntoSubfolder,
            Enabled = !_isSingleFile,
            AutoSize = true,
            Font = AppTheme.FontSmallBold,
            ForeColor = t.TextSecondary,
            Margin = new Padding(0, 4, 0, 0),
            BackColor = Color.Transparent
        };
        _chkSubfolder.CheckedChanged += (_, _) =>
        {
            _pasteIntoSubfolder = _chkSubfolder.Checked;
            RefreshEvaluation();
        };
        pathsLayout.Controls.Add(_chkSubfolder, 0, 2);
        pathsLayout.SetColumnSpan(_chkSubfolder, 2);

        pathsCard.Controls.Add(pathsLayout);

        // --- Quick Mode Switcher ---
        var modeBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0, 0, 0, 10),
            BackColor = t.WindowBg
        };
        modeBar.Controls.Add(new Label
        {
            Text = "Preset mode:",
            Font = AppTheme.FontSmallBold,
            ForeColor = t.TextSecondary,
            AutoSize = true,
            Margin = new Padding(0, 7, 8, 0)
        });

        _btnModeSafe = new ModernButton
        {
            Text = "Safe Copy (No Delete)",
            Size = new Size(162, 30),
            CornerRadius = 6,
            Font = AppTheme.FontSmallBold,
            Margin = new Padding(0, 0, 8, 0)
        };
        _btnModeSafe.Click += (_, _) =>
        {
            _activeSettings = RobocopySettings.CreateSafeCopyPreset();
            _activeSettings.PasteIntoSubfolder = _pasteIntoSubfolder;
            _activeSettings.DarkMode = _savedSettings.DarkMode;
            _chkAck.Checked = false;
            RefreshEvaluation();
        };

        _btnModeSaved = new ModernButton
        {
            Text = _savedSettings.HasDestructiveFlags ? "Saved Preset (Destructive!)" : "Saved Default Preset",
            Size = new Size(192, 30),
            CornerRadius = 6,
            Font = AppTheme.FontSmallBold,
            Margin = new Padding(0, 0, 8, 0)
        };
        _btnModeSaved.Click += (_, _) =>
        {
            _activeSettings = _savedSettings.Clone();
            _activeSettings.ListOnly = false;
            _chkAck.Checked = false;
            RefreshEvaluation();
        };

        modeBar.Controls.AddRange([_btnModeSafe, _btnModeSaved]);

        // --- Safety Findings ---
        _findingsCard = new CardPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(0, 0, 0, 10)
        };

        _rtbFindings = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            Font = AppTheme.FontBody,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            DetectUrls = false
        };
        _findingsCard.Controls.Add(_rtbFindings);

        // --- Command Preview + Destructive Ack ---
        var cmdAndAck = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 8),
            BackColor = t.WindowBg
        };

        cmdAndAck.Controls.Add(new Label
        {
            Text = "Exact command that will execute (direct robocopy.exe — no cmd.exe shell injection):",
            Font = AppTheme.FontSmallBold,
            ForeColor = t.TextSecondary,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 4)
        }, 0, 0);

        _txtCommand = new TextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            Multiline = false,
            Height = 28,
            Font = AppTheme.FontMono,
            BackColor = t.CodeBg,
            ForeColor = t.CodeText,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 0, 0, 8)
        };
        cmdAndAck.Controls.Add(_txtCommand, 0, 1);

        _chkAck = new CheckBox
        {
            Text = "I understand that files listed above will be PERMANENTLY deleted (not sent to the Recycle Bin).",
            AutoSize = true,
            Font = AppTheme.FontBodyBold,
            ForeColor = t.DangerFg,
            Visible = false,
            Margin = new Padding(2, 2, 0, 2)
        };
        _chkAck.CheckedChanged += (_, _) => UpdateExecuteButtonState();
        cmdAndAck.Controls.Add(_chkAck, 0, 2);

        // --- Bottom Buttons ---
        var btnBar = new Panel { Dock = DockStyle.Fill, BackColor = t.WindowBg };

        var leftFlow = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false, Padding = new Padding(0, 6, 0, 0), BackColor = t.WindowBg };
        _btnDryRun = new ModernButton
        {
            Text = "Dry Run (Preview /L)",
            Size = new Size(154, 36),
            Style = ModernButtonStyle.Secondary,
            Margin = new Padding(0, 0, 8, 0)
        };
        _btnDryRun.Click += (_, _) =>
        {
            RunAsDryRun = true;
            DialogResult = DialogResult.OK;
            Close();
        };

        _btnEditFull = new ModernButton
        {
            Text = "Edit Options...",
            Size = new Size(122, 36),
            Style = ModernButtonStyle.Ghost,
            Margin = new Padding(0)
        };
        _btnEditFull.Click += (_, _) =>
        {
            DialogResult = DialogResult.Retry; // Signal MainForm opening
            Close();
        };
        leftFlow.Controls.AddRange([_btnDryRun, _btnEditFull]);

        var rightFlow = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0, 6, 0, 0), BackColor = t.WindowBg };

        _btnExecute = new ModernButton
        {
            Text = "Start Copy",
            Size = new Size(176, 36),
            Style = ModernButtonStyle.Primary,
            Margin = new Padding(8, 0, 0, 0)
        };
        _btnExecute.Click += (_, _) =>
        {
            if (_currentReport.IsBlocked) return;
            if (_currentReport.RequiresDestructiveAck && !_chkAck.Checked) return;
            RunAsDryRun = false;
            DialogResult = DialogResult.OK;
            Close();
        };

        var btnCancel = new ModernButton
        {
            Text = "Cancel",
            Size = new Size(92, 36),
            Style = ModernButtonStyle.Secondary,
            Margin = new Padding(0)
        };
        btnCancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        CancelButton = btnCancel;
        rightFlow.Controls.AddRange([_btnExecute, btnCancel]);

        btnBar.Controls.Add(leftFlow);
        btnBar.Controls.Add(rightFlow);

        root.Controls.Add(header, 0, 0);
        root.Controls.Add(pathsCard, 0, 1);
        root.Controls.Add(modeBar, 0, 2);
        root.Controls.Add(_findingsCard, 0, 3);
        root.Controls.Add(cmdAndAck, 0, 4);
        root.Controls.Add(btnBar, 0, 5);

        Controls.Add(root);
        Controls.Add(gradient);
    }

    private void RefreshEvaluation()
    {
        var t = AppTheme.Current;

        ResolvedDestination = RobocopyCommandBuilder.ResolveEffectiveDestination(
            _sourcePath,
            _rawDestination,
            _pasteIntoSubfolder,
            _isSingleFile);

        _lblResolvedDest.Text = string.IsNullOrEmpty(ResolvedDestination) ? "(none)" : ResolvedDestination;

        _currentReport = SafetyAnalyzer.Analyze(
            _sourcePath,
            ResolvedDestination,
            _activeSettings,
            isDryRun: false,
            requirePathsExist: true,
            pasteIntoSubfolder: _pasteIntoSubfolder || _isSingleFile);

        _currentInvocation = RobocopyCommandBuilder.Build(
            _sourcePath,
            ResolvedDestination,
            _activeSettings,
            forceListOnly: false);

        _txtCommand.Text = _currentInvocation.DisplayCommand;

        // Badge
        _badge.SetState(
            _currentReport.Headline,
            t.ForLevelBg(_currentReport.Level),
            t.ForLevelFg(_currentReport.Level),
            t.ForLevelBorder(_currentReport.Level));

        // Mode switcher highlight
        bool usingSafe = !_activeSettings.HasDestructiveFlags && !_savedSettings.HasDestructiveFlags
            ? false
            : !_activeSettings.HasDestructiveFlags;

        _btnModeSafe.Style = usingSafe ? ModernButtonStyle.Success : ModernButtonStyle.Secondary;
        _btnModeSaved.Style = !usingSafe
            ? (_savedSettings.HasDestructiveFlags ? ModernButtonStyle.Danger : ModernButtonStyle.Primary)
            : ModernButtonStyle.Secondary;
        _btnModeSafe.Invalidate();
        _btnModeSaved.Invalidate();

        // Findings card tint
        Color cardBg = t.ForLevelBg(_currentReport.Level);
        Color cardBorder = t.ForLevelBorder(_currentReport.Level);
        _findingsCard.CustomFill = cardBg;
        _findingsCard.CustomBorder = cardBorder;
        _findingsCard.LeftAccentColor = t.ForLevelFg(_currentReport.Level);
        _findingsCard.Invalidate();

        _rtbFindings.BackColor = cardBg;
        _rtbFindings.Clear();

        if (_currentReport.Findings.Count == 0 && _currentInvocation.AutoAdjustedNotes.Count == 0)
        {
            AppendFinding(t.SafeFg, "SAFE TO COPY", "No deletion flags or path hazards were detected.");
        }
        else
        {
            foreach (var f in _currentReport.Findings.OrderByDescending(x => x.Level))
            {
                string tag = f.Level switch
                {
                    SafetyLevel.Blocked => "BLOCKED",
                    SafetyLevel.Destructive => "DANGER",
                    SafetyLevel.Caution => "NOTE",
                    _ => "INFO"
                };
                AppendFinding(t.ForLevelFg(f.Level), $"{tag}: {f.Title}", f.Detail);
            }

            foreach (string adj in _currentInvocation.AutoAdjustedNotes)
            {
                AppendFinding(t.Accent, "AUTO-ADJUSTED", adj);
            }
        }

        _chkAck.Visible = _currentReport.RequiresDestructiveAck;
        if (_currentReport.RequiresDestructiveAck)
        {
            _chkAck.Text = _currentReport.DeletesDestination && _currentReport.DeletesSource
                ? "I understand BOTH destination and source files may be permanently deleted."
                : _currentReport.DeletesDestination
                    ? $"I understand extra files inside \"{ResolvedDestination}\" will be PERMANENTLY deleted."
                    : "I understand source files will be deleted after copying to the destination.";
        }

        _btnDryRun.Enabled = !_currentReport.IsBlocked;
        UpdateExecuteButtonState();
    }

    private void AppendFinding(Color color, string title, string detail)
    {
        var t = AppTheme.Current;
        _rtbFindings.SelectionStart = _rtbFindings.TextLength;
        _rtbFindings.SelectionFont = AppTheme.FontBodyBold;
        _rtbFindings.SelectionColor = color;
        _rtbFindings.AppendText($"• {title}\n");

        _rtbFindings.SelectionStart = _rtbFindings.TextLength;
        _rtbFindings.SelectionFont = AppTheme.FontSmall;
        _rtbFindings.SelectionColor = t.TextPrimary;
        _rtbFindings.AppendText($"  {detail}\n\n");
    }

    private void UpdateExecuteButtonState()
    {
        if (_currentReport.IsBlocked)
        {
            _btnExecute.Enabled = false;
            _btnExecute.Style = ModernButtonStyle.Secondary;
            _btnExecute.Text = "Blocked (Unsafe)";
        }
        else if (_currentReport.DeletesDestination)
        {
            _btnExecute.Enabled = !_currentReport.RequiresDestructiveAck || _chkAck.Checked;
            _btnExecute.Style = ModernButtonStyle.Danger;
            _btnExecute.Text = _activeSettings.Mirror ? "Start Mirror (Deletes!)" : "Start Purge (Deletes!)";
        }
        else if (_currentReport.DeletesSource)
        {
            _btnExecute.Enabled = !_currentReport.RequiresDestructiveAck || _chkAck.Checked;
            _btnExecute.Style = ModernButtonStyle.Danger;
            _btnExecute.Text = "Start Move (Deletes!)";
        }
        else
        {
            _btnExecute.Enabled = true;
            _btnExecute.Style = ModernButtonStyle.Primary;
            _btnExecute.Text = _activeSettings.ListOnly ? "Run Dry Run (/L)" : "Start Safe Copy";
        }

        _btnExecute.Invalidate();
    }
}

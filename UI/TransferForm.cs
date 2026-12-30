using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Text;
using RobocopyGUI.Core;

namespace RobocopyGUI.UI;

public sealed class TransferForm : Form
{
    private const int MaxDisplayedLines = 15_000;

    private readonly RobocopyInvocation _invocation;
    private readonly RobocopySettings _settings;
    private readonly string _originalSource;
    private readonly string _originalRawDestination;
    private readonly bool _pasteIntoSubfolder;
    private readonly RobocopyOutputParser _parser = new();

    private readonly ConcurrentQueue<(string Line, OutputLineKind Kind)> _incomingQueue = new();
    private readonly List<(string Line, OutputLineKind Kind)> _allLines = new();
    private readonly StringBuilder _fullLogBuffer = new();
    private readonly System.Windows.Forms.Timer _uiTimer = new() { Interval = 65 };
    private readonly Stopwatch _stopwatch = new();

    private Process? _process;
    private bool _isRunning;
    private bool _userCancelled;
    private bool _truncatedNoticeShown;
    private int _displayedLines;
    private OutputLineKind? _activeFilter; // null = All

    private Label _lblStatusTitle = null!;
    private Label _lblStatusDetail = null!;
    private CardPanel _statusCard = null!;
    private ProgressBar _progressBar = null!;
    private Label _lblElapsed = null!;
    private Label _lblCopiedVal = null!;
    private Label _lblSkippedVal = null!;
    private Label _lblExtrasVal = null!;
    private Label _lblErrorsVal = null!;
    private RichTextBox _rtbLog = null!;
    private ModernButton _btnFilterAll = null!;
    private ModernButton _btnFilterCopied = null!;
    private ModernButton _btnFilterExtras = null!;
    private ModernButton _btnFilterErrors = null!;
    private ModernButton _btnRunForReal = null!;
    private ModernButton _btnOpenDest = null!;
    private ModernButton _btnOpenLog = null!;
    private ModernButton _btnCopyLog = null!;
    private ModernButton _btnCancelClose = null!;

    public TransferForm(
        RobocopyInvocation invocation,
        RobocopySettings settings,
        string originalSource,
        string originalRawDestination,
        bool pasteIntoSubfolder)
    {
        _invocation = invocation;
        _settings = settings.Clone();
        _originalSource = originalSource;
        _originalRawDestination = originalRawDestination;
        _pasteIntoSubfolder = pasteIntoSubfolder;

        InitializeUi();
        _uiTimer.Tick += (_, _) => FlushQueueAndUpdateStats();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        AppTheme.ApplyWindowChrome(this, AppTheme.Current.IsDark);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ActiveControl = _btnCancelClose;
        StartRobocopy();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_isRunning)
        {
            var res = MessageBox.Show(
                this,
                "Robocopy is still running. Do you want to stop the transfer and close this window?",
                "Transfer In Progress",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);

            if (res != DialogResult.Yes)
            {
                e.Cancel = true;
                return;
            }

            CancelProcess();
        }

        _uiTimer.Stop();
        _uiTimer.Dispose();
        base.OnFormClosing(e);
    }

    private void InitializeUi()
    {
        var t = AppTheme.Current;

        Text = _invocation.IsDryRun ? "Robocopy GUI — Dry Run Preview (/L)" : "Robocopy GUI — Live Transfer";
        Icon = AppIconProvider.GetAppIcon();
        BackColor = t.WindowBg;
        ForeColor = t.TextPrimary;
        Font = AppTheme.FontBody;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(820, 560);
        Size = new Size(980, 680);

        var gradient = new GradientBar { Dock = DockStyle.Top };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(16, 12, 16, 14),
            BackColor = t.WindowBg
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Status card
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76)); // Stat cards
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Command + Filters
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // Log viewer
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48)); // Bottom buttons

        // --- Status Card ---
        _statusCard = new CardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 10),
            Padding = new Padding(16, 12, 16, 12),
            LeftAccentColor = _invocation.IsDryRun ? t.Accent : t.SafeFg
        };

        var statusLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = Color.Transparent
        };
        statusLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        statusLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _lblStatusTitle = new Label
        {
            Text = _invocation.IsDryRun ? "Running Dry Run Preview (no files will be modified)..." : "Running Robocopy transfer...",
            Font = AppTheme.FontHeading,
            ForeColor = t.TextPrimary,
            AutoSize = true,
            Margin = new Padding(0, 0, 8, 2),
            BackColor = Color.Transparent
        };

        _lblElapsed = new Label
        {
            Text = "00:00",
            Font = AppTheme.FontMono,
            ForeColor = t.TextMuted,
            AutoSize = true,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(8, 2, 0, 0),
            BackColor = Color.Transparent
        };

        _lblStatusDetail = new Label
        {
            Text = $"{(_invocation.IsSingleFile ? "File" : "Folder")}: {_originalSource}  ->  {_invocation.DestinationDirectory}",
            Font = AppTheme.FontSmall,
            ForeColor = t.TextSecondary,
            AutoSize = true,
            MaximumSize = new Size(880, 0),
            Margin = new Padding(0, 0, 0, 8),
            BackColor = Color.Transparent
        };

        _progressBar = new ProgressBar
        {
            Dock = DockStyle.Top,
            Height = 6,
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 28
        };

        statusLayout.Controls.Add(_lblStatusTitle, 0, 0);
        statusLayout.Controls.Add(_lblElapsed, 1, 0);
        statusLayout.Controls.Add(_lblStatusDetail, 0, 1);
        statusLayout.SetColumnSpan(_lblStatusDetail, 2);

        _statusCard.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6, BackColor = Color.Transparent });
        _statusCard.Controls.Add(_progressBar);
        _statusCard.Controls.Add(statusLayout);

        // --- Stat Cards ---
        var statsGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 10),
            BackColor = t.WindowBg
        };
        for (int i = 0; i < 4; i++)
        {
            statsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        }

        statsGrid.Controls.Add(BuildStatCard("Copied / Would Copy", t.Accent, out _lblCopiedVal), 0, 0);
        statsGrid.Controls.Add(BuildStatCard("Skipped", t.TextMuted, out _lblSkippedVal), 1, 0);
        statsGrid.Controls.Add(BuildStatCard(_invocation.IsDryRun ? "Extras (Would Delete)" : "Extras / Deleted", t.DangerFg, out _lblExtrasVal), 2, 0);
        statsGrid.Controls.Add(BuildStatCard("Errors / Failed", t.DangerFg, out _lblErrorsVal), 3, 0);

        // --- Command + Filters ---
        var midPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 8),
            BackColor = t.WindowBg
        };
        midPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        midPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var txtCmd = new TextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            TabStop = false,
            Text = _invocation.DisplayCommand,
            Font = AppTheme.FontMono,
            BackColor = t.CodeBg,
            ForeColor = t.CodeText,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 0, 0, 8)
        };
        midPanel.Controls.Add(txtCmd, 0, 0);
        midPanel.SetColumnSpan(txtCmd, 2);

        var filterFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0),
            BackColor = t.WindowBg
        };

        var lblFilter = new Label
        {
            Text = "Filter log:",
            Font = AppTheme.FontSmallBold,
            ForeColor = t.TextSecondary,
            AutoSize = true,
            Margin = new Padding(0, 7, 6, 0)
        };

        _btnFilterAll = CreateFilterButton("All", null);
        _btnFilterCopied = CreateFilterButton("Copied", OutputLineKind.Copied);
        _btnFilterExtras = CreateFilterButton("Extras / Deleted", OutputLineKind.Extra);
        _btnFilterErrors = CreateFilterButton("Errors", OutputLineKind.Error);

        filterFlow.Controls.AddRange([lblFilter, _btnFilterAll, _btnFilterCopied, _btnFilterExtras, _btnFilterErrors]);
        midPanel.Controls.Add(filterFlow, 0, 1);

        var lblLegend = new Label
        {
            Text = _invocation.AutoAdjustedNotes.Count > 0
                ? string.Join(" • ", _invocation.AutoAdjustedNotes)
                : (_invocation.IsDryRun ? "Tip: Check 'Extras / Deleted' to verify nothing unexpected would be removed." : ""),
            Font = AppTheme.FontSmall,
            ForeColor = t.CautionFg,
            AutoSize = true,
            MaximumSize = new Size(460, 0),
            Anchor = AnchorStyles.Right,
            Margin = new Padding(8, 6, 0, 0)
        };
        midPanel.Controls.Add(lblLegend, 1, 1);

        // --- Log Viewer ---
        var logCard = new CardPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(8),
            Margin = new Padding(0, 0, 0, 10),
            CustomFill = t.CodeBg,
            CustomBorder = t.BorderStrong
        };

        _rtbLog = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            WordWrap = false,
            BorderStyle = BorderStyle.None,
            BackColor = t.CodeBg,
            ForeColor = t.CodeText,
            Font = AppTheme.FontMono,
            DetectUrls = false,
            HideSelection = false
        };
        logCard.Controls.Add(_rtbLog);

        // --- Bottom Buttons ---
        var bottomBar = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = t.WindowBg,
            Margin = new Padding(0)
        };

        var leftBtns = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            WrapContents = false,
            BackColor = t.WindowBg,
            Padding = new Padding(0, 6, 0, 0)
        };

        _btnCopyLog = new ModernButton { Text = "Copy Log", Size = new Size(96, 34), Style = ModernButtonStyle.Secondary, Margin = new Padding(0, 0, 8, 0) };
        _btnCopyLog.Click += (_, _) =>
        {
            if (_fullLogBuffer.Length > 0)
            {
                Clipboard.SetText(_fullLogBuffer.ToString());
                _btnCopyLog.Text = "Copied!";
                var resetTimer = new System.Windows.Forms.Timer { Interval = 1400 };
                resetTimer.Tick += (_, _) => { _btnCopyLog.Text = "Copy Log"; resetTimer.Stop(); resetTimer.Dispose(); };
                resetTimer.Start();
            }
        };

        _btnOpenLog = new ModernButton { Text = "Open Log File", Size = new Size(116, 34), Style = ModernButtonStyle.Secondary, Enabled = false, Margin = new Padding(0, 0, 8, 0) };
        _btnOpenLog.Click += (_, _) => OpenPathIfExists(_settings.LogFile);

        _btnOpenDest = new ModernButton { Text = "Open Destination", Size = new Size(134, 34), Style = ModernButtonStyle.Secondary, Margin = new Padding(0, 0, 8, 0) };
        _btnOpenDest.Click += (_, _) => OpenPathIfExists(_invocation.DestinationDirectory);

        leftBtns.Controls.AddRange([_btnCopyLog, _btnOpenLog, _btnOpenDest]);

        var rightBtns = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = t.WindowBg,
            Padding = new Padding(0, 6, 0, 0)
        };

        _btnCancelClose = new ModernButton { Text = "Stop Transfer", Size = new Size(124, 34), Style = ModernButtonStyle.Danger, Margin = new Padding(8, 0, 0, 0) };
        _btnCancelClose.Click += (_, _) =>
        {
            if (_isRunning)
            {
                CancelProcess();
            }
            else
            {
                Close();
            }
        };

        _btnRunForReal = new ModernButton
        {
            Text = "Run For Real...",
            Size = new Size(132, 34),
            Style = _settings.HasDestructiveFlags ? ModernButtonStyle.Danger : ModernButtonStyle.Primary,
            Visible = false,
            Margin = new Padding(0, 0, 0, 0)
        };
        _btnRunForReal.Click += BtnRunForReal_Click;

        rightBtns.Controls.AddRange([_btnCancelClose, _btnRunForReal]);

        bottomBar.Controls.Add(leftBtns);
        bottomBar.Controls.Add(rightBtns);

        root.Controls.Add(_statusCard, 0, 0);
        root.Controls.Add(statsGrid, 0, 1);
        root.Controls.Add(midPanel, 0, 2);
        root.Controls.Add(logCard, 0, 3);
        root.Controls.Add(bottomBar, 0, 4);

        Controls.Add(root);
        Controls.Add(gradient);

        UpdateFilterButtonStyles();
    }

    private CardPanel BuildStatCard(string title, Color valueColor, out Label valueLabel)
    {
        var t = AppTheme.Current;
        var card = new CardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 8, 0),
            Padding = new Padding(14, 8, 14, 8)
        };

        var lblTitle = new Label
        {
            Text = title,
            Font = AppTheme.FontSmallBold,
            ForeColor = t.TextSecondary,
            Dock = DockStyle.Top,
            Height = 18,
            BackColor = Color.Transparent
        };

        valueLabel = new Label
        {
            Text = "0",
            Font = new Font("Segoe UI Semibold", 16f, FontStyle.Bold),
            ForeColor = valueColor,
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent
        };

        card.Controls.Add(valueLabel);
        card.Controls.Add(lblTitle);
        return card;
    }

    private ModernButton CreateFilterButton(string text, OutputLineKind? filter)
    {
        var btn = new ModernButton
        {
            Text = text,
            Size = new Size(text.Length * 7 + 28, 28),
            CornerRadius = 14,
            Font = AppTheme.FontSmallBold,
            Margin = new Padding(0, 0, 6, 0)
        };
        btn.Click += (_, _) =>
        {
            _activeFilter = filter;
            UpdateFilterButtonStyles();
            RebuildFilteredLog();
        };
        return btn;
    }

    private void UpdateFilterButtonStyles()
    {
        SetFilterBtn(_btnFilterAll, _activeFilter == null);
        SetFilterBtn(_btnFilterCopied, _activeFilter == OutputLineKind.Copied);
        SetFilterBtn(_btnFilterExtras, _activeFilter == OutputLineKind.Extra);
        SetFilterBtn(_btnFilterErrors, _activeFilter == OutputLineKind.Error);
    }

    private static void SetFilterBtn(ModernButton btn, bool active)
    {
        btn.Style = active ? ModernButtonStyle.Primary : ModernButtonStyle.Secondary;
        btn.Invalidate();
    }

    private void StartRobocopy()
    {
        _isRunning = true;
        _parser.Reset();
        _stopwatch.Restart();
        _uiTimer.Start();

        var psi = new ProcessStartInfo
        {
            FileName = _invocation.FileName,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach (string arg in _invocation.Arguments)
        {
            psi.ArgumentList.Add(arg);
        }

        try
        {
            var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
            process.OutputDataReceived += (_, e) =>
            {
                if (e.Data != null)
                {
                    var kind = _parser.Classify(e.Data);
                    _incomingQueue.Enqueue((e.Data, kind));
                }
            };
            process.ErrorDataReceived += (_, e) =>
            {
                if (!string.IsNullOrEmpty(e.Data))
                {
                    _incomingQueue.Enqueue((e.Data, OutputLineKind.Error));
                }
            };
            process.Exited += (_, _) =>
            {
                if (!IsDisposed && IsHandleCreated)
                {
                    try
                    {
                        BeginInvoke(() => OnProcessExited(process.ExitCode));
                    }
                    catch
                    {
                        // Window already closing
                    }
                }
            };

            _process = process;
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }
        catch (Exception ex)
        {
            _isRunning = false;
            _stopwatch.Stop();
            _uiTimer.Stop();
            _incomingQueue.Enqueue(($"Failed to launch robocopy.exe: {ex.Message}", OutputLineKind.Error));
            FlushQueueAndUpdateStats();
            OnProcessExited(16);
        }
    }

    private void CancelProcess()
    {
        if (!_isRunning || _process == null) return;
        _userCancelled = true;
        _btnCancelClose.Enabled = false;
        _btnCancelClose.Text = "Stopping...";
        try
        {
            if (!_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Ignore race if process just exited
        }
    }

    private void OnProcessExited(int exitCode)
    {
        if (!_isRunning) return;
        _isRunning = false;
        _stopwatch.Stop();
        FlushQueueAndUpdateStats();
        _uiTimer.Stop();

        var t = AppTheme.Current;
        var info = _userCancelled
            ? RobocopyOutputParser.DescribeExitCode(-1, _invocation.IsDryRun)
            : RobocopyOutputParser.DescribeExitCode(exitCode, _invocation.IsDryRun);

        _progressBar.Style = ProgressBarStyle.Continuous;
        _progressBar.Value = 100;

        _lblStatusTitle.Text = info.Title;
        _lblStatusDetail.Text = info.Explanation;

        if (info.IsError)
        {
            _statusCard.LeftAccentColor = t.DangerFg;
            _lblStatusTitle.ForeColor = t.DangerFg;
        }
        else if (_invocation.IsDryRun && info.HasExtras && _settings.DeletesDestination)
        {
            _statusCard.LeftAccentColor = t.DangerFg;
            _lblStatusTitle.ForeColor = t.DangerFg;
        }
        else if (info.HasExtras)
        {
            _statusCard.LeftAccentColor = t.CautionFg;
            _lblStatusTitle.ForeColor = t.CautionFg;
        }
        else
        {
            _statusCard.LeftAccentColor = t.SafeFg;
            _lblStatusTitle.ForeColor = t.SafeFg;
        }
        _statusCard.Invalidate();

        _btnCancelClose.Enabled = true;
        _btnCancelClose.Style = ModernButtonStyle.Secondary;
        _btnCancelClose.Text = "Close";
        _btnCancelClose.Invalidate();

        _btnOpenLog.Enabled = !string.IsNullOrWhiteSpace(_settings.LogFile) && File.Exists(_settings.LogFile);
        _btnRunForReal.Visible = _invocation.IsDryRun && exitCode >= 0 && exitCode < 16 && !_userCancelled;
        if (_btnRunForReal.Visible)
        {
            _btnRunForReal.Style = (!_invocation.IsSingleFile && _settings.DeletesDestination) || _settings.DeletesSource
                ? ModernButtonStyle.Danger
                : ModernButtonStyle.Success;
            _btnRunForReal.Invalidate();
        }
    }

    private void FlushQueueAndUpdateStats()
    {
        int processed = 0;
        var batch = new List<(string Line, OutputLineKind Kind)>();

        while (processed < 400 && _incomingQueue.TryDequeue(out var item))
        {
            _allLines.Add(item);
            _fullLogBuffer.AppendLine(item.Line);
            if (MatchesFilter(item.Kind))
            {
                batch.Add(item);
            }
            processed++;
        }

        if (batch.Count > 0)
        {
            AppendColoredLines(batch);
        }

        // Prefer authoritative summary table counts once finished
        long copied = _parser.FilesSummary?.Copied ?? _parser.LiveCopied;
        long skipped = _parser.FilesSummary?.Skipped ?? _parser.LiveSkipped;
        long extras = (_parser.FilesSummary?.Extras ?? 0) + (_parser.DirsSummary?.Extras ?? 0);
        if (_parser.FilesSummary == null && _parser.DirsSummary == null)
        {
            extras = _parser.LiveExtras;
        }
        long errors = (_parser.FilesSummary?.Failed ?? 0) + (_parser.DirsSummary?.Failed ?? 0);
        if (_parser.FilesSummary == null && _parser.DirsSummary == null)
        {
            errors = _parser.LiveErrors;
        }

        _lblCopiedVal.Text = copied.ToString("N0");
        _lblSkippedVal.Text = skipped.ToString("N0");
        _lblExtrasVal.Text = extras.ToString("N0");
        _lblErrorsVal.Text = errors.ToString("N0");

        var ts = _stopwatch.Elapsed;
        _lblElapsed.Text = ts.TotalHours >= 1 ? ts.ToString(@"hh\:mm\:ss") : ts.ToString(@"mm\:ss");
    }

    private bool MatchesFilter(OutputLineKind kind)
    {
        if (_activeFilter == null)
        {
            return true;
        }

        return _activeFilter.Value switch
        {
            OutputLineKind.Copied => kind == OutputLineKind.Copied,
            OutputLineKind.Extra => kind == OutputLineKind.Extra,
            OutputLineKind.Error => kind == OutputLineKind.Error,
            _ => true
        };
    }

    private void RebuildFilteredLog()
    {
        _rtbLog.SuspendLayout();
        _rtbLog.Clear();
        _displayedLines = 0;
        _truncatedNoticeShown = false;

        var filtered = _allLines.Where(x => MatchesFilter(x.Kind)).ToList();
        AppendColoredLines(filtered);
        _rtbLog.ResumeLayout();
    }

    private void AppendColoredLines(List<(string Line, OutputLineKind Kind)> lines)
    {
        foreach (var (line, kind) in lines)
        {
            if (_displayedLines >= MaxDisplayedLines)
            {
                if (!_truncatedNoticeShown)
                {
                    _truncatedNoticeShown = true;
                    _rtbLog.SelectionStart = _rtbLog.TextLength;
                    _rtbLog.SelectionColor = Color.FromArgb(250, 204, 100);
                    _rtbLog.AppendText($"[UI display capped at {MaxDisplayedLines:N0} lines for responsiveness. Use 'Copy Log' or a log file for full output.]\n");
                }
                break;
            }

            // Skip noisy pure-percentage progress lines in the log view
            string trimmed = line.Trim();
            if (kind == OutputLineKind.Muted && trimmed.EndsWith('%') && double.TryParse(trimmed[..^1], out _))
            {
                continue;
            }

            _rtbLog.SelectionStart = _rtbLog.TextLength;
            _rtbLog.SelectionLength = 0;
            _rtbLog.SelectionColor = ColorForLine(kind);
            _rtbLog.AppendText(line + "\n");
            _displayedLines++;
        }

        _rtbLog.ScrollToCaret();
    }

    private static Color ColorForLine(OutputLineKind kind) => kind switch
    {
        OutputLineKind.Header => Color.FromArgb(148, 197, 255),
        OutputLineKind.Copied => Color.FromArgb(116, 232, 168),
        OutputLineKind.Skipped => Color.FromArgb(132, 148, 170),
        OutputLineKind.Extra => Color.FromArgb(255, 130, 140),
        OutputLineKind.Error => Color.FromArgb(255, 96, 108),
        OutputLineKind.Summary => Color.FromArgb(252, 212, 114),
        OutputLineKind.Muted => Color.FromArgb(112, 128, 150),
        _ => Color.FromArgb(214, 228, 248)
    };

    private void BtnRunForReal_Click(object? sender, EventArgs e)
    {
        var realSettings = _settings.Clone();
        realSettings.ListOnly = false;

        using var confirm = new PasteConfirmForm(
            _originalSource,
            _originalRawDestination,
            realSettings,
            initialPasteIntoSubfolder: _pasteIntoSubfolder,
            isFromDryRun: true);

        var result = confirm.ShowDialog(this);
        if (result == DialogResult.OK && !confirm.RunAsDryRun)
        {
            var realInvocation = RobocopyCommandBuilder.Build(
                _originalSource,
                confirm.ResolvedDestination,
                confirm.SelectedSettings,
                forceListOnly: false);

            var nextForm = new TransferForm(
                realInvocation,
                confirm.SelectedSettings,
                _originalSource,
                _originalRawDestination,
                confirm.PasteIntoSubfolder);
            nextForm.Show();
            Close();
        }
    }

    private static void OpenPathIfExists(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            if (File.Exists(path) || Directory.Exists(path))
            {
                Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
            }
            else
            {
                MessageBox.Show($"Path not found:\n{path}", "Not Found", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to open path:\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}

using System.ComponentModel;
using System.Text.Json.Serialization;

namespace RobocopyGUI.Core;

public class RobocopySettings : INotifyPropertyChanged
{
    // --- Copy Options ---
    private bool _copySubdirectories;
    public bool CopySubdirectories
    {
        get => _copySubdirectories;
        set { if (_copySubdirectories != value) { _copySubdirectories = value; OnPropertyChanged(nameof(CopySubdirectories)); } }
    }

    private bool _copySubdirectoriesIncludingEmpty = true;
    public bool CopySubdirectoriesIncludingEmpty
    {
        get => _copySubdirectoriesIncludingEmpty;
        set { if (_copySubdirectoriesIncludingEmpty != value) { _copySubdirectoriesIncludingEmpty = value; OnPropertyChanged(nameof(CopySubdirectoriesIncludingEmpty)); } }
    }

    private bool _restartableMode;
    public bool RestartableMode
    {
        get => _restartableMode;
        set { if (_restartableMode != value) { _restartableMode = value; OnPropertyChanged(nameof(RestartableMode)); } }
    }

    private bool _backupMode;
    public bool BackupMode
    {
        get => _backupMode;
        set { if (_backupMode != value) { _backupMode = value; OnPropertyChanged(nameof(BackupMode)); } }
    }

    private bool _restartableThenBackup;
    public bool RestartableThenBackup
    {
        get => _restartableThenBackup;
        set { if (_restartableThenBackup != value) { _restartableThenBackup = value; OnPropertyChanged(nameof(RestartableThenBackup)); } }
    }

    private bool _unbufferedIO;
    public bool UnbufferedIO
    {
        get => _unbufferedIO;
        set { if (_unbufferedIO != value) { _unbufferedIO = value; OnPropertyChanged(nameof(UnbufferedIO)); } }
    }

    private bool _copySymbolicLink;
    public bool CopySymbolicLink
    {
        get => _copySymbolicLink;
        set { if (_copySymbolicLink != value) { _copySymbolicLink = value; OnPropertyChanged(nameof(CopySymbolicLink)); } }
    }

    private bool _purge;
    public bool Purge
    {
        get => _purge;
        set { if (_purge != value) { _purge = value; OnPropertyChanged(nameof(Purge)); } }
    }

    private bool _mirror;
    public bool Mirror
    {
        get => _mirror;
        set { if (_mirror != value) { _mirror = value; OnPropertyChanged(nameof(Mirror)); } }
    }

    private bool _moveFiles;
    public bool MoveFiles
    {
        get => _moveFiles;
        set { if (_moveFiles != value) { _moveFiles = value; OnPropertyChanged(nameof(MoveFiles)); } }
    }

    private bool _moveFilesAndDirs;
    public bool MoveFilesAndDirs
    {
        get => _moveFilesAndDirs;
        set { if (_moveFilesAndDirs != value) { _moveFilesAndDirs = value; OnPropertyChanged(nameof(MoveFilesAndDirs)); } }
    }

    private bool _copyAll;
    public bool CopyAll
    {
        get => _copyAll;
        set { if (_copyAll != value) { _copyAll = value; OnPropertyChanged(nameof(CopyAll)); } }
    }

    private bool _useCustomCopyFlags;
    public bool UseCustomCopyFlags
    {
        get => _useCustomCopyFlags;
        set { if (_useCustomCopyFlags != value) { _useCustomCopyFlags = value; OnPropertyChanged(nameof(UseCustomCopyFlags)); } }
    }

    private string _copyFlags = "DAT";
    public string CopyFlags
    {
        get => _copyFlags;
        set { var v = value ?? ""; if (_copyFlags != v) { _copyFlags = v; OnPropertyChanged(nameof(CopyFlags)); } }
    }

    private string _dirCopyFlags = "DA";
    public string DirCopyFlags
    {
        get => _dirCopyFlags;
        set { var v = value ?? ""; if (_dirCopyFlags != v) { _dirCopyFlags = v; OnPropertyChanged(nameof(DirCopyFlags)); } }
    }

    private bool _securityFix;
    public bool SecurityFix
    {
        get => _securityFix;
        set { if (_securityFix != value) { _securityFix = value; OnPropertyChanged(nameof(SecurityFix)); } }
    }

    private bool _timingFix;
    public bool TimingFix
    {
        get => _timingFix;
        set { if (_timingFix != value) { _timingFix = value; OnPropertyChanged(nameof(TimingFix)); } }
    }

    // --- File Selection Options ---
    private bool _excludeChanged;
    public bool ExcludeChanged
    {
        get => _excludeChanged;
        set { if (_excludeChanged != value) { _excludeChanged = value; OnPropertyChanged(nameof(ExcludeChanged)); } }
    }

    private bool _excludeNewer;
    public bool ExcludeNewer
    {
        get => _excludeNewer;
        set { if (_excludeNewer != value) { _excludeNewer = value; OnPropertyChanged(nameof(ExcludeNewer)); } }
    }

    private bool _excludeOlder;
    public bool ExcludeOlder
    {
        get => _excludeOlder;
        set { if (_excludeOlder != value) { _excludeOlder = value; OnPropertyChanged(nameof(ExcludeOlder)); } }
    }

    private bool _excludeExtra;
    public bool ExcludeExtra
    {
        get => _excludeExtra;
        set { if (_excludeExtra != value) { _excludeExtra = value; OnPropertyChanged(nameof(ExcludeExtra)); } }
    }

    private bool _excludeLonely;
    public bool ExcludeLonely
    {
        get => _excludeLonely;
        set { if (_excludeLonely != value) { _excludeLonely = value; OnPropertyChanged(nameof(ExcludeLonely)); } }
    }

    private bool _includeSame;
    public bool IncludeSame
    {
        get => _includeSame;
        set { if (_includeSame != value) { _includeSame = value; OnPropertyChanged(nameof(IncludeSame)); } }
    }

    private bool _includeTweaked;
    public bool IncludeTweaked
    {
        get => _includeTweaked;
        set { if (_includeTweaked != value) { _includeTweaked = value; OnPropertyChanged(nameof(IncludeTweaked)); } }
    }

    private bool _excludeJunctions = true;
    public bool ExcludeJunctions
    {
        get => _excludeJunctions;
        set { if (_excludeJunctions != value) { _excludeJunctions = value; OnPropertyChanged(nameof(ExcludeJunctions)); } }
    }

    private string _excludeFiles = "";
    public string ExcludeFiles
    {
        get => _excludeFiles;
        set { var v = value ?? ""; if (_excludeFiles != v) { _excludeFiles = v; OnPropertyChanged(nameof(ExcludeFiles)); } }
    }

    private string _excludeDirectories = "";
    public string ExcludeDirectories
    {
        get => _excludeDirectories;
        set { var v = value ?? ""; if (_excludeDirectories != v) { _excludeDirectories = v; OnPropertyChanged(nameof(ExcludeDirectories)); } }
    }

    // --- Performance Options ---
    private bool _multiThreaded = true;
    public bool MultiThreaded
    {
        get => _multiThreaded;
        set { if (_multiThreaded != value) { _multiThreaded = value; OnPropertyChanged(nameof(MultiThreaded)); } }
    }

    private int _threadCount = 8;
    public int ThreadCount
    {
        get => _threadCount;
        set { var v = Math.Clamp(value, 1, 128); if (_threadCount != v) { _threadCount = v; OnPropertyChanged(nameof(ThreadCount)); } }
    }

    // --- Retry Options ---
    private int _retryCount = 2;
    public int RetryCount
    {
        get => _retryCount;
        set { var v = Math.Clamp(value, 0, 1_000_000); if (_retryCount != v) { _retryCount = v; OnPropertyChanged(nameof(RetryCount)); } }
    }

    private int _waitTimeSeconds = 3;
    public int WaitTimeSeconds
    {
        get => _waitTimeSeconds;
        set { var v = Math.Clamp(value, 0, 3600); if (_waitTimeSeconds != v) { _waitTimeSeconds = v; OnPropertyChanged(nameof(WaitTimeSeconds)); } }
    }

    private bool _waitForShareNames;
    public bool WaitForShareNames
    {
        get => _waitForShareNames;
        set { if (_waitForShareNames != value) { _waitForShareNames = value; OnPropertyChanged(nameof(WaitForShareNames)); } }
    }

    // --- Logging Options ---
    private bool _listOnly;
    public bool ListOnly
    {
        get => _listOnly;
        set { if (_listOnly != value) { _listOnly = value; OnPropertyChanged(nameof(ListOnly)); } }
    }

    private bool _verbose;
    public bool Verbose
    {
        get => _verbose;
        set { if (_verbose != value) { _verbose = value; OnPropertyChanged(nameof(Verbose)); } }
    }

    private bool _includeTimestamps;
    public bool IncludeTimestamps
    {
        get => _includeTimestamps;
        set { if (_includeTimestamps != value) { _includeTimestamps = value; OnPropertyChanged(nameof(IncludeTimestamps)); } }
    }

    private bool _fullPath;
    public bool FullPath
    {
        get => _fullPath;
        set { if (_fullPath != value) { _fullPath = value; OnPropertyChanged(nameof(FullPath)); } }
    }

    private bool _printSizesAsBytes;
    public bool PrintSizesAsBytes
    {
        get => _printSizesAsBytes;
        set { if (_printSizesAsBytes != value) { _printSizesAsBytes = value; OnPropertyChanged(nameof(PrintSizesAsBytes)); } }
    }

    private bool _noSize;
    public bool NoSize
    {
        get => _noSize;
        set { if (_noSize != value) { _noSize = value; OnPropertyChanged(nameof(NoSize)); } }
    }

    private bool _noClass;
    public bool NoClass
    {
        get => _noClass;
        set { if (_noClass != value) { _noClass = value; OnPropertyChanged(nameof(NoClass)); } }
    }

    private bool _noFileList;
    public bool NoFileList
    {
        get => _noFileList;
        set { if (_noFileList != value) { _noFileList = value; OnPropertyChanged(nameof(NoFileList)); } }
    }

    private bool _noDirectoryList;
    public bool NoDirectoryList
    {
        get => _noDirectoryList;
        set { if (_noDirectoryList != value) { _noDirectoryList = value; OnPropertyChanged(nameof(NoDirectoryList)); } }
    }

    private bool _noProgress;
    public bool NoProgress
    {
        get => _noProgress;
        set { if (_noProgress != value) { _noProgress = value; OnPropertyChanged(nameof(NoProgress)); } }
    }

    private bool _showEta;
    public bool ShowEta
    {
        get => _showEta;
        set { if (_showEta != value) { _showEta = value; OnPropertyChanged(nameof(ShowEta)); } }
    }

    private string _logFile = "";
    public string LogFile
    {
        get => _logFile;
        set { var v = value ?? ""; if (_logFile != v) { _logFile = v; OnPropertyChanged(nameof(LogFile)); } }
    }

    private bool _logAppend;
    public bool LogAppend
    {
        get => _logAppend;
        set { if (_logAppend != value) { _logAppend = value; OnPropertyChanged(nameof(LogAppend)); } }
    }

    private bool _unicodeLog;
    public bool UnicodeLog
    {
        get => _unicodeLog;
        set { if (_unicodeLog != value) { _unicodeLog = value; OnPropertyChanged(nameof(UnicodeLog)); } }
    }

    private bool _teeToConsole = true;
    public bool TeeToConsole
    {
        get => _teeToConsole;
        set { if (_teeToConsole != value) { _teeToConsole = value; OnPropertyChanged(nameof(TeeToConsole)); } }
    }

    private bool _noJobHeader;
    public bool NoJobHeader
    {
        get => _noJobHeader;
        set { if (_noJobHeader != value) { _noJobHeader = value; OnPropertyChanged(nameof(NoJobHeader)); } }
    }

    private bool _noJobSummary;
    public bool NoJobSummary
    {
        get => _noJobSummary;
        set { if (_noJobSummary != value) { _noJobSummary = value; OnPropertyChanged(nameof(NoJobSummary)); } }
    }

    // --- Safety & UX Preferences (backward-compatible with v1 JSON) ---
    private bool _pasteIntoSubfolder = true;
    public bool PasteIntoSubfolder
    {
        get => _pasteIntoSubfolder;
        set { if (_pasteIntoSubfolder != value) { _pasteIntoSubfolder = value; OnPropertyChanged(nameof(PasteIntoSubfolder)); } }
    }

    private bool _alwaysConfirmPaste = true;
    public bool AlwaysConfirmPaste
    {
        get => _alwaysConfirmPaste;
        set { if (_alwaysConfirmPaste != value) { _alwaysConfirmPaste = value; OnPropertyChanged(nameof(AlwaysConfirmPaste)); } }
    }

    private bool _confirmDestructive = true;
    public bool ConfirmDestructive
    {
        get => _confirmDestructive;
        set { if (_confirmDestructive != value) { _confirmDestructive = value; OnPropertyChanged(nameof(ConfirmDestructive)); } }
    }

    private bool _darkMode;
    public bool DarkMode
    {
        get => _darkMode;
        set { if (_darkMode != value) { _darkMode = value; OnPropertyChanged(nameof(DarkMode)); } }
    }

    [JsonIgnore]
    public bool DeletesDestination => Mirror || Purge;

    [JsonIgnore]
    public bool DeletesSource => MoveFiles || MoveFilesAndDirs;

    [JsonIgnore]
    public bool HasDestructiveFlags => DeletesDestination || DeletesSource;

    public RobocopySettings Clone() => (RobocopySettings)MemberwiseClone();

    public void Normalize()
    {
        ThreadCount = Math.Clamp(ThreadCount, 1, 128);
        RetryCount = Math.Clamp(RetryCount, 0, 1_000_000);
        WaitTimeSeconds = Math.Clamp(WaitTimeSeconds, 0, 3600);
        CopyFlags = (CopyFlags ?? "").Trim().ToUpperInvariant();
        DirCopyFlags = (DirCopyFlags ?? "").Trim().ToUpperInvariant();
        ExcludeFiles = (ExcludeFiles ?? "").Trim();
        ExcludeDirectories = (ExcludeDirectories ?? "").Trim();
        LogFile = (LogFile ?? "").Trim();

        if (CopySubdirectoriesIncludingEmpty && CopySubdirectories)
        {
            CopySubdirectories = false;
        }

        if (MoveFilesAndDirs && MoveFiles)
        {
            MoveFiles = false;
        }

        if (RestartableThenBackup)
        {
            RestartableMode = false;
            BackupMode = false;
        }

        if (UseCustomCopyFlags && CopyAll)
        {
            CopyAll = false;
        }
    }

    public static RobocopySettings CreateSafeCopyPreset() => new()
    {
        CopySubdirectoriesIncludingEmpty = true,
        ExcludeJunctions = true,
        MultiThreaded = true,
        ThreadCount = 8,
        RetryCount = 2,
        WaitTimeSeconds = 3,
        TeeToConsole = true,
        PasteIntoSubfolder = true,
        AlwaysConfirmPaste = true,
        ConfirmDestructive = true
    };

    public static RobocopySettings CreateSafeSyncPreset() => new()
    {
        CopySubdirectoriesIncludingEmpty = true,
        ExcludeNewer = true,
        ExcludeJunctions = true,
        MultiThreaded = true,
        ThreadCount = 8,
        RetryCount = 2,
        WaitTimeSeconds = 3,
        TeeToConsole = true,
        PasteIntoSubfolder = true,
        AlwaysConfirmPaste = true,
        ConfirmDestructive = true
    };

    public static RobocopySettings CreateBackupMirrorPreset() => new()
    {
        Mirror = true,
        CopySubdirectoriesIncludingEmpty = false,
        ExcludeJunctions = true,
        MultiThreaded = true,
        ThreadCount = 8,
        RetryCount = 2,
        WaitTimeSeconds = 3,
        TeeToConsole = true,
        PasteIntoSubfolder = true,
        AlwaysConfirmPaste = true,
        ConfirmDestructive = true
    };

    public static RobocopySettings CreateMovePreset() => new()
    {
        MoveFilesAndDirs = true,
        CopySubdirectoriesIncludingEmpty = true,
        ExcludeJunctions = true,
        MultiThreaded = true,
        ThreadCount = 8,
        RetryCount = 2,
        WaitTimeSeconds = 3,
        TeeToConsole = true,
        PasteIntoSubfolder = true,
        AlwaysConfirmPaste = true,
        ConfirmDestructive = true
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged(string propertyName)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

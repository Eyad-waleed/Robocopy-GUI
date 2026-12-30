namespace RobocopyGUI.Core;

public enum SafetyLevel
{
    Safe = 0,
    Caution = 1,
    Destructive = 2,
    Blocked = 3
}

public sealed record SafetyFinding(
    SafetyLevel Level,
    string Code,
    string Title,
    string Detail);

public sealed record SafetyReport(
    SafetyLevel Level,
    string Headline,
    bool IsBlocked,
    bool DeletesDestination,
    bool DeletesSource,
    bool RequiresDestructiveAck,
    bool IsSingleFile,
    IReadOnlyList<SafetyFinding> Findings);

public static class SafetyAnalyzer
{
    public static SafetyReport Analyze(
        string? rawSource,
        string? rawDestination,
        RobocopySettings settings,
        bool isDryRun = false,
        bool requirePathsExist = true,
        bool pasteIntoSubfolder = true)
    {
        var findings = new List<SafetyFinding>();

        string source = RobocopyCommandBuilder.NormalizeIncomingPath(rawSource);
        string dest = RobocopyCommandBuilder.NormalizeIncomingPath(rawDestination);

        bool sourceExistsAsFile = !string.IsNullOrEmpty(source) && File.Exists(source);
        bool sourceExistsAsDir = !string.IsNullOrEmpty(source) && Directory.Exists(source);
        bool isSingleFile = sourceExistsAsFile;

        // --- Validate Custom Copy Flags ---
        if (settings.UseCustomCopyFlags)
        {
            if (!RobocopyCommandBuilder.ValidateCopyFlags(settings.CopyFlags, isDirectory: false, out string copyErr))
            {
                findings.Add(new SafetyFinding(SafetyLevel.Blocked, "INVALID_COPY_FLAGS", "Invalid /COPY flags", copyErr));
            }

            if (!isSingleFile && !RobocopyCommandBuilder.ValidateCopyFlags(settings.DirCopyFlags, isDirectory: true, out string dirCopyErr))
            {
                findings.Add(new SafetyFinding(SafetyLevel.Blocked, "INVALID_DCOPY_FLAGS", "Invalid /DCOPY flags", dirCopyErr));
            }
        }

        // --- Validate Conflicting Destructive Flags ---
        if (!isSingleFile && settings.Mirror && (settings.MoveFiles || settings.MoveFilesAndDirs))
        {
            findings.Add(new SafetyFinding(
                SafetyLevel.Blocked,
                "MIRROR_AND_MOVE",
                "Conflicting options: Mirror (/MIR) + Move (/MOV or /MOVE)",
                "Combining /MIR with /MOVE or /MOV can wipe both destination and source data. Turn off either Mirror or Move before continuing."));
        }

        // --- Validate Source & Destination Paths ---
        if (requirePathsExist)
        {
            if (string.IsNullOrEmpty(source))
            {
                findings.Add(new SafetyFinding(SafetyLevel.Blocked, "MISSING_SOURCE", "No source selected", "Choose a source file or folder to copy."));
            }
            else if (HasInvalidPathChars(source))
            {
                findings.Add(new SafetyFinding(SafetyLevel.Blocked, "INVALID_SOURCE", "Invalid source path", $"The path \"{source}\" contains invalid characters."));
            }
            else if (!sourceExistsAsFile && !sourceExistsAsDir)
            {
                findings.Add(new SafetyFinding(SafetyLevel.Blocked, "SOURCE_NOT_FOUND", "Source does not exist", $"Could not find \"{source}\". It may have been moved or deleted."));
            }

            if (string.IsNullOrEmpty(dest))
            {
                findings.Add(new SafetyFinding(SafetyLevel.Blocked, "MISSING_DEST", "No destination selected", "Choose a destination folder."));
            }
            else if (HasInvalidPathChars(dest))
            {
                findings.Add(new SafetyFinding(SafetyLevel.Blocked, "INVALID_DEST", "Invalid destination path", $"The path \"{dest}\" contains invalid characters."));
            }
            else if (File.Exists(dest))
            {
                findings.Add(new SafetyFinding(SafetyLevel.Blocked, "DEST_IS_FILE", "Destination is a file, not a folder", $"\"{dest}\" is an existing file. Robocopy requires a destination folder."));
            }
        }

        // --- Path Relationship Guardrails ---
        bool hasBothPaths = !string.IsNullOrEmpty(source) && !string.IsNullOrEmpty(dest) &&
                            !HasInvalidPathChars(source) && !HasInvalidPathChars(dest);

        if (hasBothPaths)
        {
            if (isSingleFile)
            {
                string srcDir = Path.GetDirectoryName(source) ?? source;
                string fileName = Path.GetFileName(source);
                if (RobocopyCommandBuilder.PathsEqual(srcDir, dest))
                {
                    findings.Add(new SafetyFinding(
                        SafetyLevel.Blocked,
                        "SAME_DIR_SINGLE_FILE",
                        "Destination is the same folder as the source file",
                        $"\"{fileName}\" is already inside \"{dest}\". Choose a different destination folder."));
                }
                else if (Directory.Exists(dest))
                {
                    string targetFile = Path.Combine(dest, fileName);
                    if (File.Exists(targetFile))
                    {
                        findings.Add(new SafetyFinding(
                            SafetyLevel.Caution,
                            "FILE_OVERWRITE",
                            "Existing file may be overwritten",
                            $"\"{targetFile}\" already exists in the destination and may be replaced depending on your filter options."));
                    }
                }
            }
            else
            {
                if (RobocopyCommandBuilder.PathsEqual(source, dest))
                {
                    findings.Add(new SafetyFinding(
                        SafetyLevel.Blocked,
                        "SAME_PATH",
                        "Source and destination are the same folder",
                        $"Cannot copy or move \"{source}\" onto itself. Choose a different destination folder."));
                }
                else if (RobocopyCommandBuilder.IsSubPathOf(dest, source))
                {
                    findings.Add(new SafetyFinding(
                        SafetyLevel.Blocked,
                        "DEST_INSIDE_SOURCE",
                        "Destination is inside the source folder",
                        $"\"{dest}\" is located inside \"{source}\". Copying a folder into itself causes an infinite loop and fills up the disk."));
                }
                else if (RobocopyCommandBuilder.IsSubPathOf(source, dest) && (settings.Mirror || settings.Purge))
                {
                    findings.Add(new SafetyFinding(
                        SafetyLevel.Blocked,
                        "DEST_IS_PARENT_MIRROR",
                        "Destination is a parent folder of Source with Mirror/Purge enabled",
                        $"Running /MIR or /PURGE into parent folder \"{dest}\" would PERMANENTLY DELETE every other file and subfolder inside it (including siblings of \"{source}\"). Enable 'Create subfolder' or switch to Safe Copy."));
                }
            }
        }

        // --- Effective Deletion Flags ---
        bool deletesDest = !isSingleFile && (settings.Mirror || settings.Purge);
        bool deletesSource = settings.MoveFiles || settings.MoveFilesAndDirs;

        if (isSingleFile && (settings.Mirror || settings.Purge))
        {
            findings.Add(new SafetyFinding(
                SafetyLevel.Safe,
                "SINGLE_FILE_SAFE_GUARD",
                "Single-file protection active",
                "Mirror (/MIR) and Purge (/PURGE) are automatically disabled when copying a single file so unrelated destination files are never deleted."));
        }

        if (deletesDest)
        {
            string flags = settings.Mirror ? "/MIR (Mirror)" : "/PURGE";
            findings.Add(new SafetyFinding(
                SafetyLevel.Destructive,
                "DELETES_DEST",
                $"{flags} PERMANENTLY deletes destination files",
                $"Any file or folder in \"{DisplayPath(dest)}\" that does not exist in \"{DisplayPath(source)}\" will be PERMANENTLY deleted (NOT sent to the Recycle Bin)."));

            if (!pasteIntoSubfolder && !string.IsNullOrEmpty(dest))
            {
                findings.Add(new SafetyFinding(
                    SafetyLevel.Destructive,
                    "NO_SUBFOLDER_MIRROR",
                    "Pasting directly into destination without a subfolder",
                    $"Because 'Create subfolder' is off, /MIR or /PURGE will compare directly against \"{dest}\" and delete everything else currently inside that folder."));
            }

            string? protectedDest = GetProtectedFolderLabel(dest);
            if (protectedDest != null)
            {
                findings.Add(new SafetyFinding(
                    SafetyLevel.Destructive,
                    "PROTECTED_DEST",
                    $"Critical folder targeted: {protectedDest}",
                    $"\"{dest}\" is a protected location ({protectedDest}). Running {flags} here could wipe important OS or personal files."));
            }
        }

        if (deletesSource)
        {
            string flags = isSingleFile
                ? "/MOV (Move file)"
                : (settings.MoveFilesAndDirs ? "/MOVE (Move files & folders)" : "/MOV (Move files)");

            findings.Add(new SafetyFinding(
                SafetyLevel.Destructive,
                "DELETES_SOURCE",
                $"{flags} deletes source data after copying",
                isSingleFile
                    ? $"\"{DisplayPath(source)}\" will be deleted from the source folder once copied to the destination."
                    : $"Files{(settings.MoveFilesAndDirs ? " and folders" : "")} inside \"{DisplayPath(source)}\" will be deleted from the source after copying."));

            string? protectedSource = GetProtectedFolderLabel(isSingleFile ? Path.GetDirectoryName(source) ?? source : source);
            if (protectedSource != null)
            {
                findings.Add(new SafetyFinding(
                    SafetyLevel.Destructive,
                    "PROTECTED_SOURCE",
                    $"Moving from protected folder: {protectedSource}",
                    $"\"{source}\" is inside or is a protected location ({protectedSource}). Moving files from here can break Windows or remove personal data."));
            }
        }

        // --- Log File Inside Destination With Purge/Mirror ---
        if (!string.IsNullOrWhiteSpace(settings.LogFile) && deletesDest && !string.IsNullOrEmpty(dest))
        {
            string logPath = RobocopyCommandBuilder.NormalizeIncomingPath(settings.LogFile);
            if (RobocopyCommandBuilder.IsSubPathOf(logPath, dest))
            {
                findings.Add(new SafetyFinding(
                    SafetyLevel.Caution,
                    "LOG_INSIDE_DEST",
                    "Log file is inside the mirrored destination",
                    $"\"{logPath}\" is inside \"{dest}\". Store log files outside mirrored/purged folders to avoid conflicts."));
            }
        }

        // --- Cautions & Helpful Hints ---
        if (!deletesDest && !deletesSource && !isSingleFile && !settings.ExcludeChanged && !settings.ExcludeNewer && !settings.ExcludeOlder)
        {
            findings.Add(new SafetyFinding(
                SafetyLevel.Caution,
                "MAY_OVERWRITE",
                "Matching destination files may be overwritten",
                "Existing files with the same name and different size/timestamp will be overwritten (nothing is deleted). Enable /XN (Exclude Newer) to keep newer destination files."));
        }

        if (!isSingleFile && !settings.ExcludeJunctions && (settings.Mirror || settings.CopySubdirectories || settings.CopySubdirectoriesIncludingEmpty))
        {
            findings.Add(new SafetyFinding(
                SafetyLevel.Caution,
                "JUNCTIONS_ENABLED",
                "Junction points are NOT excluded (/XJ is off)",
                "Some Windows folders contain circular junctions/symlinks. Enabling Exclude Junctions (/XJ) prevents infinite recursion loops."));
        }

        if (settings.BackupMode || settings.RestartableThenBackup || settings.CopyAll ||
            (settings.UseCustomCopyFlags && settings.CopyFlags.Any(c => c is 'S' or 'O' or 'U')))
        {
            findings.Add(new SafetyFinding(
                SafetyLevel.Caution,
                "NEEDS_ADMIN",
                "May require Administrator privileges",
                "Backup mode (/B, /ZB) or copying NTFS security/owner/audit info (/COPYALL, S/O/U) can fail with Access Denied unless run as Administrator."));
        }

        if (settings.MultiThreaded && settings.ThreadCount > 32)
        {
            findings.Add(new SafetyFinding(
                SafetyLevel.Caution,
                "HIGH_THREADS",
                $"High thread count ({settings.ThreadCount})",
                "Values above 16–32 threads can slow down mechanical hard drives and NAS shares. 8 threads is a fast, balanced default."));
        }

        if (settings.RetryCount == 0)
        {
            findings.Add(new SafetyFinding(
                SafetyLevel.Caution,
                "ZERO_RETRIES",
                "No retries on failed files (/R:0)",
                "Files that are briefly locked by antivirus or another app will be skipped immediately with 0 retries."));
        }
        else if (settings.RetryCount > 10 && settings.WaitTimeSeconds >= 10)
        {
            findings.Add(new SafetyFinding(
                SafetyLevel.Caution,
                "LONG_RETRIES",
                $"Long retry delay (/R:{settings.RetryCount} /W:{settings.WaitTimeSeconds})",
                "Locked files could stall the transfer for a long time. Consider /R:2 /W:3 for interactive copies."));
        }

        if (isDryRun)
        {
            findings.Insert(0, new SafetyFinding(
                SafetyLevel.Safe,
                "DRY_RUN",
                "Dry Run / List Only (/L) — No files will be modified",
                "This simulation reports what Robocopy would copy, skip, or delete without touching any files."));
        }

        bool isBlocked = findings.Any(f => f.Level == SafetyLevel.Blocked);
        SafetyLevel overall = isBlocked
            ? SafetyLevel.Blocked
            : (deletesDest || deletesSource)
                ? SafetyLevel.Destructive
                : findings.Any(f => f.Level == SafetyLevel.Caution)
                    ? SafetyLevel.Caution
                    : SafetyLevel.Safe;

        string headline = overall switch
        {
            SafetyLevel.Blocked => "BLOCKED — Unsafe Configuration",
            SafetyLevel.Destructive when deletesDest && deletesSource => "DESTRUCTIVE — Deletes Dest & Source",
            SafetyLevel.Destructive when deletesDest => isDryRun ? "PREVIEW — Would Delete Destination Files" : "DESTRUCTIVE — Deletes Destination Files",
            SafetyLevel.Destructive when deletesSource => isDryRun ? "PREVIEW — Would Delete Source Files" : "DESTRUCTIVE — Deletes Source Files",
            SafetyLevel.Caution => isDryRun ? "DRY RUN — Preview Only" : "CAUTION — May Overwrite Files",
            _ => isDryRun ? "DRY RUN — Preview Only" : "SAFE — Copy Only"
        };

        bool requiresAck = !isDryRun && !isBlocked && (deletesDest || deletesSource) && settings.ConfirmDestructive;

        return new SafetyReport(
            Level: overall,
            Headline: headline,
            IsBlocked: isBlocked,
            DeletesDestination: deletesDest,
            DeletesSource: deletesSource,
            RequiresDestructiveAck: requiresAck,
            IsSingleFile: isSingleFile,
            Findings: findings);
    }

    public static string? GetProtectedFolderLabel(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        string normalized = RobocopyCommandBuilder.NormalizeIncomingPath(path);
        if (RobocopyCommandBuilder.IsDriveRoot(normalized))
        {
            return $"Drive root ({normalized})";
        }

        var protectedDirs = new (Environment.SpecialFolder Folder, string Label)[]
        {
            (Environment.SpecialFolder.Windows, "Windows folder"),
            (Environment.SpecialFolder.System, "System32 folder"),
            (Environment.SpecialFolder.ProgramFiles, "Program Files"),
            (Environment.SpecialFolder.ProgramFilesX86, "Program Files (x86)"),
            (Environment.SpecialFolder.CommonApplicationData, "ProgramData"),
            (Environment.SpecialFolder.UserProfile, "User Profile folder"),
            (Environment.SpecialFolder.DesktopDirectory, "Desktop"),
            (Environment.SpecialFolder.MyDocuments, "Documents"),
            (Environment.SpecialFolder.MyPictures, "Pictures"),
            (Environment.SpecialFolder.MyVideos, "Videos"),
            (Environment.SpecialFolder.MyMusic, "Music"),
            (Environment.SpecialFolder.ApplicationData, "AppData Roaming"),
            (Environment.SpecialFolder.LocalApplicationData, "AppData Local"),
        };

        foreach (var (folder, label) in protectedDirs)
        {
            string target = Environment.GetFolderPath(folder);
            if (!string.IsNullOrEmpty(target) && RobocopyCommandBuilder.PathsEqual(normalized, target))
            {
                return label;
            }
        }

        string downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (RobocopyCommandBuilder.PathsEqual(normalized, downloads))
        {
            return "Downloads";
        }

        string usersRoot = Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)) ?? "";
        if (!string.IsNullOrEmpty(usersRoot) && RobocopyCommandBuilder.PathsEqual(normalized, usersRoot))
        {
            return "Users root folder";
        }

        string windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (!string.IsNullOrEmpty(windowsDir) && RobocopyCommandBuilder.IsSubPathOf(normalized, windowsDir))
        {
            return "Inside Windows folder";
        }

        return null;
    }

    private static bool HasInvalidPathChars(string path)
        => path.IndexOfAny(Path.GetInvalidPathChars()) >= 0;

    private static string DisplayPath(string path)
        => string.IsNullOrWhiteSpace(path) ? "(destination)" : path;
}

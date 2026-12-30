using System.Text;

namespace RobocopyGUI.Core;

public sealed record RobocopyInvocation(
    string FileName,
    IReadOnlyList<string> Arguments,
    string DisplayCommand,
    bool IsSingleFile,
    string SourceDirectory,
    string DestinationDirectory,
    string? SingleFileName,
    bool IsDryRun,
    IReadOnlyList<string> AutoAdjustedNotes);

public static class RobocopyCommandBuilder
{
    private static readonly HashSet<char> ValidFileCopyFlags = new("DATSOUX");
    private static readonly HashSet<char> ValidDirCopyFlags = new("DATEX");

    /// <summary>
    /// Normalizes a path coming from Explorer context menus, CLI args, or textboxes.
    /// Fixes Windows CRT quote-escaping artifacts on drive roots (e.g. D:" -> D:\).
    /// </summary>
    public static string NormalizeIncomingPath(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        string path = raw.Trim();

        // Strip matching outer quotes or stray trailing quotes from \" escaping on drive roots.
        if (path.StartsWith('"'))
        {
            path = path[1..];
        }
        while (path.EndsWith('"'))
        {
            path = path[..^1];
        }

        path = path.Trim();
        if (path.Length == 0)
        {
            return string.Empty;
        }

        // Convert bare drive spec like "C:" into "C:\".
        if (path.Length == 2 && char.IsLetter(path[0]) && path[1] == ':')
        {
            path += Path.DirectorySeparatorChar;
        }

        // Strip trailing "\." injected by our safe Explorer registry command.
        if (path.EndsWith(@"\.", StringComparison.Ordinal) || path.EndsWith("/.", StringComparison.Ordinal))
        {
            path = path[..^1];
        }

        try
        {
            return TrimNonRootSeparators(Path.GetFullPath(path));
        }
        catch
        {
            return path;
        }
    }

    public static bool IsDriveRoot(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            string full = Path.GetFullPath(path);
            string? root = Path.GetPathRoot(full);
            return root != null && PathsEqual(full, root);
        }
        catch
        {
            return false;
        }
    }

    public static bool PathsEqual(string a, string b)
    {
        try
        {
            string na = TrimNonRootSeparators(Path.GetFullPath(a));
            string nb = TrimNonRootSeparators(Path.GetFullPath(b));
            return string.Equals(na, nb, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return string.Equals(a.TrimEnd('\\', '/'), b.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Returns true if candidateChild is strictly inside candidateParent.
    /// </summary>
    public static bool IsSubPathOf(string candidateChild, string candidateParent)
    {
        try
        {
            string parent = EnsureTrailingSeparator(Path.GetFullPath(candidateParent));
            string child = EnsureTrailingSeparator(Path.GetFullPath(candidateChild));
            return child.Length > parent.Length &&
                   child.StartsWith(parent, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static string GetFolderDisplayName(string sourcePath)
    {
        string normalized = NormalizeIncomingPath(sourcePath);
        if (string.IsNullOrEmpty(normalized))
        {
            return "CopiedFolder";
        }

        if (IsDriveRoot(normalized))
        {
            char letter = char.ToUpperInvariant(normalized[0]);
            return $"Drive_{letter}";
        }

        string trimmed = TrimNonRootSeparators(normalized);
        string name = Path.GetFileName(trimmed);
        return string.IsNullOrWhiteSpace(name) ? "CopiedFolder" : name;
    }

    public static string ResolveEffectiveDestination(
        string sourcePath,
        string rawDestinationDir,
        bool pasteIntoSubfolder,
        bool isSingleFile)
    {
        string dest = NormalizeIncomingPath(rawDestinationDir);
        if (string.IsNullOrEmpty(dest) || isSingleFile || !pasteIntoSubfolder)
        {
            return dest;
        }

        string src = NormalizeIncomingPath(sourcePath);
        if (string.IsNullOrEmpty(src))
        {
            return dest;
        }

        string folderName = GetFolderDisplayName(src);
        try
        {
            return Path.Combine(dest, folderName);
        }
        catch
        {
            return dest;
        }
    }

    /// <summary>
    /// Formats a directory argument safely for Robocopy.
    /// Drive roots (e.g. C:\) become C:\. so trailing backslashes never escape closing quotes.
    /// </summary>
    public static string FormatDirectoryForRobocopy(string dirPath)
    {
        string normalized = NormalizeIncomingPath(dirPath);
        if (string.IsNullOrEmpty(normalized))
        {
            return string.Empty;
        }

        if (IsDriveRoot(normalized))
        {
            string root = Path.GetPathRoot(normalized) ?? normalized;
            return root.EndsWith('\\') ? root + "." : root + @"\.";
        }

        return TrimNonRootSeparators(normalized);
    }

    public static IReadOnlyList<string> TokenizePatterns(string? input)
    {
        var tokens = new List<string>();
        if (string.IsNullOrWhiteSpace(input))
        {
            return tokens;
        }

        var current = new StringBuilder();
        bool inQuotes = false;

        foreach (char c in input)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }

            if (!inQuotes && (char.IsWhiteSpace(c) || c == ';'))
            {
                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }
                continue;
            }

            current.Append(c);
        }

        if (current.Length > 0)
        {
            tokens.Add(current.ToString());
        }

        return tokens;
    }

    public static bool ValidateCopyFlags(string? flags, bool isDirectory, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(flags))
        {
            error = isDirectory
                ? "Directory copy flags (/DCOPY) cannot be empty when custom flags are enabled (e.g. DA or DAT)."
                : "File copy flags (/COPY) cannot be empty when custom flags are enabled (e.g. DAT or DATS).";
            return false;
        }

        string upper = flags.Trim().ToUpperInvariant();
        var allowed = isDirectory ? ValidDirCopyFlags : ValidFileCopyFlags;

        foreach (char c in upper)
        {
            if (!allowed.Contains(c))
            {
                string validList = isDirectory ? "D, A, T, E, X" : "D, A, T, S, O, U, X";
                error = $"Invalid {(isDirectory ? "/DCOPY" : "/COPY")} flag '{c}'. Allowed letters: {validList}.";
                return false;
            }
        }

        return true;
    }

    public static RobocopyInvocation Build(
        string sourcePath,
        string destinationDirectory,
        RobocopySettings settings,
        bool forceListOnly = false,
        bool? isSingleFileOverride = null,
        bool ensureVerboseListForPreview = false)
    {
        var normalizedSrc = NormalizeIncomingPath(sourcePath);
        var normalizedDst = NormalizeIncomingPath(destinationDirectory);
        bool isSingleFile = isSingleFileOverride ?? (!string.IsNullOrEmpty(normalizedSrc) && File.Exists(normalizedSrc));

        string srcDir;
        string? singleFileName = null;
        if (isSingleFile)
        {
            srcDir = Path.GetDirectoryName(normalizedSrc) ?? normalizedSrc;
            singleFileName = Path.GetFileName(normalizedSrc);
        }
        else
        {
            srcDir = normalizedSrc;
        }

        string robocopySrcArg = FormatDirectoryForRobocopy(srcDir);
        string robocopyDstArg = FormatDirectoryForRobocopy(normalizedDst);

        var args = new List<string> { robocopySrcArg, robocopyDstArg };
        if (isSingleFile && !string.IsNullOrEmpty(singleFileName))
        {
            args.Add(singleFileName);
        }

        var adjustments = new List<string>();
        bool isDryRun = forceListOnly || settings.ListOnly;

        // --- Traversal & Destructive Copy Options ---
        if (isSingleFile)
        {
            if (settings.Mirror || settings.Purge || settings.CopySubdirectories || settings.CopySubdirectoriesIncludingEmpty)
            {
                adjustments.Add("Single-file mode: disabled directory options (/S, /E, /PURGE, /MIR) so sibling files in the destination are never touched.");
            }

            if (settings.MoveFilesAndDirs)
            {
                args.Add("/MOV");
                adjustments.Add("Single-file mode: converted /MOVE to /MOV so only the selected file is moved and its parent folder is kept intact.");
            }
            else if (settings.MoveFiles)
            {
                args.Add("/MOV");
            }
        }
        else
        {
            if (settings.Mirror)
            {
                args.Add("/MIR");
                if (settings.CopySubdirectories || settings.CopySubdirectoriesIncludingEmpty || settings.Purge)
                {
                    adjustments.Add("/MIR already includes /E and /PURGE; redundant flags omitted.");
                }
            }
            else
            {
                if (settings.CopySubdirectoriesIncludingEmpty)
                {
                    args.Add("/E");
                }
                else if (settings.CopySubdirectories)
                {
                    args.Add("/S");
                }

                if (settings.Purge)
                {
                    args.Add("/PURGE");
                }
            }

            if (settings.MoveFilesAndDirs)
            {
                args.Add("/MOVE");
            }
            else if (settings.MoveFiles)
            {
                args.Add("/MOV");
            }
        }

        // --- Transfer Resilience ---
        if (settings.RestartableThenBackup)
        {
            args.Add("/ZB");
        }
        else
        {
            if (settings.RestartableMode) args.Add("/Z");
            if (settings.BackupMode) args.Add("/B");
        }

        if (settings.UnbufferedIO) args.Add("/J");
        if (settings.CopySymbolicLink) args.Add("/SL");

        // --- Attributes & Copy Flags ---
        if (settings.UseCustomCopyFlags)
        {
            string copyFlags = NormalizeFlagLetters(settings.CopyFlags);
            string dirCopyFlags = NormalizeFlagLetters(settings.DirCopyFlags);

            if (!string.IsNullOrEmpty(copyFlags) && ValidateCopyFlags(copyFlags, false, out _))
            {
                args.Add($"/COPY:{copyFlags}");
            }

            if (!isSingleFile && !string.IsNullOrEmpty(dirCopyFlags) && ValidateCopyFlags(dirCopyFlags, true, out _))
            {
                args.Add($"/DCOPY:{dirCopyFlags}");
            }
        }
        else if (settings.CopyAll)
        {
            args.Add("/COPYALL");
        }

        if (settings.SecurityFix) args.Add("/SECFIX");
        if (settings.TimingFix) args.Add("/TIMFIX");

        // --- Selection & Filters ---
        if (settings.ExcludeChanged) args.Add("/XC");
        if (settings.ExcludeNewer) args.Add("/XN");
        if (settings.ExcludeOlder) args.Add("/XO");
        if (settings.ExcludeExtra) args.Add("/XX");
        if (settings.ExcludeLonely) args.Add("/XL");
        if (settings.IncludeSame) args.Add("/IS");
        if (settings.IncludeTweaked) args.Add("/IT");
        if (!isSingleFile && settings.ExcludeJunctions) args.Add("/XJ");

        if (!isSingleFile)
        {
            var xfTokens = TokenizePatterns(settings.ExcludeFiles);
            if (xfTokens.Count > 0)
            {
                args.Add("/XF");
                args.AddRange(xfTokens);
            }

            var xdTokens = TokenizePatterns(settings.ExcludeDirectories);
            if (xdTokens.Count > 0)
            {
                args.Add("/XD");
                args.AddRange(xdTokens);
            }
        }

        // --- Performance ---
        if (settings.MultiThreaded)
        {
            int threads = Math.Clamp(settings.ThreadCount, 1, 128);
            args.Add($"/MT:{threads}");
        }

        // --- Retries ---
        args.Add($"/R:{Math.Clamp(settings.RetryCount, 0, 1_000_000)}");
        args.Add($"/W:{Math.Clamp(settings.WaitTimeSeconds, 0, 3600)}");
        if (settings.WaitForShareNames) args.Add("/TBD");

        // --- Output & Logging ---
        if (isDryRun)
        {
            args.Add("/L");
        }

        bool hideFileList = settings.NoFileList && !ensureVerboseListForPreview;
        bool hideDirList = settings.NoDirectoryList && !ensureVerboseListForPreview;
        bool hideSize = settings.NoSize && !ensureVerboseListForPreview;
        bool hideClass = settings.NoClass && !ensureVerboseListForPreview;
        bool hideHeader = settings.NoJobHeader && !ensureVerboseListForPreview;
        bool hideSummary = settings.NoJobSummary && !ensureVerboseListForPreview;

        if (ensureVerboseListForPreview && (settings.NoFileList || settings.NoDirectoryList))
        {
            adjustments.Add("Dry-run preview: temporarily showing file and folder lists (/NFL /NDL ignored for preview).");
        }

        if (settings.Verbose) args.Add("/V");
        if (settings.IncludeTimestamps) args.Add("/TS");
        if (settings.FullPath) args.Add("/FP");
        if (settings.PrintSizesAsBytes) args.Add("/BYTES");
        if (hideSize) args.Add("/NS");
        if (hideClass) args.Add("/NC");
        if (hideFileList) args.Add("/NFL");
        if (hideDirList) args.Add("/NDL");
        if (settings.NoProgress) args.Add("/NP");
        if (settings.ShowEta) args.Add("/ETA");
        if (hideHeader) args.Add("/NJH");
        if (hideSummary) args.Add("/NJS");

        if (!string.IsNullOrWhiteSpace(settings.LogFile) && !forceListOnly)
        {
            string logFlag = settings.UnicodeLog ? "/UNILOG" : "/LOG";
            if (settings.LogAppend) logFlag += "+";
            args.Add($"{logFlag}:{settings.LogFile.Trim()}");
            if (settings.TeeToConsole)
            {
                args.Add("/TEE");
            }
        }
        else if (!string.IsNullOrWhiteSpace(settings.LogFile) && forceListOnly)
        {
            adjustments.Add("Dry-run preview: skipped writing to the configured log file.");
        }

        string display = BuildDisplayCommand(args);
        return new RobocopyInvocation(
            FileName: Path.Combine(Environment.SystemDirectory, "robocopy.exe"),
            Arguments: args,
            DisplayCommand: display,
            IsSingleFile: isSingleFile,
            SourceDirectory: srcDir,
            DestinationDirectory: normalizedDst,
            SingleFileName: singleFileName,
            IsDryRun: isDryRun,
            AutoAdjustedNotes: adjustments);
    }

    public static string BuildDisplayCommand(IEnumerable<string> arguments)
    {
        var sb = new StringBuilder("robocopy");
        foreach (string arg in arguments)
        {
            sb.Append(' ');
            sb.Append(QuoteForDisplay(arg));
        }
        return sb.ToString();
    }

    private static string QuoteForDisplay(string arg)
    {
        if (arg.Length == 0)
        {
            return "\"\"";
        }

        // Split /LOG:path cleanly so quotes wrap the path cleanly: /LOG:"C:\my logs\out.txt"
        int colonIdx = arg.IndexOf(':');
        if (arg.StartsWith('/') && colonIdx > 0 && colonIdx < arg.Length - 1)
        {
            string prefix = arg[..(colonIdx + 1)];
            string value = arg[(colonIdx + 1)..];
            if (value.IndexOfAny([' ', '\t', '"', '&', '|', '^', '(', ')']) >= 0)
            {
                return $"{prefix}\"{value}\"";
            }
            return arg;
        }

        if (arg.IndexOfAny([' ', '\t', '"', '&', '|', '^', '(', ')']) >= 0)
        {
            return $"\"{arg}\"";
        }

        return arg;
    }

    private static string NormalizeFlagLetters(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var seen = new HashSet<char>();
        var sb = new StringBuilder();
        foreach (char c in raw.Trim().ToUpperInvariant())
        {
            if (seen.Add(c))
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }

    private static string TrimNonRootSeparators(string fullPath)
    {
        string? root = Path.GetPathRoot(fullPath);
        if (root != null && fullPath.Length <= root.Length)
        {
            return root;
        }

        return fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static string EnsureTrailingSeparator(string path)
    {
        if (path.EndsWith(Path.DirectorySeparatorChar) || path.EndsWith(Path.AltDirectorySeparatorChar))
        {
            return path;
        }

        return path + Path.DirectorySeparatorChar;
    }
}

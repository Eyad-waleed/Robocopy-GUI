using System.Text.RegularExpressions;

namespace RobocopyGUI.Core;

public enum OutputLineKind
{
    Normal,
    Muted,
    Header,
    Copied,
    Skipped,
    Extra,
    Error,
    Summary
}

public sealed record SummaryRow(long Total, long Copied, long Skipped, long Mismatch, long Failed, long Extras);

public sealed record ExitCodeInfo(int ExitCode, string Title, string Explanation, bool IsError, bool HasChanges, bool HasExtras);

public sealed class RobocopyOutputParser
{
    private static readonly Regex SummaryRowRegex = new(
        @"^\s*(Dirs|Files)\s*:\s*(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex ExtraRegex = new(
        @"^\s*\*EXTRA\s+(File|Dir)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex CopiedRegex = new(
        @"^\s*(New File|Newer|Older|Changed|Tweaked|Modified|New Dir|Renamed)\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex SkippedRegex = new(
        @"^\s*(same|named|skipped)\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex ErrorRegex = new(
        @"(^|\s)(ERROR\s+\d+|FAILED|Access is denied|The system cannot find|being used by another process)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public int LiveCopied { get; private set; }
    public int LiveSkipped { get; private set; }
    public int LiveExtras { get; private set; }
    public int LiveErrors { get; private set; }

    public SummaryRow? DirsSummary { get; private set; }
    public SummaryRow? FilesSummary { get; private set; }

    public void Reset()
    {
        LiveCopied = 0;
        LiveSkipped = 0;
        LiveExtras = 0;
        LiveErrors = 0;
        DirsSummary = null;
        FilesSummary = null;
    }

    public OutputLineKind Classify(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return OutputLineKind.Muted;
        }

        string trimmed = line.Trim();

        if (trimmed.StartsWith("----") || trimmed.StartsWith("ROBOCOPY", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("Started :", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("Source :", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("Dest :", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("Files :", StringComparison.OrdinalIgnoreCase) && trimmed.Contains("*.*") ||
            trimmed.StartsWith("Options :", StringComparison.OrdinalIgnoreCase))
        {
            return OutputLineKind.Header;
        }

        var match = SummaryRowRegex.Match(line);
        if (match.Success)
        {
            var row = new SummaryRow(
                Total: long.Parse(match.Groups[2].Value),
                Copied: long.Parse(match.Groups[3].Value),
                Skipped: long.Parse(match.Groups[4].Value),
                Mismatch: long.Parse(match.Groups[5].Value),
                Failed: long.Parse(match.Groups[6].Value),
                Extras: long.Parse(match.Groups[7].Value));

            if (match.Groups[1].Value.Equals("Dirs", StringComparison.OrdinalIgnoreCase))
            {
                DirsSummary = row;
            }
            else
            {
                FilesSummary = row;
            }

            return OutputLineKind.Summary;
        }

        if (trimmed.StartsWith("Bytes :", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("Times :", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("Speed :", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("Ended :", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("Total    Copied", StringComparison.OrdinalIgnoreCase))
        {
            return OutputLineKind.Summary;
        }

        if (ExtraRegex.IsMatch(line))
        {
            LiveExtras++;
            return OutputLineKind.Extra;
        }

        if (ErrorRegex.IsMatch(line))
        {
            LiveErrors++;
            return OutputLineKind.Error;
        }

        if (CopiedRegex.IsMatch(line))
        {
            // Count file actions separately from dir headers when possible
            if (!trimmed.StartsWith("New Dir", StringComparison.OrdinalIgnoreCase))
            {
                LiveCopied++;
            }
            return OutputLineKind.Copied;
        }

        if (SkippedRegex.IsMatch(line))
        {
            LiveSkipped++;
            return OutputLineKind.Skipped;
        }

        // Pure percentage lines like " 45.2%" or "100%"
        if (trimmed.EndsWith('%') && double.TryParse(trimmed[..^1], out _))
        {
            return OutputLineKind.Muted;
        }

        return OutputLineKind.Normal;
    }

    public static ExitCodeInfo DescribeExitCode(int exitCode, bool isDryRun)
    {
        if (exitCode < 0)
        {
            return new ExitCodeInfo(exitCode, "Cancelled", "The operation was stopped before completing.", IsError: true, HasChanges: false, HasExtras: false);
        }

        bool copied = (exitCode & 1) != 0;
        bool extras = (exitCode & 2) != 0;
        bool mismatches = (exitCode & 4) != 0;
        bool failed = (exitCode & 8) != 0;
        bool fatal = (exitCode & 16) != 0;

        if (fatal)
        {
            return new ExitCodeInfo(exitCode, "Serious Error (Code " + exitCode + ")",
                "Robocopy encountered a fatal error (e.g. invalid path, access denied, or insufficient disk space). No files were copied.",
                IsError: true, HasChanges: false, HasExtras: extras);
        }

        var parts = new List<string>();
        if (exitCode == 0)
        {
            parts.Add(isDryRun
                ? "Everything is already in sync. Nothing would be copied or deleted."
                : "No files needed to be copied. Source and destination already match.");
        }
        else
        {
            if (copied) parts.Add(isDryRun ? "Files would be copied." : "Files were copied successfully.");
            if (extras) parts.Add(isDryRun ? "Extra files/folders exist in the destination (check red lines — /MIR or /PURGE would delete them!)." : "Extra files/folders were detected in the destination.");
            if (mismatches) parts.Add("Some mismatched files/folders were found.");
            if (failed) parts.Add("One or more files or folders FAILED to copy (retry limit exceeded). Check red error lines.");
        }

        string title = failed
            ? $"Completed with Errors (Code {exitCode})"
            : isDryRun
                ? $"Dry Run Complete (Code {exitCode})"
                : $"Completed Successfully (Code {exitCode})";

        return new ExitCodeInfo(exitCode, title, string.Join(" ", parts), IsError: failed, HasChanges: copied, HasExtras: extras);
    }
}

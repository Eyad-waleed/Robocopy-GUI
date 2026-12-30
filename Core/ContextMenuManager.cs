using System.Diagnostics;
using System.Text;
using Microsoft.Win32;

namespace RobocopyGUI.Core;

public sealed record ContextMenuStatus(
    bool PerUserInstalled,
    string? PerUserExePath,
    bool AllUsersInstalled,
    string? AllUsersExePath,
    string CurrentExePath)
{
    public bool PerUserMatchesCurrent =>
        PerUserInstalled && !string.IsNullOrEmpty(PerUserExePath) &&
        RobocopyCommandBuilder.PathsEqual(PerUserExePath, CurrentExePath);

    public bool AllUsersMatchesCurrent =>
        AllUsersInstalled && !string.IsNullOrEmpty(AllUsersExePath) &&
        RobocopyCommandBuilder.PathsEqual(AllUsersExePath, CurrentExePath);
}

public static class ContextMenuManager
{
    private const string CopyKeyName = "CopyRobocopy";
    private const string PasteKeyName = "PasteRobocopy";

    private static readonly string[] RelativeCopyKeys =
    [
        $@"*\shell\{CopyKeyName}",
        $@"Directory\shell\{CopyKeyName}"
    ];

    private static readonly string[] RelativePasteKeys =
    [
        $@"Directory\Background\shell\{PasteKeyName}",
        $@"Directory\shell\{PasteKeyName}"
    ];

    public static string GetCurrentExePath()
        => Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "RobocopyGUI.exe");

    public static ContextMenuStatus GetStatus()
    {
        string currentExe = GetCurrentExePath();

        string? perUserCmd = ReadCommandValue(Registry.CurrentUser, @"Software\Classes\Directory\shell\" + CopyKeyName + @"\command");
        string? allUsersCmd = ReadCommandValue(Registry.LocalMachine, @"Software\Classes\Directory\shell\" + CopyKeyName + @"\command");

        return new ContextMenuStatus(
            PerUserInstalled: !string.IsNullOrEmpty(perUserCmd),
            PerUserExePath: ExtractExePath(perUserCmd),
            AllUsersInstalled: !string.IsNullOrEmpty(allUsersCmd),
            AllUsersExePath: ExtractExePath(allUsersCmd),
            CurrentExePath: currentExe);
    }

    /// <summary>
    /// Installs the Explorer context menu for the current user (HKCU) — requires NO administrator privileges.
    /// </summary>
    public static void InstallPerUser(string? exePath = null)
    {
        string exe = exePath ?? GetCurrentExePath();
        string iconValue = $"{exe},0";

        using var classes = Registry.CurrentUser.CreateSubKey(@"Software\Classes", writable: true);
        if (classes == null)
        {
            throw new InvalidOperationException("Unable to open HKCU\\Software\\Classes for writing.");
        }

        // Copy with Robocopy (files & folders)
        foreach (string keyPath in RelativeCopyKeys)
        {
            using var key = classes.CreateSubKey(keyPath, writable: true);
            key.SetValue(null, "Copy with Robocopy");
            key.SetValue("Icon", iconValue);

            using var cmd = key.CreateSubKey("command", writable: true);
            cmd.SetValue(null, $"\"{exe}\" --copy \"%1\"");
        }

        // Paste with Robocopy (folder background uses %V\. to avoid drive-root \" escaping)
        using (var bgKey = classes.CreateSubKey(RelativePasteKeys[0], writable: true))
        {
            bgKey.SetValue(null, "Paste with Robocopy");
            bgKey.SetValue("Icon", iconValue);

            using var cmd = bgKey.CreateSubKey("command", writable: true);
            cmd.SetValue(null, $"\"{exe}\" --paste \"%V\\.\"");
        }

        using (var dirKey = classes.CreateSubKey(RelativePasteKeys[1], writable: true))
        {
            dirKey.SetValue(null, "Paste with Robocopy");
            dirKey.SetValue("Icon", iconValue);

            using var cmd = dirKey.CreateSubKey("command", writable: true);
            cmd.SetValue(null, $"\"{exe}\" --paste \"%1\\.\"");
        }
    }

    public static void UninstallPerUser()
    {
        using var classes = Registry.CurrentUser.OpenSubKey(@"Software\Classes", writable: true);
        if (classes == null) return;

        foreach (string keyPath in RelativeCopyKeys.Concat(RelativePasteKeys))
        {
            classes.DeleteSubKeyTree(keyPath, throwOnMissingSubKey: false);
        }
    }

    /// <summary>
    /// Installs or uninstalls All-Users (HKLM) entries via elevated reg.exe import.
    /// Shows a standard Windows UAC prompt to the user.
    /// </summary>
    public static bool RunElevatedRegScript(string regContent, out string? error)
    {
        error = null;
        string tempFile = Path.Combine(Path.GetTempPath(), $"robocopygui_{Guid.NewGuid():N}.reg");
        try
        {
            File.WriteAllText(tempFile, regContent, new UnicodeEncoding(bigEndian: false, byteOrderMark: true));
            var psi = new ProcessStartInfo
            {
                FileName = "reg.exe",
                Arguments = $"import \"{tempFile}\"",
                Verb = "runas",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };

            using var proc = Process.Start(psi);
            proc?.WaitForExit(30_000);
            if (proc != null && proc.ExitCode != 0)
            {
                error = $"reg.exe exited with code {proc.ExitCode}.";
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
        finally
        {
            try { if (File.Exists(tempFile)) File.Delete(tempFile); } catch { }
        }
    }

    public static string GenerateRegScript(string exePath, bool perUser)
    {
        string root = perUser ? @"HKEY_CURRENT_USER\Software\Classes" : @"HKEY_LOCAL_MACHINE\Software\Classes";
        string escapedExe = exePath.Replace(@"\", @"\\");

        var sb = new StringBuilder();
        sb.AppendLine("Windows Registry Editor Version 5.00");
        sb.AppendLine();
        sb.AppendLine("; Robocopy GUI - Explorer Context Menu Registration");
        sb.AppendLine("; Uses \\. suffix on paste targets to prevent drive-root quote escaping bugs.");
        sb.AppendLine();

        foreach (string key in RelativeCopyKeys)
        {
            sb.AppendLine($@"[{root}\{key}]");
            sb.AppendLine("@=\"Copy with Robocopy\"");
            sb.AppendLine($"\"Icon\"=\"{escapedExe},0\"");
            sb.AppendLine();
            sb.AppendLine($@"[{root}\{key}\command]");
            sb.AppendLine($"@=\"\\\"{escapedExe}\\\" --copy \\\"%1\\\"\"");
            sb.AppendLine();
        }

        sb.AppendLine($@"[{root}\{RelativePasteKeys[0]}]");
        sb.AppendLine("@=\"Paste with Robocopy\"");
        sb.AppendLine($"\"Icon\"=\"{escapedExe},0\"");
        sb.AppendLine();
        sb.AppendLine($@"[{root}\{RelativePasteKeys[0]}\command]");
        sb.AppendLine($"@=\"\\\"{escapedExe}\\\" --paste \\\"%V\\\\.\\\"\"");
        sb.AppendLine();

        sb.AppendLine($@"[{root}\{RelativePasteKeys[1]}]");
        sb.AppendLine("@=\"Paste with Robocopy\"");
        sb.AppendLine($"\"Icon\"=\"{escapedExe},0\"");
        sb.AppendLine();
        sb.AppendLine($@"[{root}\{RelativePasteKeys[1]}\command]");
        sb.AppendLine($"@=\"\\\"{escapedExe}\\\" --paste \\\"%1\\\\.\\\"\"");

        return sb.ToString();
    }

    public static string GenerateUninstallRegScript(bool perUser)
    {
        string root = perUser ? @"HKEY_CURRENT_USER\Software\Classes" : @"HKEY_LOCAL_MACHINE\Software\Classes";
        var sb = new StringBuilder();
        sb.AppendLine("Windows Registry Editor Version 5.00");
        sb.AppendLine();
        foreach (string key in RelativeCopyKeys.Concat(RelativePasteKeys))
        {
            sb.AppendLine($@"[-{root}\{key}]");
        }
        return sb.ToString();
    }

    private static string? ReadCommandValue(RegistryKey hive, string subKeyPath)
    {
        try
        {
            using var key = hive.OpenSubKey(subKeyPath, writable: false);
            return key?.GetValue(null) as string;
        }
        catch
        {
            return null;
        }
    }

    private static string? ExtractExePath(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return null;
        }

        string trimmed = commandLine.Trim();
        if (trimmed.StartsWith('"'))
        {
            int endQuote = trimmed.IndexOf('"', 1);
            if (endQuote > 1)
            {
                return trimmed[1..endQuote];
            }
        }

        int exeIdx = trimmed.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exeIdx > 0)
        {
            return trimmed[..(exeIdx + 4)];
        }

        return trimmed;
    }
}

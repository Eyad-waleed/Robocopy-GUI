using RobocopyGUI.Core;
using RobocopyGUI.UI;

namespace RobocopyGUI;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        PresetStore.EnsureDirectories();
        ApplicationConfiguration.Initialize();

        var defaultLoad = PresetStore.LoadDefault();
        AppTheme.Current = defaultLoad.Settings.DarkMode ? AppTheme.Dark : AppTheme.Light;

        if (args.Length > 0)
        {
            string verb = args[0].Trim().ToLowerInvariant();
            switch (verb)
            {
                case "--copy":
                    HandleCopyCommand(args);
                    return;

                case "--paste":
                    HandlePasteCommand(args, defaultLoad.Settings);
                    return;
            }
        }

        Application.Run(new MainForm());
    }

    private static void HandleCopyCommand(string[] args)
    {
        if (args.Length < 2)
        {
            MessageBox.Show("No source path was provided to --copy.", "Robocopy GUI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string source = RobocopyCommandBuilder.NormalizeIncomingPath(args[1]);
        if (string.IsNullOrEmpty(source) || (!File.Exists(source) && !Directory.Exists(source)))
        {
            MessageBox.Show(
                $"Cannot copy: the selected path does not exist:\n\n{source}",
                "Robocopy GUI",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        try
        {
            PresetStore.SaveCopiedSource(source);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to save copied source path:\n{ex.Message}", "Robocopy GUI", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void HandlePasteCommand(string[] args, RobocopySettings savedSettings)
    {
        string source = PresetStore.ReadCopiedSource();
        if (string.IsNullOrEmpty(source))
        {
            MessageBox.Show(
                "No source file or folder has been copied yet.\n\nRight-click a file or folder and choose \"Copy with Robocopy\" first.",
                "Robocopy GUI",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        if (args.Length < 2)
        {
            MessageBox.Show("No destination folder was provided to --paste.", "Robocopy GUI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string rawDestination = RobocopyCommandBuilder.NormalizeIncomingPath(args[1]);
        bool isSingleFile = File.Exists(source);
        bool useSubfolder = !isSingleFile && savedSettings.PasteIntoSubfolder;
        string resolvedDest = RobocopyCommandBuilder.ResolveEffectiveDestination(source, rawDestination, useSubfolder, isSingleFile);

        var report = SafetyAnalyzer.Analyze(
            source,
            resolvedDest,
            savedSettings,
            isDryRun: savedSettings.ListOnly,
            requirePathsExist: true,
            pasteIntoSubfolder: useSubfolder || isSingleFile);

        // Safety rule: ALWAYS show the confirmation dialog if AlwaysConfirmPaste is enabled,
        // OR if the operation is destructive, OR if it is blocked. Never silently delete files!
        bool mustConfirm = savedSettings.AlwaysConfirmPaste
                           || report.IsBlocked
                           || report.Level == SafetyLevel.Destructive;

        if (!mustConfirm)
        {
            var directInv = RobocopyCommandBuilder.Build(source, resolvedDest, savedSettings, forceListOnly: false);
            Application.Run(new TransferForm(directInv, savedSettings, source, rawDestination, useSubfolder));
            return;
        }

        using var confirm = new PasteConfirmForm(source, rawDestination, savedSettings, initialPasteIntoSubfolder: useSubfolder);
        var result = confirm.ShowDialog();

        if (result == DialogResult.Retry)
        {
            // User clicked "Edit Options..."
            Application.Run(new MainForm(source, rawDestination, confirm.SelectedSettings));
            return;
        }

        if (result == DialogResult.OK)
        {
            var invocation = RobocopyCommandBuilder.Build(
                source,
                confirm.ResolvedDestination,
                confirm.SelectedSettings,
                forceListOnly: confirm.RunAsDryRun,
                ensureVerboseListForPreview: confirm.RunAsDryRun);

            Application.Run(new TransferForm(
                invocation,
                confirm.SelectedSettings,
                source,
                rawDestination,
                confirm.PasteIntoSubfolder));
        }
    }
}

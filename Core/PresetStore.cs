using System.Text;
using System.Text.Json;

namespace RobocopyGUI.Core;

public sealed record LoadPresetResult(RobocopySettings Settings, bool LoadedFromFile, bool WasLegacyDestructive, string? ErrorMessage);

public static class PresetStore
{
    public static readonly string AppDataDirectory =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RobocopyGUI");

    public static readonly string PresetsDirectory =
        Path.Combine(AppDataDirectory, "presets");

    public static readonly string DefaultPresetPath =
        Path.Combine(AppDataDirectory, "default.json");

    public static readonly string SourcePathFile =
        Path.Combine(AppDataDirectory, "source.txt");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static void EnsureDirectories()
    {
        Directory.CreateDirectory(AppDataDirectory);
        Directory.CreateDirectory(PresetsDirectory);
    }

    public static LoadPresetResult LoadDefault()
    {
        if (!File.Exists(DefaultPresetPath))
        {
            return new LoadPresetResult(RobocopySettings.CreateSafeCopyPreset(), LoadedFromFile: false, WasLegacyDestructive: false, ErrorMessage: null);
        }

        return LoadFromFile(DefaultPresetPath);
    }

    public static LoadPresetResult LoadFromFile(string filePath)
    {
        try
        {
            if (!File.Exists(filePath))
            {
                return new LoadPresetResult(RobocopySettings.CreateSafeCopyPreset(), false, false, $"Preset file not found: {filePath}");
            }

            string json = File.ReadAllText(filePath, Encoding.UTF8);
            var settings = JsonSerializer.Deserialize<RobocopySettings>(json, JsonOptions);
            if (settings == null)
            {
                return new LoadPresetResult(RobocopySettings.CreateSafeCopyPreset(), false, false, "Preset file was empty or invalid.");
            }

            settings.Normalize();
            return new LoadPresetResult(settings, true, settings.HasDestructiveFlags, null);
        }
        catch (Exception ex)
        {
            return new LoadPresetResult(RobocopySettings.CreateSafeCopyPreset(), false, false, ex.Message);
        }
    }

    public static void SaveDefault(RobocopySettings settings)
        => SaveToFile(DefaultPresetPath, settings);

    public static void SaveToFile(string filePath, RobocopySettings settings)
    {
        settings.Normalize();
        string? dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string json = JsonSerializer.Serialize(settings, JsonOptions);
        WriteTextAtomically(filePath, json);
    }

    public static void SaveCopiedSource(string sourcePath)
    {
        EnsureDirectories();
        string normalized = RobocopyCommandBuilder.NormalizeIncomingPath(sourcePath);
        WriteTextAtomically(SourcePathFile, normalized);
    }

    public static string ReadCopiedSource()
    {
        if (!File.Exists(SourcePathFile))
        {
            return string.Empty;
        }

        string raw = File.ReadAllText(SourcePathFile, Encoding.UTF8);
        return RobocopyCommandBuilder.NormalizeIncomingPath(raw);
    }

    public static IReadOnlyList<string> ListNamedPresets()
    {
        EnsureDirectories();
        return Directory.EnumerateFiles(PresetsDirectory, "*.json")
            .OrderBy(p => Path.GetFileNameWithoutExtension(p), StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static void WriteTextAtomically(string targetPath, string content)
    {
        string tempPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(tempPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tempPath, targetPath, overwrite: true);
        }
        catch
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
                // Ignore cleanup failure
            }
            throw;
        }
    }
}

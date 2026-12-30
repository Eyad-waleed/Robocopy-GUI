using System.Drawing;
using System.Runtime.InteropServices;
using RobocopyGUI.Core;

namespace RobocopyGUI.UI;

public sealed class ThemePalette
{
    public required bool IsDark { get; init; }
    public required Color WindowBg { get; init; }
    public required Color Surface { get; init; }
    public required Color SurfaceAlt { get; init; }
    public required Color SidebarBg { get; init; }
    public required Color HeaderBg { get; init; }
    public required Color Border { get; init; }
    public required Color BorderStrong { get; init; }
    public required Color TextPrimary { get; init; }
    public required Color TextSecondary { get; init; }
    public required Color TextMuted { get; init; }
    public required Color Accent { get; init; }
    public required Color AccentHover { get; init; }
    public required Color AccentTeal { get; init; }
    public required Color AccentSoft { get; init; }
    public required Color InputBg { get; init; }
    public required Color InputBorder { get; init; }
    public required Color CodeBg { get; init; }
    public required Color CodeText { get; init; }

    public required Color SafeFg { get; init; }
    public required Color SafeBg { get; init; }
    public required Color SafeBorder { get; init; }

    public required Color CautionFg { get; init; }
    public required Color CautionBg { get; init; }
    public required Color CautionBorder { get; init; }

    public required Color DangerFg { get; init; }
    public required Color DangerBg { get; init; }
    public required Color DangerBorder { get; init; }
    public required Color DangerSolid { get; init; }
    public required Color DangerSolidHover { get; init; }

    public Color ForLevelFg(SafetyLevel level) => level switch
    {
        SafetyLevel.Safe => SafeFg,
        SafetyLevel.Caution => CautionFg,
        SafetyLevel.Destructive => DangerFg,
        SafetyLevel.Blocked => DangerFg,
        _ => Accent
    };

    public Color ForLevelBg(SafetyLevel level) => level switch
    {
        SafetyLevel.Safe => SafeBg,
        SafetyLevel.Caution => CautionBg,
        SafetyLevel.Destructive => DangerBg,
        SafetyLevel.Blocked => DangerBg,
        _ => AccentSoft
    };

    public Color ForLevelBorder(SafetyLevel level) => level switch
    {
        SafetyLevel.Safe => SafeBorder,
        SafetyLevel.Caution => CautionBorder,
        SafetyLevel.Destructive => DangerBorder,
        SafetyLevel.Blocked => DangerFg,
        _ => Accent
    };
}

public static class AppTheme
{
    public static readonly ThemePalette Light = new()
    {
        IsDark = false,
        WindowBg = Color.FromArgb(244, 246, 250),
        Surface = Color.White,
        SurfaceAlt = Color.FromArgb(248, 250, 253),
        SidebarBg = Color.FromArgb(238, 242, 248),
        HeaderBg = Color.White,
        Border = Color.FromArgb(218, 224, 234),
        BorderStrong = Color.FromArgb(190, 200, 216),
        TextPrimary = Color.FromArgb(20, 28, 42),
        TextSecondary = Color.FromArgb(68, 80, 99),
        TextMuted = Color.FromArgb(110, 122, 140),
        Accent = Color.FromArgb(14, 110, 235),
        AccentHover = Color.FromArgb(10, 92, 202),
        AccentTeal = Color.FromArgb(16, 185, 179),
        AccentSoft = Color.FromArgb(227, 239, 255),
        InputBg = Color.White,
        InputBorder = Color.FromArgb(196, 206, 220),
        CodeBg = Color.FromArgb(21, 29, 44),
        CodeText = Color.FromArgb(214, 232, 255),

        SafeFg = Color.FromArgb(16, 124, 72),
        SafeBg = Color.FromArgb(230, 247, 238),
        SafeBorder = Color.FromArgb(148, 214, 179),

        CautionFg = Color.FromArgb(162, 92, 8),
        CautionBg = Color.FromArgb(255, 246, 224),
        CautionBorder = Color.FromArgb(242, 201, 114),

        DangerFg = Color.FromArgb(182, 32, 46),
        DangerBg = Color.FromArgb(254, 235, 237),
        DangerBorder = Color.FromArgb(238, 160, 168),
        DangerSolid = Color.FromArgb(198, 40, 52),
        DangerSolidHover = Color.FromArgb(168, 28, 40)
    };

    public static readonly ThemePalette Dark = new()
    {
        IsDark = true,
        WindowBg = Color.FromArgb(18, 23, 33),
        Surface = Color.FromArgb(27, 34, 48),
        SurfaceAlt = Color.FromArgb(34, 43, 60),
        SidebarBg = Color.FromArgb(22, 28, 40),
        HeaderBg = Color.FromArgb(24, 30, 44),
        Border = Color.FromArgb(49, 60, 82),
        BorderStrong = Color.FromArgb(70, 84, 110),
        TextPrimary = Color.FromArgb(235, 240, 248),
        TextSecondary = Color.FromArgb(184, 196, 214),
        TextMuted = Color.FromArgb(132, 146, 168),
        Accent = Color.FromArgb(56, 146, 255),
        AccentHover = Color.FromArgb(84, 164, 255),
        AccentTeal = Color.FromArgb(34, 211, 204),
        AccentSoft = Color.FromArgb(30, 56, 92),
        InputBg = Color.FromArgb(20, 26, 38),
        InputBorder = Color.FromArgb(62, 76, 102),
        CodeBg = Color.FromArgb(12, 16, 24),
        CodeText = Color.FromArgb(196, 224, 255),

        SafeFg = Color.FromArgb(74, 222, 148),
        SafeBg = Color.FromArgb(18, 52, 36),
        SafeBorder = Color.FromArgb(36, 112, 76),

        CautionFg = Color.FromArgb(252, 194, 72),
        CautionBg = Color.FromArgb(60, 44, 16),
        CautionBorder = Color.FromArgb(130, 92, 28),

        DangerFg = Color.FromArgb(255, 118, 130),
        DangerBg = Color.FromArgb(64, 22, 28),
        DangerBorder = Color.FromArgb(140, 46, 56),
        DangerSolid = Color.FromArgb(205, 48, 60),
        DangerSolidHover = Color.FromArgb(228, 64, 76)
    };

    public static ThemePalette Current { get; set; } = Light;

    public static Font FontTitle { get; } = new("Segoe UI Semibold", 13.5f, FontStyle.Bold);
    public static Font FontHeading { get; } = new("Segoe UI Semibold", 11.25f, FontStyle.Bold);
    public static Font FontCardTitle { get; } = new("Segoe UI Semibold", 9.5f, FontStyle.Bold);
    public static Font FontBody { get; } = new("Segoe UI", 9.25f, FontStyle.Regular);
    public static Font FontBodyBold { get; } = new("Segoe UI Semibold", 9.25f, FontStyle.Bold);
    public static Font FontSmall { get; } = new("Segoe UI", 8.25f, FontStyle.Regular);
    public static Font FontSmallBold { get; } = new("Segoe UI Semibold", 8.25f, FontStyle.Bold);
    public static Font FontMono { get; } = new("Consolas", 9f, FontStyle.Regular);

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    public static void ApplyWindowChrome(Form form, bool dark)
    {
        try
        {
            if (form.IsHandleCreated)
            {
                int value = dark ? 1 : 0;
                DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref value, sizeof(int));
            }
        }
        catch
        {
            // Older Windows versions safely ignore
        }
    }
}

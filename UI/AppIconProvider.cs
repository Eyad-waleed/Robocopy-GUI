using System.Drawing;
using System.Reflection;

namespace RobocopyGUI.UI;

public static class AppIconProvider
{
    private static Icon? _cachedIcon;
    private static Image? _cachedLogo;

    public static Icon GetAppIcon()
    {
        if (_cachedIcon != null)
        {
            return _cachedIcon;
        }

        try
        {
            var asm = Assembly.GetExecutingAssembly();
            string? resName = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith("app.ico", StringComparison.OrdinalIgnoreCase));

            if (resName != null)
            {
                using var stream = asm.GetManifestResourceStream(resName);
                if (stream != null)
                {
                    _cachedIcon = new Icon(stream);
                    return _cachedIcon;
                }
            }
        }
        catch
        {
            // Fallback below
        }

        try
        {
            string? exe = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
            {
                _cachedIcon = Icon.ExtractAssociatedIcon(exe);
                if (_cachedIcon != null) return _cachedIcon;
            }
        }
        catch
        {
            // Fallback below
        }

        return SystemIcons.Application;
    }

    public static Image GetLogoImage()
    {
        if (_cachedLogo != null)
        {
            return _cachedLogo;
        }

        try
        {
            var asm = Assembly.GetExecutingAssembly();
            string? resName = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith("icon_preview.png", StringComparison.OrdinalIgnoreCase));

            if (resName != null)
            {
                using var stream = asm.GetManifestResourceStream(resName);
                if (stream != null)
                {
                    using var temp = Image.FromStream(stream);
                    _cachedLogo = new Bitmap(temp);
                    return _cachedLogo;
                }
            }
        }
        catch
        {
            // Fallback below
        }

        _cachedLogo = GetAppIcon().ToBitmap();
        return _cachedLogo;
    }
}

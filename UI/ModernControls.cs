using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace RobocopyGUI.UI;

internal static class GraphicsExtensions
{
    public static Color ResolveBackground(Control? control, Color fallback)
    {
        var cur = control;
        while (cur != null)
        {
            if (cur is CardPanel card)
            {
                return card.CustomFill ?? AppTheme.Current.Surface;
            }
            if (cur.BackColor.A == 255 && cur.BackColor != Color.Transparent)
            {
                return cur.BackColor;
            }
            cur = cur.Parent;
        }
        return fallback;
    }

    public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        int diameter = radius * 2;
        var path = new GraphicsPath();
        if (radius <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }

        int d = Math.Min(diameter, Math.Min(bounds.Width, bounds.Height));
        var arc = new Rectangle(bounds.Location, new Size(d, d));

        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - d;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - d;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }
}

public class GradientBar : Control
{
    public GradientBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Height = 4;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var t = AppTheme.Current;
        if (Width <= 0 || Height <= 0) return;
        using var brush = new LinearGradientBrush(ClientRectangle, t.Accent, t.AccentTeal, LinearGradientMode.Horizontal);
        e.Graphics.FillRectangle(brush, ClientRectangle);
    }
}

public class CardPanel : Panel
{
    public int CornerRadius { get; set; } = 10;
    public Color? CustomFill { get; set; }
    public Color? CustomBorder { get; set; }
    public Color? LeftAccentColor { get; set; }
    public int LeftAccentWidth { get; set; } = 4;

    public CardPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Padding = new Padding(14);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var t = AppTheme.Current;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // Paint parent background in corners to avoid harsh rectangular artifacts.
        Color parentBg = GraphicsExtensions.ResolveBackground(Parent, t.WindowBg);
        g.Clear(parentBg);

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        if (rect.Width <= 0 || rect.Height <= 0) return;

        using var path = GraphicsExtensions.RoundedRect(rect, CornerRadius);
        using (var fill = new SolidBrush(CustomFill ?? t.Surface))
        {
            g.FillPath(fill, path);
        }

        if (LeftAccentColor.HasValue)
        {
            var prevClip = g.Clip;
            g.SetClip(path);
            using var accentBrush = new SolidBrush(LeftAccentColor.Value);
            g.FillRectangle(accentBrush, 0, 0, LeftAccentWidth, Height);
            g.Clip = prevClip;
        }

        using var pen = new Pen(CustomBorder ?? t.Border, 1f);
        g.DrawPath(pen, path);
    }
}

public enum ModernButtonStyle
{
    Primary,
    Secondary,
    Danger,
    Success,
    Ghost,
    Nav
}

public class ModernButton : Button
{
    public ModernButtonStyle Style { get; set; } = ModernButtonStyle.Secondary;
    public bool IsActiveNav { get; set; }
    public int CornerRadius { get; set; } = 7;

    private bool _hovered;
    private bool _pressed;

    public ModernButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Font = AppTheme.FontBodyBold;
        Size = new Size(120, 34);
    }

    protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs mevent) { if (mevent.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(mevent); }
    protected override void OnMouseUp(MouseEventArgs mevent) { _pressed = false; Invalidate(); base.OnMouseUp(mevent); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var t = AppTheme.Current;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        g.Clear(GraphicsExtensions.ResolveBackground(Parent, t.WindowBg));

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        if (rect.Width <= 0 || rect.Height <= 0) return;

        Color bg, fg, border;
        bool drawBorder = false;

        switch (Style)
        {
            case ModernButtonStyle.Primary:
                bg = !Enabled ? (t.IsDark ? Color.FromArgb(46, 54, 68) : Color.FromArgb(204, 212, 224))
                    : _pressed ? ControlPaint.Dark(t.Accent, 0.08f)
                    : _hovered ? t.AccentHover
                    : t.Accent;
                fg = !Enabled ? t.TextMuted : Color.White;
                border = bg;
                break;

            case ModernButtonStyle.Danger:
                bg = !Enabled ? (t.IsDark ? Color.FromArgb(46, 54, 68) : Color.FromArgb(224, 210, 212))
                    : _pressed ? ControlPaint.Dark(t.DangerSolid, 0.08f)
                    : _hovered ? t.DangerSolidHover
                    : t.DangerSolid;
                fg = !Enabled ? t.TextMuted : Color.White;
                border = bg;
                break;

            case ModernButtonStyle.Success:
                var safeBase = t.IsDark ? Color.FromArgb(28, 152, 92) : Color.FromArgb(20, 138, 82);
                bg = !Enabled ? (t.IsDark ? Color.FromArgb(46, 54, 68) : Color.FromArgb(204, 212, 224))
                    : _pressed ? ControlPaint.Dark(safeBase, 0.08f)
                    : _hovered ? ControlPaint.Light(safeBase, 0.08f)
                    : safeBase;
                fg = !Enabled ? t.TextMuted : Color.White;
                border = bg;
                break;

            case ModernButtonStyle.Ghost:
                bg = _hovered && Enabled ? t.SurfaceAlt : Color.Transparent;
                fg = !Enabled ? t.TextMuted : t.TextSecondary;
                border = Color.Transparent;
                break;

            case ModernButtonStyle.Nav:
                bg = IsActiveNav ? t.AccentSoft : (_hovered && Enabled ? (t.IsDark ? Color.FromArgb(32, 42, 60) : Color.FromArgb(226, 232, 242)) : Color.Transparent);
                fg = IsActiveNav ? t.Accent : t.TextSecondary;
                border = Color.Transparent;
                break;

            default: // Secondary
                bg = !Enabled ? t.SurfaceAlt
                    : _pressed ? (t.IsDark ? Color.FromArgb(44, 54, 74) : Color.FromArgb(228, 234, 244))
                    : _hovered ? t.SurfaceAlt
                    : t.Surface;
                fg = !Enabled ? t.TextMuted : t.TextPrimary;
                border = _hovered && Enabled ? t.BorderStrong : t.Border;
                drawBorder = true;
                break;
        }

        using var path = GraphicsExtensions.RoundedRect(rect, CornerRadius);
        if (bg.A > 0)
        {
            using var fill = new SolidBrush(bg);
            g.FillPath(fill, path);
        }

        if (drawBorder)
        {
            using var pen = new Pen(border, 1f);
            g.DrawPath(pen, path);
        }

        if (Style == ModernButtonStyle.Nav && IsActiveNav)
        {
            using var pill = new SolidBrush(t.Accent);
            using var pillPath = GraphicsExtensions.RoundedRect(new Rectangle(2, 8, 4, Math.Max(8, Height - 16)), 2);
            g.FillPath(pill, pillPath);
        }

        var textRect = Style == ModernButtonStyle.Nav
            ? new Rectangle(16, 0, Width - 22, Height)
            : new Rectangle(8, 0, Width - 16, Height);

        TextFormatFlags flags = (Style == ModernButtonStyle.Nav ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter)
                                | TextFormatFlags.VerticalCenter
                                | TextFormatFlags.EndEllipsis
                                | TextFormatFlags.SingleLine
                                | TextFormatFlags.NoPrefix;

        Font drawFont = Style == ModernButtonStyle.Nav && IsActiveNav ? AppTheme.FontBodyBold : Font;
        TextRenderer.DrawText(g, Text, drawFont, textRect, fg, flags);

        if (Focused && ShowFocusCues && Style != ModernButtonStyle.Nav)
        {
            var focusRect = Rectangle.Inflate(rect, -3, -3);
            using var focusPen = new Pen(t.Accent, 1f) { DashStyle = DashStyle.Dot };
            using var focusPath = GraphicsExtensions.RoundedRect(focusRect, Math.Max(2, CornerRadius - 2));
            g.DrawPath(focusPen, focusPath);
        }
    }
}

public class StatusBadge : Control
{
    private Color _bgColor;
    private Color _fgColor;
    private Color _borderColor;

    public StatusBadge()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Font = AppTheme.FontSmallBold;
        Height = 28;
        _bgColor = AppTheme.Current.SafeBg;
        _fgColor = AppTheme.Current.SafeFg;
        _borderColor = AppTheme.Current.SafeBorder;
    }

    public void SetState(string text, Color bg, Color fg, Color border)
    {
        Text = text;
        _bgColor = bg;
        _fgColor = fg;
        _borderColor = border;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(GraphicsExtensions.ResolveBackground(Parent, AppTheme.Current.HeaderBg));

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        if (rect.Width <= 0 || rect.Height <= 0) return;

        using var path = GraphicsExtensions.RoundedRect(rect, rect.Height / 2);
        using (var brush = new SolidBrush(_bgColor))
        {
            g.FillPath(brush, path);
        }
        using (var pen = new Pen(_borderColor, 1f))
        {
            g.DrawPath(pen, path);
        }

        // Small status dot on the left
        int dotSize = 7;
        int dotY = (Height - dotSize) / 2;
        using (var dotBrush = new SolidBrush(_fgColor))
        {
            g.FillEllipse(dotBrush, 12, dotY, dotSize, dotSize);
        }

        var textRect = new Rectangle(24, 0, Width - 34, Height);
        TextRenderer.DrawText(g, Text, Font, textRect, _fgColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

public class ModeCard : Control
{
    public string Title { get; set; } = "";
    public string FlagTag { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsDangerous { get; set; }
    public bool IsSelected { get; set; }

    private bool _hovered;

    public ModeCard()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Cursor = Cursors.Hand;
        Size = new Size(180, 92);
    }

    protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var t = AppTheme.Current;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(GraphicsExtensions.ResolveBackground(Parent, t.Surface));

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        if (rect.Width <= 0 || rect.Height <= 0) return;

        Color accent = IsDangerous ? t.DangerFg : t.SafeFg;
        Color fill = IsSelected
            ? (IsDangerous ? t.DangerBg : t.AccentSoft)
            : (_hovered ? t.SurfaceAlt : t.Surface);
        Color border = IsSelected
            ? (IsDangerous ? t.DangerFg : t.Accent)
            : (_hovered ? t.BorderStrong : t.Border);

        using var path = GraphicsExtensions.RoundedRect(rect, 9);
        using (var fb = new SolidBrush(fill)) g.FillPath(fb, path);
        using (var pen = new Pen(border, IsSelected ? 2f : 1f)) g.DrawPath(pen, path);

        // Title
        Color titleColor = IsSelected ? (IsDangerous ? t.DangerFg : t.Accent) : t.TextPrimary;
        TextRenderer.DrawText(g, Title, AppTheme.FontCardTitle, new Rectangle(12, 10, Width - 24, 22), titleColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        // Flag pill
        Size tagSize = TextRenderer.MeasureText(FlagTag, AppTheme.FontSmallBold);
        var tagRect = new Rectangle(12, 34, Math.Min(Width - 24, tagSize.Width + 10), 19);
        using (var tagPath = GraphicsExtensions.RoundedRect(tagRect, 4))
        using (var tagBg = new SolidBrush(IsDangerous ? t.DangerBg : t.SafeBg))
        using (var tagBorder = new Pen(IsDangerous ? t.DangerBorder : t.SafeBorder, 1f))
        {
            g.FillPath(tagBg, tagPath);
            g.DrawPath(tagBorder, tagPath);
        }
        TextRenderer.DrawText(g, FlagTag, AppTheme.FontSmallBold, tagRect, accent,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        // Description
        TextRenderer.DrawText(g, Description, AppTheme.FontSmall, new Rectangle(12, 57, Width - 24, Height - 64), t.TextSecondary,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

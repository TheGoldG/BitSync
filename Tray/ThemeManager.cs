using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace BitSync.Tray;

public sealed record ThemePalette(
    bool IsDark,
    Color Surface,
    Color SurfaceElevated,
    Color Border,
    Color SpecularHighlight,
    Color Hover,
    Color HoverBorder,
    Color TextPrimary,
    Color TextSecondary,
    Color TextDisabled,
    Color Separator,
    Color GlassPillBg,
    Color GlassPillFg,
    Color PrismWarm,
    Color PrismCool);

public static class ThemeManager
{
    private const int DWMWA_USE_IMMUTABLE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static bool IsSystemDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int appsLight)
                return appsLight == 0;
            if (key?.GetValue("SystemUsesLightTheme") is int sysLight)
                return sysLight == 0;
        }
        catch
        {
            // Default to dark if registry read fails.
        }
        return true;
    }

    public static ThemePalette GetCurrentPalette()
    {
        bool isDark = IsSystemDarkMode();
        return isDark
            ? new ThemePalette(
                IsDark: true,
                Surface: Color.FromArgb(22, 24, 30),
                SurfaceElevated: Color.FromArgb(26, 29, 36),
                Border: Color.FromArgb(54, 59, 72),
                SpecularHighlight: Color.FromArgb(85, 255, 255, 255),
                Hover: Color.FromArgb(40, 44, 54),
                HoverBorder: Color.FromArgb(74, 80, 98),
                TextPrimary: Color.FromArgb(245, 247, 250),
                TextSecondary: Color.FromArgb(158, 165, 182),
                TextDisabled: Color.FromArgb(120, 126, 142),
                Separator: Color.FromArgb(46, 50, 62),
                GlassPillBg: Color.FromArgb(38, 42, 52),
                GlassPillFg: Color.FromArgb(245, 247, 250),
                PrismWarm: Color.FromArgb(140, 235, 95, 120),
                PrismCool: Color.FromArgb(140, 110, 210, 245))
            : new ThemePalette(
                IsDark: false,
                Surface: Color.FromArgb(245, 247, 251),
                SurfaceElevated: Color.FromArgb(250, 251, 254),
                Border: Color.FromArgb(212, 217, 228),
                SpecularHighlight: Color.FromArgb(200, 255, 255, 255),
                Hover: Color.FromArgb(230, 234, 243),
                HoverBorder: Color.FromArgb(196, 203, 218),
                TextPrimary: Color.FromArgb(17, 19, 24),
                TextSecondary: Color.FromArgb(92, 99, 114),
                TextDisabled: Color.FromArgb(132, 138, 152),
                Separator: Color.FromArgb(222, 226, 236),
                GlassPillBg: Color.FromArgb(236, 239, 246),
                GlassPillFg: Color.FromArgb(17, 19, 24),
                PrismWarm: Color.FromArgb(130, 225, 85, 110),
                PrismCool: Color.FromArgb(130, 95, 195, 235));
    }

    public static void ApplyDarkTitleBar(IntPtr hwnd, bool isDark)
    {
        try
        {
            int useDark = isDark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMUTABLE_DARK_MODE, ref useDark, sizeof(int));
        }
        catch
        {
            // Ignore on older Windows 10 builds.
        }
    }

    public static void ApplyRoundedCorners(IntPtr hwnd)
    {
        try
        {
            int pref = DWMWCP_ROUND;
            DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
        }
        catch
        {
            // Ignore on Windows 10.
        }
    }
}

public sealed class ThemedMenuRenderer : ToolStripProfessionalRenderer
{
    private readonly ThemePalette _palette;

    public ThemedMenuRenderer(ThemePalette palette)
        : base(new ThemedColorTable(palette))
    {
        _palette = palette;
        RoundedEdges = false;
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        var g = e.Graphics;
        if (e.AffectedBounds.Width <= 0 || e.AffectedBounds.Height <= 0)
            return;

        using var bgBrush = new LinearGradientBrush(
            e.AffectedBounds,
            _palette.SurfaceElevated,
            _palette.Surface,
            LinearGradientMode.Vertical);
        g.FillRectangle(bgBrush, e.AffectedBounds);

        // Subtle glass specular sheen along the top edge
        using var sheenPen = new Pen(_palette.SpecularHighlight, 1f);
        g.DrawLine(sheenPen, 1, 1, e.AffectedBounds.Width - 2, 1);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        var g = e.Graphics;
        var rect = new Rectangle(0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
        using var borderPen = new Pen(_palette.Border, 1f);
        g.DrawRectangle(borderPen, rect);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var rect = new Rectangle(5, 1, e.Item.Width - 10, e.Item.Height - 2);
        if (e.Item.Selected && e.Item.Enabled)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(_palette.Hover);
            using var borderPen = new Pen(_palette.HoverBorder, 1f);
            using var path = CreateRoundedRect(rect, 6);
            e.Graphics.FillPath(brush, path);
            e.Graphics.DrawPath(borderPen, path);
        }
        else
        {
            using var brush = new SolidBrush(Color.Transparent);
            e.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, e.Item.Size));
        }
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? _palette.TextPrimary : _palette.TextDisabled;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = e.Item?.Enabled == false ? _palette.TextDisabled : _palette.TextSecondary;
        base.OnRenderArrow(e);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        int y = e.Item.Height / 2;
        using var pen = new Pen(_palette.Separator, 1f);
        e.Graphics.DrawLine(pen, 12, y, e.Item.Width - 12, y);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var box = new Rectangle(e.ImageRectangle.Left + 2, e.ImageRectangle.Top + 2, 15, 15);
        using var bgBrush = new SolidBrush(_palette.GlassPillBg);
        using var borderPen = new Pen(_palette.HoverBorder, 1f);
        using var path = CreateRoundedRect(box, 4);
        e.Graphics.FillPath(bgBrush, path);
        e.Graphics.DrawPath(borderPen, path);

        using var pen = new Pen(_palette.GlassPillFg, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        e.Graphics.DrawLines(pen, new[]
        {
            new Point(box.Left + 3, box.Top + 8),
            new Point(box.Left + 6, box.Top + 11),
            new Point(box.Left + 11, box.Top + 4)
        });
    }

    private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private sealed class ThemedColorTable(ThemePalette palette) : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => palette.Surface;
        public override Color ImageMarginGradientBegin => palette.Surface;
        public override Color ImageMarginGradientMiddle => palette.Surface;
        public override Color ImageMarginGradientEnd => palette.Surface;
        public override Color MenuBorder => palette.Border;
        public override Color MenuItemBorder => palette.HoverBorder;
        public override Color MenuItemSelected => palette.Hover;
        public override Color SeparatorDark => palette.Separator;
        public override Color SeparatorLight => palette.Separator;
    }
}

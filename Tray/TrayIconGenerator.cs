using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using BitSync.Core;

namespace BitSync.Tray;

/// <summary>
/// Generates and caches crisp 32x32 system tray icons displaying the active sample rate
/// (e.g. "44", "48", "96", "192") with color-coded Hi-Res / Lossless / Paused styling.
/// </summary>
public sealed class TrayIconGenerator : IDisposable
{
    private readonly record struct IconKey(string Label, bool IsHiRes, bool IsPaused, bool IsHighBitDepth);

    private readonly Dictionary<IconKey, Icon> _cache = new();
    private bool _disposed;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public Icon GetIcon(AudioFormat format, bool autoSwitchEnabled)
    {
        string label = format.IsValid ? format.ShortRateLabel : "--";
        bool isHiRes = format.SampleRate > 48000;
        bool isPaused = !autoSwitchEnabled;
        bool isHighBit = format.BitDepth >= 24;

        var key = new IconKey(label, isHiRes, isPaused, isHighBit);
        if (_cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var created = RenderBadgeIcon(key);
        _cache[key] = created;
        return created;
    }

    private static Icon RenderBadgeIcon(IconKey key)
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.Transparent);

        Color topColor;
        Color bottomColor;
        Color borderColor;
        Color textColor;
        Color barColor;

        if (key.IsPaused)
        {
            topColor = Color.FromArgb(72, 78, 94);
            bottomColor = Color.FromArgb(50, 55, 68);
            borderColor = Color.FromArgb(112, 120, 140);
            textColor = Color.FromArgb(230, 234, 242);
            barColor = Color.FromArgb(150, 230, 234, 242);
        }
        else if (key.IsHiRes)
        {
            // Hi-Res Lossless (> 48 kHz): warm audiophile gold badge with ultra-high-contrast dark text.
            topColor = Color.FromArgb(250, 184, 48);
            bottomColor = Color.FromArgb(222, 132, 18);
            borderColor = Color.FromArgb(255, 214, 102);
            textColor = Color.FromArgb(18, 20, 26);
            barColor = Color.FromArgb(190, 18, 20, 26);
        }
        else
        {
            // Standard Lossless (44.1 / 48 kHz): signature BitSync crimson badge with crisp white text.
            topColor = Color.FromArgb(244, 48, 76);
            bottomColor = Color.FromArgb(194, 24, 52);
            borderColor = Color.FromArgb(255, 102, 124);
            textColor = Color.White;
            barColor = Color.FromArgb(205, 255, 255, 255);
        }

        var bounds = new Rectangle(1, 1, 30, 30);
        using (var path = CreateRoundedRect(bounds, 8))
        using (var bgBrush = new LinearGradientBrush(bounds, topColor, bottomColor, LinearGradientMode.Vertical))
        using (var borderPen = new Pen(borderColor, 1.2f))
        {
            g.FillPath(bgBrush, path);
            g.DrawPath(borderPen, path);
        }

        float fontSize = key.Label.Length >= 3 ? 9.5f : 12.2f;
        using (var font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Point))
        using (var textBrush = new SolidBrush(textColor))
        using (var sf = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap
        })
        {
            int yOffset = key.IsHighBitDepth ? -1 : 0;
            var textRect = new RectangleF(0, yOffset, 32, 31);
            g.DrawString(key.Label, font, textBrush, textRect, sf);
        }

        if (key.IsHighBitDepth)
        {
            using var barPen = new Pen(barColor, 2.0f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(barPen, 10, 26, 22, 26);
        }

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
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

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        foreach (var icon in _cache.Values)
        {
            icon.Dispose();
        }
        _cache.Clear();
    }
}

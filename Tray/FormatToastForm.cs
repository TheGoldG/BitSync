using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace BitSync.Tray;

public enum ToastBadgeTone
{
    None,
    Lossless,
    HiRes,
    Atmos,
    Warning,
    Neutral
}

public sealed class FormatToastForm : Form
{
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_TOPMOST = 0x00000008;

    private static FormatToastForm? _activeToast;

    private readonly ThemePalette _palette;
    private readonly string _formatText;
    private readonly string? _subtitleText;
    private readonly string? _badgeText;
    private readonly ToastBadgeTone _badgeTone;
    private readonly System.Windows.Forms.Timer _animTimer;
    private readonly int _targetY;
    private readonly int _slideOffsetPx;
    private int _phase; // 0 = fade+slide in, 1 = hold, 2 = fade out
    private int _holdTicks;
    private bool _isHovered;

    private FormatToastForm(
        string formatText,
        string? subtitleText,
        string? badgeText,
        ToastBadgeTone badgeTone,
        ThemePalette palette)
    {
        _formatText = formatText;
        _subtitleText = string.IsNullOrWhiteSpace(subtitleText) ? null : subtitleText;
        _badgeText = string.IsNullOrWhiteSpace(badgeText) ? null : badgeText.Trim();
        _badgeTone = _badgeText is null ? ToastBadgeTone.None : badgeTone;
        _palette = palette;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = palette.SurfaceElevated;
        Opacity = 0.0;

        float scale = DeviceDpi / 96f;
        int minWidth = (int)Math.Round((_subtitleText is not null ? 248 : 204) * scale);
        int maxWidth = (int)Math.Round(356 * scale);
        int height = (int)Math.Round((_subtitleText is not null ? 62 : 46) * scale);
        int margin = (int)Math.Round(16 * scale);
        _slideOffsetPx = (int)Math.Round(7 * scale);

        int measuredWidth = MeasureDesiredWidth(scale, minWidth, maxWidth);
        Size = new Size(measuredWidth, height);

        var workArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        int targetX = workArea.Right - Width - margin;
        _targetY = workArea.Bottom - Height - margin;
        Location = new Point(targetX, _targetY + _slideOffsetPx);

        Click += (_, _) => CloseToast();
        MouseEnter += (_, _) => _isHovered = true;
        MouseLeave += (_, _) => _isHovered = false;

        _animTimer = new System.Windows.Forms.Timer { Interval = 16 };
        _animTimer.Tick += OnAnimationTick;
    }

    private int MeasureDesiredWidth(float scale, int minWidth, int maxWidth)
    {
        try
        {
            using var bmp = new Bitmap(1, 1);
            using var g = Graphics.FromImage(bmp);
            using var titleFont = new Font("Segoe UI Semibold", 10.5f, FontStyle.Bold);
            float topRowWidth = g.MeasureString(_formatText, titleFont).Width;

            if (_badgeText is not null)
            {
                using var badgeFont = new Font("Segoe UI Semibold", 7.2f, FontStyle.Bold);
                float pillWidth = g.MeasureString(_badgeText, badgeFont).Width + (16 * scale);
                topRowWidth += pillWidth + (8 * scale);
            }

            float bottomRowWidth = 0f;
            if (_subtitleText is not null)
            {
                using var subFont = new Font("Segoe UI", 8.5f, FontStyle.Regular);
                bottomRowWidth = g.MeasureString(_subtitleText, subFont).Width;
            }

            int desired = (int)Math.Ceiling(Math.Max(topRowWidth, bottomRowWidth) + (32 * scale));
            return Math.Clamp(desired, minWidth, maxWidth);
        }
        catch
        {
            return minWidth;
        }
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST;
            return cp;
        }
    }

    public static void ShowToast(
        string formatText,
        string? subtitleText = null,
        string? badgeText = null,
        ToastBadgeTone badgeTone = ToastBadgeTone.None)
    {
        if (_activeToast is not null && !_activeToast.IsDisposed)
        {
            _activeToast.CloseToast();
        }

        var palette = ThemeManager.GetCurrentPalette();
        var toast = new FormatToastForm(formatText, subtitleText, badgeText, badgeTone, palette);
        _activeToast = toast;
        toast.Show();
        ThemeManager.ApplyRoundedCorners(toast.Handle);
        toast._animTimer.Start();
    }

    private void OnAnimationTick(object? sender, EventArgs e)
    {
        if (_phase == 0)
        {
            double nextOpacity = Math.Min(0.95, Opacity + 0.13);
            Opacity = nextOpacity;

            double progress = Math.Clamp(nextOpacity / 0.95, 0.0, 1.0);
            double eased = 1.0 - Math.Pow(1.0 - progress, 3);
            int currentY = _targetY + (int)Math.Round(_slideOffsetPx * (1.0 - eased));
            if (Top != currentY)
            {
                Top = currentY;
            }

            if (nextOpacity >= 0.94)
            {
                Top = _targetY;
                _phase = 1;
                _holdTicks = 0;
            }
        }
        else if (_phase == 1)
        {
            if (_isHovered)
                return;

            _holdTicks++;
            if (_holdTicks >= 135) // ~2.15 seconds
            {
                _phase = 2;
            }
        }
        else
        {
            if (_isHovered)
            {
                Opacity = 0.95;
                _phase = 1;
                _holdTicks = 80;
                return;
            }

            Opacity = Math.Max(0.0, Opacity - 0.08);
            if (Opacity <= 0.01)
            {
                CloseToast();
            }
        }
    }

    private void CloseToast()
    {
        _animTimer.Stop();
        _animTimer.Dispose();
        if (ReferenceEquals(_activeToast, this))
            _activeToast = null;
        if (!IsDisposed)
            Close();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (ClientRectangle.Width <= 0 || ClientRectangle.Height <= 0)
            return;

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        using (var bgBrush = new LinearGradientBrush(
            ClientRectangle,
            _palette.SurfaceElevated,
            _palette.Surface,
            LinearGradientMode.Vertical))
        {
            g.FillRectangle(bgBrush, ClientRectangle);
        }

        // Subtle top specular highlight inside border.
        using (var specPen = new Pen(_palette.SpecularHighlight, 1f))
        {
            g.DrawLine(specPen, 8, 1, Width - 9, 1);
        }

        using (var borderPen = new Pen(_palette.Border, 1f))
        {
            g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
        }

        float scale = DeviceDpi / 96f;
        int padX = (int)Math.Round(12 * scale);

        using var titleFont = new Font("Segoe UI Semibold", 10.5f, FontStyle.Bold);
        using var primaryBrush = new SolidBrush(_palette.TextPrimary);

        if (_subtitleText is null)
        {
            var rowRect = new Rectangle(padX, 0, Width - (padX * 2), Height);
            DrawFormatAndBadgeRow(g, rowRect, titleFont, primaryBrush, scale);
        }
        else
        {
            int titleHeight = (int)Math.Round(Height * 0.54f);
            var titleRect = new Rectangle(padX, (int)Math.Round(3 * scale), Width - (padX * 2), titleHeight);
            var subtitleRect = new Rectangle(padX, titleHeight - (int)Math.Round(1 * scale), Width - (padX * 2), Height - titleHeight - (int)Math.Round(2 * scale));

            DrawFormatAndBadgeRow(g, titleRect, titleFont, primaryBrush, scale);

            using var subFont = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            using var secondaryBrush = new SolidBrush(_palette.TextSecondary);
            using var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap,
                Trimming = StringTrimming.EllipsisCharacter
            };
            g.DrawString(_subtitleText, subFont, secondaryBrush, subtitleRect, sf);
        }
    }

    private void DrawFormatAndBadgeRow(
        Graphics g,
        Rectangle rowRect,
        Font titleFont,
        Brush primaryBrush,
        float scale)
    {
        if (_badgeText is null)
        {
            using var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap,
                Trimming = StringTrimming.EllipsisCharacter
            };
            g.DrawString(_formatText, titleFont, primaryBrush, rowRect, sf);
            return;
        }

        using var badgeFont = new Font("Segoe UI Semibold", 7.2f, FontStyle.Bold);
        SizeF formatSize = g.MeasureString(_formatText, titleFont);
        SizeF badgeTextSize = g.MeasureString(_badgeText, badgeFont);

        int pillPadX = (int)Math.Round(6 * scale);
        int pillWidth = (int)Math.Ceiling(badgeTextSize.Width) + (pillPadX * 2);
        int pillHeight = (int)Math.Round(17 * scale);
        int gap = (int)Math.Round(6 * scale);

        int totalWidth = (int)Math.Ceiling(formatSize.Width) + gap + pillWidth;
        int startX = rowRect.Left + Math.Max(0, (rowRect.Width - totalWidth) / 2);
        float centerY = rowRect.Top + (rowRect.Height / 2f);

        var formatLayout = new RectangleF(
            startX,
            rowRect.Top,
            Math.Min(formatSize.Width + (4 * scale), Math.Max(40, rowRect.Width - pillWidth - gap)),
            rowRect.Height);

        using (var leftSf = new StringFormat
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        })
        {
            g.DrawString(_formatText, titleFont, primaryBrush, formatLayout, leftSf);
        }

        int pillX = (int)Math.Round(formatLayout.Right) + (gap / 2);
        int pillY = (int)Math.Round(centerY - (pillHeight / 2f));
        var pillRect = new Rectangle(pillX, pillY, pillWidth, pillHeight);

        var (pillBg, pillBorder, pillFg) = GetBadgeColors(_badgeTone, _palette);
        using (var pillPath = CreateRoundedRect(pillRect, (int)Math.Max(4, Math.Round(5 * scale))))
        using (var bgBrush = new SolidBrush(pillBg))
        using (var borderPen = new Pen(pillBorder, 1f))
        {
            g.FillPath(bgBrush, pillPath);
            g.DrawPath(borderPen, pillPath);
        }

        using (var fgBrush = new SolidBrush(pillFg))
        using (var pillSf = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap
        })
        {
            g.DrawString(_badgeText, badgeFont, fgBrush, pillRect, pillSf);
        }
    }

    private static (Color Bg, Color Border, Color Fg) GetBadgeColors(ToastBadgeTone tone, ThemePalette palette)
    {
        bool dark = palette.IsDark;
        return tone switch
        {
            ToastBadgeTone.HiRes => dark
                ? (Color.FromArgb(52, 248, 184, 48), Color.FromArgb(135, 248, 184, 48), Color.FromArgb(255, 212, 108))
                : (Color.FromArgb(45, 218, 145, 16), Color.FromArgb(130, 198, 128, 12), Color.FromArgb(148, 92, 0)),
            ToastBadgeTone.Lossless => dark
                ? (Color.FromArgb(46, 96, 205, 250), Color.FromArgb(120, 96, 205, 250), Color.FromArgb(156, 224, 255))
                : (Color.FromArgb(38, 24, 142, 205), Color.FromArgb(115, 24, 142, 205), Color.FromArgb(12, 98, 148)),
            ToastBadgeTone.Atmos => dark
                ? (Color.FromArgb(52, 178, 122, 255), Color.FromArgb(130, 178, 122, 255), Color.FromArgb(214, 184, 255))
                : (Color.FromArgb(40, 132, 74, 218), Color.FromArgb(115, 132, 74, 218), Color.FromArgb(98, 44, 176)),
            ToastBadgeTone.Warning => dark
                ? (Color.FromArgb(50, 245, 148, 66), Color.FromArgb(130, 245, 148, 66), Color.FromArgb(255, 190, 128))
                : (Color.FromArgb(42, 215, 112, 28), Color.FromArgb(120, 215, 112, 28), Color.FromArgb(158, 72, 8)),
            _ => (palette.GlassPillBg, palette.HoverBorder, palette.TextSecondary)
        };
    }

    private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
    {
        int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        var path = new GraphicsPath();
        path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace AppleMusicAudioSwitcher.Tray;

public sealed class FormatToastForm : Form
{
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_TOPMOST = 0x00000008;

    private static FormatToastForm? _activeToast;

    private readonly ThemePalette _palette;
    private readonly string _formatText;
    private readonly System.Windows.Forms.Timer _animTimer;
    private int _phase; // 0 = fade in, 1 = hold, 2 = fade out
    private int _holdTicks;

    private FormatToastForm(string formatText, ThemePalette palette)
    {
        _formatText = formatText;
        _palette = palette;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        Size = new Size(192, 44);
        BackColor = palette.SurfaceElevated;
        Opacity = 0.0;

        var workArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        Location = new Point(workArea.Right - Width - 16, workArea.Bottom - Height - 16);

        Click += (_, _) => CloseToast();

        _animTimer = new System.Windows.Forms.Timer { Interval = 16 };
        _animTimer.Tick += OnAnimationTick;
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

    public static void ShowToast(string formatText, string _)
    {
        if (_activeToast is not null && !_activeToast.IsDisposed)
        {
            _activeToast.CloseToast();
        }

        var palette = ThemeManager.GetCurrentPalette();
        var toast = new FormatToastForm(formatText, palette);
        _activeToast = toast;
        toast.Show();
        ThemeManager.ApplyRoundedCorners(toast.Handle);
        toast._animTimer.Start();
    }

    private void OnAnimationTick(object? sender, EventArgs e)
    {
        if (_phase == 0)
        {
            Opacity = Math.Min(0.93, Opacity + 0.12);
            if (Opacity >= 0.92)
            {
                _phase = 1;
                _holdTicks = 0;
            }
        }
        else if (_phase == 1)
        {
            _holdTicks++;
            if (_holdTicks >= 125) // ~2.0 seconds
            {
                _phase = 2;
            }
        }
        else
        {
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

        using (var sheenPen = new Pen(_palette.SpecularHighlight, 1f))
        {
            g.DrawLine(sheenPen, 1, 1, Width - 2, 1);
        }

        using (var borderPen = new Pen(_palette.Border, 1f))
        {
            g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
        }

        using var titleFont = new Font("Segoe UI Semibold", 10.5f, FontStyle.Bold);
        using var primaryBrush = new SolidBrush(_palette.TextPrimary);
        using var sf = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap
        };

        g.DrawString(_formatText, titleFont, primaryBrush, ClientRectangle, sf);
    }
}

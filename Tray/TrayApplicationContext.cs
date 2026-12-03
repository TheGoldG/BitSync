using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AppleMusicAudioSwitcher.Audio;
using AppleMusicAudioSwitcher.Media;
using AppleMusicAudioSwitcher.Settings;

namespace AppleMusicAudioSwitcher.Tray;

public sealed class TrayApplicationContext : ApplicationContext
{
    private readonly NotifyIcon _trayIcon;
    private readonly Icon _appIcon;
    private readonly SynchronizationContext _uiContext;
    private readonly AppSettings _settings;
    private readonly AudioDeviceManager _audioManager = new();
    private readonly AppleMusicWatcher _watcher = new();
    private readonly AppleMusicUiaReader _uiaReader = new();

    private readonly ToolStripMenuItem _trackMenuItem;
    private readonly ToolStripMenuItem _deviceMenuItem;
    private readonly ToolStripMenuItem _autoSwitchItem;
    private readonly ToolStripMenuItem _switchBitDepthItem;
    private readonly ToolStripMenuItem _allowBadgeClickItem;
    private readonly ToolStripMenuItem _notificationsItem;

    private readonly List<string> _logEntries = new();
    private Form? _logForm;
    private TextBox? _logTextBox;
    private CancellationTokenSource? _detectCts;
    private string? _activeDetectTrackKey;

    public TrayApplicationContext()
    {
        _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _settings = AppSettings.Load();
        _appIcon = LoadAppIcon();

        _trackMenuItem = new ToolStripMenuItem("Track: Waiting for Apple Music...") { Enabled = false };
        _deviceMenuItem = new ToolStripMenuItem("Device: Detecting...") { Enabled = false };

        _autoSwitchItem = new ToolStripMenuItem("Auto-Switch Enabled", null, (s, _) =>
        {
            if (s is ToolStripMenuItem item)
            {
                _settings.AutoSwitchEnabled = item.Checked;
                _settings.Save();
                Log($"Auto-switch {(_settings.AutoSwitchEnabled ? "enabled" : "disabled")}.");
            }
        })
        {
            Checked = _settings.AutoSwitchEnabled,
            CheckOnClick = true
        };

        _switchBitDepthItem = new ToolStripMenuItem("Switch Bit Depth (16/24-bit)", null, (s, _) =>
        {
            if (s is ToolStripMenuItem item)
            {
                _settings.SwitchBitDepth = item.Checked;
                _settings.Save();
                Log($"Bit-depth switching {(_settings.SwitchBitDepth ? "enabled" : "disabled")}.");
            }
        })
        {
            Checked = _settings.SwitchBitDepth,
            CheckOnClick = true
        };

        _allowBadgeClickItem = new ToolStripMenuItem("Inspect Lossless Badge Flyout", null, (s, _) =>
        {
            if (s is ToolStripMenuItem item)
            {
                _settings.AllowBadgeClick = item.Checked;
                _settings.Save();
                Log($"Lossless badge flyout inspection {(_settings.AllowBadgeClick ? "enabled" : "disabled")}.");
            }
        })
        {
            Checked = _settings.AllowBadgeClick,
            CheckOnClick = true
        };

        _notificationsItem = new ToolStripMenuItem("Show Tray Notifications", null, (s, _) =>
        {
            if (s is ToolStripMenuItem item)
            {
                _settings.ShowNotifications = item.Checked;
                _settings.Save();
            }
        })
        {
            Checked = _settings.ShowNotifications,
            CheckOnClick = true
        };

        var menu = new ContextMenuStrip
        {
            ShowImageMargin = true,
            ShowCheckMargin = false,
            Font = new Font("Segoe UI", 9.5f),
            Padding = new Padding(4, 6, 4, 6),
            Renderer = new ThemedMenuRenderer(ThemeManager.GetCurrentPalette())
        };
        menu.Opening += (_, _) =>
        {
            menu.Renderer = new ThemedMenuRenderer(ThemeManager.GetCurrentPalette());
        };

        menu.Items.Add(_trackMenuItem);
        menu.Items.Add(_deviceMenuItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_autoSwitchItem);
        menu.Items.Add(_switchBitDepthItem);
        menu.Items.Add(_allowBadgeClickItem);
        menu.Items.Add(_notificationsItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Rescan Current Track", null, async (_, _) => await _watcher.ForceRefreshAsync());
        menu.Items.Add("View Activity Log", null, (_, _) => ShowLogWindow());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());

        _trayIcon = new NotifyIcon
        {
            Icon = _appIcon,
            Text = "BitSync",
            ContextMenuStrip = menu,
            Visible = true
        };

        _trayIcon.DoubleClick += (_, _) => ShowLogWindow();

        _watcher.StatusLog += msg => Log(msg);
        _watcher.TrackChanged += OnTrackChanged;

        RefreshDeviceDisplay();
        _ = StartWatcherAsync();
    }

    private async Task StartWatcherAsync()
    {
        try
        {
            await _watcher.StartAsync();
            Log("BitSync started.");
        }
        catch (Exception ex)
        {
            Log($"Failed to start SMTC watcher: {ex.Message}");
        }
    }

    private void OnTrackChanged(TrackInfo track)
    {
        if (track.IsPlaying &&
            _activeDetectTrackKey == track.CacheKey &&
            _detectCts is { IsCancellationRequested: false })
        {
            return;
        }

        _detectCts?.Cancel();
        _detectCts?.Dispose();
        var cts = new CancellationTokenSource();
        _detectCts = cts;
        _activeDetectTrackKey = track.IsPlaying ? track.CacheKey : null;

        _ = HandleTrackChangeAsync(track, cts.Token);
    }

    private async Task HandleTrackChangeAsync(TrackInfo track, CancellationToken token)
    {
        try
        {
            Log($"Track: {track.DisplayName} ({(track.IsPlaying ? "Playing" : "Paused")})");
            UpdateTrackMenu($"Track: {Truncate(track.DisplayName, 48)}");

            if (!track.IsPlaying || !_settings.AutoSwitchEnabled)
            {
                RefreshDeviceDisplay();
                return;
            }

            // Apple Music often takes 1-3 seconds after a track change to buffer the stream
            // and render/update the Lossless badge in the UI.
            int[] retryDelaysMs = [0, 600, 1200, 2000];
            DetectedAudioFormat? detected = null;

            foreach (int delayMs in retryDelaysMs)
            {
                if (delayMs > 0)
                    await Task.Delay(delayMs, token);

                detected = await _uiaReader.DetectFormatAsync(
                    track,
                    _settings.AllowBadgeClick,
                    msg => Log(msg),
                    token);

                if (detected is not null)
                    break;
            }

            if (detected is null)
            {
                Log("Could not read lossless bit depth/sample rate from Apple Music UI.");
                RefreshDeviceDisplay();
                return;
            }

            Log($"Detected {detected.BitDepth}-bit / {detected.SampleRate / 1000.0:0.##} kHz via {detected.Source}.");

            bool switched = _audioManager.TrySetDefaultDeviceFormat(
                detected.SampleRate,
                detected.BitDepth,
                _settings.SwitchBitDepth,
                out string resultMsg);

            Log(resultMsg);
            RefreshDeviceDisplay();

            if (switched && _settings.ShowNotifications && !resultMsg.StartsWith("Already at", StringComparison.Ordinal))
            {
                string formatBadge = $"{detected.BitDepth}-bit / {detected.SampleRate / 1000.0:0.##} kHz";
                _uiContext.Post(_ => FormatToastForm.ShowToast(formatBadge, track.DisplayName), null);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Log($"Error handling track change: {ex.Message}");
        }
        finally
        {
            if (_activeDetectTrackKey == track.CacheKey && !token.IsCancellationRequested)
                _activeDetectTrackKey = null;
        }
    }

    private void RefreshDeviceDisplay()
    {
        var info = _audioManager.GetDefaultPlaybackDeviceInfo();
        string deviceText = info is null
            ? "Device: None"
            : $"Device: {Truncate(info.FriendlyName, 28)} ({info.CurrentFormat})";

        string tooltipText = info is null
            ? "BitSync — No device"
            : $"BitSync: {info.CurrentFormat}";

        _uiContext.Post(_ =>
        {
            _deviceMenuItem.Text = deviceText;
            _trayIcon.Text = Truncate(tooltipText, 63);
        }, null);
    }

    private void UpdateTrackMenu(string text)
    {
        _uiContext.Post(_ => _trackMenuItem.Text = text, null);
    }

    private void Log(string message)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        _uiContext.Post(_ =>
        {
            _logEntries.Add(line);
            if (_logEntries.Count > 300)
                _logEntries.RemoveAt(0);

            if (_logTextBox is not null && !_logTextBox.IsDisposed)
            {
                _logTextBox.AppendText(line + Environment.NewLine);
            }
        }, null);
    }

    private void ShowLogWindow()
    {
        if (_logForm is not null && !_logForm.IsDisposed)
        {
            _logForm.BringToFront();
            _logForm.Activate();
            return;
        }

        var palette = ThemeManager.GetCurrentPalette();
        _logTextBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            Dock = DockStyle.Fill,
            Font = new Font("Consolas", 9.5f),
            BackColor = palette.Surface,
            ForeColor = palette.TextPrimary,
            Text = string.Join(Environment.NewLine, _logEntries) + (_logEntries.Count > 0 ? Environment.NewLine : string.Empty)
        };

        _logForm = new Form
        {
            Text = "BitSync — Activity Log",
            Size = new Size(720, 420),
            StartPosition = FormStartPosition.CenterScreen,
            BackColor = palette.Surface,
            Icon = _appIcon
        };
        _logForm.Controls.Add(_logTextBox);
        _logForm.Show();
        ThemeManager.ApplyDarkTitleBar(_logForm.Handle, palette.IsDark);
    }

    protected override void ExitThreadCore()
    {
        _detectCts?.Cancel();
        _detectCts?.Dispose();
        _watcher.Dispose();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _appIcon.Dispose();
        base.ExitThreadCore();
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..(maxLength - 1)] + "…";

    private static Icon LoadAppIcon()
    {
        try
        {
            var asm = System.Reflection.Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream("AppleMusicAudioSwitcher.Assets.BitSync.ico");
            if (stream is not null)
                return new Icon(stream);

            var exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (exeIcon is not null)
                return exeIcon;
        }
        catch
        {
            // Fall back to generated icon if resource is missing.
        }

        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using var bgBrush = new SolidBrush(Color.FromArgb(250, 36, 60));
        g.FillEllipse(bgBrush, 1, 1, 30, 30);

        using var pen = new Pen(Color.White, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(pen, 10, 12, 10, 20);
        g.DrawLine(pen, 16, 8, 16, 24);
        g.DrawLine(pen, 22, 11, 22, 21);

        return Icon.FromHandle(bmp.GetHicon());
    }
}

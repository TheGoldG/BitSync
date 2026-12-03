using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using BitSync.Audio;
using BitSync.Core;
using BitSync.Media;
using BitSync.Settings;

namespace BitSync.Tray;

public sealed class TrayApplicationContext : ApplicationContext
{
    private static readonly (int BitDepth, int SampleRate)[] ManualPresets =
    [
        (16, 44100),
        (24, 44100),
        (24, 48000),
        (24, 88200),
        (24, 96000),
        (24, 176400),
        (24, 192000)
    ];

    private static readonly (int BitDepth, int SampleRate)[] IdlePresets =
    [
        (24, 48000),
        (24, 44100),
        (16, 48000),
        (16, 44100)
    ];

    private readonly NotifyIcon _trayIcon;
    private readonly Icon _appIcon;
    private readonly Font _menuFont;
    private readonly SynchronizationContext _uiContext;
    private readonly AppSettings _settings;
    private readonly AudioDeviceManager _audioManager = new();
    private readonly AudioEndpointWatcher _endpointWatcher = new();
    private readonly AppleMusicWatcher _watcher = new();
    private readonly AppleMusicUiaReader _uiaReader = new();

    private readonly ToolStripMenuItem _trackMenuItem;
    private readonly ToolStripMenuItem _deviceMenuItem;
    private readonly ToolStripMenuItem _autoSwitchItem;
    private readonly ToolStripMenuItem _switchBitDepthItem;
    private readonly ToolStripMenuItem _fallbackItem;
    private readonly ToolStripMenuItem _allowBadgeClickItem;
    private readonly ToolStripMenuItem _notificationsItem;
    private readonly ToolStripMenuItem _startupItem;
    private readonly ToolStripMenuItem _targetDeviceMenu;
    private readonly ToolStripMenuItem _manualSwitchMenu;
    private readonly ToolStripMenuItem _idleRestoreMenu;
    private readonly ToolStripMenuItem _clearCacheItem;

    private readonly List<string> _logEntries = new();
    private readonly object _detectGate = new();
    private Form? _logForm;
    private TextBox? _logTextBox;
    private CancellationTokenSource? _detectCts;
    private CancellationTokenSource? _idleRestoreCts;
    private string? _activeDetectTrackKey;
    private bool _lastIsDarkMode;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public TrayApplicationContext()
    {
        _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _settings = AppSettings.Load();
        _appIcon = LoadAppIcon();
        _menuFont = new Font("Segoe UI", 9.5f);
        _lastIsDarkMode = ThemeManager.IsSystemDarkMode();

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

        _fallbackItem = new ToolStripMenuItem("Smart Sample-Rate Fallback", null, (s, _) =>
        {
            if (s is ToolStripMenuItem item)
            {
                _settings.EnableSampleRateFallback = item.Checked;
                _settings.Save();
                Log($"Smart sample-rate fallback {(_settings.EnableSampleRateFallback ? "enabled" : "disabled")}.");
            }
        })
        {
            Checked = _settings.EnableSampleRateFallback,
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

        _notificationsItem = new ToolStripMenuItem("Show Format Toast", null, (s, _) =>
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

        _startupItem = new ToolStripMenuItem("Start with Windows", null, (s, _) =>
        {
            if (s is ToolStripMenuItem item)
            {
                if (!StartupManager.SetEnabled(item.Checked, out string msg))
                {
                    item.Checked = !item.Checked;
                }
                Log(msg);
            }
        })
        {
            Checked = StartupManager.IsEnabled(),
            CheckOnClick = true
        };

        _targetDeviceMenu = new ToolStripMenuItem("Target Output Device");
        _manualSwitchMenu = BuildManualSwitchMenu();
        _idleRestoreMenu = BuildIdleRestoreMenu();

        _clearCacheItem = new ToolStripMenuItem(FormatClearCacheLabel(), null, (_, _) =>
        {
            int cleared = _uiaReader.ClearCache();
            Log($"Cleared {cleared} cached track format{(cleared == 1 ? string.Empty : "s")}.");
            UpdateClearCacheLabel();
        });

        var menu = new ContextMenuStrip
        {
            ShowImageMargin = true,
            ShowCheckMargin = false,
            Font = _menuFont,
            Padding = new Padding(4, 6, 4, 6),
            Renderer = new ThemedMenuRenderer(ThemeManager.GetCurrentPalette())
        };
        menu.Opening += (_, _) =>
        {
            bool isDark = ThemeManager.IsSystemDarkMode();
            if (isDark != _lastIsDarkMode)
            {
                _lastIsDarkMode = isDark;
                menu.Renderer = new ThemedMenuRenderer(ThemeManager.GetCurrentPalette());
            }

            PopulateTargetDeviceMenu();
            UpdateClearCacheLabel();
        };

        menu.Items.Add(_trackMenuItem);
        menu.Items.Add(_deviceMenuItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_autoSwitchItem);
        menu.Items.Add(_switchBitDepthItem);
        menu.Items.Add(_fallbackItem);
        menu.Items.Add(_allowBadgeClickItem);
        menu.Items.Add(_notificationsItem);
        menu.Items.Add(_startupItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_targetDeviceMenu);
        menu.Items.Add(_manualSwitchMenu);
        menu.Items.Add(_idleRestoreMenu);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Re-detect Current Track", null, (_, _) => _ = SafeRedetectCurrentTrackAsync());
        menu.Items.Add(_clearCacheItem);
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

        _endpointWatcher.DefaultPlaybackDeviceChanged += OnDefaultPlaybackDeviceChanged;
        _endpointWatcher.DevicesChanged += () => RefreshDeviceDisplay();
        try
        {
            _endpointWatcher.Start();
        }
        catch (Exception ex)
        {
            Log($"Audio endpoint watcher unavailable: {ex.Message}");
        }

        RefreshDeviceDisplay();
        _ = StartWatcherAsync();
    }

    private ToolStripMenuItem BuildManualSwitchMenu()
    {
        var menu = new ToolStripMenuItem("Manual Switch");
        foreach (var (bits, rate) in ManualPresets)
        {
            int capturedBits = bits;
            int capturedRate = rate;
            var label = $"{capturedBits}-bit / {capturedRate / 1000.0:0.##} kHz";
            menu.DropDownItems.Add(label, null, (_, _) =>
            {
                var result = _audioManager.SetDefaultDeviceFormat(
                    capturedRate,
                    capturedBits,
                    switchBitDepth: true,
                    allowedDeviceId: null,
                    enableSampleRateFallback: false);

                Log($"[Manual] {result.Message}");
                RefreshDeviceDisplay();

                if (result.Outcome == SwitchOutcome.Switched && _settings.ShowNotifications && result.AppliedFormat is { } fmt)
                {
                    _uiContext.Post(_ => FormatToastForm.ShowToast(fmt.ToString(), "Manual Switch"), null);
                }
            });
        }
        return menu;
    }

    private ToolStripMenuItem BuildIdleRestoreMenu()
    {
        var menu = new ToolStripMenuItem("Restore Format on Idle/Exit");

        var toggleItem = new ToolStripMenuItem("Enable Idle/Exit Restore", null, (s, _) =>
        {
            if (s is ToolStripMenuItem item)
            {
                _settings.RestoreFormatOnIdle = item.Checked;
                _settings.Save();
                Log($"Idle/exit format restore {(_settings.RestoreFormatOnIdle ? "enabled" : "disabled")}.");
            }
        })
        {
            Checked = _settings.RestoreFormatOnIdle,
            CheckOnClick = true
        };

        menu.DropDownItems.Add(toggleItem);
        menu.DropDownItems.Add(new ToolStripSeparator());

        var presetItems = new List<ToolStripMenuItem>();
        foreach (var (bits, rate) in IdlePresets)
        {
            int capturedBits = bits;
            int capturedRate = rate;
            var label = $"Baseline: {capturedBits}-bit / {capturedRate / 1000.0:0.##} kHz";
            var item = new ToolStripMenuItem(label)
            {
                Checked = _settings.IdleBitDepth == capturedBits && _settings.IdleSampleRate == capturedRate
            };
            item.Click += (_, _) =>
            {
                _settings.IdleBitDepth = capturedBits;
                _settings.IdleSampleRate = capturedRate;
                _settings.Save();

                foreach (var other in presetItems)
                    other.Checked = ReferenceEquals(other, item);

                Log($"Idle/exit baseline set to {capturedBits}-bit / {capturedRate / 1000.0:0.##} kHz.");
            };
            presetItems.Add(item);
            menu.DropDownItems.Add(item);
        }

        return menu;
    }

    private void PopulateTargetDeviceMenu()
    {
        _targetDeviceMenu.DropDownItems.Clear();

        var anyItem = new ToolStripMenuItem("Any Default Device (Auto)")
        {
            Checked = string.IsNullOrEmpty(_settings.TargetDeviceId)
        };
        anyItem.Click += (_, _) =>
        {
            _settings.TargetDeviceId = null;
            _settings.Save();
            Log("Target output device set to Any Default Device.");
        };
        _targetDeviceMenu.DropDownItems.Add(anyItem);
        _targetDeviceMenu.DropDownItems.Add(new ToolStripSeparator());

        var devices = _audioManager.GetActivePlaybackDevices();
        foreach (var dev in devices)
        {
            string capturedId = dev.Id;
            string capturedName = dev.FriendlyName;
            var item = new ToolStripMenuItem($"{Truncate(dev.FriendlyName, 36)} ({dev.CurrentFormat})")
            {
                Checked = string.Equals(_settings.TargetDeviceId, capturedId, StringComparison.OrdinalIgnoreCase)
            };
            item.Click += (_, _) =>
            {
                _settings.TargetDeviceId = capturedId;
                _settings.Save();
                Log($"Target output device locked to '{capturedName}'.");
            };
            _targetDeviceMenu.DropDownItems.Add(item);
        }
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

    private async Task SafeRedetectCurrentTrackAsync()
    {
        try
        {
            var current = _watcher.CurrentTrack;
            if (current is not null)
            {
                _uiaReader.RemoveFromCache(current);
                UpdateClearCacheLabel();
                Log($"Cleared cached format for '{current.DisplayName}'; re-detecting...");
            }

            await _watcher.ForceRefreshAsync();
        }
        catch (Exception ex)
        {
            Log($"Re-detect failed: {ex.Message}");
        }
    }

    private void OnDefaultPlaybackDeviceChanged(string? newDeviceId)
    {
        var info = _audioManager.GetDefaultPlaybackDeviceInfo();
        Log(info is null
            ? "Default playback device changed: None."
            : $"Default playback device changed: {info.FriendlyName} ({info.CurrentFormat}).");
        RefreshDeviceDisplay();

        // If a track is currently playing, re-apply its format to the newly active device.
        var currentTrack = _watcher.CurrentTrack;
        if (currentTrack is { IsPlaying: true } && _settings.AutoSwitchEnabled)
        {
            StartTrackDetection(currentTrack, bypassCache: false);
        }
    }

    private void OnTrackChanged(TrackInfo track)
    {
        StartTrackDetection(track, bypassCache: false);
    }

    private void StartTrackDetection(TrackInfo track, bool bypassCache)
    {
        CancellationToken token;
        lock (_detectGate)
        {
            if (track.IsPlaying &&
                !bypassCache &&
                _activeDetectTrackKey == track.CacheKey &&
                _detectCts is { IsCancellationRequested: false })
            {
                return;
            }

            CancelAndDispose(ref _idleRestoreCts);
            CancelAndDispose(ref _detectCts);

            _detectCts = new CancellationTokenSource();
            token = _detectCts.Token;
            _activeDetectTrackKey = track.IsPlaying ? track.CacheKey : null;
        }

        _ = HandleTrackChangeAsync(track, bypassCache, token);
    }

    private async Task HandleTrackChangeAsync(TrackInfo track, bool bypassCache, CancellationToken token)
    {
        try
        {
            Log($"Track: {track.DisplayName} ({(track.IsPlaying ? "Playing" : "Paused")})");
            UpdateTrackMenu($"Track: {Truncate(track.DisplayName, 48)}");

            if (!track.IsPlaying)
            {
                RefreshDeviceDisplay();
                if (_settings.RestoreFormatOnIdle)
                {
                    ScheduleIdleFormatRestore();
                }
                return;
            }

            if (!_settings.AutoSwitchEnabled)
            {
                RefreshDeviceDisplay();
                return;
            }

            // If cached, switch immediately; otherwise wait briefly for Apple Music's UI badge to settle
            // so we don't accidentally read the previous track's badge on track transition.
            bool isCached = !bypassCache && _uiaReader.TryGetCachedFormat(track, out _);
            int[] retryDelaysMs = isCached ? [0] : [350, 700, 1200, 2000];
            DetectedAudioFormat? detected = null;

            foreach (int delayMs in retryDelaysMs)
            {
                if (delayMs > 0)
                    await Task.Delay(delayMs, token);

                detected = await _uiaReader.DetectFormatAsync(
                    track,
                    _settings.AllowBadgeClick,
                    bypassCache,
                    msg => Log(msg),
                    token);

                if (detected is not null)
                    break;
            }

            if (detected is null)
            {
                Log("Could not read audio format from Apple Music UI.");
                RefreshDeviceDisplay();
                return;
            }

            Log($"Detected {detected.BitDepth}-bit / {detected.SampleRate / 1000.0:0.##} kHz via {detected.Source}.");
            UpdateClearCacheLabel();

            var result = _audioManager.SetDefaultDeviceFormat(
                detected.SampleRate,
                detected.BitDepth,
                _settings.SwitchBitDepth,
                _settings.TargetDeviceId,
                _settings.EnableSampleRateFallback);

            Log(result.Message);
            RefreshDeviceDisplay();

            if (result.Outcome == SwitchOutcome.Switched &&
                _settings.ShowNotifications &&
                result.AppliedFormat is { } applied)
            {
                _uiContext.Post(_ => FormatToastForm.ShowToast(applied.ToString(), track.DisplayName), null);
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
            lock (_detectGate)
            {
                if (_activeDetectTrackKey == track.CacheKey && !token.IsCancellationRequested)
                    _activeDetectTrackKey = null;
            }
        }
    }

    private void ScheduleIdleFormatRestore()
    {
        CancellationToken token;
        lock (_detectGate)
        {
            CancelAndDispose(ref _idleRestoreCts);
            _idleRestoreCts = new CancellationTokenSource();
            token = _idleRestoreCts.Token;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                // Grace period so brief pauses or track transitions don't thrash the DAC.
                await Task.Delay(5000, token);
                RestoreIdleFormat("Idle");
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Log($"Idle format restore error: {ex.Message}");
            }
        }, token);
    }

    private void RestoreIdleFormat(string reason)
    {
        var result = _audioManager.SetDefaultDeviceFormat(
            _settings.IdleSampleRate,
            _settings.IdleBitDepth,
            switchBitDepth: true,
            allowedDeviceId: _settings.TargetDeviceId,
            enableSampleRateFallback: _settings.EnableSampleRateFallback);

        if (result.Outcome == SwitchOutcome.Switched)
        {
            Log($"[{reason} Restore] {result.Message}");
            RefreshDeviceDisplay();
        }
    }

    private static void CancelAndDispose(ref CancellationTokenSource? cts)
    {
        if (cts is null)
            return;

        try { cts.Cancel(); } catch { /* ignore */ }
        try { cts.Dispose(); } catch { /* ignore */ }
        cts = null;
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

    private string FormatClearCacheLabel() => $"Clear Track Cache ({_uiaReader.CachedCount})";

    private void UpdateClearCacheLabel()
    {
        _uiContext.Post(_ => _clearCacheItem.Text = FormatClearCacheLabel(), null);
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
        var logFont = new Font("Consolas", 9.5f);
        var btnFont = new Font("Segoe UI", 9f);

        _logTextBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            Dock = DockStyle.Fill,
            Font = logFont,
            BackColor = palette.Surface,
            ForeColor = palette.TextPrimary,
            Text = string.Join(Environment.NewLine, _logEntries) + (_logEntries.Count > 0 ? Environment.NewLine : string.Empty)
        };

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 40,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8, 6, 8, 6),
            BackColor = palette.SurfaceElevated
        };

        Button CreateToolButton(string text, EventHandler onClick)
        {
            var btn = new Button
            {
                Text = text,
                AutoSize = true,
                FlatStyle = FlatStyle.Flat,
                Font = btnFont,
                BackColor = palette.GlassPillBg,
                ForeColor = palette.TextPrimary,
                Padding = new Padding(8, 2, 8, 2),
                Margin = new Padding(6, 0, 0, 0)
            };
            btn.FlatAppearance.BorderColor = palette.Border;
            btn.FlatAppearance.MouseOverBackColor = palette.Hover;
            btn.Click += onClick;
            return btn;
        }

        toolbar.Controls.Add(CreateToolButton("Clear Log", (_, _) =>
        {
            _logEntries.Clear();
            if (_logTextBox is not null && !_logTextBox.IsDisposed)
                _logTextBox.Clear();
        }));

        toolbar.Controls.Add(CreateToolButton("Copy Log", (_, _) =>
        {
            if (_logTextBox is not null && !_logTextBox.IsDisposed && _logTextBox.TextLength > 0)
                Clipboard.SetText(_logTextBox.Text);
        }));

        _logForm = new Form
        {
            Text = "BitSync — Activity Log",
            Size = new Size(760, 460),
            StartPosition = FormStartPosition.CenterScreen,
            BackColor = palette.Surface,
            Icon = _appIcon
        };
        _logForm.Controls.Add(_logTextBox);
        _logForm.Controls.Add(toolbar);
        _logForm.FormClosed += (_, _) =>
        {
            logFont.Dispose();
            btnFont.Dispose();
        };

        _logForm.Show();
        ThemeManager.ApplyDarkTitleBar(_logForm.Handle, palette.IsDark);

        // Scroll to the latest entry on open.
        _logTextBox.SelectionStart = _logTextBox.TextLength;
        _logTextBox.ScrollToCaret();
    }

    protected override void ExitThreadCore()
    {
        lock (_detectGate)
        {
            CancelAndDispose(ref _detectCts);
            CancelAndDispose(ref _idleRestoreCts);
        }

        if (_settings.RestoreFormatOnIdle)
        {
            try { RestoreIdleFormat("Exit"); } catch { /* ignore */ }
        }

        _endpointWatcher.Dispose();
        _watcher.Dispose();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _menuFont.Dispose();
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
            using var stream = asm.GetManifestResourceStream("BitSync.Assets.BitSync.ico");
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

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var tempIcon = Icon.FromHandle(hIcon);
            return (Icon)tempIcon.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }
}

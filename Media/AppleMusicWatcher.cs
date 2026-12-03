using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace AppleMusicAudioSwitcher.Media;

public sealed record TrackInfo(string Title, string Artist, string Album, bool IsPlaying)
{
    public string CacheKey => $"{Artist}\u001f{Album}\u001f{Title}";
    public string DisplayName => string.IsNullOrWhiteSpace(Artist) ? Title : $"{Artist} — {Title}";
}

public sealed class AppleMusicWatcher : IDisposable
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _appleSession;
    private string? _lastTrackKey;
    private bool _lastIsPlaying;
    private CancellationTokenSource? _debounceCts;
    private readonly object _gate = new();

    public event Action<TrackInfo>? TrackChanged;
    public event Action<string>? StatusLog;

    public TrackInfo? CurrentTrack { get; private set; }

    public async Task StartAsync()
    {
        _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        _manager.SessionsChanged += OnSessionsChanged;
        AttachAppleMusicSession();
    }

    private void OnSessionsChanged(GlobalSystemMediaTransportControlsSessionManager sender, SessionsChangedEventArgs args)
    {
        AttachAppleMusicSession();
    }

    private void AttachAppleMusicSession()
    {
        if (_manager is null)
            return;

        var sessions = _manager.GetSessions();
        var session = sessions.FirstOrDefault(s =>
            s.SourceAppUserModelId.Contains("AppleMusic", StringComparison.OrdinalIgnoreCase));

        lock (_gate)
        {
            if (ReferenceEquals(_appleSession, session))
                return;

            if (_appleSession is not null)
            {
                _appleSession.MediaPropertiesChanged -= OnMediaPropertiesChanged;
                _appleSession.PlaybackInfoChanged -= OnPlaybackInfoChanged;
            }

            _appleSession = session;

            if (_appleSession is not null)
            {
                _appleSession.MediaPropertiesChanged += OnMediaPropertiesChanged;
                _appleSession.PlaybackInfoChanged += OnPlaybackInfoChanged;
                StatusLog?.Invoke($"Attached to Apple Music SMTC session ({_appleSession.SourceAppUserModelId}).");
            }
            else
            {
                StatusLog?.Invoke("Waiting for Apple Music media session...");
            }
        }

        if (session is not null)
        {
            ScheduleReadTrack(session, delayMs: 250);
        }
    }

    private void OnMediaPropertiesChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args)
    {
        ScheduleReadTrack(sender, delayMs: 350);
    }

    private void OnPlaybackInfoChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args)
    {
        ScheduleReadTrack(sender, delayMs: 200);
    }

    private void ScheduleReadTrack(GlobalSystemMediaTransportControlsSession session, int delayMs)
    {
        CancellationToken token;
        lock (_gate)
        {
            _debounceCts?.Cancel();
            _debounceCts?.Dispose();
            _debounceCts = new CancellationTokenSource();
            token = _debounceCts.Token;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delayMs, token);
                await ReadAndEmitAsync(session, token);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                StatusLog?.Invoke($"SMTC read error: {ex.Message}");
            }
        }, token);
    }

    public async Task ForceRefreshAsync()
    {
        GlobalSystemMediaTransportControlsSession? session;
        lock (_gate)
        {
            session = _appleSession;
        }

        if (session is not null)
        {
            _lastTrackKey = null;
            await ReadAndEmitAsync(session, CancellationToken.None);
        }
        else
        {
            AttachAppleMusicSession();
        }
    }

    private async Task ReadAndEmitAsync(GlobalSystemMediaTransportControlsSession session, CancellationToken token)
    {
        var playbackInfo = session.GetPlaybackInfo();
        bool isPlaying = playbackInfo.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

        var props = await session.TryGetMediaPropertiesAsync();
        token.ThrowIfCancellationRequested();

        if (props is null || string.IsNullOrWhiteSpace(props.Title))
            return;

        var track = new TrackInfo(
            props.Title.Trim(),
            props.Artist?.Trim() ?? string.Empty,
            props.AlbumTitle?.Trim() ?? string.Empty,
            isPlaying);

        lock (_gate)
        {
            if (track.CacheKey == _lastTrackKey && track.IsPlaying == _lastIsPlaying)
                return;

            _lastTrackKey = track.CacheKey;
            _lastIsPlaying = track.IsPlaying;
            CurrentTrack = track;
        }

        TrackChanged?.Invoke(track);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _debounceCts?.Cancel();
            _debounceCts?.Dispose();
            if (_appleSession is not null)
            {
                _appleSession.MediaPropertiesChanged -= OnMediaPropertiesChanged;
                _appleSession.PlaybackInfoChanged -= OnPlaybackInfoChanged;
                _appleSession = null;
            }
        }

        if (_manager is not null)
        {
            _manager.SessionsChanged -= OnSessionsChanged;
            _manager = null;
        }
    }
}

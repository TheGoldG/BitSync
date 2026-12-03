using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BitSync.Core;
using Windows.Media.Control;

namespace BitSync.Media;

public sealed class AppleMusicWatcher : IDisposable
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _appleSession;
    private string? _lastTrackKey;
    private bool _lastIsPlaying;
    private CancellationTokenSource? _debounceCts;
    private readonly object _gate = new();

    public event Action<TrackInfo>? TrackChanged;
    public event Action? SessionDetached;
    public event Action<string>? StatusLog;

    public TrackInfo? CurrentTrack { get; private set; }
    public string? PreviousTrackTitle { get; private set; }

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

        bool detachedFromActive = false;

        lock (_gate)
        {
            if (ReferenceEquals(_appleSession, session))
                return;

            bool hadSession = _appleSession is not null;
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
                _debounceCts?.Cancel();
                _debounceCts?.Dispose();
                _debounceCts = null;
                _lastTrackKey = null;
                _lastIsPlaying = false;
                CurrentTrack = null;
                PreviousTrackTitle = null;
                detachedFromActive = hadSession;
                StatusLog?.Invoke("Waiting for Apple Music media session...");
            }
        }

        if (session is not null)
        {
            ScheduleReadTrack(session, delayMs: 250);
        }
        else if (detachedFromActive)
        {
            SessionDetached?.Invoke();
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
            if (session is not null)
            {
                _lastTrackKey = null;
                PreviousTrackTitle = null;
            }
        }

        if (session is not null)
        {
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

        var track = TrackInfo.FromSmtc(
            props.Title,
            props.Artist,
            props.AlbumTitle,
            isPlaying);

        lock (_gate)
        {
            if (track.CacheKey == _lastTrackKey && track.IsPlaying == _lastIsPlaying)
                return;

            if (CurrentTrack is not null && !string.Equals(CurrentTrack.CacheKey, track.CacheKey, StringComparison.Ordinal))
            {
                PreviousTrackTitle = CurrentTrack.Title;
            }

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
            _debounceCts = null;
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

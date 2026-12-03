namespace BitSync.Core;

public readonly record struct AudioFormat(int BitDepth, int SampleRate, int Channels)
{
    public bool IsValid => BitDepth > 0 && SampleRate > 0;

    public override string ToString() => $"{BitDepth}-bit / {SampleRate / 1000.0:0.##} kHz";
}

public sealed record AudioDeviceInfo(string Id, string FriendlyName, AudioFormat CurrentFormat);

public enum SwitchOutcome
{
    Switched,
    AlreadyAtFormat,
    SkippedDeviceNotAllowed,
    Failed
}

public sealed record SwitchResult(
    SwitchOutcome Outcome,
    AudioFormat? AppliedFormat,
    string DeviceName,
    string Message)
{
    public bool IsSuccess => Outcome is SwitchOutcome.Switched or SwitchOutcome.AlreadyAtFormat;
}

public sealed record TrackInfo(string Title, string Artist, string Album, bool IsPlaying)
{
    public string CacheKey => $"{Artist}\u001f{Album}\u001f{Title}";
    public string DisplayName => string.IsNullOrWhiteSpace(Artist) ? Title : $"{Artist} — {Title}";
}

public enum AudioStreamKind
{
    Lossless,
    HiResLossless,
    DolbyAtmos,
    StandardLossy,
    Unknown
}

public sealed record DetectedAudioFormat(
    int BitDepth,
    int SampleRate,
    string Source,
    bool IsExact,
    AudioStreamKind Kind = AudioStreamKind.Lossless);

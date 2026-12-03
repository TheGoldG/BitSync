using System.Collections.Generic;

namespace BitSync.Core;

public static class SampleRateFallback
{
    /// <summary>
    /// Returns an ordered list of sample rates to try for a target rate, stepping down by
    /// integer multiples within the same clock family (44.1 kHz vs 48 kHz) so DACs that cap
    /// out at 96 kHz or 48 kHz avoid non-integer resampling.
    /// </summary>
    public static IReadOnlyList<int> GetFallbackChain(int targetSampleRate, bool enableFallback = true)
    {
        if (!enableFallback)
            return [targetSampleRate];

        return targetSampleRate switch
        {
            384000 => [384000, 192000, 96000, 48000],
            352800 => [352800, 176400, 88200, 44100],
            192000 => [192000, 96000, 48000],
            176400 => [176400, 88200, 44100],
            96000 => [96000, 48000],
            88200 => [88200, 44100],
            _ => [targetSampleRate]
        };
    }
}

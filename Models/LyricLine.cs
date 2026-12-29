using System;

namespace Spectrum.Models;

public sealed class LyricLine
{
    public TimeSpan Timestamp { get; init; }
    public long TimestampMs => (long)Timestamp.TotalMilliseconds;
    public string Text { get; init; } = string.Empty;
}
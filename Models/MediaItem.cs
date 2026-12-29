using System;

namespace Spectrum.Models;

public enum MediaKind
{
    Audio,
    Video
}

public sealed class MediaItem
{
    public long Id { get; set; }
    public string FilePath { get; set; } = string.Empty;
    public MediaKind Kind { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = "Unknown Artist";
    public string Album { get; set; } = "Unknown Album";
    public uint TrackNumber { get; set; }
    public uint Year { get; set; }
    public TimeSpan Duration { get; set; }
    public long FileSizeBytes { get; set; }
    public DateTime LastModifiedUtc { get; set; }
}
namespace Spectrum.Models;

public sealed class Playlist
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int ItemCount { get; set; }
}
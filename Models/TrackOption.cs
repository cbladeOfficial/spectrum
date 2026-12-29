namespace Spectrum.Models;

public sealed class TrackOption
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;

    public override string ToString() => Name;
}
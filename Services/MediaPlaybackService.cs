using System;
using LibVLCSharp.Shared;

namespace Spectrum.Services;

public sealed class MediaPlaybackService : IDisposable
{
    private readonly LibVLC _libVLC;
    private Media? _currentMedia;

    public MediaPlayer Player { get; }

    public event EventHandler<long>? TimeChanged;
    public event EventHandler<long>? LengthChanged;
    public event EventHandler<bool>? PlayingStateChanged;
    public event EventHandler? MediaEnded;

    public bool IsPlaying => Player.IsPlaying;
    public long CurrentTimeMs => Player.Time;
    public long LengthMs => Player.Length;

    public int Volume
    {
        get => Player.Volume;
        set => Player.Volume = Math.Clamp(value, 0, 100);
    }

    public MediaPlaybackService()
    {
        Core.Initialize();
        _libVLC = new LibVLC("--quiet");
        Player = new MediaPlayer(_libVLC)
        {
            Volume = 80
        };

        Player.TimeChanged += (_, e) => TimeChanged?.Invoke(this, e.Time);
        Player.LengthChanged += (_, e) => LengthChanged?.Invoke(this, e.Length);
        Player.Playing += (_, _) => PlayingStateChanged?.Invoke(this, true);
        Player.Paused += (_, _) => PlayingStateChanged?.Invoke(this, false);
        Player.Stopped += (_, _) => PlayingStateChanged?.Invoke(this, false);
        Player.EndReached += (_, _) => MediaEnded?.Invoke(this, EventArgs.Empty);
    }

    public void LoadAndPlay(string filePath)
    {
        _currentMedia?.Dispose();
        _currentMedia = new Media(_libVLC, new Uri(filePath));
        Player.Play(_currentMedia);
    }

    public void TogglePlayPause()
    {
        if (Player.IsPlaying) Player.Pause();
        else if (_currentMedia is not null) Player.Play();
    }

    public void Stop() => Player.Stop();

    public void Seek(long positionMs)
    {
        if (Player.IsSeekable) Player.Time = Math.Clamp(positionMs, 0, Math.Max(0, Player.Length));
    }

    public void Dispose()
    {
        Player.Stop();
        _currentMedia?.Dispose();
        Player.Dispose();
        _libVLC.Dispose();
    }
}
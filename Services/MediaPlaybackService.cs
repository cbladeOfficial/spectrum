using System;
using LibVLCSharp.Shared;
using System.Collections.Generic;
using Spectrum.Models;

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

    private Equalizer? _equalizer;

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

    public List<TrackOption> GetAudioTracks()
    {
        var tracks = new List<TrackOption>();
        var descriptions = Player.AudioTrackDescription;
        if (descriptions is null) return tracks;

        foreach (var desc in descriptions)
        {
            tracks.Add(new TrackOption
            {
                Id = desc.Id,
                Name = string.IsNullOrWhiteSpace(desc.Name) ? $"Audio Track {desc.Id}" : desc.Name
            });
        }

        return tracks;
    }

    public List<TrackOption> GetSubtitleTracks()
    {
        var tracks = new List<TrackOption>();
        var descriptions = Player.SpuDescription;
        if (descriptions is null) return tracks;

        foreach (var desc in descriptions)
        {
            tracks.Add(new TrackOption
            {
                Id = desc.Id,
                Name = string.IsNullOrWhiteSpace(desc.Name) ? $"Subtitle: {desc.Id}" : desc.Name
            });
        }

        return tracks;
    }

    public void SetAudioTrack(int trackId) => Player.SetAudioTrack(trackId);

    public void SetSubtitleTrack(int trackId) => Player.SetSpu(trackId);

    public bool AddExternalSubtitle(string subtitlePath)
    {
        return Player.AddSlave(MediaSlaveType.Subtitle, new Uri(subtitlePath).AbsoluteUri, true);
    }

    public float PlaybackRate
    {
        get => Player.Rate;
        set => Player.SetRate(Math.Clamp(value, 0.25f, 3.0f));
    }

    public string[] GetEqualizerPresets()
    {
        var eq = new Equalizer();
        var presets = new string[eq.PresetCount];
        for (uint i = 0; i < eq.PresetCount; i++) presets[i] = eq.PresetName(i) ?? $"Preset {i}";
        eq.Dispose();
        return presets;
    }

    public void SetEqualizerPreset(uint presetIndex)
    {
        _equalizer?.Dispose();
        _equalizer = new Equalizer(presetIndex);
        Player.SetEqualizer(_equalizer);
    }

    public void DisableEqualizer()
    {
        Player.SetEqualizer(null!);
        _equalizer?.Dispose();
        _equalizer = null;
    }

    public void Dispose()
    {
        Player.Stop();
        _currentMedia?.Dispose();
        Player.Dispose();
        _equalizer?.Dispose();
        _libVLC.Dispose();
    }
}
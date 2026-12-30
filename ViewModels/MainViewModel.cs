using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LibVLCSharp.Shared;
using Spectrum.Models;
using Spectrum.Services;

namespace Spectrum.ViewModels;

public partial class MainViewModel : ViewModelBase, IDisposable
{
    private readonly MediaPlaybackService _playback = new();
    private readonly LibraryDatabaseService _db = new();
    private readonly LibraryScannerService _scanner;
    private readonly PlaybackQueueService _queue = new();

    private System.Collections.Generic.List<MediaItem> _allLibraryItems = [];

    private readonly LyricsService _lyricsService = new();

    private readonly SettingsService _settingsService = new();

    public bool IsRepeatOff => RepeatModeLabel == "Repeat: Off";
    public bool IsRepeatAll => RepeatModeLabel == "Repeat: All";
    public bool IsRepeatOne => RepeatModeLabel == "Repeat: One";

    public ObservableCollection<LyricLine> Lyrics { get; } = [];

    public ObservableCollection<Playlist> Playlists { get; } = [];

    public ObservableCollection<TrackOption> AudioTracks { get; } = [];
    public ObservableCollection<TrackOption> SubtitleTracks { get; } = [];

    [ObservableProperty]
    private Bitmap? _currentArtwork;

    private void UpdateArtwork(string filePath)
    {
        CurrentArtwork?.Dispose();
        CurrentArtwork = null;

        try
        {
            var bytes = LibraryScannerService.LoadArtworkBytes(filePath);
            if (bytes is { Length: > 0 })
            {
                using var ms = new MemoryStream(bytes);
                CurrentArtwork = new Bitmap(ms);
            }
        }
        catch
        {
            CurrentArtwork = null;
        }
    }

    public string[] EqualizerPresets { get; }

    [ObservableProperty]
    private int _selectedEqualizerPresetIndex = -1;

    [ObservableProperty]
    private float _playbackRate = 1.0f;
    public float[] AvailablePlaybackRates { get; } = [0.5f, 0.75f, 1.0f, 1.25f, 1.5f, 2.0f];

    partial void OnPlaybackRateChanged(float value)
    {
        _playback.PlaybackRate = value;
    }

    [ObservableProperty]
    private TrackOption? _selectedAudioTrack;

    [ObservableProperty]
    private TrackOption? _selectedSubtitleTrack;

    [ObservableProperty]
    private int _activeLyricIndex = -1;

    [ObservableProperty]
    private string _currentLyricLine = string.Empty;

    [ObservableProperty]
    private bool _hasLyrics;

    [ObservableProperty]
    private Playlist? _selectedPlaylist;

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private string _newPlaylistName = string.Empty;

    public MediaPlayer Player => _playback.Player;

    public ObservableCollection<MediaItem> LibraryItems { get; } = [];

    [ObservableProperty]
    private MediaItem? _selectedItem;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WindowTitle))]
    private string _currentFileName = string.Empty;

    public string WindowTitle =>
        string.IsNullOrWhiteSpace(CurrentFileName)
            ? "Spectrum"
            : $"{CurrentFileName} - Spectrum";

    [ObservableProperty]
    private string _currentTimeDisplay = "00:00";

    [ObservableProperty]
    private string _totalDurationDisplay = "00:00";

    [ObservableProperty]
    private string _currentArtist = string.Empty;

    [ObservableProperty]
    private bool _isPlaying;

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private string _statusMessage = "Ready";

    [ObservableProperty]
    private long _positionMs;

    [ObservableProperty]
    private long _lengthMs = 1;

    [ObservableProperty]
    private int _volume = 80;

    [ObservableProperty]
    private string _timeDisplay = "00:00 / 00:00";

    [ObservableProperty]
    private bool _isShuffleEnabled;

    [ObservableProperty]
    private string _repeatModeLabel = "Repeat: Off";

    private int _volumeBeforeMute = 80;

    [ObservableProperty]
    private bool _isMuted;

    [RelayCommand]
    private void SetPlaybackRate(float rate) => PlaybackRate = rate;

    [RelayCommand]
    private void ToggleMute()
    {
        if (IsMuted)
        {
            Volume = _volumeBeforeMute > 0 ? _volumeBeforeMute : 80;
            IsMuted = false;
        }
        else
        {
            _volumeBeforeMute = Volume;
            Volume = 0;
            IsMuted = true;
        }
    }

    [RelayCommand]
    private void SetSubtitleTrack(TrackOption? track)
    {
        if (track is null)
        {
            _playback.SetSubtitleTrack(-1);
            SelectedSubtitleTrack = null;
            StatusMessage = "Subtitles off";
            return;
        }

        _playback.SetSubtitleTrack(track.Id);
        SelectedSubtitleTrack = track;
        StatusMessage = track.Id == -1 ? "Subtitles off" : $"Subtitle: {track.Name}";
    }

    [RelayCommand]
    private void DisableSubtitles()
    {
        _playback.SetSubtitleTrack(-1);
        SelectedSubtitleTrack = null;
        StatusMessage = "Subtitles off";
    }

    public void SeekRelative(long deltaMs)
    {
        var target = Math.Clamp(_playback.CurrentTimeMs + deltaMs, 0, LengthMs);
        _playback.Seek(target);
        _isUpdatingFromPlayer = true;
        PositionMs = target;
        UpdateTimeDisplay();
        _isUpdatingFromPlayer = false;
    }

    public void AdjustVolume(int delta)
    {
        IsMuted = false;
        Volume = Math.Clamp(Volume + delta, 0, 100);
    }

    private bool _isUpdatingFromPlayer;

    public MainViewModel()
    {
        _scanner = new LibraryScannerService(_db);

        EqualizerPresets = _playback.GetEqualizerPresets();

        _playback.TimeChanged += (_, time) =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                _isUpdatingFromPlayer = true;
                PositionMs = time;
                UpdateTimeDisplay();
                _isUpdatingFromPlayer = false;

                if (Lyrics.Count > 0)
                {
                    var index = _lyricsService.GetActiveLineIndex(Lyrics, time);
                    if (index != ActiveLyricIndex)
                    {
                        ActiveLyricIndex = index;
                        CurrentLyricLine = index >= 0 ? Lyrics[index].Text : string.Empty;
                    }
                }
            });
        };

        _playback.LengthChanged += (_, length) =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                LengthMs = Math.Max(1, length);
                UpdateTimeDisplay();
                RefreshMediaTracks();
            });
        };

        _playback.PlayingStateChanged += (_, playing) =>
        {
            Dispatcher.UIThread.Post(() => IsPlaying = playing);
        };

        _playback.MediaEnded += (_, _) =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                var next = _queue.Next(isAutoAdvance: true);
                if (next is not null)
                {
                    PlayItem(next);
                }
                else
                {
                    Stop();
                }
            });
        };

        LoadLibraryFromDb();

        var settings = _settingsService.Load();
        Volume = settings.Volume;
        PlaybackRate = settings.PlaybackRate;
        if (settings.IsShuffleEnabled) ToggleShuffle();
        while (_queue.RepeatMode != settings.RepeatMode) CycleRepeat();
    }

    partial void OnSelectedEqualizerPresetIndexChanged(int value)
    {
        if (value < 0)
            _playback.DisableEqualizer();
        else
            _playback.SetEqualizerPreset((uint)value);
    }

    private void LoadLibraryFromDb()
    {
        _allLibraryItems = _db.GetAllItems();
        ApplyFilter();
        LoadPlaylistsFromDb();
        StatusMessage = $"{LibraryItems.Count} items in library";
    }

    private void LoadPlaylistsFromDb()
    {
        Playlists.Clear();
        foreach (var p in _db.GetAllPlaylists()) Playlists.Add(p);
    }

    partial void OnSearchQueryChanged(string value) => ApplyFilter();

    private void ApplyFilter()
    {
        var source = SelectedPlaylist is not null
            ? _db.GetPlaylistItems(SelectedPlaylist.Id)
            : _allLibraryItems;

        LibraryItems.Clear();

        var query = SearchQuery.Trim();
        foreach (var item in source)
        {
            if (string.IsNullOrEmpty(query) ||
                item.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.Artist.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                LibraryItems.Add(item);
            }
        }
    }

    [RelayCommand]
    private void PruneLibrary()
    {
        var removed = _db.PruneMissingFiles();
        LoadLibraryFromDb();
        StatusMessage = $"Cleaned up {removed} missing file(s)";
    }

    [RelayCommand]
    private void ShowAllLibrary()
    {
        SelectedPlaylist = null;
        SearchQuery = string.Empty;
        ApplyFilter();
    }

    [RelayCommand]
    private void SelectPlaylist(Playlist? playlist)
    {
        SelectedPlaylist = playlist;
        ApplyFilter();
    }

    [RelayCommand]
    private void CreatePlaylist()
    {
        if (string.IsNullOrWhiteSpace(NewPlaylistName)) return;
        _db.CreatePlaylist(NewPlaylistName);
        NewPlaylistName = string.Empty;
        LoadPlaylistsFromDb();
    }

    [RelayCommand]
    private void DeletePlaylist(Playlist? playlist)
    {
        if (playlist is null) return;
        _db.DeletePlaylist(playlist.Id);
        if (SelectedPlaylist?.Id == playlist.Id) SelectedPlaylist = null;
        LoadPlaylistsFromDb();
        ApplyFilter();
    }

    [RelayCommand]
    private void AddSelectedToPlaylist(Playlist? playlist)
    {
        if (playlist is null || SelectedItem is null) return;
        _db.AddItemToPlaylist(playlist.Id, SelectedItem.Id);
        LoadPlaylistsFromDb();
        if (SelectedPlaylist?.Id == playlist.Id) ApplyFilter();
    }

    [RelayCommand]
    private void RemoveFromCurrentPlaylist(MediaItem? item)
    {
        if (SelectedPlaylist is null || item is null) return;
        _db.RemoveItemFromPlaylist(SelectedPlaylist.Id, item.Id);
        LoadPlaylistsFromDb();
        ApplyFilter();
    }

    public async Task ScanFolderAsync(string folderPath)
    {
        if (IsScanning || string.IsNullOrWhiteSpace(folderPath)) return;

        IsScanning = true;
        StatusMessage = $"Scanning {folderPath}...";

        try
        {
            var found = await _scanner.ScanFolderAsync(folderPath);
            LoadLibraryFromDb();
            StatusMessage = $"Scanned and indexed {found.Count} files ({_allLibraryItems.Count} total)";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Scan failed. Error: {ex.Message}";
        }
        finally
        {
            IsScanning = false;
        }
    }

    partial void OnVolumeChanged(int value)
    {
        _playback.Volume = value;
    }

    partial void OnPositionMsChanged(long value)
    {
        if (!_isUpdatingFromPlayer)
        {
            _playback.Seek(value);
            UpdateTimeDisplay();
        }
    }

    public void LoadFile(string filePath)
    {
        if (!File.Exists(filePath)) return;

        var singleItem = new MediaItem
        {
            FilePath = filePath,
            Title = Path.GetFileNameWithoutExtension(filePath),
            Kind = LibraryScannerService.GetMediaKind(filePath)
        };

        _queue.SetQueue([singleItem], 0);
        PlayItem(singleItem);
    }

    [RelayCommand]
    private void PlayFromLibrary(MediaItem? item)
    {
        if (item is null) return;

        var index = LibraryItems.IndexOf(item);
        if (index < 0) return;

        _queue.SetQueue(LibraryItems, index);
        PlayItem(item);
    }

    private void PlayItem(MediaItem item)
    {
        SelectedItem = item;
        CurrentFileName = item.Title;
        CurrentArtist = item.Artist;
        _playback.LoadAndPlay(item.FilePath);
        LoadLyrics(item.FilePath);
        UpdateArtwork(item.FilePath);
    }

    private void LoadLyrics(string filePath)
    {
        Lyrics.Clear();
        ActiveLyricIndex = -1;
        CurrentLyricLine = string.Empty;

        var parsed = _lyricsService.LoadForMedia(filePath);
        foreach (var line in parsed) Lyrics.Add(line);

        HasLyrics = Lyrics.Count > 0;
    }

    [RelayCommand]
    private void TogglePlayPause() => _playback.TogglePlayPause();

    [RelayCommand]
    private void Stop()
    {
        _playback.Stop();
        IsPlaying = false;
        _isUpdatingFromPlayer = true;
        PositionMs = 0;
        UpdateTimeDisplay();
        _isUpdatingFromPlayer = false;
    }

    [RelayCommand]
    private void NextTrack()
    {
        var next = _queue.Next(isAutoAdvance: false);
        if (next is not null) PlayItem(next);
    }

    [RelayCommand]
    private void PreviousTrack()
    {
        if (_playback.CurrentTimeMs > 3000)
        {
            _playback.Seek(0);
            return;
        }

        var prev = _queue.Previous();
        if (prev is not null) PlayItem(prev);
    }

    [RelayCommand]
    private void ToggleShuffle()
    {
        _queue.ToggleShuffle();
        IsShuffleEnabled = _queue.IsShuffleEnabled;
    }

    [RelayCommand]
    private void CycleRepeat()
    {
        var mode = _queue.CycleRepeatMode();
        RepeatModeLabel = $"Repeat: {mode}";
        OnPropertyChanged(nameof(IsRepeatOff));
        OnPropertyChanged(nameof(IsRepeatAll));
        OnPropertyChanged(nameof(IsRepeatOne));
    }

    private void UpdateTimeDisplay()
    {
        var current = TimeSpan.FromMilliseconds(Math.Max(0, PositionMs));
        var total = TimeSpan.FromMilliseconds(Math.Max(0, LengthMs));
        CurrentTimeDisplay = $"{current:mm\\:ss}";
        TotalDurationDisplay = $"{total:mm\\:ss}";
    }

    public void RefreshMediaTracks()
    {
        AudioTracks.Clear();
        foreach (var track in _playback.GetAudioTracks()) AudioTracks.Add(track);

        SubtitleTracks.Clear();
        foreach (var track in _playback.GetSubtitleTracks()) SubtitleTracks.Add(track);

        SelectedAudioTrack = AudioTracks.Count > 0 ? AudioTracks[0] : null;
        SelectedSubtitleTrack = SubtitleTracks.Count > 0 ? SubtitleTracks[0] : null;
    }

    partial void OnSelectedAudioTrackChanged(TrackOption? value)
    {
        if (value is not null) _playback.SetAudioTrack(value.Id);
    }

    partial void OnSelectedSubtitleTrackChanged(TrackOption? value)
    {
        if (value is not null) _playback.SetSubtitleTrack(value.Id);
    }

    public void LoadExternalSubtitle(string subtitlePath)
    {
        if (!File.Exists(subtitlePath)) return;
        if (_playback.AddExternalSubtitle(subtitlePath)) RefreshMediaTracks();
    }

    public void Dispose()
    {
        _settingsService.Save(new AppSettings
        {
            Volume = IsMuted ? _volumeBeforeMute : Volume,
            IsShuffleEnabled = IsShuffleEnabled,
            RepeatMode = _queue.RepeatMode,
            PlaybackRate = PlaybackRate
        });
        _playback.Dispose();
    }
}
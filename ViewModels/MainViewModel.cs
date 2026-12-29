using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LibVLCSharp.Shared;
using Spectrum.Models;
using Spectrum.Services;
using TagLib.Riff;

namespace Spectrum.ViewModels;

public partial class MainViewModel : ViewModelBase, IDisposable
{
    private readonly MediaPlaybackService _playback = new();
    private readonly LibraryDatabaseService _db = new();
    private readonly LibraryScannerService _scanner;
    private readonly PlaybackQueueService _queue = new();

    private System.Collections.Generic.List<MediaItem> _allLibraryItems = [];

    public ObservableCollection<Playlist> Playlists { get; } = [];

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
    private string _currentFileName = "No media loaded";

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
    private void ToggleMute()
    {
        if (IsMuted)
        {
            Volume = _volumeBeforeMute > 0 ? _volumeBeforeMute : 80;
            IsMuted = false;
        } else
        {
            _volumeBeforeMute = Volume;
            Volume = 0;
            IsMuted = true;
        }
    }

    public void SeekRelative(long deltaMs)
    {
        _playback.Seek(_playback.CurrentTimeMs + deltaMs);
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

        _playback.TimeChanged += (_, time) =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                _isUpdatingFromPlayer = true;
                PositionMs = time;
                UpdateTimeDisplay();
                _isUpdatingFromPlayer = false;
            });
        };

        _playback.LengthChanged += (_, length) =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                LengthMs = Math.Max(1, length);
                UpdateTimeDisplay();
            });
        };

        _playback.PlayingStateChanged += (_, playing) =>
        {
            Dispatcher.UIThread.Post(() => IsPlaying = playing);
        };

        _playback.MediaEnded += (_, playing) =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                var next = _queue.Next(isAutoAdvance: true);
                if (next is not null) PlayItem(next);
            });
        };

        LoadLibraryFromDb();
    }

    private void LoadLibraryFromDb()
    {
        //LibraryItems.Clear();
        _allLibraryItems = _db.GetAllItems();
        LoadPlaylistsFromDb();
        //foreach (var item in items) LibraryItems.Add(item);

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
                item.Artist.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.Artist.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                LibraryItems.Add(item);
            }
        }
    }

    [RelayCommand]
    private void ShowAllLibrary()
    {
        SelectedPlaylist = null;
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
            StatusMessage = $"Scanning {folderPath}";
        } catch (Exception ex)
        {
            StatusMessage = $"Scan failed. Error: {ex.Message}";
        } finally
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
        if (!System.IO.File.Exists(filePath)) return;

        var singleItem = new MediaItem
        {
            FilePath = filePath,
            Title = Path.GetFileNameWithoutExtension(filePath),
            Kind = MediaKind.Audio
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
    }

    [RelayCommand]
    private void TogglePlayPause() => _playback.TogglePlayPause();

    [RelayCommand]
    private void Stop()
    {
        _playback.Stop();
        PositionMs = 0;
        UpdateTimeDisplay();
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
        // seek to 1st if later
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
    }

    private void UpdateTimeDisplay()
    {
        var current = TimeSpan.FromMilliseconds(Math.Max(0, PositionMs));
        var total = TimeSpan.FromMilliseconds(Math.Max(0, LengthMs));
        TimeDisplay = $"{current:mm\\:ss} / {total:mm\\:ss}";
    }

    public void Dispose() => _playback.Dispose();
}
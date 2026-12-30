using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Spectrum.Models;
using Spectrum.Services;
using Spectrum.ViewModels;

namespace Spectrum.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);

        Loaded += (_, _) =>
        {
            if (DataContext is MainViewModel vm)
                PlayerView.MediaPlayer = vm.Player;
        };

        Closed += (_, _) => (DataContext as MainViewModel)?.Dispose();
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        if (e.Source is TextBox) return;

        switch (e.Key)
        {
            case Key.MediaPlayPause:
            case Key.Space:
                vm.TogglePlayPauseCommand.Execute(null);
                e.Handled = true;
                break;

            case Key.MediaStop:
                vm.StopCommand.Execute(null);
                e.Handled = true;
                break;

            case Key.MediaNextTrack:
                vm.NextTrackCommand.Execute(null);
                e.Handled = true;
                break;

            case Key.MediaPreviousTrack:
                vm.PreviousTrackCommand.Execute(null);
                e.Handled = true;
                break;

            case Key.VolumeMute:
                vm.ToggleMuteCommand.Execute(null);
                e.Handled = true;
                break;

            case Key.VolumeUp:
                vm.AdjustVolume(5);
                e.Handled = true;
                break;

            case Key.VolumeDown:
                vm.AdjustVolume(-5);
                e.Handled = true;
                break;

            case Key.Left:
                vm.SeekRelative(-5000);
                e.Handled = true;
                break;

            case Key.Right:
                vm.SeekRelative(5000);
                e.Handled = true;
                break;
        }
    }

    private async void OnOpenFileClick(object? sender, RoutedEventArgs e)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null) return;

        var patterns = LibraryScannerService.AudioExtensions
            .Concat(LibraryScannerService.VideoExtensions)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(ext => $"*{ext}")
            .ToList();

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open Media File",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Media Files")
                {
                    Patterns = patterns
                }
            ]
        });

        if (files.Count > 0 && DataContext is MainViewModel vm)
        {
            var path = files[0].Path.LocalPath;
            vm.LoadFile(path);

            if (LibraryScannerService.IsVideoFile(path))
            {
                PlaylistPanel.IsVisible = false;
                PlayerView.IsVisible = true;
            }
        }
    }

    private async void OnScanFolderClick(object? sender, RoutedEventArgs e)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Select Media Folder",
            AllowMultiple = false
        });

        if (folders.Count > 0 && DataContext is MainViewModel vm)
        {
            await vm.ScanFolderAsync(folders[0].Path.LocalPath);
        }
    }

    private void OnLibraryItemDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is MainViewModel vm && vm.SelectedItem is not null)
        {
            var isVideo = vm.SelectedItem.Kind == MediaKind.Video
                          || LibraryScannerService.IsVideoFile(vm.SelectedItem.FilePath);
            vm.PlayFromLibraryCommand.Execute(vm.SelectedItem);
            if (isVideo)
            {
                PlaylistPanel.IsVisible = false;
                PlayerView.IsVisible = true;
            }
        }
    }

    private void OnTogglePlaylistClick(object? sender, RoutedEventArgs e)
    {
        var showPlaylist = !PlaylistPanel.IsVisible;
        PlaylistPanel.IsVisible = showPlaylist;
        PlayerView.IsVisible = !showPlaylist;
    }

    private void OnToggleInfoClick(object? sender, RoutedEventArgs e)
    {
        InfoPanel.IsVisible = !InfoPanel.IsVisible;
    }

    private void OnQuitClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Spectrum.ViewModels;

namespace Spectrum.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        Loaded += (_, _) =>
        {
            if (DataContext is MainViewModel vm)
                PlayerView.MediaPlayer = vm.Player;
        };

        KeyDown += OnWindowKeyDown;
        Closed += (_, _) => (DataContext as MainViewModel)?.Dispose();
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        //prevent issues in txt boxes with space/arrow keys...

        if (e.Source is TextBox || DataContext is not MainViewModel vm) return;

        switch (e.Key)
        {
            case Key.Space:
                vm.TogglePlayPauseCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Right:
                vm.SeekRelative(5000);
                e.Handled = true;
                break;
            case Key.Left:
                vm.SeekRelative(-5000);
                e.Handled = true;
                break;
            case Key.Up:
                vm.AdjustVolume(5);
                e.Handled = true;
                break;
            case Key.Down:
                vm.AdjustVolume(-5);
                e.Handled = true;
                break;
            case Key.M:
                vm.ToggleMuteCommand.Execute(null);
                e.Handled = true;
                break;
        }
    }

    private async void OnOpenFileClick(object? sender, RoutedEventArgs e)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null) return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open Media File",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Media Files")
                {
                    Patterns = ["*.mp3", "*.flac", "*.wav", "*.ogg", "*.m4a", "*.mp4", "*.mkv", "*.avi", "*.mov", "*.webm"]
                }
            ]
        });

        if (files.Count > 0 && DataContext is MainViewModel vm)
        {
            vm.LoadFile(files[0].Path.LocalPath);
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
            vm.PlayFromLibraryCommand.Execute(vm.SelectedItem);
            PlaylistPanel.IsVisible = false;
            PlayerView.IsVisible = true;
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
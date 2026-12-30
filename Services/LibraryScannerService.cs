using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Spectrum.Models;

namespace Spectrum.Services;

public sealed class LibraryScannerService
{
    public static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".flac", ".wav", ".aac", ".m4a", ".m4b", ".m4p", ".alac",
        ".ogg", ".oga", ".opus", ".wma", ".aiff", ".aif", ".aifc", ".ape",
        ".wv", ".mpc", ".mp+", ".mpp", ".tta", ".dsf", ".dff", ".ac3", ".eac3",
        ".dts", ".amr", ".awb", ".caf", ".mid", ".midi", ".ra", ".ram", ".spx",
        ".mka", ".mp2", ".mp1", ".au", ".snd", ".voc", ".xm", ".it", ".s3m", ".mod"
    };

    public static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".m4v", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".flv", ".f4v",
        ".mpg", ".mpeg", ".mpe", ".mpv", ".m2v", ".m2ts", ".mts", ".ts",
        ".vob", ".ogv", ".3gp", ".3g2", ".asf", ".divx", ".xvid", ".rm",
        ".rmvb", ".qt", ".mxf", ".dv", ".nsv", ".nut", ".wtv", ".dvr-ms"
    };

    public static bool IsVideoFile(string? path) =>
        !string.IsNullOrWhiteSpace(path) &&
        VideoExtensions.Contains(Path.GetExtension(path));

    public static bool IsAudioFile(string? path) =>
        !string.IsNullOrWhiteSpace(path) &&
        AudioExtensions.Contains(Path.GetExtension(path));

    public static bool IsSupportedMediaFile(string? path) =>
        IsVideoFile(path) || IsAudioFile(path);

    public static MediaKind GetMediaKind(string? path) =>
        IsVideoFile(path) ? MediaKind.Video : MediaKind.Audio;

    private readonly LibraryDatabaseService _db;

    private static readonly string[] CoverFileNames = ["cover.jpg", "cover.png", "folder.jpg", "folder.png", "front.jpg"];

    public static byte[]? LoadArtworkBytes(string filePath)
    {
        var embedded = ExtractEmbeddedArtwork(filePath);
        if (embedded is { Length: > 0 }) return embedded;

        var dir = Path.GetDirectoryName(filePath);
        if (string.IsNullOrEmpty(dir)) return null;

        foreach (var name in CoverFileNames)
        {
            var candidate = Path.Combine(dir, name);
            if (File.Exists(candidate)) return File.ReadAllBytes(candidate);
        }

        return null;
    }

    public LibraryScannerService(LibraryDatabaseService db)
    {
        _db = db;
    }

    public Task<List<MediaItem>> ScanFolderAsync(string folderPath, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            var foundItems = new List<MediaItem>();
            if (!Directory.Exists(folderPath)) return foundItems;

            var files = Directory.EnumerateFiles(folderPath, "*.*", new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true
            });

            foreach (var file in files)
            {
                ct.ThrowIfCancellationRequested();

                if (!IsSupportedMediaFile(file)) continue;

                foundItems.Add(ReadMetadata(file, GetMediaKind(file)));
            }

            if (foundItems.Count > 0)
            {
                _db.AddWatchFolder(folderPath);
                _db.UpsertItems(foundItems);
            }

            return foundItems;
        }, ct);
    }

    private static MediaItem ReadMetadata(string filePath, MediaKind kind)
    {
        var info = new FileInfo(filePath);
        var item = new MediaItem
        {
            FilePath = filePath,
            Kind = kind,
            Title = Path.GetFileNameWithoutExtension(filePath),
            FileSizeBytes = info.Length,
            LastModifiedUtc = info.LastWriteTimeUtc
        };

        try
        {
            using var tagFile = TagLib.File.Create(filePath);
            if (!string.IsNullOrWhiteSpace(tagFile.Tag.Title))
                item.Title = tagFile.Tag.Title.Trim();

            var artist = tagFile.Tag.FirstPerformer ?? tagFile.Tag.FirstAlbumArtist;
            if (!string.IsNullOrWhiteSpace(artist))
                item.Artist = artist.Trim();

            if (!string.IsNullOrWhiteSpace(tagFile.Tag.Album))
                item.Album = tagFile.Tag.Album.Trim();

            item.TrackNumber = tagFile.Tag.Track;
            item.Year = tagFile.Tag.Year;
            item.Duration = tagFile.Properties.Duration;
        }
        catch
        {
        }

        return item;
    }

    public static byte[]? ExtractEmbeddedArtwork(string filePath)
    {
        try
        {
            using var tagFile = TagLib.File.Create(filePath);
            var pic = tagFile.Tag.Pictures.FirstOrDefault();
            return pic?.Data.Data;
        }
        catch
        {
            return null;
        }
    }
}
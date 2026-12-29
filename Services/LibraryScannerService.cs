using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Spectrum.Models;

namespace Spectrum.Services;

public sealed class LibraryScannerService
{
    private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".flac", ".wav", ".ogg", ".m4a", ".aac", ".opus", ".wma"
    };

    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mov", ".mkv", ".avi", ".webm", ".wmv", ".m4v"
    };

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

                var ext = Path.GetExtension(file);
                MediaKind kind;
                if (AudioExtensions.Contains(ext))
                    kind = MediaKind.Audio;
                else if (VideoExtensions.Contains(ext))
                    kind = MediaKind.Video;
                else continue;

                foundItems.Add(ReadMetadata(file, kind));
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
            // fallback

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
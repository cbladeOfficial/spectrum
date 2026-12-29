using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using Microsoft.Data.Sqlite;
using Spectrum.Models;

namespace Spectrum.Services;

public sealed class LibraryDatabaseService
{
    private readonly string _connectionString;

    public LibraryDatabaseService()
    {
        var appDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Spectrum");
        Directory.CreateDirectory(appDir);

        var dbPath = Path.Combine(appDir, "library.db");
        _connectionString = $"Data Source={dbPath}";
        InitializeDatabase();
    }

    private void InitializeDatabase()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS MediaItems (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                FilePath TEXT NOT NULL UNIQUE,
                Kind INTEGER NOT NULL,
                Title TEXT NOT NULL,
                Artist TEXT NOT NULL,
                Album TEXT NOT NULL,
                TrackNumber INTEGER NOT NULL,
                Year INTEGER NOT NULL,
                DurationMs INTEGER NOT NULL,
                FileSizeBytes INTEGER NOT NULL,
                LastModifiedTicks INTEGER NOT NULL
            );

            CREATE TABLE IF NOT EXISTS WatchFolders (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                FolderPath TEXT NOT NULL UNIQUE
            );

            CREATE TABLE IF NOT EXISTS Playlists (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL UNIQUE
            );

            CREATE TABLE IF NOT EXISTS PlaylistItems (
                PlaylistId INTEGER NOT NULL,
                MediaItemId INTEGER NOT NULL,
                Position INTEGER NOT NULL,
                PRIMARY KEY (PlaylistId, MediaItemId),
                FOREIGN KEY (PlaylistId) REFERENCES Playlists(Id) ON DELETE CASCADE,
                FOREIGN KEY (MediaItemId) REFERENCES MediaItems(Id) ON DELETE CASCADE
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public void UpsertItems(IEnumerable<MediaItem> items)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var transaction = conn.BeginTransaction();

        using var cmd = conn.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO MediaItems
                (FilePath, Kind, Title, Artist, Album, TrackNumber, Year, DurationMs, FileSizeBytes, LastModifiedTicks)
            VALUES
                ($path, $kind, $title, $artist, $album, $track, $year, $duration, $size, $modified)
            ON CONFLICT(FilePath) DO UPDATE SET
                Kind = excluded.Kind,
                Title = excluded.Title,
                Artist = excluded.Artist,
                Album = excluded.Album,
                TrackNumber = excluded.TrackNumber,
                Year = excluded.Year,
                DurationMs = excluded.DurationMs,
                FileSizeBytes = excluded.FileSizeBytes,
                LastModifiedTicks = excluded.LastModifiedTicks;
            """;

        var pPath = cmd.Parameters.Add("$path", SqliteType.Text);
        var pKind = cmd.Parameters.Add("$kind", SqliteType.Integer);
        var pTitle = cmd.Parameters.Add("$title", SqliteType.Text);
        var pArtist = cmd.Parameters.Add("$artist", SqliteType.Text);
        var pAlbum = cmd.Parameters.Add("$album", SqliteType.Text);
        var pTrack = cmd.Parameters.Add("$track", SqliteType.Integer);
        var pYear = cmd.Parameters.Add("$year", SqliteType.Integer);
        var pDuration = cmd.Parameters.Add("$duration", SqliteType.Integer);
        var pSize = cmd.Parameters.Add("$size", SqliteType.Integer);
        var pModified = cmd.Parameters.Add("$modified", SqliteType.Integer);

        foreach (var item in items)
        {
            pPath.Value = item.FilePath;
            pKind.Value = (int)item.Kind;
            pTitle.Value = item.Title;
            pArtist.Value = item.Artist;
            pAlbum.Value = item.Album;
            pTrack.Value = item.TrackNumber;
            pYear.Value = item.Year;
            pDuration.Value = (long)item.Duration.TotalMilliseconds;
            pSize.Value = item.FileSizeBytes;
            pModified.Value = item.LastModifiedUtc.Ticks;
            cmd.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public List<MediaItem> GetAllItems()
    {
        var results = new List<MediaItem>();

        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM MediaItems ORDER BY Artist, Album, TrackNumber, Title;";

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            results.Add(new MediaItem
            {
                Id = reader.GetInt64(0),
                FilePath = reader.GetString(1),
                Kind = (MediaKind)reader.GetInt32(2),
                Title = reader.GetString(3),
                Artist = reader.GetString(4),
                Album = reader.GetString(5),
                TrackNumber = (uint)reader.GetInt64(6),
                Year = (uint)reader.GetInt64(7),
                Duration = TimeSpan.FromMilliseconds(reader.GetInt64(8)),
                FileSizeBytes = reader.GetInt64(9),
                LastModifiedUtc = new DateTime(reader.GetInt64(10), DateTimeKind.Utc)
            });

        }

        return results;

    }

    public void AddWatchFolder(string folderPath)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT OR IGNORE INTO WatchFolders (FolderPath) VALUES ($path);";
        cmd.Parameters.AddWithValue("$path", folderPath);
        cmd.ExecuteNonQuery();
    }

    public List<string> GetWatchFolders()
    {
        var folders = new List<string>();
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT FolderPath FROM WatchFolders ORDER BY FolderPath;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) folders.Add(reader.GetString(0));
        return folders;
    }

    public long CreatePlaylist(string name)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Playlists (Name) VALUES ($name);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$name", name.Trim());
        return (long)cmd.ExecuteScalar()!;

    }

    public void RenamePlaylist(long playlistId, string newName)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Playlists SET Name = $name WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$name", newName.Trim());
        cmd.Parameters.AddWithValue("$id", playlistId);
        cmd.ExecuteNonQuery();
    }

    public void DeletePlaylist(long playlistId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_keys = ON; DELETE FROM Playlists WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", playlistId);
        cmd.ExecuteNonQuery();
    }

    public List<Playlist> GetAllPlaylists()
    {
        var list = new List<Playlist>();
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT p.Id, p.Name, COUNT(pi.MediaItemId)
            FROM Playlists p
            LEFT JOIN PlaylistItems pi ON p.Id = pi.PlaylistId
            GROUP BY p.Id, p.Name
            ORDER BY p.Name;
            """;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new Playlist
            {
                Id = reader.GetInt64(0),
                Name = reader.GetString(1),
                ItemCount = reader.GetInt32(2)
            });
        }

        return list;
    }

    public void AddItemToPlaylist(long playlistId, long mediaItemId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT OR IGNORE INTO PlaylistItems (PlaylistId, MediaItemId, Position)
            VALUES (
                $pid,
                $mid,
                COALESCE((SELECT MAX(Position) + 1 FROM PlaylistItems WHERE PlaylistId = $pid), 0)
            );
            """;
        cmd.Parameters.AddWithValue("$pid", playlistId);
        cmd.Parameters.AddWithValue("$mid", mediaItemId);
        cmd.ExecuteNonQuery();
    }

    public void RemoveItemFromPlaylist(long playlistId, long mediaItemId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM PlaylistItems WHERE PlaylistId = $pid AND MediaItemId = $mid;";
        cmd.Parameters.AddWithValue("$pid", playlistId);
        cmd.Parameters.AddWithValue("$mid", mediaItemId);
        cmd.ExecuteNonQuery();
    }

    public List<MediaItem> GetPlaylistItems(long playlistId)
    {
        var results = new List<MediaItem>();
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT m.*
            FROM MediaItems m
            INNER JOIN PlaylistItems pi ON m.Id = pi.MediaItemId
            WHERE pi.PlaylistId = $pid
            ORDER BY pi.Position;
            """;
        cmd.Parameters.AddWithValue("$pid", playlistId);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            results.Add(new MediaItem
            {
                Id = reader.GetInt64(0),
                FilePath = reader.GetString(1),
                Kind = (MediaKind)reader.GetInt32(2),
                Title = reader.GetString(3),
                Artist = reader.GetString(4),
                Album = reader.GetString(5),
                TrackNumber = (uint)reader.GetInt64(6),
                Year = (uint)reader.GetInt64(7),
                Duration = TimeSpan.FromMilliseconds(reader.GetInt64(8)),
                FileSizeBytes = reader.GetInt64(9),
                LastModifiedUtc = new DateTime(reader.GetInt64(10), DateTimeKind.Utc)
            });
        }

        return results;
    }

    public int PruneMissingFiles()
    {
        var all = GetAllItems();
        var missingIds = new List<long>();

        foreach (var item in all)
        {
            if (!File.Exists(item.FilePath)) missingIds.Add(item.Id);
        }

        if (missingIds.Count == 0) return 0;

        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var tx = conn.BeginTransaction();
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "PRAGMA foreign_keys = ON; DELETE FROM MediaItems WHERE Id = $id;";
        var pId = cmd.Parameters.Add("$id", SqliteType.Integer);

        foreach (var id in missingIds)
        {
            pId.Value = id;
            cmd.ExecuteNonQuery();
        }

        tx.Commit();
        return missingIds.Count;
    }
}
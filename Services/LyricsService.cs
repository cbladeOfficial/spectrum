using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Spectrum.Models;

namespace Spectrum.Services;

public sealed partial class LyricsService
{
    [GeneratedRegex(@"\[(\d{1,2}):(\d{2})(?:\.(\d{1,3}))?\]")]
    private static partial Regex TimestampRegex();

    public List<LyricLine> LoadForMedia(string mediaFilePath)
    {
        var lrcPath = Path.ChangeExtension(mediaFilePath, ".lrc");
        if (File.Exists(lrcPath))
        {
            var content = File.ReadAllText(lrcPath);
            return ParseLrc(content);
        }

        try
        {
            using var tagFile = TagLib.File.Create(mediaFilePath);
            if (!string.IsNullOrWhiteSpace(tagFile.Tag.Lyrics)) return ParseLrc(tagFile.Tag.Lyrics);
        } catch
        {

        }

        return [];
    }

    public List<LyricLine> ParseLrc(string rawText)
    {
        var lines = new List<LyricLine>();
        if (string.IsNullOrWhiteSpace(rawText)) return lines;

        foreach (var rawLine in rawText.Split("\n"))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line)) continue;

            var matches = TimestampRegex().Matches(line);

            if (matches.Count == 0) continue; //skip metadata like artists albums and all in this case...

            var lyricText = TimestampRegex().Replace(line, string.Empty).Trim();

            foreach (Match match in matches)
            {
                var minutes = int.Parse(match.Groups[1].Value);
                var seconds = int.Parse(match.Groups[2].Value);
                var fracRaw = match.Groups[3].Value;

                var milliseconds = fracRaw.Length switch
                {
                    1 => int.Parse(fracRaw) * 100,
                    2 => int.Parse(fracRaw) * 10,
                    3 => int.Parse(fracRaw),
                    _ => 0
                };

                lines.Add(new LyricLine
                {
                    Timestamp = new TimeSpan(0, 0, minutes, seconds, milliseconds),
                    Text = lyricText
                });
            }

            
        }

        return [.. lines.OrderBy(l => l.TimestampMs)];
    }

    public int GetActiveLineIndex(IReadOnlyList<LyricLine> lyrics, long positionMs)
    {
        if (lyrics.Count == 0) return -1;

        var activeIndex = -1;
        for (var i = 0; i < lyrics.Count; i++)
        {
            if (lyrics[i].TimestampMs <= positionMs) activeIndex = i;
            else break;
        }

        return activeIndex;
    }
}
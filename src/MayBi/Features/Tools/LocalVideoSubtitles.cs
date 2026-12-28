using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace MayBi;

/// <summary>Plain-text sidecar subtitles. No rendering, playback, or file associations.</summary>
internal sealed class LocalVideoSubtitles
{
    private sealed record Cue(TimeSpan Start, TimeSpan End, string Text);
    private readonly Cue[] _cues;
    private readonly TimeSpan[] _maximumEnds;
    internal string SourcePath { get; }
    internal int Count => _cues.Length;

    private LocalVideoSubtitles(string sourcePath, Cue[] cues)
    {
        SourcePath = sourcePath;
        _cues = cues;
        _maximumEnds = new TimeSpan[cues.Length];
        var maximum = TimeSpan.Zero;
        for (var i = 0; i < cues.Length; i++)
        {
            if (cues[i].End > maximum) maximum = cues[i].End;
            _maximumEnds[i] = maximum;
        }
    }

    /// <summary>Find only an exact basename match, preferring SRT to WebVTT.</summary>
    internal static string? FindSidecar(string videoPath)
    {
        try
        {
            foreach (var extension in new[] { ".srt", ".vtt" })
            {
                var candidate = Path.ChangeExtension(videoPath, extension);
                if (File.Exists(candidate)) return candidate;
            }
        }
        catch (ArgumentException) { }
        catch (NotSupportedException) { }
        return null;
    }

    /// <summary>IO errors propagate to the caller; malformed cue blocks are skipped.</summary>
    internal static LocalVideoSubtitles Load(string subtitlePath)
    {
        using var stream = File.OpenRead(subtitlePath);
        if (stream.Length > 16 * 1024 * 1024) throw new InvalidDataException("Subtitle file exceeds 16 MB.");
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return Parse(reader.ReadToEnd(), subtitlePath);
    }

    internal static LocalVideoSubtitles Parse(string text, string sourcePath = "")
    {
        var cues = new List<Cue>();
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        for (var i = 0; i < lines.Length && cues.Count < 50000; i++)
        {
            var line = lines[i].Trim().TrimStart('\uFEFF');
            // WebVTT metadata blocks can contain arbitrary text, including arrows.
            if (line == "STYLE" || line == "REGION" || line == "NOTE" || line.StartsWith("NOTE ", StringComparison.Ordinal))
            {
                while (i + 1 < lines.Length && !string.IsNullOrWhiteSpace(lines[i + 1])) i++;
                continue;
            }
            var arrow = line.IndexOf("-->", StringComparison.Ordinal);
            if (arrow < 0) continue;
            var endToken = line[(arrow + 3)..].Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (!TryTime(line[..arrow].Trim(), out var start) || !TryTime(endToken, out var end) || end <= start) continue;
            var body = new StringBuilder();
            while (i + 1 < lines.Length && !string.IsNullOrWhiteSpace(lines[i + 1]))
            {
                // Recover if a malformed file forgot the blank line between cues.
                if (lines[i + 1].Contains("-->", StringComparison.Ordinal)) break;
                if (body.Length > 0) body.Append('\n');
                body.Append(lines[++i]);
            }
            var plain = Regex.Replace(body.ToString(), "<[^>]*>", "", RegexOptions.None, TimeSpan.FromSeconds(1));
            plain = WebUtility.HtmlDecode(plain).Trim();
            if (plain.Length > 0) cues.Add(new Cue(start, end, plain));
        }
        return new LocalVideoSubtitles(sourcePath, cues.OrderBy(c => c.Start).ToArray());
    }

    /// <summary>Start inclusive, end exclusive; combines simultaneous cues after any seek.</summary>
    internal string? GetText(TimeSpan position)
    {
        var low = 0;
        var high = _cues.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (_cues[middle].Start <= position) low = middle + 1;
            else high = middle;
        }
        List<string>? active = null;
        for (var i = low - 1; i >= 0 && _maximumEnds[i] > position; i--)
        {
            if (_cues[i].End <= position) continue;
            (active ??= new List<string>()).Add(_cues[i].Text);
        }
        if (active == null) return null;
        active.Reverse();
        return string.Join("\n", active);
    }

    private static bool TryTime(string? token, out TimeSpan time)
    {
        time = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(token)) return false;
        var parts = token.Replace(',', '.').Split(':');
        if (parts.Length is not (2 or 3)) return false;
        var hours = 0;
        if (parts.Length == 3 && (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out hours) || hours < 0)) return false;
        if (!int.TryParse(parts[^2], NumberStyles.None, CultureInfo.InvariantCulture, out var minutes) || minutes is < 0 or > 59) return false;
        if (!double.TryParse(parts[^1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds) || !double.IsFinite(seconds) || seconds is < 0 or >= 60) return false;
        var total = hours * 3600d + minutes * 60d + seconds;
        if (total > TimeSpan.MaxValue.TotalSeconds) return false;
        time = TimeSpan.FromSeconds(total);
        return true;
    }
}

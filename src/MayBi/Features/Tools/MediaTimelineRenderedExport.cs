using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Editing;
using Windows.Storage;

namespace MayBi;

// The proxy and the saved copy share this renderer so edits cannot disappear from playback or export.
internal static class MediaTimelineRenderedExport
{
    internal sealed record PreviewRangeMetadata(double StartSeconds, double EndSeconds, double FramesPerSecond);

    private sealed record Source(MediaTimelineItem Item, string Path, bool Image, int AudioStreams, uint Width, uint Height,
        uint FrameRateNumerator = 0, uint FrameRateDenominator = 0);

    private sealed record PreviewPart(Source Source, double From, double To, double DecodeFrom, double DecodeTo)
    {
        internal double Duration => To - From;
        internal double Seek => Source.Item.InSeconds + DecodeFrom * (Source.Item.Effects?.Speed ?? 1);
        internal double DecodeDuration => (DecodeTo - DecodeFrom) * (Source.Item.Effects?.Speed ?? 1);
    }

    private readonly record struct FrameRate(uint Numerator, uint Denominator)
    {
        internal double Value => (double)Numerator / Denominator;
        public override string ToString() => Numerator.ToString(CultureInfo.InvariantCulture) + "/" + Denominator.ToString(CultureInfo.InvariantCulture);
    }

    // A range is a crop of the processed timeline, not a new edit with restarted fades or transitions.
    // Only the intersecting source intervals (plus a short filter preroll) are decoded.
    internal static async Task<PreviewRangeMetadata> WritePreviewRangeAsync(IReadOnlyList<MediaTimelineItem> items,
        string ffmpeg, string destination, double startSeconds, double endSeconds, CancellationToken cancellation)
    {
        var snapshot = items.ToArray();
        if (snapshot.Length == 0 || snapshot.Length > 1000 || snapshot.Any(i => !MediaTimelineProject.IsValid(i)) ||
            snapshot.Select(i => i.Id).Distinct().Count() != snapshot.Length)
            throw new ArgumentException(L("The timeline is empty or contains invalid clip boundaries."));
        double total = snapshot.Max(i => i.OffsetSeconds + i.PlaybackSeconds);
        if (!double.IsFinite(startSeconds) || !double.IsFinite(endSeconds) || startSeconds < 0 ||
            endSeconds <= startSeconds || startSeconds >= total)
            throw new ArgumentException(L("The timeline has no playable duration."));
        ffmpeg = Path.GetFullPath(ffmpeg);
        if (!LocalMiniPlayerWindow.IsLocalFile(ffmpeg) || !Path.GetFileName(ffmpeg).Equals("ffmpeg.exe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(L("Choose a local video and an explicitly selected ffmpeg.exe."));
        string output = Path.GetFullPath(destination);
        if (!Path.GetExtension(output).Equals(".mp4", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(L("Choose an MP4 destination."));
        if (File.Exists(output)) throw new IOException(L("Choose a new file name to save a copy."));
        CheckVideoSequence(snapshot.Where(i => i.Kind == MediaTimelineKind.Video).ToArray());
        cancellation.ThrowIfCancellationRequested();
        string staging = Path.Combine(Path.GetDirectoryName(output)!, ".maybi-timeline-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        string temporary = Path.Combine(staging, "render.mp4");
        try
        {
            var sources = new List<Source>();
            foreach (var item in snapshot.Where(i => i.Kind != MediaTimelineKind.Text))
                sources.Add(await InspectSource(item, staging, cancellation).ConfigureAwait(false));
            var (width, height) = Canvas(sources.FirstOrDefault(s => s.Item.Kind == MediaTimelineKind.Video), true);
            FrameRate fps = OutputFrameRate(sources, true);
            double start = Math.Floor(startSeconds * fps.Value + 1e-7) / fps.Value;
            double end = Math.Min(total, Math.Ceiling(endSeconds * fps.Value - 1e-7) / fps.Value);
            // xfade/acrossfade must see the entire overlap to retain their original progress.
            // Recheck after frame rounding, which can include the edge of another overlap.
            bool expanded;
            do
            {
                expanded = false;
                foreach (var source in sources.Where(s => s.Item.Transition != null))
                {
                    double overlapEnd = source.Item.OffsetSeconds + source.Item.PlaybackSeconds;
                    double overlapStart = overlapEnd - source.Item.Transition!.DurationSeconds;
                    if (start >= overlapEnd - 1e-9 || end <= overlapStart + 1e-9) continue;
                    double from = Math.Min(start, Math.Floor(overlapStart * fps.Value + 1e-7) / fps.Value);
                    double to = Math.Min(total, Math.Max(end, Math.Ceiling(overlapEnd * fps.Value - 1e-7) / fps.Value));
                    if (from < start || to > end) { start = from; end = to; expanded = true; }
                }
            } while (expanded);
            double duration = end - start;
            var parts = sources.Where(s => s.Item.OffsetSeconds < end && s.Item.OffsetSeconds + s.Item.PlaybackSeconds > start)
                .Select(s =>
                {
                    double from = Math.Max(0, start - s.Item.OffsetSeconds);
                    double to = Math.Min(s.Item.PlaybackSeconds, end - s.Item.OffsetSeconds);
                    // Keep the original decoded frame phase through speed and fps. Seeking to an
                    // arbitrary source timestamp would reset the first surviving frame to a new clock.
                    double sourceClock = s.Image ? fps.Value : NormalizeFrameRate(s.FrameRateNumerator, s.FrameRateDenominator).Value;
                    double decodeClock = sourceClock * (s.Item.Effects?.Speed ?? 1);
                    double preroll = Math.Floor(Math.Max(0, from - .25) * decodeClock + 1e-7) / decodeClock;
                    return new PreviewPart(s, from, to, preroll, Math.Min(s.Item.PlaybackSeconds, to + .25));
                }).ToArray();
            var info = new ProcessStartInfo(ffmpeg)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
                RedirectStandardError = true, WorkingDirectory = staging
            };
            Add(info, "-nostdin", "-hide_banner", "-loglevel", "error", "-nostats", "-progress", "pipe:1", "-n", "-filter_complex_threads", PreviewFilterThreads());
            foreach (var part in parts)
            {
                var source = part.Source;
                if (source.Image)
                    Add(info, "-stream_loop", "-1", "-f", "rawvideo", "-pixel_format", "bgra", "-video_size",
                        source.Width + "x" + source.Height, "-framerate", fps.ToString());
                else Add(info, "-ss", N(part.Seek));
                Add(info, "-t", N(part.DecodeDuration), "-i", source.Path);
            }
            var graph = new List<string>();
            var videos = new List<(PreviewPart Part, string Video, string Audio)>();
            var layers = new List<string>();
            for (int input = 0; input < parts.Length; input++)
            {
                var part = parts[input]; var source = part.Source; var item = source.Item;
                var effects = item.Effects ?? new MediaClipEffectOptions();
                if (item.Kind == MediaTimelineKind.Video)
                {
                    string crop = item.Crop is { } margins
                        ? "crop=w='max(2,trunc(iw*" + N(1 - margins.Left - margins.Right) + "/2)*2)':h='max(2,trunc(ih*" +
                            N(1 - margins.Top - margins.Bottom) + "/2)*2)':x='iw*" + N(margins.Left) + "':y='ih*" + N(margins.Top) + "',"
                        : "";
                    graph.Add($"[{input}:v:0]trim=duration={N(part.DecodeDuration)},{crop}" +
                        MediaClipEffects.VideoFilter(effects with { FadeIn = 0, FadeOut = 0 }, item.DurationSeconds, PreviewScale(width, height)) +
                        $",setpts=PTS+{N(part.DecodeFrom)}/TB" + RangeFades(item, false) +
                        $",scale={width}:{height}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2," +
                        $"setsar=1,fps={fps},format=yuv420p,settb=AVTB,trim=start={N(part.From)}:end={N(part.To)},setpts=PTS-STARTPTS," +
                        $"tpad=stop_mode=clone:stop_duration=1,trim=duration={N(part.Duration)}[rv{input}]");
                    graph.Add(RangeAudio(part, input, $"ra{input}"));
                    videos.Add((part, $"rv{input}", $"ra{input}"));
                }
                else
                {
                    graph.Add(RangeAudio(part, input, $"rlocal{input}"));
                    long samples = checked((long)Math.Round(Math.Max(0, item.OffsetSeconds - start) * 48000));
                    graph.Add($"[rlocal{input}]adelay={samples}S:all=1[rlayer{input}]");
                    layers.Add($"rlayer{input}");
                }
            }
            string video, audio;
            double videoEnd;
            if (videos.Count == 0)
            {
                graph.Add($"color=c=black:s={width}x{height}:r={fps}:d={N(duration)},settb=AVTB[rvbase]");
                graph.Add($"anullsrc=r=48000:cl=stereo,atrim=duration={N(duration)},asetpts=PTS-STARTPTS[rabase]");
                video = "rvbase"; audio = "rabase"; videoEnd = duration;
            }
            else
            {
                video = videos[0].Video; audio = videos[0].Audio;
                for (int index = 1; index < videos.Count; index++)
                {
                    var previous = videos[index - 1].Part.Source.Item; var next = videos[index];
                    string joinedVideo = "rvjoin" + index, joinedAudio = "rajoin" + index;
                    if (previous.Transition is { } transition)
                    {
                        string kind = transition.Kind switch
                        {
                            MediaTimelineTransitionKind.Dissolve => "fade", MediaTimelineTransitionKind.FadeThroughBlack => "fadeblack",
                            MediaTimelineTransitionKind.WipeLeft => "wipeleft", _ => throw new ArgumentException(L("Choose a supported transition."))
                        };
                        graph.Add($"[{video}][{next.Video}]xfade=transition={kind}:duration={N(transition.DurationSeconds)}:offset={N(next.Part.Source.Item.OffsetSeconds - start)}[{joinedVideo}]");
                        graph.Add($"[{audio}][{next.Audio}]acrossfade=d={N(transition.DurationSeconds)}:c1=tri:c2=tri[{joinedAudio}]");
                    }
                    else graph.Add($"[{video}][{audio}][{next.Video}][{next.Audio}]concat=n=2:v=1:a=1[{joinedVideo}][{joinedAudio}]");
                    video = joinedVideo; audio = joinedAudio;
                }
                videoEnd = Math.Min(end, videos[^1].Part.Source.Item.OffsetSeconds + videos[^1].Part.To) - start;
            }
            graph.Add($"[{video}]tpad=stop_mode=add:color=black:stop_duration={N(Math.Max(0, duration - videoEnd) + 1)},trim=duration={N(duration)},setpts=PTS-STARTPTS[rvcanvas]");
            graph.Add($"[{audio}]apad,atrim=duration={N(duration)},asetpts=PTS-STARTPTS[ratrack]");
            video = "rvcanvas"; audio = "ratrack";
            if (layers.Count > 0)
            {
                graph.Add($"[{audio}]" + string.Concat(layers.Select(layer => "[" + layer + "]")) +
                    $"amix=inputs={layers.Count + 1}:duration=first:dropout_transition=0:normalize=0,atrim=duration={N(duration)}[ramixed]");
                audio = "ramixed";
            }
            int captionInput = parts.Length, captionNumber = 0;
            foreach (var item in snapshot.Where(i => i.Kind == MediaTimelineKind.Text && i.OffsetSeconds < end && i.OffsetSeconds + i.PlaybackSeconds > start))
            {
                cancellation.ThrowIfCancellationRequested();
                string png = Path.Combine(staging, "caption-" + captionNumber + ".png");
                await MediaTimelineExport.CaptionPng(item.Title, png, width, height, cancellation).ConfigureAwait(false);
                string raw = Path.Combine(staging, "caption-" + captionNumber + ".bgra");
                await DecodeImage(png, raw, cancellation).ConfigureAwait(false);
                Add(info, "-f", "rawvideo", "-pixel_format", "bgra", "-video_size", width + "x" + height, "-framerate", fps.ToString(), "-i", raw);
                string result = "rvcaption" + captionNumber++;
                graph.Add($"[{captionInput++}:v:0]setpts=PTS-STARTPTS[rcaption{captionNumber}]");
                graph.Add($"[{video}][rcaption{captionNumber}]overlay=eof_action=repeat:enable='gte(t,{N(Math.Max(0, item.OffsetSeconds - start))})*lt(t,{N(item.OffsetSeconds + item.PlaybackSeconds - start)})'[{result}]");
                video = result;
            }
            string script = Path.Combine(staging, "timeline.ffgraph");
            await File.WriteAllTextAsync(script, string.Join(";\n", graph), new UTF8Encoding(false), cancellation).ConfigureAwait(false);
            Add(info, "-/filter_complex", script, "-map", "[" + video + "]", "-map", "[" + audio + "]", "-sn", "-dn",
                "-c:v", "libx264", "-preset", "ultrafast", "-crf", "28", "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "128k", "-ar", "48000", "-ac", "2",
                "-t", N(duration), "-map_metadata", "-1", "-disposition:a:0", "default", "-movflags", "+faststart", temporary);
            await Run(info, temporary, duration, cancellation, new RenderProgress(null)).ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            File.Move(temporary, output);
            return new PreviewRangeMetadata(start, end, fps.Value);
        }
        finally
        {
            try { Directory.Delete(staging, true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private static string RangeFades(MediaTimelineItem item, bool audio)
    {
        var effects = item.Effects ?? new MediaClipEffectOptions();
        double fadeIn = Math.Min(effects.FadeIn, item.PlaybackSeconds / 2);
        double fadeOut = Math.Min(effects.FadeOut, item.PlaybackSeconds / 2);
        string filter = audio ? "afade" : "fade";
        return (fadeIn > 0 ? $",{filter}=t=in:st=0:d={N(fadeIn)}" : "") +
            (fadeOut > 0 ? $",{filter}=t=out:st={N(item.PlaybackSeconds - fadeOut)}:d={N(fadeOut)}" : "");
    }

    private static string RangeAudio(PreviewPart part, int input, string output)
    {
        var item = part.Source.Item;
        var effects = item.Effects ?? new MediaClipEffectOptions();
        return part.Source.AudioStreams > 0
            ? $"[{input}:a:0]atrim=duration={N(part.DecodeDuration)}," +
                MediaClipEffects.AudioFilter(effects with { FadeIn = 0, FadeOut = 0 }, item.DurationSeconds) +
                $",aresample=48000,aformat=sample_fmts=fltp:channel_layouts=stereo" + RangeAudioFades(item, part.DecodeFrom) +
                $",asetpts=PTS+{N(part.DecodeFrom)}/TB,volume={N(item.Volume)},atrim=start={N(part.From)}:end={N(part.To)}," +
                $"asetpts=PTS-STARTPTS,apad,atrim=duration={N(part.Duration)}[{output}]"
            : $"anullsrc=r=48000:cl=stereo,atrim=duration={N(part.Duration)},asetpts=PTS-STARTPTS[{output}]";
    }

    private static string RangeAudioFades(MediaTimelineItem item, double from)
    {
        var effects = item.Effects ?? new MediaClipEffectOptions();
        double fadeIn = Math.Min(effects.FadeIn, item.PlaybackSeconds / 2);
        double fadeOut = Math.Min(effects.FadeOut, item.PlaybackSeconds / 2);
        if (fadeIn <= 0 && fadeOut <= 0) return "";
        // afade counts samples rather than reading PTS. Evaluate the same linear envelope
        // at each sample's original clip time so an in-progress fade is never restarted.
        string time = "(n/s+" + N(from) + ")";
        string gain = (fadeIn > 0 ? "*min(1,max(0," + time + "/" + N(fadeIn) + "))" : "") +
            (fadeOut > 0 ? "*min(1,max(0,(" + N(item.PlaybackSeconds) + "-" + time + ")/" + N(fadeOut) + "))" : "");
        return ",aeval=exprs='val(0)" + gain + "|val(1)" + gain + "'";
    }

    internal static async Task WriteAsync(IReadOnlyList<MediaTimelineItem> items, string ffmpeg, string destination,
        CancellationToken cancellation, IProgress<double>? progress = null, bool preview = false)
    {
        var snapshot = items.ToArray();
        if (snapshot.Length == 0 || snapshot.Length > 1000 || snapshot.Any(i => !MediaTimelineProject.IsValid(i)) ||
            snapshot.Select(i => i.Id).Distinct().Count() != snapshot.Length)
            throw new ArgumentException(L("The timeline is empty or contains invalid clip boundaries."));
        ffmpeg = Path.GetFullPath(ffmpeg);
        if (!LocalMiniPlayerWindow.IsLocalFile(ffmpeg) || !Path.GetFileName(ffmpeg).Equals("ffmpeg.exe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(L("Choose a local video and an explicitly selected ffmpeg.exe."));
        string output = Path.GetFullPath(destination);
        if (!Path.GetExtension(output).Equals(".mp4", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(L("Choose an MP4 destination."));
        if (File.Exists(output)) throw new IOException(L("Choose a new file name to save a copy."));
        double total = snapshot.Max(i => i.OffsetSeconds + i.PlaybackSeconds);
        if (!double.IsFinite(total) || total <= 0)
            throw new ArgumentException(L("The timeline has no playable duration."));
        CheckVideoSequence(snapshot.Where(i => i.Kind == MediaTimelineKind.Video).ToArray());
        cancellation.ThrowIfCancellationRequested();
        var updates = new RenderProgress(progress);
        updates.Report(0);
        string staging = Path.Combine(Path.GetDirectoryName(output)!, ".maybi-timeline-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        string temporary = Path.Combine(staging, "render.mp4");
        try
        {
            var sources = new List<Source>();
            foreach (var item in snapshot.Where(i => i.Kind != MediaTimelineKind.Text))
            {
                sources.Add(await InspectSource(item, staging, cancellation).ConfigureAwait(false));
                updates.Report(4d * sources.Count / snapshot.Length);
            }
            var firstVideo = sources.FirstOrDefault(s => s.Item.Kind == MediaTimelineKind.Video);
            var (width, height) = Canvas(firstVideo, preview);
            FrameRate fps = OutputFrameRate(sources, preview);
            int audioStreamCount = preview ? 1 : Math.Max(1, sources.Where(s => s.Item.Kind == MediaTimelineKind.Video)
                .Select(s => s.AudioStreams).DefaultIfEmpty(0).Max());
            var info = new ProcessStartInfo(ffmpeg)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
                RedirectStandardError = true, WorkingDirectory = staging
            };
            Add(info, "-nostdin", "-hide_banner", "-loglevel", "error", "-nostats", "-progress", "pipe:1", "-n",
                "-filter_complex_threads", preview ? PreviewFilterThreads() : "1");
            for (int i = 0; i < sources.Count; i++)
            {
                if (sources[i].Image) Add(info, "-stream_loop", "-1", "-f", "rawvideo", "-pixel_format", "bgra",
                    "-video_size", sources[i].Width + "x" + sources[i].Height, "-framerate", fps.ToString());
                else if (sources[i].Item.InSeconds > 0) Add(info, "-ss", N(sources[i].Item.InSeconds));
                Add(info, "-i", sources[i].Path);
            }
            var graph = new List<string>();
            var videos = new List<(MediaTimelineItem Item, string Video, string[] Audio)>();
            var audioLayers = new List<string>();
            for (int i = 0; i < sources.Count; i++)
            {
                var source = sources[i]; var item = source.Item;
                var effects = item.Effects ?? new MediaClipEffectOptions();
                if (item.Kind == MediaTimelineKind.Video)
                {
                    string crop = item.Crop is { } margins
                        ? "crop=w='max(2,trunc(iw*" + N(1 - margins.Left - margins.Right) + "/2)*2)':h='max(2,trunc(ih*" +
                            N(1 - margins.Top - margins.Bottom) + "/2)*2)':x='iw*" + N(margins.Left) + "':y='ih*" + N(margins.Top) + "',"
                        : "";
                    graph.Add($"[{i}:v:0]trim=start={N(source.Image ? item.InSeconds : 0)}:duration={N(item.DurationSeconds)},{crop}" +
                        MediaClipEffects.VideoFilter(effects, item.DurationSeconds, preview ? PreviewScale(width, height) : null) +
                        $",scale={width}:{height}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2," +
                        $"setsar=1,fps={fps},format=yuv420p,settb=AVTB,tpad=stop_mode=clone:stop_duration=1,trim=duration={N(item.PlaybackSeconds)}[v{i}]");
                    var tracks = new string[audioStreamCount];
                    for (int track = 0; track < tracks.Length; track++)
                    {
                        tracks[track] = $"a{i}_{track}";
                        graph.Add(Audio(source, i, effects, tracks[track], track));
                    }
                    videos.Add((item, $"v{i}", tracks));
                }
                else
                {
                    graph.Add(Audio(source, i, effects, $"alocal{i}"));
                    // Sample delays preserve sub-millisecond track placement without changing the mix volume.
                    long samples = checked((long)Math.Round(item.OffsetSeconds * 48000));
                    graph.Add($"[alocal{i}]adelay={samples}S:all=1[alayer{i}]");
                    audioLayers.Add($"alayer{i}");
                }
            }
            string video;
            string[] audio;
            double videoEnd;
            if (videos.Count == 0)
            {
                graph.Add($"color=c=black:s={width}x{height}:r={fps}:d={N(total)},settb=AVTB[vbase]");
                graph.Add($"anullsrc=r=48000:cl=stereo,atrim=duration={N(total)},asetpts=PTS-STARTPTS[abase]");
                video = "vbase"; audio = ["abase"]; videoEnd = total;
            }
            else
            {
                video = videos[0].Video; audio = videos[0].Audio;
                for (int i = 1; i < videos.Count; i++)
                {
                    var previous = videos[i - 1].Item;
                    var next = videos[i];
                    string joinedVideo = $"vjoin{i}";
                    string[] joinedAudio = Enumerable.Range(0, audioStreamCount).Select(track => $"ajoin{i}_{track}").ToArray();
                    if (previous.Transition is { } transition)
                    {
                        string kind = transition.Kind switch
                        {
                            MediaTimelineTransitionKind.Dissolve => "fade",
                            MediaTimelineTransitionKind.FadeThroughBlack => "fadeblack",
                            MediaTimelineTransitionKind.WipeLeft => "wipeleft",
                            _ => throw new ArgumentException(L("Choose a supported transition."))
                        };
                        graph.Add($"[{video}][{next.Video}]xfade=transition={kind}:duration={N(transition.DurationSeconds)}:offset={N(next.Item.OffsetSeconds)}[{joinedVideo}]");
                        for (int track = 0; track < audioStreamCount; track++)
                            graph.Add($"[{audio[track]}][{next.Audio[track]}]acrossfade=d={N(transition.DurationSeconds)}:c1=tri:c2=tri[{joinedAudio[track]}]");
                    }
                    else graph.Add($"[{video}]" + string.Concat(audio.Select(track => "[" + track + "]")) +
                        $"[{next.Video}]" + string.Concat(next.Audio.Select(track => "[" + track + "]")) +
                        $"concat=n=2:v=1:a={audioStreamCount}[{joinedVideo}]" + string.Concat(joinedAudio.Select(track => "[" + track + "]")));
                    video = joinedVideo; audio = joinedAudio;
                }
                videoEnd = videos[^1].Item.OffsetSeconds + videos[^1].Item.PlaybackSeconds;
            }
            // Independent audio and captions may extend the project beyond the last video.
            graph.Add($"[{video}]tpad=stop_mode=add:color=black:stop_duration={N(Math.Max(0, total - videoEnd) + 1)},trim=duration={N(total)},setpts=PTS-STARTPTS[vcanvas]");
            for (int track = 0; track < audio.Length; track++)
            {
                graph.Add($"[{audio[track]}]apad,atrim=duration={N(total)},asetpts=PTS-STARTPTS[atrack{track}]");
                audio[track] = "atrack" + track;
            }
            video = "vcanvas";
            if (audioLayers.Count > 0)
            {
                graph.Add("[" + audio[0] + "]" + string.Concat(audioLayers.Select(a => "[" + a + "]")) +
                    $"amix=inputs={audioLayers.Count + 1}:duration=first:dropout_transition=0:normalize=0,atrim=duration={N(total)}[amixed]");
                audio[0] = "amixed";
            }
            int input = sources.Count, captionNumber = 0;
            foreach (var item in snapshot.Where(i => i.Kind == MediaTimelineKind.Text))
            {
                cancellation.ThrowIfCancellationRequested();
                string png = Path.Combine(staging, "caption-" + captionNumber + ".png");
                await MediaTimelineExport.CaptionPng(item.Title, png, width, height, cancellation).ConfigureAwait(false);
                string raw = Path.Combine(staging, "caption-" + captionNumber + ".bgra");
                await DecodeImage(png, raw, cancellation).ConfigureAwait(false);
                Add(info, "-f", "rawvideo", "-pixel_format", "bgra", "-video_size", width + "x" + height,
                    "-framerate", fps.ToString(), "-i", raw);
                string result = "vcaption" + captionNumber++;
                graph.Add($"[{input++}:v:0]setpts=PTS-STARTPTS[caption{captionNumber}]");
                graph.Add($"[{video}][caption{captionNumber}]overlay=eof_action=repeat:enable='gte(t,{N(item.OffsetSeconds)})*lt(t,{N(item.OffsetSeconds + item.PlaybackSeconds)})'[{result}]");
                video = result;
            }
            string script = Path.Combine(staging, "timeline.ffgraph");
            await File.WriteAllTextAsync(script, string.Join(";\n", graph), new UTF8Encoding(false), cancellation).ConfigureAwait(false);
            Add(info, "-/filter_complex", script, "-map", "[" + video + "]");
            foreach (string track in audio) Add(info, "-map", "[" + track + "]");
            Add(info, "-sn", "-dn",
                "-c:v", "libx264", "-preset", preview ? "ultrafast" : "veryfast", "-crf", preview ? "28" : "17", "-pix_fmt", "yuv420p",
                "-c:a", "aac", "-b:a", preview ? "128k" : "192k", "-ar", "48000", "-ac", "2", "-t", N(total),
                "-map_metadata", "-1", "-disposition:a:0", "default");
            for (int track = 1; track < audio.Length; track++) Add(info, "-disposition:a:" + track, "0");
            Add(info, "-movflags", "+faststart", temporary);
            updates.Report(5);
            await Run(info, temporary, total, cancellation, updates).ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            File.Move(temporary, output);
            updates.Report(100);
        }
        finally
        {
            try { Directory.Delete(staging, true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private static void CheckVideoSequence(MediaTimelineItem[] videos)
    {
        double end = 0;
        for (int i = 0; i < videos.Length; i++)
        {
            var item = videos[i];
            double overlap = i > 0 ? videos[i - 1].Transition?.DurationSeconds ?? 0 : 0;
            if (Math.Abs(item.OffsetSeconds - (end - overlap)) > .001)
                throw new ArgumentException(L("The timeline is empty or contains invalid clip boundaries."));
            if (item.Transition is { } transition && (i == videos.Length - 1 || transition.NextId != videos[i + 1].Id ||
                transition.DurationSeconds > Math.Min(item.PlaybackSeconds, videos[i + 1].PlaybackSeconds) / 2 + 1e-9))
                throw new ArgumentException(L("Choose a supported transition."));
            end = item.OffsetSeconds + item.PlaybackSeconds;
        }
    }

    private static async Task<Source> InspectSource(MediaTimelineItem item, string staging, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (!LocalMiniPlayerWindow.IsLocalFile(item.Path))
            throw new FileNotFoundException(L("Choose an existing local media source."), item.Path);
        string path = Path.GetFullPath(item.Path);
        try
        {
            if (item.Kind == MediaTimelineKind.Video && MediaTimelineExport.IsImage(path))
            {
                // Selected encoders may omit image decoders. WPF supplies the same bitmap formats as the editor.
                string raw = Path.Combine(staging, item.Id.ToString("N") + ".bgra");
                var size = await DecodeImage(path, raw, cancellation).ConfigureAwait(false);
                return new Source(item, raw, true, 0, (uint)size.Width, (uint)size.Height);
            }
            var file = await StorageFile.GetFileFromPathAsync(path).AsTask(cancellation).ConfigureAwait(false);
            if (item.Kind == MediaTimelineKind.Audio)
            {
                var track = await BackgroundAudioTrack.CreateFromFileAsync(file).AsTask(cancellation).ConfigureAwait(false);
                CheckTrim(item, track.OriginalDuration);
                return new Source(item, path, false, 1, 0, 0);
            }
            var clip = await MediaClip.CreateFromFileAsync(file).AsTask(cancellation).ConfigureAwait(false);
            CheckTrim(item, clip.OriginalDuration);
            var geometry = clip.GetVideoEncodingProperties();
            if (geometry.Width < 2 || geometry.Height < 2) throw new ArgumentException(L("Both sources must contain video."));
            // MediaClip can report coded HEVC padding (for example 1280x736 for a 1280x720 recording).
            // Shell video properties describe the displayed picture, which is also what FFmpeg decodes.
            var display = await file.Properties.GetVideoPropertiesAsync().AsTask(cancellation).ConfigureAwait(false);
            uint width = display.Width >= 2 ? display.Width : geometry.Width;
            uint height = display.Height >= 2 ? display.Height : geometry.Height;
            // Only the count is shared with FFmpeg: WinRT can enumerate the embedded tracks in reverse order.
            return new Source(item, path, false, clip.EmbeddedAudioTracks.Count, width, height,
                geometry.FrameRate.Numerator, geometry.FrameRate.Denominator);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        { throw new NotSupportedException(L("Windows could not decode this video or image:") + " " + Path.GetFileName(path), ex); }
    }

    private static Task<(int Width, int Height)> DecodeImage(string path, string raw, CancellationToken cancellation) => Task.Run(() =>
    {
        cancellation.ThrowIfCancellationRequested();
        using var stream = File.OpenRead(path);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnDemand);
        var frame = decoder.Frames[0];
        int width = frame.PixelWidth, height = frame.PixelHeight;
        if (width < 2 || height < 2 || width > 8192 || height > 8192 || (long)width * height > 34_000_000)
            throw new NotSupportedException(L("Caption canvas is too large for native export."));
        var converted = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
        byte[] pixels = new byte[checked(width * height * 4)];
        converted.CopyPixels(pixels, checked(width * 4), 0);
        cancellation.ThrowIfCancellationRequested();
        using (var output = new FileStream(raw, FileMode.CreateNew, FileAccess.Write)) output.Write(pixels);
        return (width, height);
    }, cancellation);

    private static void CheckTrim(MediaTimelineItem item, TimeSpan duration)
    {
        if (item.InSeconds >= duration.TotalSeconds || item.OutSeconds > duration.TotalSeconds + .15)
            throw new ArgumentException(L("The saved clip boundaries exceed the decoded source:") + " " + Path.GetFileName(item.Path));
    }

    private static (int Width, int Height) Canvas(Source? source, bool preview)
    {
        double width = source?.Width ?? 1280, height = source?.Height ?? 720;
        if (source?.Item.Crop is { } crop)
        { width *= 1 - crop.Left - crop.Right; height *= 1 - crop.Top - crop.Bottom; }
        double aspect = source?.Item.Effects?.Crop switch { "16:9" => 16d / 9, "9:16" => 9d / 16, "1:1" => 1, _ => 0 };
        if (aspect > 0) { width = Math.Min(width, height * aspect); height = Math.Min(height, width / aspect); }
        double maximumWidth = preview ? 640 : width >= height ? 3840 : 2160;
        double maximumHeight = preview ? 360 : width >= height ? 2160 : 3840;
        double factor = Math.Min(1, Math.Min(maximumWidth / width, maximumHeight / height));
        return (Math.Max(2, (int)(width * factor) / 2 * 2), Math.Max(2, (int)(height * factor) / 2 * 2));
    }

    // Color balance converts every pixel to RGB. Do that at proxy size after the source crop.
    private static string PreviewScale(int width, int height) =>
        $"scale=w='min(iw,{width})':h='min(ih,{height})':force_original_aspect_ratio=decrease:force_divisible_by=2";

    private static FrameRate OutputFrameRate(IEnumerable<Source> sources, bool preview)
    {
        FrameRate rate = sources.Where(source => source.Item.Kind == MediaTimelineKind.Video && !source.Image)
            .Select(source => NormalizeFrameRate(source.FrameRateNumerator, source.FrameRateDenominator))
            .DefaultIfEmpty(new FrameRate(30, 1)).MaxBy(candidate => candidate.Value);
        return preview && rate.Value > 60 ? new FrameRate(60, 1) : rate;
    }

    private static FrameRate NormalizeFrameRate(uint numerator, uint denominator)
    {
        if (numerator == 0 || denominator == 0) return new FrameRate(30, 1);
        double rate = (double)numerator / denominator;
        if (rate < 1 || rate > 240) return new FrameRate(30, 1);
        // Keep common fractional standards exact; averaged capture rates near an integer use their nominal clock.
        foreach (uint fractional in new uint[] { 24000, 30000, 60000, 120000, 240000 })
            if (Math.Abs(rate - fractional / 1001d) < rate * .0005) return new FrameRate(fractional, 1001);
        uint rounded = (uint)Math.Round(rate);
        return Math.Abs(rate - rounded) < rate * .005 ? new FrameRate(rounded, 1) : new FrameRate(numerator, denominator);
    }

    private static string Audio(Source source, int input, MediaClipEffectOptions effects, string output, int stream = 0)
    {
        var item = source.Item;
        return source.AudioStreams > stream
            ? $"[{input}:a:{stream}]atrim=start=0:duration={N(item.DurationSeconds)}," +
                MediaClipEffects.AudioFilter(effects, item.DurationSeconds) +
                $",aresample=48000,aformat=sample_fmts=fltp:channel_layouts=stereo,volume={N(item.Volume)},apad,atrim=duration={N(item.PlaybackSeconds)},asetpts=PTS-STARTPTS[{output}]"
            : $"anullsrc=r=48000:cl=stereo,atrim=duration={N(item.PlaybackSeconds)},asetpts=PTS-STARTPTS[{output}]";
    }

    private static async Task Run(ProcessStartInfo info, string temporary, double duration, CancellationToken cancellation, RenderProgress progress)
    {
        cancellation.ThrowIfCancellationRequested();
        using var process = new Process { StartInfo = info };
        if (!process.Start()) throw new IOException(L("FFmpeg did not start."));
        using var stop = cancellation.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(true); }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        });
        Task<string> errors = Drain(process.StandardError);
        Task updates = ReadProgress(process.StandardOutput, duration, progress);
        await process.WaitForExitAsync().ConfigureAwait(false);
        await updates.ConfigureAwait(false);
        string failure = await errors.ConfigureAwait(false);
        cancellation.ThrowIfCancellationRequested();
        if (process.ExitCode != 0 || !File.Exists(temporary) || new FileInfo(temporary).Length < 32)
            throw new IOException(L("FFmpeg could not render the selected effects.") + " " + failure);
    }

    private sealed class RenderProgress(IProgress<double>? target)
    {
        private double maximum;
        internal void Report(double percent)
        {
            maximum = Math.Max(maximum, Math.Clamp(percent, 0, 100));
            target?.Report(maximum);
        }
    }
    private static async Task ReadProgress(StreamReader reader, double duration, RenderProgress progress)
    {
        string? line;
        while ((line = await reader.ReadLineAsync().ConfigureAwait(false)) != null)
            if (line.StartsWith("out_time_us=", StringComparison.Ordinal) &&
                double.TryParse(line.AsSpan(12), NumberStyles.Float, CultureInfo.InvariantCulture, out double microseconds))
                progress.Report(5 + Math.Clamp(microseconds / 1_000_000 / duration, 0, 1) * 94.9);
    }
    private static async Task<string> Drain(StreamReader reader)
    {
        var result = new StringBuilder(); var buffer = new char[2048]; int count;
        while ((count = await reader.ReadAsync(buffer).ConfigureAwait(false)) > 0)
        { result.Append(buffer, 0, count); if (result.Length > 8192) result.Remove(0, result.Length - 8192); }
        return result.ToString().Trim();
    }
    private static void Add(ProcessStartInfo info, params string[] args) { foreach (string arg in args) info.ArgumentList.Add(arg); }
    private static string PreviewFilterThreads() => Math.Clamp(Environment.ProcessorCount / 2, 1, 8).ToString(CultureInfo.InvariantCulture);
    private static string N(double number) => number.ToString("0.#########", CultureInfo.InvariantCulture);
    private static string L(string key) => Localization.Text(key);
}

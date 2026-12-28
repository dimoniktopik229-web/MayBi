using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MayBi;

internal sealed partial class MediaTimelineWindow
{
    private enum PreviewJob { Focus, Ahead, Full }

    private sealed class PreviewPart(string path, MediaElement player, double start, double end, bool full)
    {
        internal string Path { get; } = path;
        internal MediaElement Player { get; } = player;
        internal double Start { get; } = start;
        internal double End { get; } = end;
        internal bool Full { get; } = full;
        internal bool Opened { get; set; }
    }

    private MediaElement renderedPlayer = CreateRenderedPlayer();
    private readonly TextBlock previewNotice = Caption("", 11, true);
    private readonly string? encoderCache;
    private string? previewFile;
    private double previewRangeStart, previewRangeEnd;
    private bool previewOutputOpened, preferRenderedPreview, activeFullPreview, waitingForPreview;
    private string? preparedSnapshot;
    private MediaTimelineItem[] previewSnapshot = [];
    private PreviewPart? stagedPreview;
    private readonly Queue<(MediaElement Player, string? File)> retiredPreviews = new();
    private CancellationTokenSource? previewRequest;
    private PreviewJob previewJob;
    private double requestedStart, requestedEnd;
    private double focusEncoderSeconds, focusRenderSeconds;
    private bool encoderWarmupRequested;

    private void WarmPreviewEncoder()
    {
        if (encoderWarmupRequested || closed) return;
        encoderWarmupRequested = true;
        _ = WarmPreviewEncoderAsync();
    }

    private async Task WarmPreviewEncoderAsync()
    {
        try { await BundledFFmpeg.GetPathAsync(lifetime.Token, encoderCache); }
        catch (OperationCanceledException) { }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            // An actual preview reports an actionable error. The editor stays usable
            // while the background warm-up has no user-facing work to finish.
        }
    }

    private static MediaElement CreateRenderedPlayer() => new()
    {
        LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual,
        ScrubbingEnabled = true, Stretch = System.Windows.Media.Stretch.Uniform, Visibility = Visibility.Collapsed
    };

    private static bool NeedsRenderedTimeline(MediaTimelineItem[] snapshot) =>
        snapshot.Any(item => item.Effects != null || item.Crop != null || item.Transition != null);

    private bool UsingRenderedPreview => renderedPlayer.IsVisible && previewOutputOpened &&
        preferRenderedPreview && previewFile != null && cropClipId == null && trackTrimGesture == null;

    private bool HasPreviewTime(double begin, double end, double time) =>
        time >= begin - .004 && (time < end - .014 || end >= project.DurationSeconds - .014 && time <= end + .004);

    private bool ProcessedPreviewReadyAt(double seconds) =>
        previewOutputOpened && HasPreviewTime(previewRangeStart, previewRangeEnd, seconds) ||
        stagedPreview is { Opened: true } part && HasPreviewTime(part.Start, part.End, seconds);

    private bool WaitForProcessedPreview()
    {
        if (!preferRenderedPreview || cropClipId != null || trackTrimGesture != null || ProcessedPreviewReadyAt(playhead)) return false;
        waitingForPreview = true;
        renderedPlayer.Pause(); video.Pause();
        foreach (var player in audioPlayers.Values) player.Pause();
        RequestFocusedPreview(playhead);
        return true;
    }

    private void QueueRenderedPreview()
    {
        if (closed) return;
        string snapshotId = project.Snapshot();
        if (preparedSnapshot == snapshotId) return;
        preparedSnapshot = snapshotId;
        CancelPreviewWork();
        ReleaseRenderedPreview();
        previewSnapshot = project.Items.ToArray();
        preferRenderedPreview = NeedsRenderedTimeline(previewSnapshot);
        if (!preferRenderedPreview) { previewNotice.Text = ""; return; }
        RequestFocusedPreview(playhead);
    }

    private void RequestFocusedPreview(double time)
    {
        if (previewRequest != null && previewJob != PreviewJob.Full && HasPreviewTime(requestedStart, requestedEnd, time)) return;
        if (stagedPreview is { } staged && HasPreviewTime(staged.Start, staged.End, time)) return;
        DiscardStagedPreview();
        // A little footage before the cursor lets a user review the blend by
        // dragging backwards without making a second encoding request.
        double start = Math.Max(0, time - .65);
        double end = Math.Min(project.DurationSeconds, time + 1.7);
        previewNotice.Text = Localization.Text("Preparing preview with effects…");
        StartPreviewWork(PreviewJob.Focus, start, end, delayMilliseconds: 110);
    }

    private void MaintainPreview()
    {
        if (closed || !preferRenderedPreview || !previewOutputOpened || activeFullPreview || cropClipId != null || trackTrimGesture != null) return;
        if ((previewRequest != null && previewJob == PreviewJob.Focus) || stagedPreview is { Full: true }) return;
        if (playing)
        {
            if (previewRangeEnd >= project.DurationSeconds - .025) return;
            if (stagedPreview is { } next && HasPreviewTime(next.Start, next.End, previewRangeEnd)) return;
            if (previewRequest != null && previewJob == PreviewJob.Ahead) return;
            DiscardStagedPreview();
            double start = previewRangeEnd;
            double end = Math.Min(project.DurationSeconds, previewRangeEnd + 8);
            StartPreviewWork(PreviewJob.Ahead, start, end, delayMilliseconds: 0);
        }
        else if (previewRequest == null || previewJob == PreviewJob.Ahead)
        {
            // While the editor rests, prepare a single continuous seekable copy.
            // A new edit, distant seek, or starting playback can take priority.
            DiscardStagedPreview();
            StartPreviewWork(PreviewJob.Full, 0, project.DurationSeconds, delayMilliseconds: 430);
        }
    }

    private void StartPreviewWork(PreviewJob job, double begin, double end, int delayMilliseconds)
    {
        if (end <= begin || closed) return;
        CancelPreviewWork();
        var request = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        previewRequest = request; previewJob = job; requestedStart = begin; requestedEnd = end;
        string destination = Path.Combine(Path.GetTempPath(), "MayBi-timeline-preview-" + Guid.NewGuid().ToString("N") + ".mp4");
        _ = RenderPreviewWorkAsync(previewSnapshot, destination, request, job, begin, end, delayMilliseconds);
    }

    private void CancelPreviewWork()
    {
        var previous = previewRequest;
        previewRequest = null;
        previous?.Cancel();
    }

    private async Task RenderPreviewWorkAsync(MediaTimelineItem[] snapshot, string destination, CancellationTokenSource request,
        PreviewJob job, double begin, double end, int delayMilliseconds)
    {
        bool queued = false;
        try
        {
            if (delayMilliseconds > 0) await Task.Delay(delayMilliseconds, request.Token);
            var result = await Task.Run(async () =>
            {
                var timer = Stopwatch.StartNew();
                string? encoder = await BundledFFmpeg.GetPathAsync(request.Token, encoderCache).ConfigureAwait(false);
                double preparation = timer.Elapsed.TotalSeconds;
                timer.Restart();
                if (encoder != null)
                {
                    if (job == PreviewJob.Full)
                        await MediaTimelineRenderedExport.WriteAsync(snapshot, encoder, destination, request.Token, preview: true).ConfigureAwait(false);
                    else
                    {
                        var range = await MediaTimelineRenderedExport.WritePreviewRangeAsync(snapshot, encoder, destination, begin, end, request.Token).ConfigureAwait(false);
                        begin = range.StartSeconds; end = range.EndSeconds;
                    }
                }
                return (Available: encoder != null, Preparation: preparation, Render: timer.Elapsed.TotalSeconds);
            }, request.Token);
            if (!result.Available)
            {
                if (!closed && ReferenceEquals(previewRequest, request))
                {
                    previewNotice.Text = Localization.Text("The built-in video encoder is unavailable.");
                    preferRenderedPreview = false;
                    if (waitingForPreview) StopPlayback();
                }
                return;
            }
            if (closed || !ReferenceEquals(previewRequest, request) || request.IsCancellationRequested) return;
            if (job == PreviewJob.Focus)
            {
                focusEncoderSeconds = result.Preparation;
                focusRenderSeconds = result.Render;
            }
            var part = new PreviewPart(destination, CreateRenderedPlayer(), begin, end,
                begin <= .002 && end >= project.DurationSeconds - .014);
            StagePreview(part);
            queued = true;
        }
        catch (OperationCanceledException) { }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException
            or Win32Exception or System.Runtime.InteropServices.COMException)
        {
            if (!closed && ReferenceEquals(previewRequest, request))
            {
                if (job == PreviewJob.Focus) preferRenderedPreview = false;
                previewNotice.Text = Localization.Text("Could not build the edited preview. Check the source files and available disk space.");
                if (waitingForPreview) StopPlayback();
            }
        }
        finally
        {
            if (!queued) DeletePreviewFile(destination);
            if (ReferenceEquals(previewRequest, request))
            {
                previewRequest = null;
                if (queued && stagedPreview == null) MaintainPreview();
            }
            request.Dispose();
        }
    }

    private void StagePreview(PreviewPart part)
    {
        DiscardStagedPreview();
        stagedPreview = part;
        var player = part.Player;
        player.MediaOpened += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
        {
            if (closed || !ReferenceEquals(stagedPreview, part) || part.Opened) return;
            part.Opened = true;
            player.Pause();
            // Prime the next frame before handing the clock to this graph.
            // An exact adjacency starts at zero and needs no seek during playback.
            double resumeAt = playing && previewOutputOpened ? previewRangeEnd : playhead;
            if (HasPreviewTime(part.Start, part.End, resumeAt))
                player.Position = TimeSpan.FromSeconds(Math.Max(0, resumeAt - part.Start));
            if (HasPreviewTime(part.Start, part.End, playhead) &&
                (!previewOutputOpened || waitingForPreview || !HasPreviewTime(previewRangeStart, previewRangeEnd, playhead) || part.Full && !playing))
            {
                ActivatePreview(part);
                UpdatePreview(true);
            }
        }));
        // Changing or closing a MediaElement inside its native MediaEnded
        // callback can block the dispatcher waiting for that callback to return.
        player.MediaEnded += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
        {
            if (closed || !playing || !ReferenceEquals(player, renderedPlayer) || !UsingRenderedPreview) return;
            playhead = Math.Min(project.DurationSeconds, previewRangeEnd);
            if (previewRangeEnd >= project.DurationSeconds - .025)
            {
                StopPlayback(); UpdateClock(); MaintainPreview();
                return;
            }
            if (stagedPreview is { Opened: true } next && HasPreviewTime(next.Start, next.End, playhead))
            {
                ActivatePreview(next);
                UpdateClock(); UpdatePreview(false);
                return;
            }
            // Keep the last processed frame awake on a slow decoder until the
            // look-ahead becomes available. Never replace it with raw footage.
            waitingForPreview = true;
            previewNotice.Text = Localization.Text("Preparing the next preview section…");
            UpdateClock(); MaintainPreview();
        }));
        player.MediaFailed += (_, _) =>
        {
            if (closed) return;
            if (ReferenceEquals(stagedPreview, part))
            {
                DiscardStagedPreview();
                if (waitingForPreview) StopPlayback();
            }
            else if (ReferenceEquals(renderedPlayer, player))
            {
                ReleaseRenderedPreview();
                preferRenderedPreview = false; StopPlayback();
                UpdatePreview(true);
            }
            else return;
            previewNotice.Text = Localization.Text("Processed preview could not be played. The timeline is still editable.");
        };
        programCanvas.Children.Insert(programCanvas.Children.IndexOf(emptyPreview), player);
        player.Source = new Uri(part.Path);
        player.Volume = 0;
        player.Play();
    }

    private void ActivatePreview(PreviewPart part)
    {
        stagedPreview = null;
        var retiredPlayer = renderedPlayer;
        string? retiredFile = previewFile;
        retiredPlayer.Visibility = Visibility.Collapsed;
        retiredPlayer.Volume = 0;
        renderedPlayer = part.Player;
        retiredPreviews.Enqueue((retiredPlayer, retiredFile));
        if (!playing || retiredPreviews.Count > 2)
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(ReleaseRetiredPreviews));
        previewFile = part.Path;
        previewRangeStart = part.Start; previewRangeEnd = part.End;
        previewOutputOpened = true; activeFullPreview = part.Full; waitingForPreview = false;
        previewNotice.Text = Localization.Text(part.Full ? "Preview with effects" : "Preview with effects · current section");
    }

    private bool TryUseRenderedPreview(bool force)
    {
        if (cropClipId != null || trackTrimGesture != null || !preferRenderedPreview)
        {
            renderedPlayer.Visibility = Visibility.Collapsed; renderedPlayer.Pause(); return false;
        }
        if (stagedPreview is { Opened: true } part && HasPreviewTime(part.Start, part.End, playhead) &&
            (!previewOutputOpened || !HasPreviewTime(previewRangeStart, previewRangeEnd, playhead) || part.Full && !playing))
            ActivatePreview(part);
        if (!previewOutputOpened || previewFile == null || !HasPreviewTime(previewRangeStart, previewRangeEnd, playhead))
        {
            renderedPlayer.Visibility = Visibility.Collapsed; renderedPlayer.Pause();
            RequestFocusedPreview(playhead);
            return false;
        }
        if (previewId != null)
        {
            video.Stop(); video.Source = null; previewId = null; previewReady = false;
        }
        photo.Source = null; imagePath = null;
        video.Visibility = photo.Visibility = emptyPreview.Visibility = textOverlay.Visibility = Visibility.Collapsed;
        foreach (var player in audioPlayers.Values) player.Close();
        audioPlayers.Clear();
        renderedPlayer.Visibility = Visibility.Visible;
        // The decoder can round NaturalDuration down. Preserve the exact
        // timeline-relative clock, including fractional tails.
        double wanted = Math.Clamp(playhead - previewRangeStart, 0, Math.Max(0, previewRangeEnd - previewRangeStart - .001));
        if (force) renderedPlayer.Position = TimeSpan.FromSeconds(wanted);
        renderedPlayer.Volume = 1;
        renderedPlayer.IsMuted = video.IsMuted;
        if (playing) renderedPlayer.Play(); else renderedPlayer.Pause();
        MaintainPreview();
        return true;
    }

    private void DiscardStagedPreview()
    {
        if (stagedPreview is not { } part) return;
        stagedPreview = null;
        UnloadPreview(part.Player, part.Path, remove: true);
    }

    private void ReleaseRenderedPreview()
    {
        DiscardStagedPreview();
        ReleaseRetiredPreviews();
        previewOutputOpened = false; activeFullPreview = false; waitingForPreview = false;
        previewRangeStart = previewRangeEnd = 0;
        UnloadPreview(renderedPlayer, previewFile, remove: false);
        previewFile = null;
    }

    private void ReleaseRetiredPreviews()
    {
        // Closing an old graph may block WPF. Keep at most two retired graphs
        // during playback and close the rest when the editor is paused.
        while (retiredPreviews.Count > (playing && !closed ? 2 : 0))
        {
            var retired = retiredPreviews.Dequeue();
            UnloadPreview(retired.Player, retired.File, remove: true);
        }
    }

    private void UnloadPreview(MediaElement player, string? file, bool remove)
    {
        player.Stop(); player.Source = null; player.Visibility = Visibility.Collapsed;
        if (remove) programCanvas.Children.Remove(player);
        if (file != null) _ = DeleteReleasedPreviewAsync(file);
    }

    private static async Task DeleteReleasedPreviewAsync(string path)
    {
        // The native media element may retain a read handle briefly after Source is cleared.
        for (int attempt = 0; attempt < 4; attempt++)
        {
            try { File.Delete(path); return; }
            catch (IOException) { await Task.Delay(200).ConfigureAwait(false); }
            catch (UnauthorizedAccessException) { return; }
        }
    }

    private static void DeletePreviewFile(string path)
    {
        try { File.Delete(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }
}

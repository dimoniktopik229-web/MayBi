using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MayBi;

internal static class MediaTimelineProjectTests
{
    private static void Assert(bool condition, string reason) { if (!condition) throw new Exception(reason); }
    private static string Captions(int count) => JsonSerializer.Serialize(Enumerable.Range(0, count).Select(i =>
        new MediaTimelineItem(Guid.NewGuid(), "", MediaTimelineKind.Text, 2, 0, 2, i, "Caption " + i)));
    private static bool Refused(Action edit) { try { edit(); return false; } catch (InvalidOperationException) { return true; } }

    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static T Field<T>(MediaTimelineWindow editor, string name) => (T)typeof(MediaTimelineWindow).GetField(name, Hidden)!.GetValue(editor)!;
    private static bool Closed(MediaTimelineWindow editor) => Field<bool>(editor, "closed");
    private static void Press(FrameworkElement view, string caption) =>
        Diagnostics.LogicalDescendants(view).OfType<Button>().Single(button => UI.Identity(button) == caption).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static void Pump(Func<bool>? until = null)
    {
        var frame = new DispatcherFrame(); var clock = System.Diagnostics.Stopwatch.StartNew(); var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
        timer.Tick += (_, _) => { if (until == null ? clock.ElapsedMilliseconds >= 120 : until() || clock.ElapsedMilliseconds > 8000) frame.Continue = false; };
        timer.Start(); Dispatcher.PushFrame(frame); timer.Stop();
        if (until != null && !until()) throw new TimeoutException("The timeline editor did not finish.");
    }
    // The real editor, never shown, with one caption added by the person and no real dialogs.
    private static void WithEditor(Window? host, Action<MediaTimelineWindow, List<string>, string> body)
    {
        var before = SynchronizationContext.Current; string folder = Path.Combine(Path.GetTempPath(), "MayBi-timeline-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
        try
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var calls = new List<string>(); var editor = new MediaTimelineWindow(null, host: host);
            editor.AskToSave = () => { calls.Add("ask"); return MessageBoxResult.Cancel; }; editor.ChooseProjectFile = () => { calls.Add("choose"); return null; };
            try { Field<MediaTimelineProject>(editor, "project").AddText("Synthetic", 0, 2); body(editor, calls, folder); }
            finally { editor.AskToSave = () => MessageBoxResult.No; if (!Closed(editor)) editor.DisposeHostedEditor(); }
        }
        finally { SynchronizationContext.SetSynchronizationContext(before); Directory.Delete(folder, true); }
    }

    internal static void Run(Action<string, Action> test)
    {
        test("A timeline refuses the clip that would make its project file unreadable and keeps the project and undo", () =>
        {
            var project = new MediaTimelineProject(); project.Restore(Captions(998), clearHistory: true);
            var audio = project.Add("C:\\synthetic.wav", MediaTimelineKind.Audio, 5);
            Assert(MediaTimelineWindow.ValidateProjectDocument(project.Snapshot()).Length == 999, "999 clips did not reopen.");
            project.AddText("The last one", 0, 2); string full = project.Snapshot(); int changes = 0; project.Changed += () => changes++;
            Assert(MediaTimelineWindow.ValidateProjectDocument(full).Length == 1000, "1000 clips did not reopen.");
            Assert(Refused(() => project.AddText("One more", 0, 2)) && Refused(() => project.Add("C:\\b.mp4", MediaTimelineKind.Video, 5)) && Refused(() => project.Split(audio, 2)), "Clip 1001 was accepted.");
            Assert(project.Snapshot() == full && changes == 0 && project.CanUndo && !project.CanRedo, "A refused clip changed the project.");
            Assert(project.Undo() && project.Items.Count == 999 && project.Undo() && project.Items.Count == 998 && project.Redo() && project.Redo() && project.Snapshot() == full, "Undo was lost after a refusal.");
            Assert(project.Change(audio, 3, .5) && project.Remove(audio) && project.AddText("Again", 0, 2) != Guid.Empty, "A full project cannot be edited.");
        });
        test("A timeline refuses an edit that would push its project file over 2 MiB", () =>
        {
            var project = new MediaTimelineProject(); var first = project.AddText("x", 0, 2); var second = project.AddText("y", 0, 2);
            string Title(int extra) => new('x', MediaTimelineProject.MaximumBytes - project.Snapshot().Length + project.Items[0].Title.Length + extra);
            string exact = Title(0), over = Title(1);
            Assert(project.Change(first, 0, 1, exact) && project.Snapshot().Length == MediaTimelineProject.MaximumBytes && MediaTimelineWindow.ValidateProjectDocument(project.Snapshot()).Length == 2, "A project of exactly 2 MiB did not reopen.");
            string full = project.Snapshot();
            Assert(Refused(() => project.Change(first, 0, 1, over)) && Refused(() => project.AddText("z", 0, 2)) && project.Snapshot() == full, "A project over 2 MiB was accepted.");
            Assert(project.Change(first, 0, 1, "short") && project.Undo() && project.Snapshot() == full, "A project at the limit cannot be made smaller.");
        });
        test("A timeline project saved by an older version with more than 1000 clips opens with every clip", () =>
        {
            string old = Captions(1200); var project = new MediaTimelineProject();
            Assert(MediaTimelineWindow.ValidateProjectDocument(old).Length == 1200 && project.Restore(old, clearHistory: true) && project.Items.Count == 1200 && project.Snapshot() == old, "Clips of an older project were lost.");
            Assert(Refused(() => project.AddText("More", 0, 2)) && project.Change(project.Items[5].Id, 9, 1, "Edited") && project.Remove(project.Items[0].Id) && MediaTimelineWindow.ValidateProjectDocument(project.Snapshot()).Length == 1199, "An older project cannot be edited and saved again.");
        });
        test("Closing the timeline editor asks about unsaved changes and stays open until they are saved or given up", () =>
        {
            WithEditor(null, (editor, calls, folder) =>
            {
                var project = Field<MediaTimelineProject>(editor, "project"); string edited = project.Snapshot();
                editor.Close(); Pump(() => calls.Count > 0); Pump();
                Assert(!Closed(editor) && calls.SequenceEqual(["ask"]) && project.Snapshot() == edited, "Cancel did not keep the editor.");
                calls.Clear(); editor.AskToSave = () => { calls.Add("save"); return MessageBoxResult.Yes; };
                Press((FrameworkElement)editor.Content, "Close editor"); Pump(() => calls.Count == 2); Pump();
                Assert(!Closed(editor) && calls.SequenceEqual(["save", "choose"]), "Cancelling the file dialog lost the project.");
                string target = Path.Combine(folder, "saved.maybi-timeline"); editor.ChooseProjectFile = () => target;
                editor.WriteProject = (_, _) => { calls.Add("fail"); return Task.FromException(new IOException("busy")); };
                calls.Clear(); editor.Close(); Pump(() => calls.Contains("fail")); Pump();
                Assert(!Closed(editor) && project.Snapshot() == edited && editor.HasUnsavedChanges, "A failed write lost the project.");
                editor.WriteProject = (path, text) => { File.WriteAllText(path, text); return Task.CompletedTask; };
                editor.Close(); Pump(() => Closed(editor));
                Assert(MediaTimelineWindow.ValidateProjectDocument(File.ReadAllText(target)).Single().Title == "Synthetic", "The saved project does not open.");
            });
            WithEditor(null, (editor, calls, folder) =>
            {
                editor.AskToSave = () => { calls.Add("no"); return MessageBoxResult.No; };
                editor.Close(); Pump(() => Closed(editor)); Assert(calls.SequenceEqual(["no"]), "Leaving without saving asked again or wrote a file.");
            });
            WithEditor(null, (editor, calls, folder) =>
            {
                Field<MediaTimelineProject>(editor, "project").Undo(); editor.Close();
                Assert(Closed(editor) && calls.Count == 0, "An unchanged project was asked about.");
            });
        });
        test("Closing the timeline editor waits for a project file that is still being written", () => WithEditor(null, (editor, calls, folder) =>
        {
            string target = Path.Combine(folder, "slow.maybi-timeline"); var gate = new TaskCompletionSource(); var write = editor.WriteProject;
            editor.ChooseProjectFile = () => target; editor.WriteProject = async (path, text) => { await gate.Task; await write(path, text); };
            var saving = editor.SaveProjectAsync(); editor.Close(); Pump();
            Assert(!Closed(editor) && !File.Exists(target), "Closing did not wait for the file.");
            gate.SetResult(); Pump(() => Closed(editor));
            Assert(saving.IsCompletedSuccessfully && calls.Count == 0 && MediaTimelineWindow.ValidateProjectDocument(File.ReadAllText(target)).Length == 1 && Directory.GetFiles(folder).Length == 1, "The file was cut off.");
        }));
        test("The timeline editor inside the player asks before going back, opening the export or closing with its windows", () =>
        {
            var owner = new Window(); new System.Windows.Interop.WindowInteropHelper(owner).EnsureHandle();
            var player = new Window { Owner = owner }; bool playerClosed = false, ownerClosed = false; player.Closed += (_, _) => playerClosed = true; owner.Closed += (_, _) => ownerClosed = true;
            WithEditor(player, (editor, calls, folder) =>
            {
                int returned = 0; string opened = ""; player.Closed += (_, _) => editor.DisposeHostedEditor();
                var view = editor.AttachToPlayer(player, () => returned++, path => opened = path);
                Press(view, "Back to video"); Pump(() => calls.Count == 1); Pump(); Assert(returned == 0, "Going back to the player dropped the changes.");
                string export = Path.Combine(folder, "export.mp4"); File.WriteAllText(export, "synthetic"); typeof(MediaTimelineWindow).GetField("lastExportPath", Hidden)!.SetValue(editor, export);
                Press(view, "Open exported video"); Pump(() => calls.Count == 2); Pump(); Assert(opened == "", "Opening the exported video dropped the changes.");
                player.Close(); Pump(() => calls.Count == 3); Pump(); Assert(!playerClosed, "Closing the player dropped the changes.");
                owner.Close(); Pump(() => calls.Count == 4); Pump(); Assert(!playerClosed && !ownerClosed, "Closing the library dropped the changes.");
                editor.AskToSave = () => { calls.Add("no"); return MessageBoxResult.No; };
                owner.Close(); Pump(() => ownerClosed); Assert(playerClosed && Closed(editor) && calls.Count == 5, "The windows did not close after one answer.");
            });
            WithEditor(new Window(), (editor, calls, folder) =>
            {
                int returned = 0; var view = editor.AttachToPlayer(Field<Window>(editor, "editorHost"), () => returned++, _ => { });
                Field<MediaTimelineProject>(editor, "project").Undo(); Press(view, "Back to video"); Assert(returned == 1 && calls.Count == 0, "An unchanged project was asked about.");
            });
        });
        test("Media timeline edits effects and crop without touching the source and undoes each edit", () =>
        {
            var project = new MediaTimelineProject();
            var first = project.Add("a.mp4", MediaTimelineKind.Video, 12);
            project.Add("b.mp4", MediaTimelineKind.Video, 3);
            project.Trim(first, 2, 10);
            if (!project.SetEffects(first, new MediaClipEffectOptions(Speed: 2, Brightness: .2, Sharpen: true)) ||
                project.Items[0].PlaybackSeconds != 4 || project.Items[0].DurationSeconds != 8 || project.Items[1].OffsetSeconds != 4 || project.DurationSeconds != 7)
                throw new Exception("An effects edit did not ripple playback time while preserving the source span.");
            if (!project.SetCrop(first, new MediaTimelineCrop(.1, .2, .3, .1))) throw new Exception("Free crop was rejected.");
            string edited = project.Snapshot();
            if (!project.Undo() || project.Items[0].Crop != null || project.Items[0].Effects?.Speed != 2 ||
                !project.Undo() || project.Items[0].Effects != null || project.Items[1].OffsetSeconds != 8 ||
                !project.Redo() || !project.Redo() || project.Snapshot() != edited)
                throw new Exception("Effects or crop were not independent reversible edits.");
            if (project.SetEffects(first, project.Items[0].Effects) || project.SetCrop(first, project.Items[0].Crop))
                throw new Exception("Identical settings created another edit.");
            if (!project.SetEffects(first, null) || !project.SetCrop(first, null) || project.Items[1].OffsetSeconds != 8)
                throw new Exception("Effects and crop could not be reset independently.");
        });
        test("Media timeline bounds adjacent transitions after speed and trim edits with reversible ripple", () =>
        {
            var project = new MediaTimelineProject();
            var first = project.Add("a.mp4", MediaTimelineKind.Video, 8);
            var middle = project.Add("b.mp4", MediaTimelineKind.Video, 8);
            project.Add("c.mp4", MediaTimelineKind.Video, 8);
            if (!project.SetTransition(first, MediaTimelineTransitionKind.Dissolve, 10) ||
                !project.SetTransition(middle, MediaTimelineTransitionKind.WipeLeft, 10) ||
                project.Items[0].Transition?.DurationSeconds != 4 || project.Items[1].OffsetSeconds != 4 ||
                project.Items[2].OffsetSeconds != 8 || project.DurationSeconds != 16)
                throw new Exception("Adjacent overlaps were not bounded to prevent three simultaneous clips.");
            string transitions = project.Snapshot();
            if (!project.SetEffects(middle, new MediaClipEffectOptions(Speed: 2)) ||
                project.Items[0].Transition?.DurationSeconds != 2 || project.Items[1].Transition?.DurationSeconds != 2 ||
                project.Items[1].OffsetSeconds != 6 || project.Items[2].OffsetSeconds != 8)
                throw new Exception("Changing speed did not cap both neighbouring transitions.");
            if (!project.Trim(middle, 2, 6) || project.Items[0].Transition?.DurationSeconds != 1 ||
                project.Items[1].Transition?.DurationSeconds != 1 || project.Items[1].OffsetSeconds != 7 || project.Items[2].OffsetSeconds != 8)
                throw new Exception("Trimming did not recalculate overlap from the new playback span.");
            if (!project.Undo() || !project.Undo() || project.Snapshot() != transitions || !project.Redo() || !project.Redo())
                throw new Exception("Ripple edits lost earlier transition values in undo or redo.");
        });
        test("Media timeline split keeps the outgoing transition on the right piece and speed-correct audio offset", () =>
        {
            var project = new MediaTimelineProject();
            var first = project.Add("a.mp4", MediaTimelineKind.Video, 8);
            var middle = project.Add("b.mp4", MediaTimelineKind.Video, 8);
            var last = project.Add("c.mp4", MediaTimelineKind.Video, 8);
            project.SetEffects(middle, new MediaClipEffectOptions(Speed: 2));
            project.SetCrop(middle, new MediaTimelineCrop(.1));
            project.SetTransition(first, MediaTimelineTransitionKind.Dissolve, 1);
            project.SetTransition(middle, MediaTimelineTransitionKind.FadeThroughBlack, 1);
            if (!project.Split(middle, 4) || project.Items[1].Id != middle || project.Items[1].Transition != null ||
                project.Items[0].Transition?.NextId != middle || project.Items[2].Transition?.NextId != last ||
                project.Items[2].Transition?.Kind != MediaTimelineTransitionKind.FadeThroughBlack ||
                project.Items[1].Crop != project.Items[2].Crop || project.Items[2].Effects?.Speed != 2 ||
                project.Items[2].OffsetSeconds != 9 || project.Items[3].OffsetSeconds != 10)
                throw new Exception("Split lost the crop, speed or the boundary owning a transition.");
            var audio = project.Add("bed.wav", MediaTimelineKind.Audio, 8, 20);
            project.SetEffects(audio, new MediaClipEffectOptions(Speed: 2));
            if (!project.Split(audio, 4) || project.Items.Last().OffsetSeconds != 22)
                throw new Exception("Split audio used source time instead of playback time.");
        });
        test("Media timeline invalidates changed transition adjacency and restores it on undo", () =>
        {
            var project = new MediaTimelineProject();
            var first = project.Add("a.mp4", MediaTimelineKind.Video, 5);
            var middle = project.Add("b.mp4", MediaTimelineKind.Video, 5);
            var last = project.Add("c.mp4", MediaTimelineKind.Video, 5);
            project.SetTransition(first, MediaTimelineTransitionKind.Dissolve, 1);
            project.SetTransition(middle, MediaTimelineTransitionKind.WipeLeft, 1);
            string joined = project.Snapshot();
            if (!project.Move(last, -1) || project.Items.Any(i => i.Transition != null) || !project.Undo() || project.Snapshot() != joined)
                throw new Exception("Reorder kept a transition between clips that are no longer neighbours.");
            if (!project.Remove(middle) || project.Items[0].Transition != null || !project.Undo() || project.Snapshot() != joined)
                throw new Exception("Removal kept a dangling transition or undo lost it.");
            if (!project.SetTransition(first, null, 0) || project.Items[0].Transition != null || project.Items[1].Transition == null)
                throw new Exception("Clearing one transition changed another boundary.");
            project.Restore(joined.Replace("\"NextId\":\"" + last + "\"", "\"NextId\":\"" + Guid.NewGuid() + "\""));
            if (project.Items[1].Transition != null) throw new Exception("Restore retained a mismatched transition target.");
        });
        test("Media timeline rejects unsupported and nonfinite edits without history or events", () =>
        {
            var project = new MediaTimelineProject();
            var video = project.Add("a.mp4", MediaTimelineKind.Video, 5);
            var audio = project.Add("bed.wav", MediaTimelineKind.Audio, 5);
            var title = project.AddText("Synthetic", 0, 2);
            project.Add("b.mp4", MediaTimelineKind.Video, 5);
            string before = project.Snapshot(); int changed = 0; project.Changed += () => changed++;
            foreach (var invalid in new[] { new MediaClipEffectOptions(Speed: double.NaN), new MediaClipEffectOptions(FadeOut: double.PositiveInfinity),
                new MediaClipEffectOptions(Contrast: 3), new MediaClipEffectOptions(Crop: "invalid") })
                if (project.SetEffects(video, invalid)) throw new Exception("Invalid effects were accepted.");
            foreach (var invalid in new[] { new MediaTimelineCrop(double.NaN), new MediaTimelineCrop(Right: double.PositiveInfinity),
                new MediaTimelineCrop(-.1), new MediaTimelineCrop(.6, 0, .4), new MediaTimelineCrop(0, .5, 0, .5) })
                if (project.SetCrop(video, invalid)) throw new Exception("Invalid normalized margins were accepted.");
            if (project.SetEffects(title, new MediaClipEffectOptions()) || project.SetCrop(audio, new MediaTimelineCrop(.1)) ||
                project.SetTransition(audio, MediaTimelineTransitionKind.Dissolve, 1) || project.SetTransition(project.Items.Last().Id, MediaTimelineTransitionKind.Dissolve, 1) ||
                project.SetTransition(video, (MediaTimelineTransitionKind)99, 1) || project.SetTransition(video, MediaTimelineTransitionKind.Dissolve, double.NaN) ||
                project.SetTransition(video, MediaTimelineTransitionKind.Dissolve, 0) || project.SetEffects(Guid.NewGuid(), null) ||
                project.Snapshot() != before || changed != 0)
                throw new Exception("Rejected or unsupported edits changed project state.");
        });
        test("Media timeline rejects finite inputs whose playback endpoint overflows", () =>
        {
            var project = new MediaTimelineProject();
            var audio = project.Add("synthetic.wav", MediaTimelineKind.Audio, 4e307, 1e308);
            string before = project.Snapshot();
            if (project.SetEffects(audio, new MediaClipEffectOptions(Speed: .5)) || project.Snapshot() != before)
                throw new Exception("An overflowing playback endpoint was committed.");
        });
        test("Media timeline reads legacy projects and restores speed effects without changing source cuts", () =>
        {
            var project = new MediaTimelineProject();
            string legacy = "[{\"Id\":\"39c79ef3-35dd-4055-bd27-e3ae91df6c3c\",\"Path\":\"synthetic.mp4\",\"Kind\":0,\"SourceSeconds\":12,\"InSeconds\":2,\"OutSeconds\":10}]";
            project.Restore(legacy);
            if (project.DurationSeconds != 8) throw new Exception("Legacy source cuts changed.");
            project.Restore(legacy.Replace("\"OutSeconds\":10", "\"OutSeconds\":10,\"Effects\":{\"Speed\":2},\"Crop\":{\"Left\":0.1,\"Bottom\":0.2}"));
            if (project.DurationSeconds != 4 || project.Items[0].InSeconds != 2 || project.Items[0].OutSeconds != 10)
                throw new Exception("Playback duration ignored the nondestructive speed setting.");
            using var saved = JsonDocument.Parse(project.Snapshot());
            if (saved.RootElement[0].GetProperty("Effects").GetProperty("Speed").GetDouble() != 2 ||
                saved.RootElement[0].GetProperty("Crop").GetProperty("Left").GetDouble() != .1)
                throw new Exception("Saved project lost effects or free crop margins.");
        });
        test("Media timeline normalizes restored transition overlap and retains independent track offsets", () =>
        {
            var project = new MediaTimelineProject();
            project.Restore("""
                [
                  {"Id":"39c79ef3-35dd-4055-bd27-e3ae91df6c3c","Path":"a.mp4","Kind":0,"SourceSeconds":12,"InSeconds":0,"OutSeconds":12,"Effects":{"Speed":2},"Transition":{"NextId":"f534859c-ae72-4951-949c-0fa4c3f18a33","Kind":0,"DurationSeconds":8}},
                  {"Id":"c48a2e35-bb02-44f9-b886-6866d1480efb","Path":"bed.wav","Kind":1,"SourceSeconds":4,"InSeconds":0,"OutSeconds":4,"OffsetSeconds":20,"Effects":{"Speed":2}},
                  {"Id":"f534859c-ae72-4951-949c-0fa4c3f18a33","Path":"b.mp4","Kind":0,"SourceSeconds":4,"InSeconds":0,"OutSeconds":4}
                ]
                """);
            if (project.Items[2].OffsetSeconds != 4 || project.Items[1].OffsetSeconds != 20 || project.DurationSeconds != 22)
                throw new Exception("Speed, bounded overlap or independent audio timing was lost.");
            using var saved = JsonDocument.Parse(project.Snapshot());
            if (saved.RootElement[0].GetProperty("Transition").GetProperty("DurationSeconds").GetDouble() != 2)
                throw new Exception("Overlap exceeded half of the next clip.");
        });
        test("Media timeline rejects malformed raw edits atomically", () =>
        {
            var project = new MediaTimelineProject();
            project.Add("synthetic.mp4", MediaTimelineKind.Video, 3);
            string valid = project.Snapshot();
            string prefix = "[{\"Id\":\"39c79ef3-35dd-4055-bd27-e3ae91df6c3c\",\"Path\":\"synthetic.mp4\",\"Kind\":0,\"SourceSeconds\":4,\"InSeconds\":0,\"OutSeconds\":4,";
            foreach (string setting in new[]
            {
                "\"Effects\":{\"Speed\":0}", "\"Effects\":{\"Speed\":5}", "\"Effects\":{\"Brightness\":0.6}",
                "\"Effects\":{\"Contrast\":0.4}", "\"Effects\":{\"Saturation\":-1}", "\"Effects\":{\"FadeIn\":11}",
                "\"Effects\":{\"FadeOut\":-1}", "\"Effects\":{\"Color\":\"Unknown\"}", "\"Effects\":{\"Crop\":\"Unknown\"}",
                "\"Crop\":{\"Left\":-0.1}", "\"Crop\":{\"Left\":0.5,\"Right\":0.5}", "\"Crop\":{\"Top\":1}",
                "\"Transition\":{\"NextId\":\"f534859c-ae72-4951-949c-0fa4c3f18a33\",\"Kind\":0,\"DurationSeconds\":-1}",
                "\"Transition\":{\"NextId\":\"00000000-0000-0000-0000-000000000000\",\"Kind\":0,\"DurationSeconds\":1}",
                "\"Transition\":{\"NextId\":\"f534859c-ae72-4951-949c-0fa4c3f18a33\",\"Kind\":9,\"DurationSeconds\":1}"
            })
            {
                bool rejected = false;
                try { project.Restore(prefix + setting + "}]"); } catch (ArgumentException) { rejected = true; }
                if (!rejected || project.Snapshot() != valid) throw new Exception("Invalid edit was accepted or changed the current project: " + setting);
            }
            using var duplicate = JsonDocument.Parse(valid);
            bool duplicateRejected = false;
            try { project.Restore("[" + duplicate.RootElement[0].GetRawText() + "," + duplicate.RootElement[0].GetRawText() + "]"); }
            catch (ArgumentException) { duplicateRejected = true; }
            if (!duplicateRejected) throw new Exception("Duplicate clip identities were accepted.");
        });
        test("Media timeline accepts exact tenth-second cuts and restores serialized snapshots", () =>
        {
            var project = new MediaTimelineProject();
            var id = project.Add("synthetic.mp4", MediaTimelineKind.Video, .3);
            if (!project.Split(id, .2)) throw new Exception("A valid 0.1 second tail was rejected by floating point rounding.");
            string snapshot = project.Snapshot(); project.Remove(id); project.Restore(snapshot);
            if (project.Items.Count != 2 || Math.Abs(project.DurationSeconds - .3) > 1e-8)
                throw new Exception("Serialized clip boundaries did not round-trip.");
            project.Restore(snapshot, clearHistory: true);
            if (project.CanUndo || project.CanRedo || project.Items.Count != 2)
                throw new Exception("Opening a project retained the previous document's edit history.");
        });
        test("Media timeline resizes only still images and titles with one undo step", () =>
        {
            var project = new MediaTimelineProject();
            var image = project.Add("synthetic.PNG", MediaTimelineKind.Video, 5);
            if (!project.SetDuration(image, 9) || project.Items[0].SourceSeconds != 9) throw new Exception("Still duration did not change.");
            project.Undo(); if (project.Items[0].OutSeconds != 5) throw new Exception("Duration was not one undo step.");
            var video = project.Add("synthetic.mp4", MediaTimelineKind.Video, 5);
            if (project.SetDuration(video, 9)) throw new Exception("A timed media source duration changed.");
        });
        test("Media timeline undo steps share unchanged clips and stay within their memory", () =>
        {
            var project = new MediaTimelineProject { HistoryLimit = 2_000_000 };
            var ids = Enumerable.Range(0, 300).Select(i => project.Add("clip" + i + ".mp4", MediaTimelineKind.Video, 3)).ToArray();
            project.Restore(project.Snapshot(), clearHistory: true);
            Assert(!project.CanUndo && !project.CanRedo && project.HistoryBytes == 0, "Opening a project keeps the history of the one before.");
            // 300 edits of one clip: only that clip is new in each step.
            var seen = new HashSet<MediaTimelineItem>(project.Items, ReferenceEqualityComparer.Instance);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 300; i++) { Assert(project.SetCrop(ids[0], new(Left: (i % 2 + 1) / 10d)), "An edit was refused."); seen.UnionWith(project.Items); }
            Assert(seen.Count == 600 && project.UndoSteps == 300, $"{seen.Count} clip objects for 300 edits of one of 300 clips.");
            Assert(clock.ElapsedMilliseconds < 6000, "300 edits of 300 clips take " + clock.ElapsedMilliseconds + " ms.");
            // Trimming moves every later clip. Undo and redo give exactly the states that were there; only the oldest are gone.
            var states = new List<string>();
            var random = new Random(44);
            for (int i = 0; i < 200; i++)
            {
                states.Add(project.Snapshot());
                var id = ids[random.Next(ids.Length)];
                bool done = (i % 4) switch { 0 => project.Trim(id, 0, 2 + random.NextDouble() * .9), 1 => project.SetTransition(ids[random.Next(299)], MediaTimelineTransitionKind.Dissolve, .4 + random.NextDouble() / 9),
                    2 => project.Move(id, random.Next(2) == 0 ? -300 : 300), _ => project.Change(project.AddText("Title " + i, i, 2), i + 1, 1) };
                if (i % 4 == 3) states.Add(null!);
                if (!done) states.RemoveAt(states.Count - 1);
            }
            Assert(project.HistoryBytes <= project.HistoryLimit && project.UndoSteps < states.Count && project.UndoSteps > 20, $"History: {project.UndoSteps} steps, {project.HistoryBytes} bytes.");
            string last = project.Snapshot(); int steps = 0; long bytes = project.HistoryBytes;
            for (int at = states.Count - 1; project.Undo(); at--, steps++) if (states[at] != null) Assert(project.Snapshot() == states[at], "Undo step " + at + " differs.");
            Assert(steps > 20 && project.HistoryBytes == bytes, "Undo changed the size of the history.");
            while (project.Redo()) steps--;
            Assert(steps == 0 && project.Snapshot() == last, "Redo does not lead back.");
            Assert(project.Undo() && project.Remove(ids[5]) && !project.CanRedo && project.HistoryBytes > 0, "A new edit keeps the undone ones.");
        });
        test("Media timeline splits a trimmed source without losing frames and supports undo redo", () =>
        {
            var project = new MediaTimelineProject();
            var first = project.Add("synthetic-a.mp4", MediaTimelineKind.Video, 8);
            var second = project.Add("synthetic-b.mp4", MediaTimelineKind.Video, 5);
            project.Trim(first, 1, 7);
            if (!project.Split(first, 4)) throw new Exception("Split rejected.");
            if (project.Items.Count != 3 || project.Items[0].InSeconds != 1 || project.Items[0].OutSeconds != 4 ||
                project.Items[1].InSeconds != 4 || project.Items[1].OutSeconds != 7 || project.Items[2].OffsetSeconds != 6)
                throw new Exception("Source intervals or ripple offsets changed.");
            if (!project.Undo() || project.Items.Count != 2 || !project.Redo() || project.Items.Count != 3)
                throw new Exception("Undo or redo lost the split.");
            if (!project.Move(second, -1) || project.Items[1].Id != second || project.Items[1].OffsetSeconds != 3)
                throw new Exception("Reordering did not ripple the video sequence.");
        });
        test("Media timeline retains independent audio and text timing and protects history snapshots", () =>
        {
            var project = new MediaTimelineProject();
            var audio = project.Add("synthetic.wav", MediaTimelineKind.Audio, 10);
            project.Change(audio, 2, .4);
            var text = project.AddText("Синтетический заголовок", 3, 2);
            var snapshot = project.Items;
            project.Remove(text);
            if (snapshot.Count != 2 || project.Items.Count != 1 || !project.Undo() || project.Items.Count != 2 ||
                project.Items.First(i => i.Id == audio).OffsetSeconds != 2 || project.Items.First(i => i.Id == audio).Volume != .4)
                throw new Exception("Snapshot or independent track timing changed.");
            if (project.Trim(audio, 4, 4.01) || project.Split(audio, 0) || project.Change(audio, double.NaN, 1))
                throw new Exception("An invalid interval or position was accepted.");
            project.Undo(); project.Trim(audio, 1, 8);
            if (project.CanRedo) throw new Exception("A new edit retained stale redo history.");
        });
    }
}

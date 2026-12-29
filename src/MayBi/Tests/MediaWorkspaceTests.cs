using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal static class MediaWorkspaceTests
{
    internal static void Run(Action<string, Action> test)
    {
        static void Check(bool result, string message) { if (!result) throw new InvalidOperationException(message); }

        test("Media library playback follows changes of the list it plays and of no other one", () =>
        {
            const bool once = false, again = true;
            static bool Any(string path) => true;
            var mine = Guid.NewGuid(); var other = Guid.NewGuid();
            MediaLibraryPlaylist List(Guid id, params string[] paths) => new(id, "List", paths);
            foreach (var source in new[] { MediaPlaybackOrder.Source.Queue, MediaPlaybackOrder.Source.Playlist })
            {
                MediaPlaybackOrder Playing(params string[] paths) { var order = new MediaPlaybackOrder(); order.Start(source, mine, paths, "A"); return order; }
                // Whatever happens to the active list, another list holds X, Y, Z.
                void Change(MediaPlaybackOrder order, string[] paths, string current = "A") => order.Follow(source == MediaPlaybackOrder.Source.Queue ? paths : ["X", "Y"],
                    source == MediaPlaybackOrder.Source.Queue ? [List(mine, "Y", "X"), List(other, "Z")] : [List(mine, paths), List(other, "Z", "A")], current);
                var order = Playing("A", "B", "C");
                Change(order, ["A", "C"]); Check(order.Next("A", once, Any) == "C", "A removed track still plays next.");
                Change(order, ["C", "A", "D"]); Check(order.Next("A", once, Any) == "D" && order.Previous("A", once, Any) == "C", "A new order is not followed.");
                Change(order, ["C", "D"]); Check(order.Next("A", once, Any) == "D" && order.Previous("A", once, Any) == "C" && order.Next("D", again, Any) == "C", "The place of a removed current track is lost.");
                Change(order, []); Check(order.Next("A", once, Any) == null && order.Next("A", again, Any) == null && order.Previous("A", again, Any) == null, "A cleared list goes on playing.");
                Change(order, ["E"]); Check(order.Next("A", once, Any) == "E", "A track added to a cleared list does not follow.");
                Check(order.Next("E", again, Any) == "E" && order.Next("E", once, Any) == null, "Repeat brings a removed track back.");
            }
            // Deleted playlist, and changes of lists that are not playing.
            var list = new MediaPlaybackOrder(); list.Start(MediaPlaybackOrder.Source.Playlist, mine, ["A", "B"], "A");
            list.Follow(["B", "A", "Q"], [List(other, "B", "A", "Z"), List(mine, "A", "B")], "A"); Check(list.Next("A", once, Any) == "B" && list.Next("B", once, Any) == null, "Another list took over.");
            list.Follow([], [List(other, "Z")], "A"); Check(list.Next("A", again, Any) == null, "A deleted playlist goes on.");
            var page = new MediaPlaybackOrder(); page.Start(MediaPlaybackOrder.Source.Page, null, ["A", "B", "C"], "A");
            page.Follow(["C", "A"], [List(other, "A", "C")], "A"); Check(page.Next("A", once, Any) == "B", "The queue took over a library page.");
            page.Remove("B", "A"); Check(page.Next("A", once, Any) == "C" && page.Next("A", once, path => path != "C") == null, "A file removed from the library still plays.");
            // Started from a search in the queue: the rest of the queue does not join.
            var part = new MediaPlaybackOrder(); part.Start(MediaPlaybackOrder.Source.Queue, null, ["A", "C"], "A", part: true);
            part.Follow(["C", "B", "A"], [], "A"); Check(part.Previous("A", once, Any) == "C" && part.Next("A", once, Any) == null, "Tracks outside of the search joined.");
        });
        test("Media library shuffle keeps its order while tracks come and go", () =>
        {
            static bool Any(string path) => true;
            string[] tracks = Enumerable.Range(0, 30).Select(i => "t" + i).ToArray();
            var order = new MediaPlaybackOrder(new Random(43)); order.Shuffle(true, null); order.Start(MediaPlaybackOrder.Source.Queue, null, tracks, "t7");
            string[] Rest(string from) { var rest = new System.Collections.Generic.List<string>(); for (string? at = order.Next(from, false, Any); at != null; at = order.Next(at, false, Any)) rest.Add(at); return rest.ToArray(); }
            var before = Rest("t7");
            Check(before.Length == 29 && !before.SequenceEqual(tracks.Where(track => track != "t7")), "The order is not shuffled.");
            order.Follow(tracks.Reverse().ToArray(), [], "t7"); Check(Rest("t7").SequenceEqual(before), "Moving a track in the list mixed the rest again.");
            string current = before[9];
            order.Follow(tracks.Where(track => track != before[10] && track != current).Append("new").ToArray(), [], current);
            var after = Rest(current);
            Check(after.Contains("new") && after.Where(track => track != "new").SequenceEqual(before.Skip(11)), "The unplayed rest changed.");
            Check(order.Previous(current, false, Any) == before[8], "The way back changed.");
            // Every track comes once per round.
            string? next = current; var round = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < 29; i++) { next = order.Next(next, true, Any); Check(next != null && round.Add(next) && next != current, "A round repeats a track."); }
            order.Shuffle(false, next); Check(order.Next("t0", false, Any) == "t1", "Switching shuffle off does not return to the list.");
        });
        test("Starting a track never waits for a busy media library file and no edit is lost", () =>
        {
            var root = Directory.CreateTempSubdirectory("maybi-played-");
            try
            {
                string profile = Path.Combine(root.FullName, "profile"), a = Path.Combine(root.FullName, "a.mp3"), b = Path.Combine(root.FullName, "b.mp3");
                File.WriteAllText(a, "a"); File.WriteAllText(b, "b");
                var catalog = new MediaLibraryCatalog(profile); catalog.Add([a, b]); var second = new MediaLibraryCatalog(profile);
                DateTimeOffset? Played(MediaLibraryCatalog from, string path) => from.Items.Single(item => item.Path == path).PlayedAt;
                Task[] writes;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                using (new FileStream(Path.Combine(profile, ".media-library.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                {
                    writes = [catalog.MarkPlayed(a), catalog.MarkPlayed(a), catalog.MarkPlayed(b), catalog.MarkPlayed(a)];
                    Check(Played(catalog, a) > Played(catalog, b) && catalog.Queue.Count == 0, "The last play does not count at once.");
                    Thread.Sleep(100); _ = catalog.Items;
                    Check(clock.ElapsedMilliseconds < 700, "Starting a track waited " + clock.ElapsedMilliseconds + " ms.");
                    Thread.Sleep(1400);
                    Check(!writes[^1].IsCompleted, "A busy file ended the attempt.");
                }
                // The second window writes meanwhile, and this one edits while a play may still be waiting.
                second.SetQueue([b]); catalog.CreatePlaylist("Mine");
                Task.WhenAll(writes).WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
                var saved = new MediaLibraryCatalog(profile);
                Check(Played(saved, a) == Played(catalog, a) && Played(saved, b) == Played(catalog, b) && saved.Queue.SequenceEqual([b]) && saved.Playlists.Count == 1, "A play or an edit was lost.");
                // Closing takes along what is still waiting, and a file removed from the library does not come back.
                using (new FileStream(Path.Combine(profile, ".media-library.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)) _ = catalog.MarkPlayed(b);
                catalog.FinishPlayed(); Check(Played(new MediaLibraryCatalog(profile), b) == Played(catalog, b), "Closing lost the last play.");
                using (new FileStream(Path.Combine(profile, ".media-library.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)) _ = catalog.MarkPlayed(b);
                catalog.Remove(b); Check(new MediaLibraryCatalog(profile).Items.Single().Path == a, "A removed file came back.");
                // A damaged file is reported after the patience, stays untouched, and the play waits for a better time.
                string document = Path.Combine(profile, "media-library.json"), good = File.ReadAllText(document);
                catalog.PlayedPatience = TimeSpan.FromMilliseconds(300); File.WriteAllText(document, "{");
                bool failed = false; try { catalog.MarkPlayed(a).WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult(); } catch (IOException) { failed = true; }
                Check(failed && File.ReadAllText(document) == "{", "A final failure is not reported.");
                File.WriteAllText(document, good); catalog.FinishPlayed(); Check(Played(new MediaLibraryCatalog(profile), a) == Played(catalog, a), "The play was dropped with the failure.");
            }
            finally { root.Delete(true); }
        });
    }
}

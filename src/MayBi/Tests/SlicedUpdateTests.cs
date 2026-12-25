using System;
using System.Collections.Generic;

namespace MayBi;

internal static class SlicedUpdateTests
{
    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    internal static void Run(Action<string, Action> test)
    {
        test("A theme change reaches every window in short portions", () =>
        {
            long now = 0; int finished = 0;
            Action? changed = null; var called = new List<int>(); var later = new Queue<Action>();
            var update = new SlicedUpdate(() => changed?.GetInvocationList() ?? [], () => finished++, later.Enqueue, () => now);
            Action Window(int id, long cost = 5) => () => { called.Add(id); now += cost; };
            Action closing = Window(3);
            changed += Window(1); changed += Window(2); changed += closing; changed += Window(4);

            update.Start();
            Assert(string.Join(",", called) == "1,2" && later.Count == 1 && finished == 0 && update.Running, "The first portion was not short.");
            changed -= closing;
            later.Dequeue()();
            Assert(string.Join(",", called) == "1,2,4" && finished == 1 && !update.Running, "A closed window was called or an open one was missed.");

            // A second change starts over, a full settings update replaces both.
            called.Clear(); update.Start(); update.Start();
            Assert(string.Join(",", called) == "1,2,1,2", "A repeated change did not start over.");
            while (later.Count > 0) later.Dequeue()();
            Assert(string.Join(",", called) == "1,2,1,2,4" && finished == 2, "The dropped run continued.");
            called.Clear(); update.Start(); update.Cancel();
            while (later.Count > 0) later.Dequeue()();
            Assert(called.Count == 2 && finished == 2 && !update.Running, "A cancelled run continued.");

            // One broken window does not keep the rest in the old colours.
            changed = null; called.Clear();
            changed += () => throw new InvalidOperationException("Synthetic failure."); changed += Window(7);
            bool thrown = false;
            try { update.Start(); } catch (InvalidOperationException) { thrown = true; }
            while (later.Count > 0) later.Dequeue()();
            Assert(thrown && called.Count == 1 && called[0] == 7 && finished == 3, "The windows after a failed one were skipped.");
            changed = null; update.Start();
            Assert(finished == 4 && !update.Running, "An empty update did not finish.");
        });
    }
}

using System;
using System.Collections.Generic;

namespace MayBi;

// Runs every subscriber of an event in short portions, so the screen keeps drawing between them.
// A new start or a cancel drops the rest of the previous run.
internal sealed class SlicedUpdate(Func<Delegate[]> subscribers, Action finished, Action<Action> later, Func<long> milliseconds)
{
    internal const int PortionMilliseconds = 8;
    private readonly Queue<Action> waiting = new();
    private int run;

    internal bool Running { get; private set; }

    internal void Start()
    {
        Cancel();
        foreach (var subscriber in subscribers()) waiting.Enqueue((Action)subscriber);
        Running = true;
        Portion(run);
    }

    internal void Cancel()
    {
        run++;
        waiting.Clear();
        Running = false;
    }

    private void Portion(int id)
    {
        if (id != run) return;
        long started = milliseconds();
        try
        {
            while (waiting.Count > 0 && milliseconds() - started < PortionMilliseconds)
            {
                var next = waiting.Dequeue();
                // A window closed since the start no longer listens.
                if (Array.IndexOf(subscribers(), next) < 0) continue;
                next();
                if (id != run) return;
            }
        }
        finally
        {
            // One failed subscriber does not leave the others in the old colours.
            if (id == run && waiting.Count > 0) later(() => Portion(id));
        }
        if (id != run || waiting.Count > 0) return;
        Running = false;
        finished();
    }
}

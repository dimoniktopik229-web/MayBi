using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace MayBi;

internal enum PeripheralBatteryState { WaitingForSample, Armed, LowObserved, Notified }

internal static class PeripheralBatteryPolicy
{
    internal const int MinimumThreshold = 5;
    internal const int MaximumThreshold = 90;
    internal const int DefaultThreshold = 20;
    internal const int RechargeMargin = 5;

    internal static (PeripheralBatteryState State, bool Notify) Evaluate(PeripheralBatteryState state, int? level, int threshold, bool repeat)
    {
        if (level is not (>= 0 and <= 100)) return (state, false);
        if (state == PeripheralBatteryState.WaitingForSample) return (level > threshold ? PeripheralBatteryState.Armed : PeripheralBatteryState.LowObserved, false);
        if (state == PeripheralBatteryState.Armed && level <= threshold) return (PeripheralBatteryState.Notified, true);
        if ((state == PeripheralBatteryState.LowObserved || state == PeripheralBatteryState.Notified && repeat) && level >= threshold + RechargeMargin)
            return (PeripheralBatteryState.Armed, false);
        return (state, false);
    }

    internal static Dictionary<string, int> CurrentLevels(IEnumerable<(string Id, bool Connected, int? Level)> endpoints)
    {
        var levels = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var endpoint in endpoints)
        {
            if (!endpoint.Connected || endpoint.Level is not (>= 0 and <= 100)) continue;
            int level = endpoint.Level.Value;
            if (!levels.TryGetValue(endpoint.Id, out int previous) || level < previous) levels[endpoint.Id] = level;
        }
        return levels;
    }
}

internal sealed record PeripheralBatteryRule(string Id, string Name, int Threshold, bool Repeat, PeripheralBatteryState State);

internal sealed class PeripheralBatteryDocument
{
    public PeripheralBatteryRule[] Rules { get; set; } = [];
}

internal sealed class PeripheralBatteryReminder : IDisposable
{
    private const string Document = "peripheral-battery";
    private const int MaximumRules = 24;
    private readonly App app;
    private readonly bool diagnostics;
    private readonly DispatcherTimer poll;
    private PeripheralBatteryRule[] rules;
    private CancellationTokenSource? pending;
    private bool disposed;

    internal PeripheralBatteryReminder(App app, bool diagnostics)
    {
        this.app = app;
        this.diagnostics = diagnostics;
        rules = diagnostics ? [] : Normalize(app.Store.Load<PeripheralBatteryDocument>(Document).Rules);
        poll = new DispatcherTimer(DispatcherPriority.Background, app.Dispatcher) { Interval = TimeSpan.FromMinutes(3) };
        poll.Tick += Poll;
        UpdateTimer();
    }

    internal PeripheralBatteryRule? Rule(string id) => rules.FirstOrDefault(rule => string.Equals(rule.Id, id, StringComparison.OrdinalIgnoreCase));

    internal bool Apply(string id, string name, int? current, bool enabled, int threshold, bool repeat)
    {
        if (disposed || string.IsNullOrWhiteSpace(id)) return false;
        var previous = Rule(id);
        var candidate = rules.Where(rule => !string.Equals(rule.Id, id, StringComparison.OrdinalIgnoreCase)).ToList();
        if (enabled)
        {
            if (candidate.Count >= MaximumRules) return false;
            threshold = Math.Clamp(threshold, PeripheralBatteryPolicy.MinimumThreshold, PeripheralBatteryPolicy.MaximumThreshold);
            var state = previous != null && previous.Threshold == threshold ? previous.State
                : PeripheralBatteryPolicy.Evaluate(PeripheralBatteryState.WaitingForSample, current, threshold, repeat).State;
            candidate.Add(new(id, name, threshold, repeat, state));
        }
        if (!Replace(candidate.ToArray())) return false;
        UpdateTimer();
        return true;
    }

    private static PeripheralBatteryRule[] Normalize(PeripheralBatteryRule[]? input) => (input ?? [])
        .Where(rule => rule is not null && !string.IsNullOrWhiteSpace(rule.Id) && rule.Id.Length <= 1024)
        .DistinctBy(rule => rule.Id, StringComparer.OrdinalIgnoreCase).Take(MaximumRules)
        .Select(rule => rule with
        {
            Name = string.IsNullOrWhiteSpace(rule.Name) ? "" : rule.Name[..Math.Min(180, rule.Name.Length)],
            Threshold = Math.Clamp(rule.Threshold, PeripheralBatteryPolicy.MinimumThreshold, PeripheralBatteryPolicy.MaximumThreshold),
            State = Enum.IsDefined(rule.State) ? rule.State : PeripheralBatteryState.WaitingForSample
        }).ToArray();

    private bool Replace(PeripheralBatteryRule[] next)
    {
        try
        {
            next = Normalize(next);
            if (!diagnostics) app.Store.Save(Document, new PeripheralBatteryDocument { Rules = next });
            rules = next;
            return true;
        }
        catch (Exception error) { app.Store.Log(error); return false; }
    }

    private void UpdateTimer()
    {
        if (!diagnostics && !disposed && rules.Length > 0) poll.Start();
        else { poll.Stop(); pending?.Cancel(); }
    }

    private async void Poll(object? sender, EventArgs e)
    {
        if (disposed || diagnostics || pending != null || rules.Length == 0 || app.GameForegroundPaused) return;
        using var request = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        pending = request;
        try
        {
            var levels = await MayFinderSystem.ReadPairedBatteryLevels(rules.Select(rule => rule.Id).ToHashSet(StringComparer.OrdinalIgnoreCase), request.Token);
            if (disposed || app.GameForegroundPaused || request.IsCancellationRequested) return;
            Observe(levels);
        }
        catch (Exception error) when (error is OperationCanceledException or COMException or UnauthorizedAccessException) { }
        catch (Exception error) { if (!disposed) app.Store.Log(error); }
        finally { pending = null; }
    }

    private void Observe(IReadOnlyDictionary<string, int> levels)
    {
        var alerts = new List<(string Name, int Percent)>();
        var next = rules.Select(rule =>
        {
            if (!levels.TryGetValue(rule.Id, out int level)) return rule;
            var result = PeripheralBatteryPolicy.Evaluate(rule.State, level, rule.Threshold, rule.Repeat);
            if (result.Notify) alerts.Add((rule.Name, level));
            return rule with { State = result.State };
        }).ToArray();
        if (next.SequenceEqual(rules) || !Replace(next)) return;
        foreach (var alert in alerts)
            app.PostNotice(new("smart-warning", Localization.Text("Peripheral battery low"), Localization.Format("{0} · {1}% remaining", alert.Name, alert.Percent)));
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        UpdateTimer();
        poll.Tick -= Poll;
    }
}

using System;
using System.Text.Json;

namespace MayBi;

internal static class PeripheralBatteryTests
{
    internal static void Run(Action<string, bool> check)
    {
        var unknown = PeripheralBatteryPolicy.Evaluate(PeripheralBatteryState.WaitingForSample, null, 20, repeat: true);
        var lowOnEnable = PeripheralBatteryPolicy.Evaluate(unknown.State, 18, 20, repeat: true);
        check("Peripheral alert needs a real crossing and unknown never establishes a zero baseline",
            unknown.State == PeripheralBatteryState.WaitingForSample && !unknown.Notify && lowOnEnable.State == PeripheralBatteryState.LowObserved && !lowOnEnable.Notify);

        var above = PeripheralBatteryPolicy.Evaluate(PeripheralBatteryState.WaitingForSample, 50, 20, repeat: true);
        var disconnected = PeripheralBatteryPolicy.Evaluate(above.State, null, 20, repeat: true);
        var crossing = PeripheralBatteryPolicy.Evaluate(disconnected.State, 0, 20, repeat: true);
        var stillLow = PeripheralBatteryPolicy.Evaluate(crossing.State, 20, 20, repeat: true);
        check("Peripheral threshold crosses once, preserves legitimate zero, and survives an unavailable reading",
            above.State == PeripheralBatteryState.Armed && !above.Notify && disconnected.State == above.State && !disconnected.Notify && crossing.Notify && !stillLow.Notify);

        var justAbove = PeripheralBatteryPolicy.Evaluate(stillLow.State, 24, 20, repeat: true);
        var recharged = PeripheralBatteryPolicy.Evaluate(justAbove.State, 25, 20, repeat: true);
        var secondCrossing = PeripheralBatteryPolicy.Evaluate(recharged.State, 20, 20, repeat: true);
        var oneTime = PeripheralBatteryPolicy.Evaluate(stillLow.State, 100, 20, repeat: false);
        var firstRecharge = PeripheralBatteryPolicy.Evaluate(lowOnEnable.State, 100, 20, repeat: false);
        check("Peripheral reminders rearm only five points after recharging, and repeat can be disabled",
            justAbove.State == PeripheralBatteryState.Notified && recharged.State == PeripheralBatteryState.Armed && !recharged.Notify && secondCrossing.Notify &&
            oneTime.State == PeripheralBatteryState.Notified && firstRecharge.State == PeripheralBatteryState.Armed);

        var values = PeripheralBatteryPolicy.CurrentLevels(new (string Id, bool Connected, int? Level)[]
        {
            ("fixture-A", false, 0), ("fixture-A", true, 60), ("fixture-A", true, 45), ("fixture-B", false, 33), ("fixture-C", true, 101)
        });
        check("Peripheral battery sampling uses fresh connected Windows values and keeps different IDs distinct",
            values.Count == 1 && values.TryGetValue("fixture-A", out int valid) && valid == 45);

        var savedRule = new PeripheralBatteryRule("endpoint:fixture-A", "Synthetic mouse", 20, false, crossing.State);
        var saved = JsonSerializer.Serialize(new PeripheralBatteryDocument { Rules = [savedRule] });
        var restored = JsonSerializer.Deserialize<PeripheralBatteryDocument>(saved)?.Rules;
        check("Peripheral reminder reload keeps one-time alert latch and does not duplicate it on startup",
            restored is [var rule] && rule == savedRule && !PeripheralBatteryPolicy.Evaluate(rule.State, 10, rule.Threshold, rule.Repeat).Notify);
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MayBi;

public sealed record PresetScheduleRule(string Time, string PresetName);

public sealed partial class Settings
{
    public bool PresetScheduleEnabled { get; set; }
    public List<PresetScheduleRule> PresetScheduleRules { get; set; } = new();
    public PresetScheduleRule? PresetScheduleLastAppliedRule { get; set; }

    private void NormalizePresetSchedule()
    {
        PresetScheduleRules = PresetSchedulePolicy.NormalizeRules(PresetScheduleRules);
        var last = PresetSchedulePolicy.NormalizeRule(PresetScheduleLastAppliedRule);
        PresetScheduleLastAppliedRule = PresetScheduleEnabled && last != null
            ? PresetScheduleRules.Find(rule => PresetSchedulePolicy.SameRule(rule, last))
            : null;
    }
}

internal static class PresetSchedulePolicy
{
    internal const int Limit = 6;
    internal const string TimeFormat = "HH':'mm";

    internal static PresetScheduleRule? NormalizeRule(PresetScheduleRule? rule)
    {
        string? name = rule?.PresetName?.Trim();
        if (name is not { Length: > 0 and <= SettingsPresetPolicy.NameLimit } ||
            !TimeOnly.TryParseExact(rule?.Time?.Trim(), TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            return null;
        return new PresetScheduleRule(time.ToString(TimeFormat, CultureInfo.InvariantCulture), name);
    }

    internal static List<PresetScheduleRule> NormalizeRules(IEnumerable<PresetScheduleRule>? rules) =>
        (rules ?? []).Select(NormalizeRule).OfType<PresetScheduleRule>()
            .DistinctBy(rule => rule.Time, StringComparer.Ordinal).Take(Limit).ToList();

    internal static bool SameRule(PresetScheduleRule rule, PresetScheduleRule? other) =>
        other != null && rule.Time == other.Time && SettingsPresetPolicy.NameComparer.Equals(rule.PresetName, other.PresetName);

    internal static PresetScheduleRule? ActiveRule(IEnumerable<PresetScheduleRule>? rules, TimeOnly localTime, IEnumerable<string> presetNames)
    {
        var known = presetNames.ToHashSet(SettingsPresetPolicy.NameComparer);
        var eligible = NormalizeRules(rules).Where(rule => known.Contains(rule.PresetName))
            .OrderBy(rule => rule.Time, StringComparer.Ordinal).ToArray();
        string now = localTime.ToString(TimeFormat, CultureInfo.InvariantCulture);
        return eligible.LastOrDefault(rule => string.CompareOrdinal(rule.Time, now) <= 0) ?? eligible.LastOrDefault();
    }
}

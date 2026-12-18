using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MayBi;

internal sealed class SettingsDraft
{
    private static readonly PropertyInfo[] Properties = typeof(Settings).GetProperties()
        .Where(property => property.GetMethod?.IsPublic == true && property.SetMethod?.IsPublic == true).ToArray();
    private static readonly string[] ItemKeys = ["MonitorId", "Id", "Target", "Monitor", "Path"];
    private JsonObject baseline;

    internal SettingsDraft(Settings live)
    {
        baseline = Snapshot(live);
        Working = baseline.Deserialize<Settings>()!;
    }

    internal Settings Working { get; }
    internal bool IsDirty => !JsonNode.DeepEquals(baseline, Snapshot(Working));
    internal int ChangeCount
    {
        get
        {
            var edited = Snapshot(Working);
            return edited.Count(item => !baseline.ContainsKey(item.Key) || !JsonNode.DeepEquals(baseline[item.Key], item.Value))
                + baseline.Count(item => !edited.ContainsKey(item.Key));
        }
    }
    internal bool BackupOnApply { get; private set; }

    internal string[] ChangedKeys() => Snapshot(Working).Where(item => !baseline.ContainsKey(item.Key) || !JsonNode.DeepEquals(baseline[item.Key], item.Value))
        .Select(item => item.Key).ToArray();

    // Puts one edited setting back to its saved value.
    internal void Revert(string key)
    {
        if (Properties.FirstOrDefault(property => property.Name == key) is { } property)
            property.SetValue(Working, property.GetValue(baseline.Deserialize<Settings>()));
    }

    internal void Stage(Settings candidate, bool needsBackup = false)
    {
        CopyValues(candidate, Working);
        BackupOnApply |= needsBackup;
    }

    internal void ResetFrom(Settings live)
    {
        baseline = Snapshot(live);
        CopyValues(baseline.Deserialize<Settings>()!, Working);
        BackupOnApply = false;
    }

    internal void AcceptExplorerStyleDisabled()
    {
        baseline[nameof(Settings.ExplorerStyleEnabled)] = false;
        Working.ExplorerStyleEnabled = false;
    }

    internal void AcceptExplorerReplacementDisabled()
    {
        AcceptExplorerStyleDisabled();
        baseline[nameof(Settings.ExplorerReplacementEnabled)] = false;
        Working.ExplorerReplacementEnabled = false;
    }

    internal bool ApplyTo(Settings live, Action<Settings>? persist = null)
    {
        var edited = Snapshot(Working);
        if (JsonNode.DeepEquals(baseline, edited))
        {
            ResetFrom(live);
            return false;
        }

        var current = Snapshot(live);
        var merged = (JsonObject)current.DeepClone();
        MergeObject(merged, baseline, edited);
        var candidate = merged.Deserialize<Settings>()!;
        candidate.Normalize();
        var committed = Snapshot(candidate);
        var rebased = committed.Deserialize<Settings>()!;

        // Keep the live instance and its untouched values available to existing feature owners.
        // Persistence is the last fallible step before publishing the prepared values.
        persist?.Invoke(candidate);
        CopyValues(candidate, live, current, committed);
        baseline = committed;
        CopyValues(rebased, Working);
        BackupOnApply = false;
        return true;
    }

    private static JsonObject Snapshot(Settings settings) => (JsonObject)JsonSerializer.SerializeToNode(settings)!;

    private static void CopyValues(Settings from, Settings to, JsonObject? before = null, JsonObject? after = null)
    {
        foreach (var property in Properties)
            if (before == null || !JsonNode.DeepEquals(before[property.Name], after![property.Name]))
                property.SetValue(to, property.GetValue(from));
    }

    private static void MergeObject(JsonObject current, JsonObject before, JsonObject after)
    {
        foreach (string key in before.Select(entry => entry.Key))
            if (!after.ContainsKey(key)) current.Remove(key);
        foreach (var (key, edited) in after)
        {
            if (before.TryGetPropertyValue(key, out var original) && JsonNode.DeepEquals(original, edited)) continue;
            current[key] = MergeValue(current[key], original, edited);
        }
    }

    private static JsonNode? MergeValue(JsonNode? live, JsonNode? before, JsonNode? after)
    {
        if (live is JsonObject current && before is JsonObject original && after is JsonObject edited)
        {
            var merged = (JsonObject)current.DeepClone();
            MergeObject(merged, original, edited);
            return merged;
        }
        if (live is JsonArray currentList && before is JsonArray originalList && after is JsonArray editedList)
        {
            // Profiles, widgets and shortcuts are keyed settings even when stored as arrays.
            // Resolve each item independently so a concurrent edit on another display or
            // another option in the same profile survives an Apply from Settings.
            foreach (string key in ItemKeys)
                if (Index(currentList, key) is { } liveItems && Index(originalList, key) is { } beforeItems && Index(editedList, key) is { } afterItems)
                    return MergeItems(liveItems, beforeItems, afterItems);
        }
        return after?.DeepClone();
    }

    private static Dictionary<string, JsonObject>? Index(JsonArray array, string key)
    {
        var items = new Dictionary<string, JsonObject>(key == "Id" ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);
        foreach (var node in array)
        {
            if (node is not JsonObject item || item[key] is not JsonValue value || !value.TryGetValue<string>(out var id) ||
                string.IsNullOrEmpty(id)) return null;
            if(key=="Target")id=item["AppId"] is JsonValue appId&&appId.TryGetValue<string>(out var app)?"app:"+app:"target:"+id.Trim();
            if(!items.TryAdd(id,item))return null;
        }
        return items;
    }

    private static JsonArray MergeItems(Dictionary<string, JsonObject> live, Dictionary<string, JsonObject> before,
        Dictionary<string, JsonObject> after)
    {
        var merged = new Dictionary<string, JsonObject>(live, live.Comparer);
        foreach (string id in before.Keys)
            if (!after.ContainsKey(id)) merged.Remove(id);
        foreach (var (id, edited) in after)
        {
            before.TryGetValue(id, out var original);
            if (JsonNode.DeepEquals(original, edited)) continue;
            merged[id] = (JsonObject)MergeValue(live.GetValueOrDefault(id), original, edited)!;
        }

        bool reordered = !before.Keys.Where(after.ContainsKey)
            .SequenceEqual(after.Keys.Where(before.ContainsKey), before.Comparer);
        var order = (reordered ? after.Keys : live.Keys).Where(merged.ContainsKey).ToList();
        string[] draftOrder = after.Keys.ToArray();
        for (int i = draftOrder.Length - 1; i >= 0; i--)
        {
            string id = draftOrder[i];
            if (!merged.ContainsKey(id) || order.Contains(id, merged.Comparer)) continue;
            int next = i + 1 < draftOrder.Length ? order.FindIndex(item => merged.Comparer.Equals(item, draftOrder[i + 1])) : -1;
            order.Insert(next < 0 ? order.Count : next, id);
        }
        var result = new JsonArray();
        foreach (string id in order.Concat(merged.Keys.Where(id => !order.Contains(id, merged.Comparer))))
            result.Add(merged[id].DeepClone());
        return result;
    }
}

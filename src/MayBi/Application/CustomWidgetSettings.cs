using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

public sealed class CustomWidgetDefinition
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public List<string> Blocks { get; set; } = ["clock", "cpu", "ram"];
    public string Tint { get; set; } = "Neutral";
    public int Width { get; set; } = 220;
    public string HeaderIcon { get; set; } = "";
    public bool MetricFill { get; set; }
    public bool AnimateFill { get; set; } = true;
    public string ClickAction { get; set; } = "";
    public bool Compact { get; set; }
    public string Style { get; set; } = "Standard";
    // Empty: the card follows the panel theme as before. Otherwise one of WidgetLook.Backgrounds,
    // and the text takes TextColor, one of WidgetLook.TextColors.
    public string Background { get; set; } = "";
    public string TextColor { get; set; } = "White";
    public bool Enabled { get; set; } = true;
    public bool AutoHide { get; set; } = true;
    public string Presentation { get; set; } = "Fill";
    public string ShowWhen { get; set; } = "Always";
    public bool ShowLabels { get; set; } = true;
    public MonitoringPinPosition Position { get; set; } = new() { X = .85, Y = .25 };
}

internal static class CustomWidgetCatalog
{
    internal static readonly (string Id, string Caption, string Icon)[] Blocks = [
        ("clock", "Clock", "clock"), ("cpu", "CPU", "settings-cpu"), ("ram", "Memory", "settings-ram"),
        ("gpu", "GPU", "settings-gpu"), ("network", "Network", "settings-network"), ("disk", "Disk space", "settings-diskSpace"),
        ("disk-activity", "Disk activity", "settings-diskPulse"), ("upload","Upload","send"), ("focus", "Focus countdown", "timer"), ("quick", "Quick access", "nav-launch"),
        ("date","Date","clock"),("battery","Battery","battery"),("uptime","System uptime","clock"),
        ("event","Next calendar event","calendar"),("weather","Weather","weather"),("calendar-count","Upcoming events","calendar"),
        ("bigdate","Large date and time","clock"),("music","Music player","play"),("tasks","To-do list","notes"),("brightness","Brightness slider","sun")];
    // Blocks that fill the card with their own layout instead of an icon, label and value row.
    internal static bool IsHero(string id)=>id is "bigdate" or "music" or "tasks" or "brightness";
    internal static readonly (string Id,string Caption)[] Actions=[("","No action"),("quick-access","Quick access"),("tools-record","Screen recording"),("tools-note","Floating note"),("tools-event","Until an event"),("tools-phone","Phone transfer")];
    internal static readonly string[] Tints = ["Neutral", "Green", "Amber", "Violet", "Blue", "Rose"];
    internal static List<string> NormalizeBlocks(IEnumerable<string>? blocks) => (blocks ?? Array.Empty<string>())
        .Where(b => Blocks.Any(x => x.Id == b)).Distinct(StringComparer.Ordinal).Take(4).ToList();
    internal static MayFinderEdgeDemand Demand(IEnumerable<CustomWidgetDefinition> cards, Func<CustomWidgetDefinition, bool>? visible = null) => cards.Where(c => c.Enabled && (visible == null || visible(c)))
        .SelectMany(c => c.Blocks).Aggregate(MayFinderEdgeDemand.None, (d, block) => d | (block switch
        {
            "cpu" => MayFinderEdgeDemand.Cpu, "ram" => MayFinderEdgeDemand.Ram, "gpu" => MayFinderEdgeDemand.Gpu,
            "network" or "upload" => MayFinderEdgeDemand.Network, "disk" => MayFinderEdgeDemand.Disk, "disk-activity"=>MayFinderEdgeDemand.DiskActivity, _ => MayFinderEdgeDemand.None
        }));
}

public sealed partial class Settings
{
    public List<CustomWidgetDefinition> CustomIslandWidgets { get; set; } = [];
    private void NormalizeCustomWidgets()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        CustomIslandWidgets = (CustomIslandWidgets ?? []).Where(c => c != null).Take(12).ToList();
        foreach (var card in CustomIslandWidgets)
        {
            if (!Guid.TryParseExact(card.Id, "N", out _) || !ids.Add(card.Id))
            { card.Id = Guid.NewGuid().ToString("N"); ids.Add(card.Id); }
            card.Name = (card.Name ?? "").Trim(); if (card.Name.Length > 60) card.Name = card.Name[..60];
            card.Blocks = CustomWidgetCatalog.NormalizeBlocks(card.Blocks); if (card.Blocks.Count == 0) card.Blocks.Add("clock");
            card.Width = Math.Clamp(card.Width, 160, 340);
            if(!FunctionIconCatalog.Icons.Any(x=>x.Id==card.HeaderIcon))card.HeaderIcon="";
            if(!CustomWidgetCatalog.Actions.Any(x=>x.Id==card.ClickAction))card.ClickAction="";
            if (!CustomWidgetCatalog.Tints.Contains(card.Tint)) card.Tint = "Neutral";
            card.Style=WidgetPresentation.CustomStyle(card.Style);
            if(!WidgetLook.Backgrounds.Contains(card.Background))card.Background="";
            if(!WidgetLook.TextColors.Contains(card.TextColor))card.TextColor="White";
            card.Presentation=WidgetPresentation.Meter(card.Presentation);card.ShowWhen=WidgetPresentation.DesktopMode(card.ShowWhen);
            card.Position ??= new(); card.Position.Monitor ??= "";
            card.Position.X = double.IsFinite(card.Position.X) ? Math.Clamp(card.Position.X, 0, 1) : .85;
            card.Position.Y = double.IsFinite(card.Position.Y) ? Math.Clamp(card.Position.Y, 0, 1) : .25;
        }
    }
}

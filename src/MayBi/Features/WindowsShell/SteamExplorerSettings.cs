using System;

namespace MayBi;

public sealed partial class Settings
{
    public bool SteamExplorerEnabled { get; set; }
    public string SteamExplorerLayout { get; set; } = "steam";
    public string SteamExplorerPosition { get; set; } = "aboveThisPC";
    public string SteamExplorerIconStyle { get; set; } = "icon";
    public string SteamExplorerNavigationIcon { get; set; } = "";
    public string SteamExplorerGamesName { get; set; } = "";
    public string SteamExplorerExcludedAppIds { get; set; } = "228980";
    public bool SteamExplorerShowRecent { get; set; } = true;
    public int SteamExplorerRecentDays { get; set; } = 30;
    public bool SteamExplorerShowNeverPlayed { get; set; } = true;
    public bool SteamExplorerShowStale { get; set; } = true;
    public int SteamExplorerStaleMonths { get; set; } = 6;
    public bool SteamExplorerShowBiggest { get; set; } = true;
    public int SteamExplorerBiggestCount { get; set; } = 10;
    public bool SteamExplorerShowUpdates { get; set; } = true;
    public bool SteamExplorerCleanupOnDisable { get; set; } = true;

    internal void NormalizeSteamExplorerSettings()
    {
        var options = SteamExplorerOptions.FromSettings(this);
        SteamExplorerLayout = options.Layout;
        SteamExplorerPosition = options.Position;
        SteamExplorerIconStyle = options.IconStyle;
        SteamExplorerNavigationIcon = options.NavigationIcon;
        SteamExplorerGamesName = options.GamesName;
        SteamExplorerExcludedAppIds = options.ExcludedAppIds;
        SteamExplorerRecentDays = options.RecentDays;
        SteamExplorerStaleMonths = options.StaleMonths;
        SteamExplorerBiggestCount = options.BiggestCount;
    }
}

internal sealed record SteamExplorerOptions(string Layout, string Position, string IconStyle,
    string NavigationIcon, string GamesName, string ExcludedAppIds, bool ShowRecent, int RecentDays,
    bool ShowNeverPlayed, bool ShowStale, int StaleMonths, bool ShowBiggest, int BiggestCount,
    bool ShowUpdates)
{
    internal static SteamExplorerOptions FromSettings(Settings source) => new(
        source.SteamExplorerLayout is "games" ? "games" : "steam",
        source.SteamExplorerPosition is "top" or "bottom" ? source.SteamExplorerPosition : "aboveThisPC",
        source.SteamExplorerIconStyle is "cover" ? "cover" : "icon",
        Limit(source.SteamExplorerNavigationIcon, 260),
        Limit(source.SteamExplorerGamesName, 80),
        Limit(source.SteamExplorerExcludedAppIds, 1024),
        source.SteamExplorerShowRecent, Math.Clamp(source.SteamExplorerRecentDays, 1, 365),
        source.SteamExplorerShowNeverPlayed, source.SteamExplorerShowStale, Math.Clamp(source.SteamExplorerStaleMonths, 1, 120),
        source.SteamExplorerShowBiggest, Math.Clamp(source.SteamExplorerBiggestCount, 1, 100),
        source.SteamExplorerShowUpdates);

    private static string Limit(string? value, int maxLength)
    {
        value = value?.Trim() ?? "";
        return value.Length <= maxLength ? value : value[..maxLength];
    }
}

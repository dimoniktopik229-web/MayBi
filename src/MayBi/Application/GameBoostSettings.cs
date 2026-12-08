using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// Game mode: while a game is in front, MayBi can switch off Windows extras that cost frames.
// Every item is its own switch and is put back exactly as it was when the game ends.
public sealed partial class Settings
{
    // Set by the "Gaming" mode in the settings bar; the boosts below run only while it is on.
    public bool GameBoostEnabled {get;set;}
    public bool GameBoostWindowsGameMode {get;set;}=true;
    public bool GameBoostNoBackgroundRecording {get;set;}=true;
    public bool GameBoostHighPerformancePower {get;set;}=true;
    public bool GameBoostDoNotDisturb {get;set;}=true;
    public bool GameBoostHighPriority {get;set;}=true;
    public bool GameBoostStopMayBiMotion {get;set;}=true;
    public bool GameBoostNoTransparency {get;set;}
    public bool GameBoostNoPointerPrecision {get;set;}
    public bool GameBoostPauseOneDrive {get;set;}
    // These need administrator rights; without them MayBi skips the item and says so.
    public bool GameBoostPauseIndexing {get;set;}
    public bool GameBoostPauseUpdates {get;set;}
    public bool GameBoostTrimStandby {get;set;}
    public bool GameBoostCloseApps {get;set;}
    // Process names (without .exe) closed for the game and opened again afterwards.
    public List<string> GameBoostApps {get;set;}=new();
    // Games (process names) that start game mode on their own, even in a window.
    public List<string> GameBoostGames {get;set;}=new();
    // "Any": any fullscreen game or listed game; "Mine": only the listed games.
    public string GameBoostScope {get;set;}="Any";

    internal void NormalizeGameBoost()
    {
        GameBoostApps=(GameBoostApps??new()).Select(GameBoostPolicy.ProcessName).Where(name=>name.Length>0)
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(32).ToList();
        GameBoostGames=(GameBoostGames??new()).Select(GameBoostPolicy.ProcessName).Where(name=>name.Length>0&&GameBoostPolicy.MayClose(name,null))
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(64).ToList();
        if(GameBoostScope!="Mine")GameBoostScope="Any";
    }
}

internal static class GameBoostPolicy
{
    // "Discord.exe", "C:\...\Discord.exe" and " discord " all mean the process "Discord".
    internal static string ProcessName(string? value)
    {
        string name=(value??"").Trim().Trim('"');
        name=System.IO.Path.GetFileName(name);
        if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))name=name[..^4];
        return name.Length>64||name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())>=0?"":name;
    }

    // MayBi itself, Windows and the game are never closed.
    private static readonly HashSet<string> Protected=new(StringComparer.OrdinalIgnoreCase)
        {"MayBi","explorer","dwm","csrss","winlogon","lsass","services","svchost","System","Idle","ShellExperienceHost","StartMenuExperienceHost","SearchHost","sihost","ctfmon"};
    internal static bool MayClose(string name,string? game)=>name.Length>0&&!Protected.Contains(name)&&!string.Equals(name,game,StringComparison.OrdinalIgnoreCase);

    // Whether the app in front should start game mode.
    internal static bool Starts(Settings s,bool fullscreenGame,string? process)
    {
        bool mine=process!=null&&s.GameBoostGames.Contains(process,StringComparer.OrdinalIgnoreCase);
        return s.GameBoostEnabled&&(mine||s.GameBoostScope!="Mine"&&fullscreenGame);
    }

    internal static IEnumerable<string> Parse(string text)=>text.Split([',',';','\n','\r'],StringSplitOptions.RemoveEmptyEntries).Select(ProcessName).Where(n=>n.Length>0);
}

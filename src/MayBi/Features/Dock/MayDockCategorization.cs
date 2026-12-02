using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MayBi;

public sealed partial class Settings
{
    public Dictionary<string,string> MayDockCategoryOverrides {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    private void NormalizeDockCategories()
    {
        MayDockCategoryOverrides=(MayDockCategoryOverrides??new()).Where(p=>DockPersonalization.ValidId(p.Key)&&MayDockCategorization.Categories.Contains(p.Value))
            .GroupBy(p=>p.Key,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).Take(4096).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.OrdinalIgnoreCase);
    }
}

internal static class MayDockCategorization
{
    internal static readonly string[] Categories=["Games","Applications","Utilities","System","Other"];
    private sealed record Index(HashSet<ulong> Games,HashSet<ulong> Apps);
    private static readonly Lazy<Index> catalog=new(ReadIndex);
    private static readonly Lazy<Task> warmup=new(()=>Task.Run(()=>{_ = catalog.Value;}));
    private static readonly ConcurrentDictionary<string,string> resolved=new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string,string> known=Known();
    private static Dictionary<string,string> Known()
    {
        var result=new Dictionary<string,string>(StringComparer.Ordinal);
        void Add(string category,string names){foreach(var title in names.Split('|'))result[Key(title)]=category;}
        Add("Games","World of Tanks|Мир танков|World of Tanks Blitz|Tanks Blitz|Valheim|Counter-Strike 2|Counter Strike 2|CS2|Counter-Strike Global Offensive|Dota 2|Cyberpunk 2077|Grand Theft Auto V|GTA V|GTA 5|GTA Online|Minecraft|Roblox|Fortnite|Apex Legends|PUBG Battlegrounds|Valorant|Overwatch 2|War Thunder|World of Warships|Мир кораблей|League of Legends|Honkai Star Rail|Genshin Impact|Zenless Zone Zero|The Witcher 3|Assassin's Creed|Assassin's Creed Black Flag|Assassin's Creed Black Flag Resynced|Red Dead Redemption 2|Elden Ring|Baldur's Gate 3|Stardew Valley|Terraria|Rust|DayZ|ARK Survival Ascended|Hogwarts Legacy|Rocket League|Dead by Daylight|Warframe|Path of Exile|Escape from Tarkov|Among Us|Satisfactory|Factorio|The Sims 4|Euro Truck Simulator 2|American Truck Simulator|Need for Speed|Forza Horizon 5|Mafia|Battlefield|Call of Duty|Half-Life|Portal 2|Left 4 Dead 2|Team Fortress 2|Fallout 4|Skyrim|Death Stranding|The Last of Us|Hades|Hollow Knight|Geometry Dash|Clash of Clans|Crossout|StarCraft II|Diablo IV|Diablo III|Lost Ark|Destiny 2|No Man's Sky|The Forest|Sons Of The Forest|Raft|Deep Rock Galactic|Helldivers 2|Palworld|Phasmophobia");
        Add("Applications","ChatGPT|Codex|OpenAI Codex|Claude|Hermes|TRAE|Cursor|Visual Studio Code|Visual Studio|Steam|Steam Client|Steam Client Bootstrapper|Epic Games Launcher|GOG Galaxy|EA App|Origin|Battle.net|Ubisoft Connect|Wargaming Game Center|Lesta Game Center|Xbox|Discord|Telegram|Ayugram|WhatsApp|Skype|Signal|Firefox|Mozilla Firefox|Google Chrome|Chrome|Microsoft Edge|Opera|Opera GX|Brave|Vivaldi|Thunderbird|Outlook|Microsoft Word|Microsoft Excel|Microsoft PowerPoint|Office|Microsoft 365|LibreOffice|Notion|Obsidian|Spotify|Apple Music|VLC|VLC Media Player|PotPlayer|AIMP|foobar2000|OBS Studio|Blender|GIMP|Inkscape|Krita|Adobe Photoshop|Adobe Premiere Pro|DaVinci Resolve|Figma|Canva|Audacity|FL Studio|Reaper|7-Zip File Manager|qBittorrent|Zoom|Microsoft Teams|OneNote|GitHub Desktop|Android Studio|Unity Hub|Unreal Engine|Python|Docker Desktop|Postman|Everything|FileZilla|Razer Synapse|Logitech G Hub|iCUE|SteelSeries GG|Wallpaper Engine");
        Add("System","Windows settings|Settings|Параметры|Настройки Windows|File Explorer|Explorer|Проводник|This PC|Этот компьютер|Recycle bin|Корзина|Control Panel|Панель управления|Task Manager|Диспетчер задач|Device Manager|Диспетчер устройств|Computer Management|Управление компьютером|Windows Security|Безопасность Windows|Windows Defender|Microsoft Defender|Windows Update|Центр обновления Windows|Windows Terminal|Command Prompt|Командная строка|PowerShell|Windows PowerShell|Registry Editor|Редактор реестра|Event Viewer|Просмотр событий|Task Scheduler|Планировщик заданий|Disk Management|Управление дисками|Resource Monitor|Монитор ресурсов|Performance Monitor|Disk Cleanup|Очистка диска|System Information|Сведения о системе|Settings Reset|Windows Tools|Windows Accessories|Windows Administrative Tools|Windows Memory Diagnostic|Narrator|Magnifier|Экранная лупа|On-Screen Keyboard|Экранная клавиатура|Windows Backup|Remote Desktop Connection|Calculator|Калькулятор|Notepad|Блокнот|Paint|Snipping Tool|Ножницы|Character Map|Таблица символов|Microsoft Store|Windows Store");
        Add("Utilities","MyDockFinder|MayBi|MayDock|Seelen UI|PowerToys|Microsoft PowerToys|ShareX|HWiNFO|HWiNFO64|AIDA64|CPU-Z|GPU-Z|MSI Afterburner|RivaTuner Statistics Server|RTSS|Fan Control|FanControl|ASUS Armoury Crate|Armoury Crate|ASUS DriverHub|ASUS AI Suite|NVIDIA App|NVIDIA Control Panel|AMD Software|AMD Software Adrenalin Edition|Realtek Audio Console|Thermalright|TRCC|Thermalright Control Center|Bluetooth Command Line Tools|7-Zip|WinRAR|WinZip|Rufus|CrystalDiskInfo|CrystalDiskMark|DiskGenius|TreeSize|WizTree|Process Explorer|Autoruns|Process Monitor|Sysinternals|Cheat Engine|Everything Search|EarTrumpet|FxSound|Revo Uninstaller|CCleaner|Bitwarden|KeePass|Malwarebytes|NordVPN|Cloudflare WARP|OpenVPN|WireGuard|Tailscale|Rainmeter|DisplayFusion|Twinkle Tray|Monitorian|Ditto|AutoHotkey");
        return result;
    }
    internal static string Key(string value)
    {
        if(string.IsNullOrEmpty(value))return "";
        try
        {
            var text=value.Normalize(NormalizationForm.FormKC);var key=new StringBuilder(Math.Min(180,text.Length));
            foreach(var c in text)if(char.IsLetterOrDigit(c)){if(key.Length>=180)return "";key.Append(char.ToUpperInvariant(c));}
            return key.ToString();
        }
        catch(ArgumentException){return "";}
    }
    private static ulong Hash(ReadOnlySpan<char> value)
    {
        unchecked{ulong hash=14695981039346656037UL;foreach(char c in value){hash^=c;hash*=1099511628211UL;}return hash;}
    }
    private static Index ReadIndex()
    {
        var games=new HashSet<ulong>();var apps=new HashSet<ulong>();
        using var raw=typeof(MayDockCategorization).Assembly.GetManifestResourceStream("MayBi.MayDockCategories");
        if(raw==null)return new(games,apps);
        using var data=new GZipStream(raw,CompressionMode.Decompress);using var reader=new StreamReader(data,Encoding.UTF8);
        while(reader.ReadLine() is {} line)
        {
            if(line.Length<4||line[1]!='\t')continue;var hash=Hash(line.AsSpan(2));
            if(line[0]=='G')games.Add(hash);else if(line[0]=='A')apps.Add(hash);
        }
        return new(games,apps);
    }
    internal static (int Apps,int Games) IndexCounts => (catalog.Value.Apps.Count,catalog.Value.Games.Count);
    internal static bool IsReady=>catalog.IsValueCreated;
    // The first All/category view can warm the compact global index on a
    // worker instead of decompressing 186k names during a WPF click handler.
    internal static Task PrepareAsync()=>catalog.IsValueCreated?Task.CompletedTask:warmup.Value;
    internal static IReadOnlyList<Shortcut> Sort(IEnumerable<Shortcut> source,Settings? settings=null)
        =>source.Select(app=>(App:app,Category:Category(app,settings))).OrderBy(x=>Array.IndexOf(Categories,x.Category)).ThenBy(x=>x.App.Name,StringComparer.CurrentCultureIgnoreCase).Select(x=>x.App).ToArray();
    internal static string Category(Shortcut item,Settings? settings=null)
    {
        settings??=App.Current?.Settings;string id=DockPinPolicy.Identity(item);
        if(settings?.MayDockCategoryOverrides.TryGetValue(id,out var category)==true&&Categories.Contains(category))return category;
        return resolved.GetOrAdd(id+"\0"+item.Name,_=>Classify(item));
    }
    private static string Classify(Shortcut item)
    {
        var key=Key(item.Name);if(known.TryGetValue(key,out var category))return category;
        string target=item.Target??"",path=Environment.ExpandEnvironmentVariables(target),lower=path.ToLowerInvariant();
        if(lower.StartsWith("ms-settings:")||lower.Equals("explorer.exe")||lower.Contains(@"\administrative tools\")||lower.Contains(@"\windows tools\")||lower.Contains(@"\accessibility\"))return "System";
        if(item.AppId is {} appId&&(appId.Contains("SecHealthUI",StringComparison.OrdinalIgnoreCase)||appId.Contains("WindowsTerminal",StringComparison.OrdinalIgnoreCase)||appId.Contains("immersivecontrolpanel",StringComparison.OrdinalIgnoreCase)))return "System";
        string simple=Regex.Replace(item.Name,@"\s*\((?:x86|x64|32[- ]?bit|64[- ]?bit|arm64)(?:\s+[^)]*)?\)\s*$","",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        var simpler=Key(simple);if(known.TryGetValue(simpler,out category))return category;
        if(lower.Contains(@"\steamapps\common\")||lower.Contains(@"\epic games\")&&!lower.Contains("launcher")||lower.Contains(@"\gog games\")||lower.Contains(@"\games\")&&!lower.EndsWith("launcher.lnk"))return "Games";
        if(lower.StartsWith("steam://rungameid/")||LocalSteamShortcut(path))return "Games";
        var db=catalog.Value;ulong hash=Hash(key),baseHash=Hash(simpler);
        // An exact package name wins over an ambiguous same-name game unless
        // the shortcut itself is a game launch location or a known title.
        if(db.Apps.Contains(hash)||db.Apps.Contains(baseHash))return "Applications";
        if(key.Length>=3&&(db.Games.Contains(hash)||db.Games.Contains(baseHash)))return "Games";
        if(item.AppId!=null)return "Applications";
        return "Other";
    }
    private static bool LocalSteamShortcut(string path)
    {
        try
        {
            if(!Path.GetExtension(path).Equals(".url",StringComparison.OrdinalIgnoreCase)||!MayDockLibraryIcons.Local(path)||!File.Exists(path)||new FileInfo(path).Length>65536)return false;
            foreach(var line in File.ReadLines(path))if(line.TrimStart().StartsWith("URL=steam://rungameid/",StringComparison.OrdinalIgnoreCase))return true;
        }
        catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
        return false;
    }
}

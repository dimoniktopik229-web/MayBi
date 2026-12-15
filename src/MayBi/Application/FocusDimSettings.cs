using System;
using System.Linq;
using System.Windows.Media;

namespace MayBi;

// Focus dimming: everything except the active window fades into a soft shade, so only the
// window you work in stays bright. It can be switched on by hand (shortcut, the Focus page on
// the island, Settings) or follow focus sessions. It steps aside in games and full-screen apps.
public sealed partial class Settings
{
    // On by hand: dims until it is switched off again.
    public bool FocusDimEnabled {get;set;}
    // Also dims on its own while a focus session (the work part, not the break) is running.
    public bool FocusDimWithTimer {get;set;}
    // How dark the shade is, 10–90 %.
    public int FocusDimStrength {get;set;}=55;
    // One of Settings.FocusDimStyles: Black, Graphite, Night, Warm or Accent.
    public string FocusDimStyle {get;set;}="Black";
    // How long the shade takes to move to the newly active window, 0–800 ms.
    public int FocusDimFadeMs {get;set;}=260;
    // Dims the other displays too; otherwise only the display with the active window.
    public bool FocusDimAllDisplays {get;set;}=true;
    public bool FocusDimPauseGames {get;set;}=true;
    public bool FocusDimPauseFullscreen {get;set;}=true;
    // Keeps the shade out of screenshots, recordings and screen sharing.
    public bool FocusDimHideFromCapture {get;set;}
    public bool FocusDimHotkeyEnabled {get;set;}=true;
    public string FocusDimHotkeyModifiers {get;set;}="Ctrl+Alt";
    public string FocusDimHotkeyKey {get;set;}="F";

    internal static readonly string[] FocusDimStyles=["Black","Graphite","Night","Warm","Accent"];

    internal void NormalizeFocusDim()
    {
        FocusDimStrength=Math.Clamp(FocusDimStrength,10,90);
        FocusDimFadeMs=Math.Clamp(FocusDimFadeMs,0,800);
        if(Array.IndexOf(FocusDimStyles,FocusDimStyle)<0)FocusDimStyle="Black";
        if(FocusDimHotkeyModifiers is not ("Ctrl+Alt" or "Ctrl+Shift" or "Alt+Shift"))FocusDimHotkeyModifiers="Ctrl+Alt";
        if(FocusDimHotkeyKey is not {Length:1}||FocusDimHotkeyKey[0]<'A'||FocusDimHotkeyKey[0]>'Z')FocusDimHotkeyKey="F";
    }
}

// The rules behind focus dimming, kept apart from the windows so the self-tests can check them.
internal static class FocusDimPolicy
{
    internal static readonly (string Id,string Title)[] StyleTitles=
        [("Black","Black"),("Graphite","Graphite"),("Night","Night blue"),("Warm","Warm"),("Accent","Accent color")];

    // The shade's color. Accent is the accent pressed down to a deep tone, so it tints without glowing.
    internal static Color ShadeColor(string style,Color accent)=>style switch
    {
        "Graphite"=>Color.FromRgb(0x16,0x18,0x1D),
        "Night"=>Color.FromRgb(0x06,0x0B,0x24),
        "Warm"=>Color.FromRgb(0x1C,0x10,0x06),
        "Accent"=>Color.FromRgb((byte)(accent.R*.22),(byte)(accent.G*.22),(byte)(accent.B*.22)),
        _=>Colors.Black
    };

    // Layered-window alpha (0–255) for a strength in percent.
    internal static byte Alpha(int strength)=>(byte)Math.Round(Math.Clamp(strength,0,100)*2.55);

    // Is a focus session in its work part right now?
    internal static bool FocusWork(Countdown focus,DateTimeOffset now)=>focus.Running&&focus.Phase=="work"&&focus.Remaining(now)>0;

    // Should the shade be shown at all? snoozedRun is the focus session the person switched dimming off in.
    internal static bool Wanted(Settings s,Countdown focus,Guid? snoozedRun,DateTimeOffset now)
        =>s.FocusDimEnabled||(s.FocusDimWithTimer&&FocusWork(focus,now)&&focus.RunId!=snoozedRun);

    // Why the shade is hidden now: Game, Fullscreen, or "" when it may show.
    internal static string PauseReason(Settings s,bool game,bool fullscreen)
        =>s.FocusDimPauseGames&&game?"Game":s.FocusDimPauseFullscreen&&fullscreen?"Fullscreen":"";

    // Windows of the shell keep the shade where it was (Start, Alt+Tab, the taskbar), the desktop clears it.
    internal static FocusTargetKind Classify(string windowClass)=>windowClass switch
    {
        "Progman" or "WorkerW"=>FocusTargetKind.Desktop,
        "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow" or "MultitaskingViewFrame"
            or "TaskListThumbnailWnd" or "ForegroundStaging" or "NotifyIconOverflowWindow" or "TopLevelWindowForOverflowXamlIsland" or "#32768"
            or "TaskSwitcherWnd" or "Shell_InputSwitchTopLevelWindow"=>FocusTargetKind.Hold,
        _=>FocusTargetKind.Window
    };

    // Fade length, shortened to nothing when Windows or MayBi turn animations off.
    internal static int FadeMs(Settings s,bool motion)=>motion&&!s.ReduceMotion?s.FocusDimFadeMs:0;

    internal static string[] SettingNames()=>typeof(Settings).GetProperties()
        .Where(property=>property.Name.StartsWith("FocusDim",StringComparison.Ordinal)&&property.CanWrite).Select(property=>property.Name).ToArray();
}

internal enum FocusTargetKind{Window,Desktop,Hold}

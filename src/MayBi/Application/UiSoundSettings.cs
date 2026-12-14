using System;
using System.Linq;

namespace MayBi;

// Short interface sounds for MayBi's own buttons and switches, island notifications and MayDock.
// Off by default. One pack gives the character; each sound can be switched off on its own.
public sealed partial class Settings
{
    public bool UiSoundsEnabled {get;set;}
    // One of UiSoundPacks.All.
    public string UiSoundPack {get;set;}="Soft";
    // 0–100 %, on top of the Windows volume.
    public int UiSoundVolume {get;set;}=45;
    public bool UiSoundClick {get;set;}=true;
    public bool UiSoundToggle {get;set;}=true;
    public bool UiSoundNotification {get;set;}=true;
    public bool UiSoundDockLaunch {get;set;}=true;
    public bool UiSoundDockSwitch {get;set;}=true;
    // Stay silent during notification quiet hours.
    public bool UiSoundFollowQuiet {get;set;}=true;
    // Stay silent while a game runs or Gaming mode is on.
    public bool UiSoundPauseGames {get;set;}=true;

    internal void NormalizeUiSounds()
    {
        if(!UiSoundPacks.All.Any(pack=>pack.Id==UiSoundPack))UiSoundPack="Soft";
        UiSoundVolume=Math.Clamp(UiSoundVolume,0,100);
    }
}

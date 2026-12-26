using System;
using System.Collections.Generic;

namespace MayBi;

public sealed partial class Settings
{
    // New installs start without desktop notes (see default-preferences.json); a saved profile keeps its value.
    public bool FloatingNoteEnabled {get;set;}=true;
    public bool FloatingNoteAutoHide {get;set;}
    public bool FloatingNoteSnapToGrid {get;set;}=true;
    public FloatingNoteZonePreferences FloatingNoteZone {get;set;}=new();
    public bool MusicDuckingEnabled {get;set;}
    public int MusicDuckingPercent {get;set;}=25;
    public int MusicDuckingTransitionMs {get;set;}=350;
    public List<string> MusicDuckingApps {get;set;}=[];
    public int PhoneTransferExpiryMinutes {get;set;}=15;
    internal void NormalizeDesktopTools()
    {
        FloatingNoteZone=FloatingNoteZonePlacement.Normalize(FloatingNoteZone);
        MusicDuckingPercent=Math.Clamp(MusicDuckingPercent,0,100);
        MusicDuckingTransitionMs=Math.Clamp(MusicDuckingTransitionMs,100,3000);
        MusicDuckingApps??=[];
        PhoneTransferExpiryMinutes=Math.Clamp(PhoneTransferExpiryMinutes,1,60);
    }
}

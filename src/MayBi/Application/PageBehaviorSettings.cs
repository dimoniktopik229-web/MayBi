using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// Behaviour behind the approved settings pages "Position and size", "Show and hide"
// and "Island pet". Every default leaves an existing setup exactly as it was.
public sealed partial class Settings
{
    // Forced hiding: "Off", "Media" (the kinds below) or "Fullscreen" (any fullscreen window).
    public string ForcedHideMode {get;set;}="Off";
    // Comma separated ids from ForcedHidePolicy.Kinds, used while the mode is "Media".
    public string ForcedHideKinds {get;set;}="FullscreenVideo,Games";
    // Programs the island always tucks away over: full .exe paths or bare file names.
    public List<string> HideOverApps {get;set;}=new();
    // What happens while forced hiding is at work; none of it matters while the mode is "Off".
    // False leaves the dock, MayFinder and capsules in place and tucks only the island.
    public bool ForcedHideSurfaces {get;set;}=true;
    // Comma separated ids from ForcedHidePolicy.PassKinds: these arrive at once, the rest wait.
    public string ForcedHidePass {get;set;}="Calls,Alarms,Important";
    // Names that make a mirrored alert important when they appear in its title.
    public List<string> ImportantPeople {get;set;}=new();
    public bool PetSleepEnabled {get;set;}
    public string PetSleepStart {get;set;}="23:00";
    public string PetSleepEnd {get;set;}="07:00";

    internal void NormalizePageBehaviors()
    {
        if(ForcedHideMode is not ("Off" or "Media" or "Fullscreen"))ForcedHideMode="Off";
        ForcedHideKinds=ForcedHidePolicy.JoinKinds(ForcedHidePolicy.ParseKinds(ForcedHideKinds));
        HideOverApps=(HideOverApps??new()).Where(item=>!string.IsNullOrWhiteSpace(item)&&item.Length<=1024)
            .Select(item=>item.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Take(40).ToList();
        ForcedHidePass=ForcedHidePolicy.JoinPass(ForcedHidePolicy.ParsePass(ForcedHidePass));
        ImportantPeople=(ImportantPeople??new()).Where(item=>!string.IsNullOrWhiteSpace(item))
            .Select(item=>item.Trim()).Where(item=>item.Length is >=2 and <=80).Distinct(StringComparer.OrdinalIgnoreCase).Take(40).ToList();
        if(!LocalRulePolicy.Time(PetSleepStart,out _))PetSleepStart="23:00";
        if(!LocalRulePolicy.Time(PetSleepEnd,out _))PetSleepEnd="07:00";
    }

    // The island shape tiles. They are a view over settings that already exist, so an
    // imported profile or an old setup shows the right tile without a migration.
    internal string GetIslandShape()=>AlwaysTucked?"Strip":Preset=="Mac"?"Drop":"Pill";
    internal void SetIslandShape(string shape)
    {
        if(shape is not ("Pill" or "Drop" or "Strip")||shape==GetIslandShape())return;
        AlwaysTucked=shape=="Strip";
        if(shape=="Strip"){if(TuckEdge<3)TuckEdge=6;return;}
        Preset=shape=="Drop"?"Mac":"iPhone";
        if(shape=="Drop"&&DockEdge=="Floating")DockEdge="Top";
        if(shape=="Pill"&&Top<8)Top=8;
    }

    // "Random look" in the pet's wardrobe: always changes something the person can see.
    internal void RandomizePetLook(Random random)
    {
        if(PetCharacter=="Spark")
        {
            var choices=SparkAccessories.Ids.Where(id=>!PetSparkAccessories||PetSparkAccessoryMode!="Manual"||id!=PetSparkAccessory).ToArray();
            PetSparkAccessories=true;PetSparkAccessoryMode="Manual";PetSparkAccessory=choices[random.Next(choices.Length)];
            return;
        }
        PetEditorHat=!PetEditorHat;
        PetEditorMood=random.Next(2)==0?"Calm":"Happy";
    }
}

internal static class PetSleepPolicy
{
    internal static bool Asleep(Settings s,DateTime local)
    {
        if(!s.PetSleepEnabled||!LocalRulePolicy.Time(s.PetSleepStart,out var start)||!LocalRulePolicy.Time(s.PetSleepEnd,out var end))return false;
        var time=local.TimeOfDay;
        // A night usually crosses midnight; equal times mean no sleeping hours at all.
        return start<end?time>=start&&time<end:start>end&&(time>=start||time<end);
    }
}

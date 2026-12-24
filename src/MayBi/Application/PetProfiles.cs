using System;
using System.Collections.Generic;

namespace MayBi;

public sealed record PetPreferenceProfile
{
    public string BodyColor {get;init;}="#23262D";
    public bool Hat {get;init;}
    public string Mood {get;init;}="Calm";
    public bool ReduceMotion {get;init;}
    public bool Reactions {get;init;}=true;
    public bool RareReactions {get;init;}=true;
    public int Chance {get;init;}=15;
    public int CooldownSeconds {get;init;}=90;
    public string TimerAppearance {get;init;}="Auto";

    internal PetPreferenceProfile Normalize(string id)=>this with
    {
        BodyColor=Settings.ValidPetBodyColor(BodyColor)?BodyColor:"#23262D",
        Mood=Mood is "Calm" or "Happy"||id=="Spark"&&Mood=="Curious"?Mood:"Calm",
        Chance=Math.Clamp(Chance,0,100),
        CooldownSeconds=Math.Clamp(CooldownSeconds,10,600),
        TimerAppearance=TimerAppearance is "Liquid" or "Spring" or "Quiet"?TimerAppearance:"Auto"
    };
}

public sealed partial class Settings
{
    // The active pet keeps the original scalar preferences for compatibility.
    // Only inactive profiles need a snapshot when the person switches pets.
    public Dictionary<string,PetPreferenceProfile> PetProfiles {get;set;}=new(StringComparer.Ordinal);
    public bool PetSparkFollowPointer {get;set;}=true;
    public bool PetSparkIdleMotion {get;set;}=true;

    private void NormalizePetProfiles()
    {
        if(System.Array.IndexOf(SparkWeathers.Often,PetScreenWeatherOften)<0)PetScreenWeatherOften="Sometimes";
        var profiles=new Dictionary<string,PetPreferenceProfile>(StringComparer.Ordinal);
        if(PetProfiles!=null)
            foreach(var id in PetCharacters.Ids)
                if(id!=PetCharacter&&PetProfiles.TryGetValue(id,out var stored)&&stored!=null)profiles[id]=stored.Normalize(id);
        PetProfiles=profiles;
    }

    internal void SelectPetCharacter(string selected)
    {
        string next=PetCharacters.Normalize(selected),previous=PetCharacters.Normalize(PetCharacter);
        if(next==previous)return;
        PetProfiles??=new(StringComparer.Ordinal);
        PetProfiles[previous]=new PetPreferenceProfile
        {
            BodyColor=PetBodyColor,Hat=PetEditorHat,Mood=PetEditorMood,ReduceMotion=PetEditorReduceMotion,
            Reactions=PetLiveReactions,RareReactions=PetRareReactions,Chance=PetReactionChance,CooldownSeconds=PetReactionCooldownSeconds,
            TimerAppearance=PowerTimerAppearance
        }.Normalize(previous);
        PetProfiles.Remove(next,out var preferences);
        PetCharacter=next;
        SetPetPreferences(preferences?.Normalize(next)??new());
    }

    internal void ResetCurrentPetPreferences()
    {
        SetPetPreferences(new());
        if(PetCharacter=="Spark"){PetSparkFollowPointer=PetSparkIdleMotion=PetEyesFollowEvents=PetScreenCounts=PetScreenWeather=PetScreenForecast=true;PetScreenWeatherOften="Sometimes";ResetSparkAccessories();}
    }

    internal Settings CopyForPetPreview()
    {
        var copy=(Settings)MemberwiseClone();
        copy.PetProfiles=new(PetProfiles??new(),StringComparer.Ordinal);
        return copy;
    }

    private void SetPetPreferences(PetPreferenceProfile preferences)
    {
        PetBodyColor=preferences.BodyColor;PetEditorHat=preferences.Hat;
        PetEditorMood=preferences.Mood;PetEditorReduceMotion=preferences.ReduceMotion;
        PetLiveReactions=preferences.Reactions;PetRareReactions=preferences.RareReactions;
        PetReactionChance=preferences.Chance;PetReactionCooldownSeconds=preferences.CooldownSeconds;
        PowerTimerAppearance=preferences.TimerAppearance;
    }
}

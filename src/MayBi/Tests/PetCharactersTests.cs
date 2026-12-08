using System;
using System.Linq;
using System.Text.Json;
using System.Windows;

namespace MayBi;

internal static class PetCharactersTests
{
    internal static void Run(Action<string,bool> check)
    {
        check("Pet default is Spark and unknown character normalizes to Spark; the round pet needs an explicit choice",new Settings().PetCharacter=="Spark"&&PetCharacters.Normalize("coin")=="Spark"&&PetCharacters.Normalize(null)=="Spark"&&PetCharacters.Normalize("Orb")=="Orb");
        check("Fresh MayBi profiles select Spark, settings without a pet get Spark and a saved pet is kept",FactoryDefaults.Create().PetCharacter=="Spark"&&JsonSerializer.Deserialize<Settings>("{}")!.PetCharacter=="Spark"&&JsonSerializer.Deserialize<Settings>("{\"PetCharacter\":\"Orb\"}")!.PetCharacter=="Orb");
        foreach(string id in new[]{"Orb","Cat","Ghost"})
        {
            var existing=JsonSerializer.Deserialize<Settings>("{\"PetCharacter\":\""+id+"\",\"PetEditorMood\":\"Happy\",\"PetEditorReduceMotion\":true}")!;
            existing.Normalize();
            check("Loading an existing profile preserves the selected pet and motion: "+id,existing.PetCharacter==id&&existing.PetEditorMood=="Happy"&&existing.PetEditorReduceMotion);
        }
        var profiles=new Settings{PetCharacter="Orb",PetEditorHat=true,PetBodyColor="#A0B0C0",PetLiveReactions=false,PowerTimerAppearance="Quiet"};
        profiles.SelectPetCharacter("Spark");
        bool sparkStartsFresh=!profiles.PetEditorHat&&profiles.PetLiveReactions&&profiles.PowerTimerAppearance=="Auto";
        profiles.PetEditorMood="Curious";profiles.PetSparkFollowPointer=false;profiles.PetReactionChance=27;
        profiles.SelectPetCharacter("Orb");
        var roundTrip=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(profiles))!;roundTrip.Normalize();
        bool orbRestored=roundTrip.PetEditorHat&&roundTrip.PetBodyColor=="#A0B0C0"&&!roundTrip.PetLiveReactions&&roundTrip.PowerTimerAppearance=="Quiet";
        roundTrip.SelectPetCharacter("Spark");roundTrip.Normalize();
        check("Pet switching preserves distinct reactions, palette, motion and timer settings across saves",sparkStartsFresh&&orbRestored&&
            roundTrip.PetEditorMood=="Curious"&&!roundTrip.PetSparkFollowPointer&&roundTrip.PetReactionChance==27);
        var live=new Settings{PetCharacter="Cat",PetEditorMood="Happy",PetEditorReduceMotion=true};
        var draft=new SettingsDraft(live);
        draft.Working.SelectPetCharacter("Spark");
        draft.Working.PetEditorMood="Curious";draft.Working.PetSparkIdleMotion=false;draft.Working.PetSparkFollowPointer=false;
        check("Pet selection and Spark motion stay in the draft until Apply",draft.IsDirty&&live.PetCharacter=="Cat"&&live.PetEditorMood=="Happy"&&live.PetEditorReduceMotion&&live.PetSparkIdleMotion&&live.PetSparkFollowPointer&&live.PetProfiles.Count==0);
        draft.ResetFrom(live);
        check("Discard restores the pet and removes unapplied Spark preferences",!draft.IsDirty&&draft.Working.PetCharacter=="Cat"&&draft.Working.PetEditorMood=="Happy"&&draft.Working.PetEditorReduceMotion&&draft.Working.PetSparkIdleMotion&&draft.Working.PetSparkFollowPointer&&draft.Working.PetProfiles.Count==0);
        draft.Working.SelectPetCharacter("Spark");
        draft.Working.PetEditorMood="Curious";draft.Working.PetSparkIdleMotion=false;draft.Working.PetSparkFollowPointer=false;
        Settings? persisted=null;
        bool applied=draft.ApplyTo(live,saved=>persisted=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(saved)));
        var appliedPet=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(live))!;appliedPet.Normalize();
        bool sparkApplied=applied&&persisted?.PetCharacter=="Spark"&&!draft.IsDirty&&appliedPet.PetCharacter=="Spark"&&appliedPet.PetEditorMood=="Curious"&&!appliedPet.PetEditorReduceMotion&&!appliedPet.PetSparkIdleMotion&&!appliedPet.PetSparkFollowPointer;
        appliedPet.SelectPetCharacter("Ghost");appliedPet.PetEditorMood="Calm";appliedPet.PetEditorReduceMotion=true;
        appliedPet.SelectPetCharacter("Orb");appliedPet.PetEditorMood="Happy";appliedPet.PetEditorReduceMotion=false;
        appliedPet=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(appliedPet))!;appliedPet.Normalize();
        bool profilesRestored=true;
        foreach(var (id,mood,reduced) in new[]{("Cat","Happy",true),("Ghost","Calm",true),("Orb","Happy",false),("Spark","Curious",false)})
        {
            appliedPet.SelectPetCharacter(id);appliedPet.Normalize();
            profilesRestored&=appliedPet.PetEditorMood==mood&&appliedPet.PetEditorReduceMotion==reduced;
        }
        check("Apply persists Spark and restores each character's mood and reduced motion after reload",sparkApplied&&profilesRestored&&!appliedPet.PetSparkIdleMotion&&!appliedPet.PetSparkFollowPointer);
        appliedPet.SelectPetCharacter("Cat");appliedPet.ResetCurrentPetPreferences();appliedPet.SelectPetCharacter("Spark");
        bool catResetKeptSpark=appliedPet.PetEditorMood=="Curious"&&!appliedPet.PetSparkIdleMotion&&!appliedPet.PetSparkFollowPointer;
        appliedPet.ResetCurrentPetPreferences();appliedPet.SelectPetCharacter("Ghost");
        check("Reset this pet preserves other profiles and restores Spark idle and pointer defaults",catResetKeptSpark&&appliedPet.PetSparkIdleMotion&&appliedPet.PetSparkFollowPointer&&appliedPet.PetEditorMood=="Calm"&&appliedPet.PetEditorReduceMotion);
        foreach(string id in PetCharacters.Ids)
        {
            var shape=PetCharacters.ShapeFor(id);
            check("Pet character keeps both original eye centers inside body: "+id,shape.FillContains(new Point(35,41))&&shape.FillContains(new Point(65,41))&&shape.Bounds.Left>=0&&shape.Bounds.Right<=100&&shape.Bounds.Top>=0&&shape.Bounds.Bottom<=100);
        }
        check("Alternate vector silhouettes are cached and frozen",PetCharacters.Cat.IsFrozen&&PetCharacters.Ghost.IsFrozen&&!ReferenceEquals(PetCharacters.Cat,PetCharacters.Ghost));
        var settings=new Settings{PetCharacter="Cat"};settings.NormalizePetCharacter();var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;
        check("Pet character survives preferences serialization without replacing packs",restored.PetCharacter=="Cat"&&restored.PowerTimerAppearance==settings.PowerTimerAppearance);
        var imported=new Settings();CustomizationProfile.Import(CustomizationProfile.Export(settings),imported);
        check("Pet character exports and resets with Island pet",imported.PetCharacter=="Cat"&&PreferenceReset.Categories["IslandPet"].Contains("PetCharacter"));
        var sampler=new PetEventSampler();
        check("Pet CPU scene emits on high edge only",sampler.SampleDesktopSignals(84,0).Count==0&&sampler.SampleDesktopSignals(88,0).SequenceEqual(new[]{PetCue.CpuPeak})&&sampler.SampleDesktopSignals(99,0).Count==0&&sampler.SampleDesktopSignals(74,0).Count==0);
        sampler.SampleDesktopSignals(60,0);
        check("Pet CPU hysteresis rearms only after quiet CPU",sampler.SampleDesktopSignals(86,0).SequenceEqual(new[]{PetCue.CpuPeak})&&sampler.SampleDesktopSignals(double.NaN,0).Count==0);
        check("Idle ball is sampled once per long idle period",sampler.SampleDesktopSignals(50,301).SequenceEqual(new[]{PetCue.IdlePlay})&&sampler.SampleDesktopSignals(50,600).Count==0);
        sampler.SampleDesktopSignals(50,0);
        check("New activity rearms a later idle ball scene",sampler.SampleDesktopSignals(50,305).SequenceEqual(new[]{PetCue.IdlePlay}));
        var policy=new PetReactionPolicy(_=>0);var s=new Settings{PetReactionChance=100,PetReactionCooldownSeconds=90};
        check("New pet scenes are all rare and share the existing cooldown",new[]{PetCue.CpuPeak,PetCue.Download,PetCue.IdlePlay}.All(PetReactionPolicy.Rare)&&policy.Accept(PetCue.CpuPeak,0,s,true)&&!policy.Accept(PetCue.Download,89000,s,true)&&policy.Accept(PetCue.Download,91000,s,true));
        check("Rare scene does not repeat consecutively or bypass priority",!policy.Accept(PetCue.Download,200000,s,true)&&!policy.Accept(PetCue.IdlePlay,200000,s,false)&&policy.Accept(PetCue.IdlePlay,200000,s,true));
        s.PetReactionChance=0;check("New pet scenes obey zero chance",!policy.Accept(PetCue.CpuPeak,400000,s,true));
        var deferred=new PetDeferredDownload();deferred.Queue(1000);
        check("Download scene waits for notification dispatch and does not run behind its banner",!deferred.Take(1100,true,false)&&!deferred.Take(7000,false,false)&&deferred.Take(7600,true,false)&&!deferred.Take(7601,true,false));
        deferred.Queue(10000);check("An urgent power countdown cancels a deferred download scene",!deferred.Take(11000,true,true)&&!deferred.Take(12000,true,false));
        deferred.Queue(20000);check("Deferred download scene expires instead of replaying much later",!deferred.Take(51000,true,false));
    }
}

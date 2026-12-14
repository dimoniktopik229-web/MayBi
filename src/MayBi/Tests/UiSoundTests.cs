using System;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
namespace MayBi;
internal static class UiSoundTests
{
    internal static void Run(Action<string,Action> test)
    {
        void Assert(bool condition,string reason="Interface sound invariant failed"){if(!condition)throw new Exception(reason);}
        test("Interface sounds are off by default and odd values are cleaned up",()=>
        {
            var fresh=new Settings();fresh.Normalize();
            Assert(!fresh.UiSoundsEnabled&&fresh.UiSoundPack=="Soft"&&fresh.UiSoundVolume==45,"defaults");
            Assert(fresh.UiSoundClick&&fresh.UiSoundToggle&&fresh.UiSoundNotification&&fresh.UiSoundDockLaunch&&fresh.UiSoundDockSwitch&&fresh.UiSoundFollowQuiet&&fresh.UiSoundPauseGames,"each sound on");
            var odd=new Settings{UiSoundPack="Kazoo",UiSoundVolume=400};odd.Normalize();
            Assert(odd.UiSoundPack=="Soft"&&odd.UiSoundVolume==100,"clamped");
            var low=new Settings{UiSoundVolume=-5};low.Normalize();Assert(low.UiSoundVolume==0,"floor");
        });
        test("Every sound pack makes every sound, within its loudness",()=>
        {
            Assert(UiSoundPacks.All.Length>=5,"several packs");
            Assert(UiSoundPacks.All.Select(pack=>pack.Id).Distinct().Count()==UiSoundPacks.All.Length,"unique ids");
            Assert(UiSoundPacks.For("Nope").Id=="Soft"&&UiSoundPacks.For("Retro").Id=="Retro","lookup");
            foreach(var pack in UiSoundPacks.All)
            {
                Assert(System.Windows.Media.ColorConverter.ConvertFromString(pack.Color) is System.Windows.Media.Color,"color of "+pack.Id);
                foreach(string sound in UiSoundEvents.All)
                {
                    var samples=UiSoundSynth.Render(pack.Id,sound);
                    double seconds=samples.Length/(double)UiSoundSynth.Rate;
                    Assert(samples.Length>0&&seconds<=1.6,"length of "+pack.Id+" "+sound);
                    double peak=samples.Max(sample=>Math.Abs(sample));
                    Assert(peak>0.01&&peak<=UiSoundSynth.Loudness(sound)*pack.Gain+1e-4,"loudness of "+pack.Id+" "+sound);
                    Assert(samples.All(float.IsFinite),"finite "+pack.Id+" "+sound);
                    Assert(Math.Abs(samples[^1])<0.02,"fades out "+pack.Id+" "+sound);
                }
                Assert(!UiSoundSynth.Render(pack.Id,UiSoundEvents.ToggleOn).SequenceEqual(UiSoundSynth.Render(pack.Id,UiSoundEvents.ToggleOff)),"switch on and off differ in "+pack.Id);
            }
            Assert(UiSoundSynth.Render("Soft",UiSoundEvents.Click).SequenceEqual(UiSoundSynth.Render("Soft",UiSoundEvents.Click)),"cached and stable");
            Assert(UiSoundSynth.Draw([],.5).Length==0,"no tones, no sound");
        });
        test("Interface sounds hold back when switched off, muted, in quiet hours or in games",()=>
        {
            var now=DateTimeOffset.Now;
            var on=new Settings{UiSoundsEnabled=true};on.Normalize();
            Assert(UiSounds.Hold(on,UiSoundEvents.Click,now,false)=="","plays");
            Assert(UiSounds.Hold(new Settings(),UiSoundEvents.Click,now,false)=="Off","off by default");
            Assert(UiSounds.Hold(new Settings{UiSoundsEnabled=true,UiSoundVolume=0},UiSoundEvents.Click,now,false)=="Volume","muted");
            Assert(UiSounds.Hold(new Settings{UiSoundsEnabled=true,UiSoundClick=false},UiSoundEvents.Click,now,false)=="Sound","click off");
            Assert(UiSounds.Hold(new Settings{UiSoundsEnabled=true,UiSoundClick=false},UiSoundEvents.Notification,now,false)=="","others still play");
            Assert(UiSounds.Hold(new Settings{UiSoundsEnabled=true,UiSoundToggle=false},UiSoundEvents.ToggleOff,now,false)=="Sound","toggle off covers both");
            Assert(UiSounds.Hold(new Settings{UiSoundsEnabled=true,UiSoundDockLaunch=false},UiSoundEvents.DockLaunch,now,false)=="Sound","dock launch off");
            Assert(UiSounds.Hold(new Settings{UiSoundsEnabled=true,UiSoundDockSwitch=false},UiSoundEvents.DockSwitch,now,false)=="Sound","dock switch off");
            Assert(UiSounds.Hold(new Settings{UiSoundsEnabled=true,UiSoundNotification=false},UiSoundEvents.Notification,now,false)=="Sound","notification off");
            Assert(UiSounds.Hold(new Settings{UiSoundsEnabled=true,ModeQuietNotifications=true},UiSoundEvents.Click,now,false)=="Quiet","quiet");
            Assert(UiSounds.Hold(new Settings{UiSoundsEnabled=true,ModeQuietNotifications=true,UiSoundFollowQuiet=false},UiSoundEvents.Click,now,false)=="","quiet ignored");
            Assert(UiSounds.Hold(on,UiSoundEvents.Click,now,true)=="Game","game");
            Assert(UiSounds.Hold(new Settings{UiSoundsEnabled=true,UiSoundPauseGames=false},UiSoundEvents.Click,now,true)=="","game ignored");
            Assert(UiSoundEvents.All.All(sound=>typeof(Settings).GetProperty(UiSoundEvents.Setting(sound))?.PropertyType==typeof(bool)),"every sound has a switch");
        });
        test("Interface sounds follow real presses and pick the sound for each control",()=>
        {
            Assert(UiSounds.FromPerson(1000,900)&&UiSounds.FromPerson(1000,1000),"recent press");
            Assert(!UiSounds.FromPerson(5000,1000)&&!UiSounds.FromPerson(1000,1200),"old or future press");
            Assert(UiSounds.SoundFor(new Button())==UiSoundEvents.Click,"button");
            Assert(UiSounds.SoundFor(new RadioButton{IsChecked=true})==UiSoundEvents.Click,"radio");
            Assert(UiSounds.SoundFor(new CheckBox{IsChecked=true})==UiSoundEvents.ToggleOn,"switch on");
            Assert(UiSounds.SoundFor(new ToggleButton{IsChecked=false})==UiSoundEvents.ToggleOff,"switch off");
            Assert(UiSounds.SoundFor(new MenuItem())==UiSoundEvents.Click,"menu");
            Assert(UiSounds.SoundFor(new TextBox())==null,"text box is silent");
            var panel=new StackPanel();var inside=new Button();panel.Children.Add(inside);
            UiSounds.SetSilent(panel,true);Assert(UiSounds.GetSilent(inside),"silence is inherited");
        });
        test("Interface sound volume follows a gentle curve and the waveform reads 0 to 1",()=>
        {
            Assert(UiSoundPlayer.Gain(0)==0&&Math.Abs(UiSoundPlayer.Gain(100)-1)<1e-6,"ends");
            Assert(UiSoundPlayer.Gain(50)<.5f&&UiSoundPlayer.Gain(50)>0,"curve");
            Assert(Enumerable.Range(0,101).Select(UiSoundPlayer.Gain).Zip(Enumerable.Range(1,100).Select(UiSoundPlayer.Gain)).All(pair=>pair.First<pair.Second),"rises");
            var outline=UiSoundSynth.Outline(UiSoundSynth.Render("Glass",UiSoundEvents.Notification),24);
            Assert(outline.Length==24&&outline.All(value=>value is >=0 and <=1)&&Math.Abs(outline.Max()-1)<1e-9,"outline");
            Assert(UiSoundSynth.Outline([],8).All(value=>value==0),"empty outline");
        });
        test("Interface sound settings reset, export and undo with the Sounds page",()=>
        {
            var keys=typeof(Settings).GetProperties().Where(property=>property.Name.StartsWith("UiSound")&&property.CanWrite).Select(property=>property.Name).ToArray();
            Assert(keys.Length==10,"property count");
            Assert(keys.All(key=>PreferenceReset.Categories["Sounds"].Contains(key)),"reset");
            Assert(keys.All(key=>CustomizationProfile.CustomizationKeys.Contains(key)),"export");
        });
    }
}

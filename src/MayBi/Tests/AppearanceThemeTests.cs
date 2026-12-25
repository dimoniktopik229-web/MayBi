using System;
using System.Linq;
using System.Text.Json;
using System.Windows.Controls;
using System.Windows.Media;
namespace MayBi;
internal static class AppearanceThemeTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool pass,string reason="Appearance invariant failed"){if(!pass)throw new Exception(reason);}
        test("MayBi appearance upgrades preserve Glass and existing colors until explicit opt-in",()=>
        {
            foreach(string style in new[]{"Glass","Dark","Light"})
            {
                var s=JsonSerializer.Deserialize<Settings>("{\"MayFinderStyle\":\""+style+"\",\"Background\":\"#182028\",\"Opacity\":0.85,\"HideFullscreen\":true}")!;s.Normalize();
                Assert(s.MayFinderStyle==style && s.CollapsedSameColor==null && !IslandPalette.CustomColors(s));
                Assert(s.Background=="#182028" && s.Opacity==.85 && s.HideFullscreen);
            }
            var fresh=FactoryDefaults.Create();Assert(fresh.MayFinderStyle=="Glass" && fresh.CollapsedSameColor==null && fresh.CollapsedOpacity==1);
        });
        test("MayBi Follow Windows resolves both Windows modes without replacing the saved choice",()=>
        {
            Assert(MayFinderAppearance.ResolveStyle("System",true)=="Light" && MayFinderAppearance.ResolveStyle("System",false)=="Dark");
            foreach(bool windowsLight in new[]{true,false})foreach(string fixedStyle in new[]{"Glass","Dark","Light"})Assert(MayFinderAppearance.ResolveStyle(fixedStyle,windowsLight)==fixedStyle);
            var s=new Settings{MayFinderStyle="System"};s.Normalize();Assert(s.MayFinderStyle=="System");
            Assert(!ThemeInk.Resolve("Glass",true) && ThemeInk.Resolve("System",true) && !ThemeInk.Resolve("System",false));
        });
        test("The album cover backdrop can be applied, cancelled, saved, shared, reset and restored",()=>SettingPathTests.Follow(("AlbumCoverBackdrop",true)));
        test("Window zones can be applied, cancelled, saved, shared, reset and restored",()=>SettingPathTests.Follow(("WindowZonesEnabled",false),("WindowZoneLayout","Quarters")));
        test("MayBi separate collapsed colors and opacity affect the surface only",()=>
        {
            var s=new Settings{CollapsedSameColor=false,Background="#182028",CollapsedBackground="#E3D2AF",CollapsedOpacity=.5,Opacity=.85};s.Normalize();
            Assert(IslandPalette.CustomColors(s) && !IslandPalette.SameColor(s));
            Assert(IslandPalette.Collapsed(s)=="#E3D2AF" && IslandPalette.Background(s)=="#182028");
            Assert(IslandPalette.Fill(s,true) is SolidColorBrush closed && closed.Color.A==128 && closed.IsFrozen);
            Assert(IslandPalette.Fill(s,false) is SolidColorBrush open && open.Color.A==255 && s.Opacity==.85);
            Assert(IslandPalette.ToneFor("#E3D2AF")==Tone.Light && IslandPalette.ToneFor("#182028")==Tone.Dark);
            s.Background="#000000";Assert(IslandPalette.Background(s)=="#000000","Opt-in black is literal even on Light surfaces");s.Background="#182028";
            s.CollapsedSameColor=true;Assert(IslandPalette.Collapsed(s)=="#182028" && IslandPalette.CollapsedOpacity(s)==1);
        });
        test("MayBi appearance rejects malformed colors and non-finite opacity",()=>
        {
            var s=new Settings{MayFinderStyle="unknown",CollapsedBackground="red",CollapsedOpacity=double.NaN};s.Normalize();
            Assert(s.MayFinderStyle=="Glass" && s.CollapsedBackground=="#000000" && s.CollapsedOpacity==1 && s.CollapsedSameColor==null);
            s.CollapsedOpacity=-5;s.Normalize();Assert(s.CollapsedOpacity==.2);s.CollapsedOpacity=8;s.Normalize();Assert(s.CollapsedOpacity==1);
        });
        test("MayBi appearance reset export and undo include state colors and theme",()=>
        {
            Assert(AppearanceTheme.Keys.All(k=>PreferenceReset.Categories["Appearance"].Contains(k)&&CustomizationProfile.CustomizationKeys.Contains(k)));
            var source=new Settings{MayFinderStyle="System",CollapsedSameColor=false,CollapsedBackground="#2E3036",CollapsedOpacity=.6};var target=new Settings();
            CustomizationProfile.Import(CustomizationProfile.Export(source),target);
            Assert(target.MayFinderStyle=="System" && target.CollapsedSameColor==false && target.CollapsedBackground=="#2E3036" && target.CollapsedOpacity==.6);
        });
        test("MayBi translucent collapsed text remains readable over black and white wallpaper",()=>
        {
            if(Accessibility.HighContrast)return;
            foreach(string surface in new[]{"#E3D2AF","#182028","#FFFFFF","#000000"})
            foreach(double opacity in new[]{.2,.55,.84})
            {
                var s=new Settings{CollapsedSameColor=false,CollapsedBackground=surface,CollapsedOpacity=opacity};var tone=IslandPalette.ToneFor(surface);
                var backing=(SolidColorBrush)IslandPalette.ReadingBacking(s,true,tone)!;
                var ink=(SolidColorBrush)(tone==Tone.Light?ThemeInk.Remap(UI.Brush("#F2F3F5"),ThemeInk.Role.Ink):UI.Brush("#F2F3F5"));
                foreach(var wallpaper in new[]{Colors.Black,Colors.White})
                {
                    var fill=(SolidColorBrush)IslandPalette.Fill(s,true);var under=IslandPalette.Composite(fill.Color,wallpaper);
                    Assert(ThemeInk.Contrast(ink.Color,IslandPalette.Composite(backing.Color,under))>=4.5,"Tiny text backing contrast "+surface+"/"+opacity);
                }
                Assert(IslandPalette.ReadingBacking(s,false,tone)==null,"Expanded state remains unchanged");
            }
            var solid=new Settings{CollapsedSameColor=false,CollapsedOpacity=1};Assert(IslandPalette.ReadingBacking(solid,true,Tone.Dark)==null);
        });
        test("MayBi custom translucent light paint stays literal while its content uses readable dark ink",()=>
        {
            if(Accessibility.HighContrast)return;
            var paint=UI.Brush("#8CE3D2AF");var label=new TextBlock{Foreground=UI.Brush("#F2F3F5")};var layers=new StackPanel();layers.Children.Add(label);
            var preview=new Border{Background=paint};ThemeInk.SetTone(preview,Tone.Fixed);ThemeInk.SetTone(layers,Tone.Light);preview.Child=layers;ThemeInk.Refresh(preview);
            Assert(ReferenceEquals(preview.Background,paint),"A chosen translucent light fill cannot become a black theme wash");
            Assert(label.Foreground is SolidColorBrush ink && ThemeInk.Luminance(ink.Color)<.1,"Pale custom surfaces carry dark content ink");
        });
        test("MayBi light island ink restores original colors on return to Dark",()=>
        {
            if(Accessibility.HighContrast)return;
            var white=UI.Brush("#F2F3F5");var dark=UI.Brush("#16191F");var text=new TextBlock{Foreground=white};var card=new Border{Background=dark};var kept=new Border{Background=dark};ThemeInk.SetTone(kept,Tone.Fixed);
            var host=new StackPanel();host.Children.Add(text);host.Children.Add(card);host.Children.Add(kept);
            ThemeInk.SetTone(host,Tone.Light);ThemeInk.Refresh(host);
            Assert(text.Foreground is SolidColorBrush ink && ThemeInk.Contrast(ink.Color,ThemeInk.LightBase)>=4.5);
            Assert(card.Background is SolidColorBrush fill && ThemeInk.Luminance(fill.Color)>.7 && ReferenceEquals(kept.Background,dark));
            ThemeInk.SetTone(host,Tone.Dark);ThemeInk.Refresh(host);Assert(ReferenceEquals(text.Foreground,white)&&ReferenceEquals(card.Background,dark));
        });
    }
}

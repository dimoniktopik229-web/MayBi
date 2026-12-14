using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Own colour and icon for each library category.
internal static class MayDockLibraryCategoryLookTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
        test("Library category looks keep valid choices and drop damaged ones",()=>
        {
            var s=new Settings
            {
                MayDockLibraryCategoryColors=new(){["games"]="#fb923c",["Utilities"]="red",["Nowhere"]="#112233",["Other"]="#12345"},
                MayDockLibraryCategoryIcons=new(){["SYSTEM"]="music",["Games"]="gamepad",["Other"]="not-a-glyph",["All"]="tiles"},
            };
            MayDockLibraryPreferences.Normalize(s);
            Assert(s.MayDockLibraryCategoryColors.Count==1&&s.MayDockLibraryCategoryColors["Games"]=="#FB923C","Colours were not cleaned to one canonical entry.");
            Assert(s.MayDockLibraryCategoryIcons.Count==1&&s.MayDockLibraryCategoryIcons["System"]=="music","Icons kept a default, unknown or non-category entry.");
            Assert(MayDockLibraryCategoryLook.Glyph(s,"System")=="music"&&MayDockLibraryCategoryLook.Glyph(s,"Games")=="gamepad"&&MayDockLibraryCategoryLook.Glyph(s,null)=="tiles","Glyph lookup ignored the choice or its fallback.");
            Assert(MayDockLibraryCategoryLook.Tint(s,"Games")==Color.FromRgb(0xFB,0x92,0x3C)&&MayDockLibraryCategoryLook.Tint(s,"Other")==null&&MayDockLibraryCategoryLook.Tint(s,null)==null,"Tint lookup returned the wrong colour.");
            Assert(MayDockCategorization.Categories.Select(MayDockLibraryCategoryLook.DefaultGlyph).Distinct().Count()==MayDockCategorization.Categories.Length,"Two categories share one default icon.");
            Assert(MayDockCategorization.Categories.All(c=>MayDockLibraryCategoryLook.IsGlyph(MayDockLibraryCategoryLook.DefaultGlyph(c))),"A default icon is missing from the icon choices.");
        });
        test("Library category look changes, resets and ignores All",()=>
        {
            var s=new Settings();
            MayDockLibraryCategoryLook.SetColor(s,"Utilities","#2dd4bf");MayDockLibraryCategoryLook.SetGlyph(s,"Utilities","coffee");
            Assert(s.MayDockLibraryCategoryColors["Utilities"]=="#2DD4BF"&&MayDockLibraryCategoryLook.Glyph(s,"Utilities")=="coffee","A choice was not stored.");
            MayDockLibraryCategoryLook.SetGlyph(s,"Utilities","nav-tools");
            Assert(!s.MayDockLibraryCategoryIcons.ContainsKey("Utilities"),"Choosing the default icon left a stored override.");
            MayDockLibraryCategoryLook.SetColor(s,"Utilities","oops");
            Assert(!s.MayDockLibraryCategoryColors.ContainsKey("Utilities"),"An invalid colour was stored or kept.");
            MayDockLibraryCategoryLook.SetColor(s,"All","#FFFFFF");MayDockLibraryCategoryLook.SetGlyph(s,"All","music");
            Assert(s.MayDockLibraryCategoryColors.Count==0&&s.MayDockLibraryCategoryIcons.Count==0,"The All entry became customisable.");
            MayDockLibraryCategoryLook.SetColor(s,"Games","#5B8CFF");MayDockLibraryCategoryLook.SetGlyph(s,"Other","layers");
            MayDockLibraryCategoryLook.Reset(s,"Games");
            Assert(!MayDockLibraryCategoryLook.IsCustomized(s,"Games")&&MayDockLibraryCategoryLook.IsCustomized(s,"Other"),"A single reset touched another category.");
            MayDockLibraryCategoryLook.Reset(s);
            Assert(s.MayDockLibraryCategoryColors.Count==0&&s.MayDockLibraryCategoryIcons.Count==0,"Reset all left choices behind.");
            var dark=Color.FromRgb(0x10,0x20,0x40);var lifted=MayDockLibraryCategoryLook.Readable(dark);
            Assert(lifted.R>dark.R&&lifted.G>dark.G&&lifted.B>dark.B&&MayDockLibraryCategoryLook.Readable(Colors.White)==Colors.White,"Readable glyph colours were not lifted only for dark choices.");
        });
        test("Library category looks survive saving, backups and resets",()=>
        {
            var source=new Settings();
            MayDockLibraryCategoryLook.SetColor(source,"Games","#F472B6");MayDockLibraryCategoryLook.SetGlyph(source,"System","settings-cpu");
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(source))!;restored.Normalize();
            Assert(MayDockLibraryCategoryLook.Tint(restored,"Games")==Color.FromRgb(0xF4,0x72,0xB6)&&MayDockLibraryCategoryLook.Glyph(restored,"System")=="settings-cpu","Settings lost the category look.");
            var partial=SettingsBackupFile.ImportCandidate(SettingsBackupFile.Export(source,"MayDock"),new Settings{WeatherCity="Paris"},out _);
            Assert(partial.MayDockLibraryCategoryColors.GetValueOrDefault("Games")=="#F472B6"&&partial.MayDockLibraryCategoryIcons.GetValueOrDefault("System")=="settings-cpu"&&partial.WeatherCity=="Paris","The MayDock backup dropped the category look or touched another section.");
            Assert(PreferenceReset.Categories["MayDock"].Contains("MayDockLibraryCategoryColors")&&PreferenceReset.Categories["MayDock"].Contains("MayDockLibraryCategoryIcons"),"Resetting MayDock would keep the category look.");
            var fresh=new Settings();
            Assert(fresh.MayDockLibraryCategoryColors.Count==0&&fresh.MayDockLibraryCategoryIcons.Count==0&&FactoryDefaults.Create().MayDockLibraryCategoryColors.Count==0,"New profiles start with category colours.");
        });
        test("Library category mark shows the chosen glyph in the chosen colour",()=>
        {
            var s=new Settings();
            var plain=MayDockLibraryWindow.CategoryMark(s,"Games",26);
            MayDockLibraryCategoryLook.SetColor(s,"Games","#4ADE80");MayDockLibraryCategoryLook.SetGlyph(s,"Games","music");
            var tinted=MayDockLibraryWindow.CategoryMark(s,"Games",26);
            Assert(plain is Border {Width:26} a&&tinted is Border {Width:26} b&&a.Child!=null&&b.Child!=null,"The category mark lost its frame or icon.");
            if(!Accessibility.HighContrast)
            {
                // Glass settings may soften the plate, so compare it with the uncoloured mark.
                var fill=((Border)tinted).Background as SolidColorBrush;var neutral=((Border)plain).Background as SolidColorBrush;
                Assert(fill!=null&&neutral!=null&&(fill.Color.R,fill.Color.G,fill.Color.B)!=(neutral.Color.R,neutral.Color.G,neutral.Color.B),"The category colour did not reach the mark.");
            }
        });
    }
}

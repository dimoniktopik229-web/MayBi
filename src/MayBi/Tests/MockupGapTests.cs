using System;
using System.Linq;

namespace MayBi;

internal static class MockupGapTests
{
    internal static void Run(Action<string,bool> report)
    {
        {
            bool ok=true;
            var s=new Settings();s.Normalize();
            ok&=(s.MayStageIncludeOpen&&s.MayStageExcludedApps.Count==0&&s.StartPetOutfit=="None"&&!s.WeatherOnClosed&&!s.WeatherRainWarning);
            ok&=(MayFinderRightIcons.Ids.All(id=>MayFinderRightIcons.Shown(s,id)));
            ok&=(OpenCloseSpeed.Open(s)==s.AnimationMs&&OpenCloseSpeed.Close(s)==Math.Max(160,s.AnimationMs*.78));
            report("new options keep today's behaviour",ok);
        }
        {
            bool ok=true;
            var s=new Settings{AnimationMs=360,OpenAnimationMs=480,CloseAnimationMs=220};
            ok&=(OpenCloseSpeed.Open(s)==480&&OpenCloseSpeed.Close(s)==220);
            s.AnimationMs=0;ok&=(OpenCloseSpeed.Open(s)==0);
            report("open and close speeds override the general one",ok);
        }
        {
            bool ok=true;
            ok&=(MayFinderRightIcons.Normalize("control, tray, junk")=="Tray,Control");
            ok&=(MayFinderRightIcons.Normalize("")==MayFinderRightIcons.Default);
            report("right capsule icons",ok);
        }
        {
            bool ok=true;
            var a=new Shortcut{Name="a",Target="a"};var b=new Shortcut{Name="b",Target="b"};var c=new Shortcut{Name="c",Target="c"};
            ShortcutFolders.Merge(c,a,"Games");
            var tiles=ShortcutFolders.Group(new[]{a,b,c});
            ok&=(tiles.Count==2&&tiles[0].IsFolder&&tiles[0].Items.Count==2&&!tiles[1].IsFolder);
            report("pins in one folder share a tile",ok);
        }
        {
            bool ok=true;
            var s=new Settings{PetSparkAccessoryMode="Manual",PetSparkAccessory="NewYear"};
            var at=new DateTime(2026,6,1,12,0,0);
            ok&=(StartPetOutfit.Resolve(s,at,DateTimeOffset.UtcNow,null)==null);
            s.StartPetOutfit="Island";ok&=(StartPetOutfit.Resolve(s,at,DateTimeOffset.UtcNow,null)==SparkAccessories.Resolve(s,at,DateTimeOffset.UtcNow,null));
            s.StartPetOutfit="Own";s.StartPetAccessory="Straw";ok&=(StartPetOutfit.Resolve(s,at,DateTimeOffset.UtcNow,null)==SparkAccessories.Normalize("Straw"));
            report("Spark in Start wears nothing unless asked",ok);
        }
        {
            bool ok=true;
            var now=new DateTimeOffset(2026,6,1,12,10,0,TimeSpan.Zero);
            var data=new WeatherSnapshot{Code=1};
            data.Hours.Add(new(){Stamp="2026-06-01T13:00",Time="13:00",Code=61});
            ok&=(RainWarning.Coming(data,now)?.Time=="13:00");
            data.Code=61;ok&=(RainWarning.Coming(data,now)==null);
            data.Code=1;ok&=(RainWarning.Coming(data,now.AddHours(-2))==null);
            report("rain warning only when dry now and wet soon",ok);
        }
    }
}

using System;
using System.Linq;
using System.Text.Json;
using System.Windows;
namespace MayBi;
internal static class MayFinderCapsuleSizingTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool pass,string reason){if(!pass)throw new Exception(reason);}
        test("MayFinder right capsule is enabled for old profiles and changes independently through drafts and layouts",()=>
        {
            var live=JsonSerializer.Deserialize<Settings>("{}")!;
            Assert(live.MayFinderRightCapsuleEnabled,"An older profile hid its controls.");
            live.MayFinderLeftSlot="Weather";live.MayFinderTrafficEnabled=true;
            var draft=new SettingsDraft(live);
            draft.Working.MayFinderRightCapsuleEnabled=false;
            Assert(live.MayFinderRightCapsuleEnabled&&MayFinderSlotSettings.ActiveSource(live)=="Weather","A right capsule draft changed live or left state.");
            draft.ResetFrom(live);
            Assert(draft.Working.MayFinderRightCapsuleEnabled,"Discard failed to restore controls.");
            draft.Working.MayFinderRightCapsuleEnabled=false;
            Assert(draft.ApplyTo(live)&&!live.MayFinderRightCapsuleEnabled&&MayFinderSlotSettings.ActiveSource(live)=="Weather","Apply failed or changed left content.");
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(live))!;
            var imported=new Settings();CustomizationProfile.Import(CustomizationProfile.Export(live),imported);
            Assert(!restored.MayFinderRightCapsuleEnabled&&!imported.MayFinderRightCapsuleEnabled,"Right capsule visibility was lost in persistence or layouts.");
            Assert(PreferenceReset.Categories["MayFinder"].Contains(nameof(Settings.MayFinderRightCapsuleEnabled)),"Right capsule is absent from its category reset.");
        });
        test("MayFinder capsule sizing preserves legacy defaults and independent profile values",()=>
        {
            var legacy=JsonSerializer.Deserialize<Settings>("{}")!;legacy.Normalize();
            Assert(legacy.MayFinderLeftCapsuleWidth==0&&legacy.MayFinderLeftCapsuleHeight==0&&legacy.MayFinderRightCapsuleWidth==0&&legacy.MayFinderRightCapsuleHeight==0,"Old profiles lost automatic geometry.");
            Assert(Math.Abs(MayFinderCapsuleSizing.Left(legacy,"Network").Width-MayFinderCapsuleSizing.HorizontalInset-96)<.01&&Math.Abs(MayFinderCapsuleSizing.Left(legacy,"Timer").Width-MayFinderCapsuleSizing.HorizontalInset-154)<.01,"Automatic content widths changed.");
            var sized=new Settings{MayFinderLeftCapsuleWidth=120,MayFinderLeftCapsuleHeight=32,MayFinderRightCapsuleWidth=280,MayFinderRightCapsuleHeight=64,EcoMode=true};
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(sized))!;restored.Normalize();
            var imported=new Settings();CustomizationProfile.Import(CustomizationProfile.Export(sized),imported);
            foreach(var value in new[]{restored,imported})Assert(value.MayFinderLeftCapsuleWidth==120&&value.MayFinderLeftCapsuleHeight==32&&value.MayFinderRightCapsuleWidth==280&&value.MayFinderRightCapsuleHeight==64&&value.EcoMode,"Independent sizing or economy preference was lost.");
            foreach(string key in new[]{"MayFinderLeftCapsuleWidth","MayFinderLeftCapsuleHeight","MayFinderRightCapsuleWidth","MayFinderRightCapsuleHeight"})Assert(PreferenceReset.Categories["MayFinder"].Contains(key),"Missing category reset: "+key);
            sized.MayFinderLeftCapsuleWidth=double.NaN;sized.MayFinderLeftCapsuleHeight=-1;sized.MayFinderRightCapsuleWidth=2000;sized.MayFinderRightCapsuleHeight=1;sized.Normalize();
            Assert(sized.MayFinderLeftCapsuleWidth==0&&sized.MayFinderLeftCapsuleHeight==0&&sized.MayFinderRightCapsuleWidth==400&&sized.MayFinderRightCapsuleHeight==32,"Malformed sizing escaped its safe range.");
        });
        test("MayFinder custom capsules fit 100 150 200 percent displays without occupying the timer reservation",()=>
        {
            foreach(double scale in new[]{1d,1.5,2d})foreach(double physicalWidth in new[]{1280d,1920d})
            foreach(var sizes in new[]{(new Size(108,32),new Size(140,32)),(new Size(360,72),new Size(400,72)),(new Size(220,48),new Size(300,60))})
            {
                var work=new Rect(-physicalWidth/scale,0,physicalWidth/scale,720/scale);double width=Math.Min(400,work.Width*.45);
                foreach(double x in new[]{work.Left,work.Left+(work.Width-width)/2,work.Right-width})foreach(double y in new[]{work.Top,work.Bottom-42})
                {
                    var island=new Rect(x,y,width,42);var placed=MayFinderCapsulePlacement.Place(island,work,sizes.Item1,sizes.Item2);
                    var left=new Rect(placed.Traffic,sizes.Item1);var right=new Rect(placed.Tools,sizes.Item2);var timer=PowerDropPlacement.Place(island,work,1);
                    Assert(work.Contains(left)&&work.Contains(right),"Custom capsule leaves the display.");
                    Assert(!left.IntersectsWith(right)&&!left.IntersectsWith(island)&&!right.IntersectsWith(island),"Custom capsules overlap controls.");
                    Assert(timer is {} drop&&!left.IntersectsWith(drop.Bounds)&&!right.IntersectsWith(drop.Bounds),"Custom size occupies the stable timer slot.");
                    var content=MayFinderCapsuleSizing.Content(sizes.Item1,work);Assert(content.Width>0&&content.Height>=30,"Custom content was clipped to a tiny target.");
                }
            }
        });
    }
}

using System;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal static class DockPanelOptionsTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string reason){if(!value)throw new Exception(reason);}
        test("MayDock panel offset clamps inside negative monitor bounds for every edge",()=>
        {
            var work=new Rect(-2560,-400,1920,1080);
            foreach(string edge in DockPlacement.Edges)
            {
                var original=DockPlacement.Place(work,400,100,edge);
                var moved=DockPanelOptions.Offset(original,work,10000,-10000);
                Assert(work.Contains(moved)&&moved.Size==original.Size,"Offset escaped monitor or resized dock.");
                Assert(moved.Top==work.Top+8&&moved.Right==work.Right-8,"Offset clamping ignored work area.");
            }
        });
        test("MayDock panel options persist independently per display and saved layout",()=>
        {
            var s=new Settings{MayDockOffsetX=300,MayDockSegmented=true,MayDockRecentFilesEnabled=true,MayDockZonePercent=65,MayDockWaveWidth=250,MayDockPinnedSizePercent=80};
            var profile=MayDockDisplayProfilePolicy.Capture(s,"display-fixture","Fixture");
            var restored=JsonSerializer.Deserialize<MayDockDisplayProfile>(JsonSerializer.Serialize(profile))!;restored.Normalize();
            Assert(restored.MayDockOffsetX==300&&restored.MayDockSegmented&&restored.MayDockRecentFilesEnabled&&restored.MayDockZonePercent==65&&restored.MayDockWaveWidth==250&&restored.MayDockPinnedSizePercent==80,"Panel options lost in profile transfer.");
            restored.MayDockOffsetX=10;Assert(s.MayDockOffsetX==300,"Display preference mutated shared settings.");
            restored.MayDockZonePercent=0;restored.MayDockWaveWidth=int.MaxValue;restored.MayDockIndicatorStyle="bad";restored.Normalize();
            Assert(restored.MayDockZonePercent==20&&restored.MayDockWaveWidth==300&&restored.MayDockIndicatorStyle=="Line","Panel values not bounded.");
        });
        test("MayDock recent files accepts local document paths without remote or command targets",()=>
        {
            Assert(DockRecentFiles.Candidate(@"C:\Documents\Report.pdf"),"Local path rejected.");
            Assert(!DockRecentFiles.Candidate(@"\\server\share\file.pdf")&&!DockRecentFiles.Candidate("https://example.com/file")&&!DockRecentFiles.Candidate("relative.txt"),"Nonlocal recent target accepted.");
        });
        test("MayDock count and halo styles survive per-display persistence",()=>
        {
            foreach(string style in new[]{"Count","Halo"})
            {
                var settings=new Settings{MayDockIndicatorStyle=style};settings.Normalize();
                var profile=MayDockDisplayProfilePolicy.Capture(settings,"display-fixture","Fixture");
                var restored=JsonSerializer.Deserialize<MayDockDisplayProfile>(JsonSerializer.Serialize(profile))!;restored.Normalize();
                Assert(settings.MayDockIndicatorStyle==style&&restored.MayDockIndicatorStyle==style,$"The {style} indicator fell back to the default line.");
            }
        });
        test("MayDock manual background opacity normalizes and persists without changing icon color",()=>
        {
            var s=new Settings();var value=new MayDockItemAppearance(Background:"#AABBCC",BackgroundOpacity:25);
            DockAppearancePolicy.Set(s,"utility:settings",value);
            var copy=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;
            Assert(DockAppearancePolicy.Get(copy,"utility:settings")==value,"Manual transparency did not persist.");
            Assert(DockAppearancePolicy.Normalize(value with{BackgroundOpacity=-10}).BackgroundOpacity==0,"Manual opacity not clamped.");
        });
    }
}

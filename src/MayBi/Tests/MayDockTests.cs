using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;

namespace MayBi;

internal static class MayDockTests
{
    internal static void Run(Action<string,Action> test)
    {
        DockPanelOptionsTests.Run(test);
        static void Assert(bool ok,string reason){if(!ok)throw new Exception(reason);}
        static DockWindow Win(int handle,string path,string title,bool minimized=false)=>new(new(handle),1,path,"Synthetic",title,"main",minimized);
        test("MayDock only uses a foreground event that matches the clicked tile during a null transition",()=>
        {
            var window=Win(100,@"C:\Fixture\Active.exe","Active");
            var active=new DockWindowIdentity(window.Handle,window.Pid);
            var other=new DockWindowIdentity(new(101),window.Pid);
            var recycled=new DockWindowIdentity(window.Handle,window.Pid+1);
            var dock=new IntPtr(102);
            bool MatchesTarget(DockWindowIdentity identity)=>identity.Matches(window);
            var observed=MayDockWindow.MouseActivationTarget(default,active,MatchesTarget);
            var down=DockWindowPress.Capture(dock,new(dock,2),observed);
            Assert(DockWindowActions.ShouldMinimize(window,true,false,default,false,down.Foreground,dock),
                "The matching foreground event did not survive the null foreground handoff.");
            Assert(MayDockWindow.MouseActivationTarget(other,active,MatchesTarget)==default&&
                MayDockWindow.MouseActivationTarget(default,other,MatchesTarget)==default&&
                MayDockWindow.MouseActivationTarget(default,recycled,MatchesTarget)==default,
                "MayDock accepted a newer different window or a reused HWND.");
            Assert(!DockWindowActions.ShouldMinimize(window,true,false,other,false,down.Foreground,dock),
                "A different live foreground on release did not supersede the press.");
        });
        test("The icons of MayDock take the clicks of the Windows taskbar",()=>
        {
            const System.Windows.Input.ModifierKeys none=System.Windows.Input.ModifierKeys.None,shift=System.Windows.Input.ModifierKeys.Shift,control=System.Windows.Input.ModifierKeys.Control;
            Assert(DockTileClicks.Read(none,false,2,true)==DockTileClick.Ordinary&&DockTileClicks.Read(control,false,1,true)==DockTileClick.Ordinary,"An ordinary click changed.");
            Assert(DockTileClicks.Read(shift,false,1,true)==DockTileClick.NewWindow&&DockTileClicks.Read(none,true,0,true)==DockTileClick.NewWindow,"Shift or the middle button did not ask for another window.");
            Assert(DockTileClicks.Read(shift|control,false,1,true)==DockTileClick.Administrator&&DockTileClicks.Read(shift|control,false,1,false)==DockTileClick.Ordinary,"Ctrl + Shift did not ask for an administrator start.");
            Assert(DockTileClicks.Read(control,false,2,false)==DockTileClick.NextWindow&&DockTileClicks.Read(none,true,2,false)==DockTileClick.Ordinary,"Ctrl did not go through the windows.");
            DockWindow[] group=[Win(30,"a.exe","3",true),Win(10,"a.exe","1"),Win(20,"a.exe","2")];
            Assert(DockTileClicks.Next(group,99).Handle==10,"Coming from another app did not bring the window used last.");
            // The order on the screen changes with every step, the order of the steps must not.
            Assert(DockTileClicks.Next(group,10).Handle==20&&DockTileClicks.Next([..group.Reverse()],20).Handle==30&&DockTileClicks.Next(group,30).Handle==10,"Repeated clicks did not reach every window.");
        });
        test("MayDock migrates app labels and shares the selected display's appearance independently of the library",()=>
        {
            var s=JsonSerializer.Deserialize<Settings>("""{"MayDockShowNames":true,"MayDockDisplayProfiles":[{"MonitorId":"one","MayDockShowNames":false}]}""")!;
            s.Normalize();
            var profile=s.MayDockDisplayProfiles.Single();
            Assert(s.MayDockLabelMode=="Always"&&profile.MayDockLabelMode=="Never","Legacy label settings were lost.");
            s.MayDockIndependentDisplays=true;
            profile.MayDockIconStyle="Circle";profile.MayDockLabelMode="Hover";profile.MayDockMaterial="Acrylic";
            var preset=SettingsPresetFile.Export("Dock",s);
            Assert(SettingsPresetFile.TryRead(preset,s,out _,out var snapshot),"Dock preset was rejected.");
            var copy=SettingsPresetPolicy.Read(snapshot)!;
            Assert(copy.MayDockIconStyle=="Circle"&&copy.MayDockLabelMode=="Hover"&&copy.MayDockMaterial=="Acrylic"&&
                copy.MayDockLibraryLabelMode==s.MayDockLibraryLabelMode,"Dock preset lost the selected display or changed library labels.");
            copy.MayDockIconStyle="Square";copy.MayDockMaterial="Solid";
            var captured=DockSavedLayoutPolicy.Capture(copy);
            Assert(captured.MayDockIconStyle=="Square"&&captured.MayDockMaterial=="Solid"&&captured.MayDockLabelMode=="Hover","Saved layout lost the dock appearance.");
            var reset=PreferenceReset.ResetCandidate(copy,"MayDock");
            Assert(reset.MayDockDisplayProfiles.Single() is {MayDockIconStyle:"Rounded",MayDockLabelMode:"Never",MayDockMaterial:"Glass"},"Reset left display overrides.");
        });
        test("MayDock pins remain independent, validate settings and preserve saved order",()=>
        {
            var s=new Settings{MayDockIconSize=500,MayDockMagnification=-5,MayStagePreviewSize=2,MayDockEdge="Bad",MayStageEdge="Top",MayDockPins=[
                new(){Name="One",Target=@"C:\Fixture\One.exe"},new(){Name="Two",Target=@"C:\Fixture\Two.exe"},
                new(){Name="Duplicate",Target=@"c:\fixture\one.exe"},new(){Name="Rejected",Target="javascript:alert(1)"}]};
            s.Normalize();Assert(s.MayDockPins.Count==2&&s.MayDockIconSize==76&&s.MayDockMagnification==0&&s.MayStagePreviewSize==140&&s.MayDockEdge=="Bottom"&&s.MayStageEdge=="Right","Dock settings were not normalized.");
            Assert(DockPinPolicy.Move(s.MayDockPins,DockPinPolicy.Identity(s.MayDockPins[0]),1),"Pin could not be reordered.");
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;restored.Normalize();
            Assert(restored.MayDockPins.Select(p=>p.Name).SequenceEqual(new[]{"Two","One"})&&restored.Shortcuts.Count==s.Shortcuts.Count,"Dock reorder changed other shortcuts or failed to persist.");
            Assert(!DockPinPolicy.Valid(new(){Name="Network",Target=@"\\server\share\app.exe"}),"Network pin accepted.");
        });
        test("MayDock groups running windows with pinned apps and retains running order across foreground churn",()=>
        {
            var p=new Shortcut{Name="Pinned",Target=@"C:\Fake\A.exe"};var pins=new[]{p};
            var matches=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){[DockPinPolicy.Identity(p)]=DockPinPolicy.Key(p.Target)};
            DockWindow a=Win(1,p.Target,"A"),a2=Win(2,p.Target,"A2",true),b=Win(3,@"C:\Fake\B.exe","B"),c=Win(4,@"C:\Fake\C.exe","C");
            var projection=new DockProjection();
            var first=projection.Build(pins,matches,[a,b,a2,c],true);
            Assert(first.Length==3&&first[0].Pinned&&first[0].Windows.Length==2&&first[0].Windows.Any(w=>w.Minimized),"Pinned windows failed to merge.");
            var next=projection.Build(pins,matches,[c,a2,b,a],true);Assert(next.Select(x=>x.Id).SequenceEqual(first.Select(x=>x.Id)),"Running icons jumped on foreground change.");
            Assert(projection.Build(pins,matches,[c,a,b],false).Length==1,"Running-only visibility altered pinned items.");

            var package=new Shortcut{Name="Packaged fixture",Target=@"shell:AppsFolder\Fixture_app!Main",AppId="Fixture_app!Main"};
            matches[DockPinPolicy.Identity(package)]=DockPinPolicy.Key("",package.AppId);
            var packagedWindow=a with{AppId=package.AppId};
            var desktopFirst=projection.Build([p,package],matches,[packagedWindow],true);
            var packageFirst=projection.Build([package,p],matches,[packagedWindow],true);
            Assert(desktopFirst.Length==2&&desktopFirst[0].Windows.Single()==packagedWindow&&desktopFirst[1].Windows.Length==0&&
                packageFirst.Length==2&&packageFirst[0].Windows.Single()==packagedWindow&&packageFirst[1].Windows.Length==0,
                "The first pin must receive a window matched by both executable and package identity.");
        });
        test("MayDock placement works on left and bottom edges across negative-coordinate monitors",()=>
        {
            var work=new Rect(-2560,-200,2560,1440);
            var bottom=DockPlacement.Place(work,500,84,"Bottom");var left=DockPlacement.Place(work,84,500,"Left");
            Assert(bottom.Bottom==work.Bottom-8&&bottom.Left==work.Left+(work.Width-500)/2&&left.Left==work.Left+8&&left.Top==work.Top+(work.Height-500)/2,"Dock placement escaped monitor coordinates.");
            Assert(DockPlacement.Wake(bottom,work,"Bottom",4).Bottom==work.Bottom,"Wake strip was not confined to edge.");
        });
        test("MayDock auto-hide moves only toward the chosen monitor edge and preserves panel dimensions",()=>
        {
            var screen=new Rect(-1920,-100,1920,1080);
            foreach(string edge in new[]{"Bottom","Left","Right","Top"})
            {
                var start=DockPlacement.Place(screen,400,100,edge);var end=DockPlacement.Hidden(start,screen,edge);var middle=DockPlacement.Interpolate(start,end,.5);
                Assert(!end.IntersectsWith(screen)&&middle.Size==start.Size&&end.Size==start.Size,"Hidden dock escapes its motion geometry.");
                Assert(DockPlacement.Interpolate(start,end,0)==start&&DockPlacement.Interpolate(start,end,1)==end,"Motion endpoints are wrong.");
                Assert(DockPlacement.Horizontal(edge)?middle.X==start.X:middle.Y==start.Y,"Dock moved in the cross direction.");
            }
        });
        test("Interrupted edge slides use the remaining travel instead of restarting a full-duration transition",()=>
        {
            var screen=new Rect(-1920,-100,1920,1080);
            foreach(string edge in DockPlacement.Edges)
            {
                var visible=DockPlacement.Place(screen,400,100,edge);var hidden=DockPlacement.Hidden(visible,screen,edge);
                const double duration=240;
                Assert(Math.Abs(DockPlacement.SlideDuration(visible,hidden,visible,hidden,duration)-duration)<.001,"A complete hide changed the configured duration.");
                Assert(Math.Abs(DockPlacement.SlideDuration(hidden,visible,visible,hidden,duration)-duration)<.001,"A complete reveal changed the configured duration.");
                var partial=DockPlacement.Interpolate(visible,hidden,.5);
                double reverse=DockPlacement.SlideDuration(partial,visible,visible,hidden,duration),finish=DockPlacement.SlideDuration(partial,hidden,visible,hidden,duration);
                Assert(Math.Abs(reverse-duration*.875)<.001&&Math.Abs(finish-duration*.125)<.001,"A partially completed cubic slide restarts at a full duration.");
                Assert(reverse+finish<=duration+.001,"Interrupted edge motion lengthens the total travel duration.");
                Assert(DockPlacement.SlideDuration(visible,visible,visible,hidden,duration)==1,"A stationary retarget has an unbounded duration.");
            }
        });
        test("MayDock and MayStage respect game and hidden fullscreen policies regardless of visual options",()=>
        {
            var pixels=new Rect(500,950,700,70);
            var normal=new VisibilitySnapshot(1,1,new(1),new(1),new(1),new(0,0,1920,1040),new(0,0,1920,1040),"main",true,true);
            Assert(!DockPlacement.NormallyVisible("Smart",normal,"main",pixels,false)&&!DockPlacement.NormallyVisible("Desktop",normal,"main",pixels,false),"Dock covers normal maximized apps.");
            Assert(DockPlacement.NormallyVisible("Desktop",normal,"main",pixels,true)&&DockPlacement.NormallyVisible("Always",normal,"main",pixels,false),"Desktop or explicit always-visible rule was lost.");
            Assert(!DockPlacement.NormallyVisible("Always",normal with{Game=true},"main",pixels,false)&&!DockPlacement.NormallyVisible("Always",normal with{FullscreenManaged=true},"main",pixels,false),"A game kept desktop overlays active.");
            Assert(DockPlacement.NormallyVisible("Smart",normal with{Game=true},"second",pixels,false),"Game suppression crossed the monitor boundary.");
        });
        test("Dock live preview popup stays on the selected monitor and outside the dock edge when room exists",()=>
        {
            var work=new Rect(-1920,0,1920,1080);var dock=DockPlacement.Place(work,500,88,"Bottom");
            var anchor=new Rect(dock.Left+20,dock.Top+12,42,42);
            var popup=DockPlacement.Preview(work,dock,anchor,420,164,"Bottom",8);
            Assert(work.Contains(popup)&&popup.Bottom<=dock.Top-8,"Bottom preview overlapped the dock or escaped the screen.");
            var side=DockPlacement.Place(work,88,500,"Right");var right=DockPlacement.Preview(work,side,new(side.Left,side.Top+10,50,50),350,200,"Right",8);
            Assert(work.Contains(right)&&right.Right<=side.Left-8,"Side preview overlapped the dock.");
        });
        test("Dock refinement validates custom icons and display controls without changing other settings",()=>
        {
            var pin=new Shortcut{Name="Local",Target=@"C:\Fixture\One.exe"};
            var s=new Settings{MayDockPins=[pin],MayDockOpacity=20,MayDockCornerRadius=99,MayDockPreviewDelayMs=1,MayDockCustomIcons=new(){[DockPinPolicy.Identity(pin)]=@"C:\Fixture\my-icon.png",["invalid"]=@"C:\Fixture\other.ico"}};
            s.Normalize();Assert(s.MayDockOpacity==65&&s.MayDockCornerRadius==36&&s.MayDockPreviewDelayMs==150&&s.MayDockCustomIcons.Count==1,"Dock custom settings normalization failed.");
            Assert(!DockPinPolicy.ValidIconPath(@"\\server\share\icon.png")&&!DockPinPolicy.ValidIconPath("https://example.com/icon.png")&&!DockPinPolicy.ValidIconPath(@"C:\Fixture\icon.exe"),"Invalid custom icon accepted.");
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;restored.Normalize();Assert(restored.MayDockCustomIcons.Count==1&&restored.MayDockHoverPreviews&&restored.MayDockFolderStacks&&restored.MayStageLivePreviews,"Dock refinement preferences did not persist.");
        });
        test("Folder stack reads a bounded synthetic directory and custom icon decodes without retaining the file",()=>
        {
            string root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"MayBi-dock-files-"+Guid.NewGuid().ToString("N"));System.IO.Directory.CreateDirectory(root);
            string sub=System.IO.Path.Combine(root,"Folder");System.IO.Directory.CreateDirectory(sub);
            try
            {
                for(int i=0;i<20;i++)System.IO.File.WriteAllText(System.IO.Path.Combine(root,$"File{i:00}.txt"),"Synthetic");
                var items=DockFiles.Folder(root).GetAwaiter().GetResult();Assert(items.Length==16&&items[0]==sub,"Folder stack returned an unbounded or wrongly ordered list.");
                // More entries than the old limit of 256: the first names still come first, folders before files.
                string big=System.IO.Path.Combine(root,"Big");System.IO.Directory.CreateDirectory(big);
                for(int i=299;i>=0;i--)System.IO.File.WriteAllText(System.IO.Path.Combine(big,$"m{i:000}.txt"),"");
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(big,"zz"));System.IO.File.WriteAllText(System.IO.Path.Combine(big,"zy.txt"),"");
                var first=DockFiles.Folder(big).GetAwaiter().GetResult();Assert(first.Length==16&&System.IO.Path.GetFileName(first[0])=="zz"&&System.IO.Path.GetFileName(first[1])=="m000.txt"&&System.IO.Path.GetFileName(first[15])=="m014.txt","A big folder does not start with its first names.");
                System.IO.Directory.Delete(big,true);
                var png=System.IO.Path.Combine(root,"custom.png");var image=System.Windows.Media.Imaging.BitmapSource.Create(2,2,96,96,System.Windows.Media.PixelFormats.Bgra32,null,new byte[]{40,90,140,255,40,90,140,255,40,90,140,255,40,90,140,255},8);
                var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));using(var stream=System.IO.File.Create(png))encoder.Save(stream);
                var decoded=DockFiles.Icon(png).GetAwaiter().GetResult();Assert(decoded!=null&&decoded.IsFrozen,"Local custom icon did not decode.");
                using var access=new System.IO.FileStream(png,System.IO.FileMode.Open,System.IO.FileAccess.ReadWrite,System.IO.FileShare.None);
            }
            finally{foreach(string file in System.IO.Directory.GetFiles(root))System.IO.File.Delete(file);System.IO.Directory.Delete(sub);System.IO.Directory.Delete(root);}
        });
        test("MayStage compositor preview fits without stretching or drawing over adjacent cards",()=>
        {
            var area=new Rect(10,20,200,120);var wide=NativeDockThumbnail.Fit(area,1920,1080);var tall=NativeDockThumbnail.Fit(area,500,1000);
            Assert(area.Contains(wide)&&area.Contains(tall)&&Math.Abs(wide.Width/wide.Height-1920d/1080)<.001&&Math.Abs(tall.Width/tall.Height-.5)<.001,"Native thumbnail lost correct aspect or overflowed.");
        });
    }
}

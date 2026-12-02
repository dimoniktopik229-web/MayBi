using System;
using System.Linq;
using System.Windows;

namespace MayBi;

internal static class MayDockDisplayProfileDiagnostics
{
    // No real second display is claimed: hidden WPF surfaces consume synthetic
    // monitor geometry and inert windows, while exercising the real coordinator.
    internal static void Run(App app,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Synthetic monitor diagnostics require an isolated profile.");
        var settings=app.Settings;bool previous=settings.MayDockIndependentDisplays;var profiles=settings.MayDockDisplayProfiles;
        bool dockEnabled=settings.MayDockEnabled,stageEnabled=settings.MayStageEnabled;
        var left=new DockDisplaySnapshot("synthetic-left",new(-1920,-100,1920,1080),new(-1920,-100,1920,1040),1,false);
        var main=new DockDisplaySnapshot("synthetic-main",new(0,0,2560,1440),new(0,0,2560,1400),1.5,true);
        try
        {
            settings.MayDockIndependentDisplays=true;settings.MayDockDisplayProfiles=[];settings.MayDockEnabled=settings.MayStageEnabled=true;
            using var manager=new MayDockCoordinator(app,fixture:true,headless:true,fixtureDisplays:[left,main]);
            var leftSession=manager.Sessions.Single(s=>s.Target.Id==left.Id);var mainSession=manager.Sessions.Single(s=>s.Target.Id==main.Id);
            check("Synthetic monitors create two independent Dock and Stage window pairs",manager.Sessions.Count==2&&leftSession.Dock!=null&&leftSession.Stage!=null&&mainSession.Dock!=null&&mainSession.Stage!=null&&!ReferenceEquals(leftSession.Dock,mainSession.Dock));
            check("Synthetic monitor panels retain separate negative-coordinate and mixed-DPI geometry",leftSession.Dock!.ScreenPixels==left.Bounds&&mainSession.Dock!.WorkPixels==main.WorkArea&&leftSession.Dock.Scale==1&&mainSession.Dock.Scale==1.5&&left.WorkArea.Contains(leftSession.Dock.DesiredPixels)&&main.WorkArea.Contains(mainSession.Dock.DesiredPixels));
            var entries=new[]{new DockWindow(new(101),1,@"C:\Fixture\Left.exe","Left app","Synthetic left window",left.Id,false,SourceWidth:800,SourceHeight:500),new DockWindow(new(102),2,@"C:\Fixture\Main.exe","Main app","Synthetic main window",main.Id,false,SourceWidth:600,SourceHeight:800)};
            manager.SetFixture(entries);
            check("Synthetic monitor Stage inventories contain only their own source window",leftSession.Stage!.WindowCount==1&&mainSession.Stage!.WindowCount==1);
            int leftPins=leftSession.Settings.MayDockPins.Count,mainPins=mainSession.Settings.MayDockPins.Count,legacyPins=settings.MayDockPins.Count;
            manager.AddPin(new(){Name="Main-only app",Target=@"C:\Fixture\MainOnly.exe"},source:mainSession.Dock);
            check("Real scoped coordinator pin action modifies only its originating synthetic monitor",mainSession.Settings.MayDockPins.Count==mainPins+1&&leftSession.Settings.MayDockPins.Count==leftPins&&settings.MayDockPins.Count==legacyPins);
            manager.SetFixture([entries[0] with{Monitor=main.Id},entries[1]]);
            check("Synthetic window movement transfers the Stage card between existing monitor panels",leftSession.Stage?.WindowCount==0&&mainSession.Stage?.WindowCount==2);
            var saved=mainSession.Settings;manager.DiagnosticSetDisplays(left);
            check("Synthetic display disconnect closes only that monitor's active session and keeps its saved profile",manager.Sessions.Count==1&&ReferenceEquals(manager.Sessions[0],leftSession)&&mainSession.Dock==null&&mainSession.Stage==null&&settings.MayDockDisplayProfiles.Any(p=>ReferenceEquals(p,saved)));
            manager.DiagnosticSetDisplays(left,main);
            check("Synthetic display reconnect restores the same independent pin set and profile",manager.Sessions.Count==2&&ReferenceEquals(manager.Sessions.Single(s=>s.Target.Id==main.Id).Settings,saved)&&saved.MayDockPins.Count==mainPins+1);
            check("Synthetic monitor fixture does not show a real panel or create active native previews",manager.Sessions.All(s=>s.Dock?.IsVisible!=true&&s.Stage?.IsVisible!=true&&s.Stage?.NativeThumbnailCount==0));
        }
        finally
        {
            settings.MayDockIndependentDisplays=previous;settings.MayDockDisplayProfiles=profiles;settings.MayDockEnabled=dockEnabled;settings.MayStageEnabled=stageEnabled;app.ChangeSettings();
        }
    }
}

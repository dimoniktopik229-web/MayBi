using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace MayBi;

internal static class MayStageRefinementTests
{
    private sealed class WindowActions(DockWindow window):IDockWindowActions
    {
        internal DockWindowIdentity Current=new(new(99),2);
        internal bool CurrentValid=true,Iconic,RestoreAccepted=true,ForegroundAccepted=true,CompletesActivation=true,CompletesMinimize=true;
        internal int Restores,Activations,Minimizes,Delays,Elapsed,RestoreAfterDelays;
        internal Action<WindowActions>? AfterDelay;
        public bool Valid(DockWindow candidate)=>CurrentValid&&candidate.Handle==window.Handle&&candidate.Pid==window.Pid;
        public bool Minimized(DockWindow candidate)=>Iconic;
        public DockWindowIdentity Foreground=>Current;
        public bool IsOwn(DockWindowIdentity identity)=>identity.Pid==999;
        public bool Restore(DockWindow candidate){Restores++;if(RestoreAccepted&&RestoreAfterDelays==0)Iconic=false;return RestoreAccepted;}
        public bool Activate(DockWindow candidate){Activations++;if(ForegroundAccepted&&CompletesActivation&&!Iconic)Current=new(candidate.Handle,candidate.Pid);return ForegroundAccepted;}
        public bool Minimize(DockWindow candidate){Minimizes++;if(CompletesMinimize){Iconic=true;Current=new(new(99),2);}return CompletesMinimize;}
        public Task Delay(int milliseconds){Delays++;Elapsed+=milliseconds;if(Restores>0&&RestoreAccepted&&Delays>=RestoreAfterDelays)Iconic=false;AfterDelay?.Invoke(this);return Task.CompletedTask;}
    }
    internal static void Run(Action<string,Action> test)
    {
        MayStageCollectionTests.Run(test);
        static void Assert(bool ok,string reason){if(!ok)throw new Exception(reason);}
        test("System Task Manager fallback cannot launch an arbitrary observed path or an unrelated window",()=>
        {
            const string system=@"C:\Windows\System32\Taskmgr.exe";
            Assert(DockWindowCatalog.IsSystemTaskManagerCandidate("Taskmgr","TaskManagerWindow","",system),"Restricted system window was not recognized.");
            Assert(DockWindowCatalog.IsSystemTaskManagerCandidate("Taskmgr","TaskManagerWindow",system,system),"Trusted system app was excluded.");
            Assert(!DockWindowCatalog.IsSystemTaskManagerCandidate("Taskmgr","OtherWindow","",system)&&!DockWindowCatalog.IsSystemTaskManagerCandidate("OtherApp","TaskManagerWindow","",system)&&!DockWindowCatalog.IsSystemTaskManagerCandidate("Taskmgr","TaskManagerWindow",@"C:\Other\taskmgr.exe",system),"Fallback accepted a different window or path.");
        });
        test("MayStage Smart hides when a foreground window covers it and returns when its edge is clear",()=>
        {
            var display=new Rect(-1920,0,1920,1080);var work=new Rect(-1920,0,1920,1040);
            var panel=new Rect(-230,265,222,510);
            var frame=new Rect(-630,280,440,360);
            var normal=new VisibilitySnapshot(1,1,new(1),new(1),new(1),frame,frame,"main",false,true);
            bool Shows(string mode,VisibilitySnapshot snapshot,bool desktop=false)=>DockPlacement.StageNormallyVisible(mode,snapshot,"main",display,work,panel,desktop);

            Assert(!Shows("Smart",normal),"A normal overlapping window leaves Stage on top of its content.");
            var touching=new Rect(-630,280,400,360);
            Assert(Shows("Smart",normal with{Frame=touching}),"A window that only touches Stage or overlaps via its invisible resize border hides it.");
            Assert(Shows("Smart",normal with{Frame=new Rect(-630,280,399,360)}),"An uncovered Stage stays hidden after its foreground window moves away.");
            Assert(!Shows("Smart",normal with{Frame=touching,Maximized=true}),"A maximized app leaves Stage visible.");
            Assert(!Shows("Smart",normal with{Frame=display,WindowBounds=display}),"A full-screen app leaves Stage visible.");
            var remote=new Rect(0,0,2560,1440);
            Assert(Shows("Smart",normal with{Monitor="other",Frame=remote,WindowBounds=remote,Maximized=true}),"A window entirely on another monitor hides Stage.");
            Assert(!Shows("Smart",normal with{Monitor="other",Frame=new Rect(-90,280,550,360)}),"A window assigned to the other monitor overlaps Stage across the display boundary.");
            Assert(!Shows("Desktop",normal)&&Shows("Desktop",VisibilitySnapshot.Empty,true)&&!Shows("Hover",normal,true)&&Shows("Always",normal with{Maximized=true}),"An explicit visibility mode was lost.");
            foreach(string mode in DockPlacement.Modes)
                Assert(!Shows(mode,normal with{Game=true},true)&&!Shows(mode,normal with{FullscreenManaged=true},true),"A visibility option bypasses game suppression.");
        });
        test("MayStage migrates the previous Desktop preset once and preserves later explicit visibility choices",()=>
        {
            var settings=new Settings{MayDockDesignVersion=1,MayStageVisibility="Desktop"};settings.Normalize();
            Assert(settings.MayStageVisibility=="Smart"&&settings.MayDockDesignVersion==2,"Previous Desktop preset was not migrated.");
            settings.MayStageVisibility="Desktop";settings.Normalize();Assert(settings.MayStageVisibility=="Desktop","An explicit Desktop choice was remigrated.");
            foreach(string mode in new[]{"Always","Hover","Smart"}){var selected=new Settings{MayDockDesignVersion=1,MayStageVisibility=mode};selected.Normalize();Assert(selected.MayStageVisibility==mode,"An explicit mode changed during migration.");}
            var fresh=new Settings();fresh.Normalize();Assert(fresh.MayStageVisibility=="Smart","New profiles do not default to Smart Stage.");
        });
        test("Unrelated settings and personal library saves do not invalidate dock and stage surfaces",()=>
        {
            var s=new Settings();s.Normalize();string key=MayDockCoordinator.SurfaceSettingsKey(s);
            s.MayDockLibraryRows++;s.MayDockLibraryIconSize++;s.MayDockLibraryBlur++;s.MayDockCategoryOverrides["fixture"]="Applications";
            s.MayDockLibraryApps.Add(new(){Name="Fixture",Target=@"C:\Fixture\One.exe"});
            Assert(MayDockCoordinator.SurfaceSettingsKey(s)==key,"Personal library presentation invalidates window surfaces.");
            s.MayStageIncludeMinimized=!s.MayStageIncludeMinimized;Assert(MayDockCoordinator.SurfaceSettingsKey(s)!=key,"Stage filter changes are ignored.");
            key=MayDockCoordinator.SurfaceSettingsKey(s);s.GlassOpacity=.3;Assert(MayDockCoordinator.SurfaceSettingsKey(s)!=key,"Shared appearance changes are ignored.");
            key=MayDockCoordinator.SurfaceSettingsKey(s);s.MayDockLibraryEnabled=!s.MayDockLibraryEnabled;Assert(MayDockCoordinator.SurfaceSettingsKey(s)!=key,"The library utility toggle no longer updates the dock.");
        });
        test("Stage hides only the active unminimized exact window on its own monitor by default",()=>
        {
            var s=new Settings();s.Normalize();Assert(s.MayStageHideActive,"A new Stage does not hide its active full preview.");
            var active=new DockWindow(new(41),1,@"C:\Fixture\Writer.exe","Writer","Synthetic document","main",false);
            var another=active with{Handle=new(42)};var remote=active with{Monitor="second"};
            Assert(MayStageWindow.ActivePreviewToHide([active,another],active.Handle,"main",true)==active,"The policy did not remove exactly the current task.");
            Assert(MayStageWindow.ActivePreviewToHide([remote,another],remote.Handle,"main",true)==null,"A foreground task on another monitor hid a local preview.");
            Assert(MayStageWindow.ActivePreviewToHide([active with{Minimized=true}],active.Handle,"main",true)==null,"A minimized task failed to return to the preview list.");
            Assert(MayStageWindow.ActivePreviewToHide([active],active.Handle,"main",false)==null,"The old active-card setting was not honored.");
            s.MayStageHideActive=false;var profile=MayDockDisplayProfilePolicy.Capture(s,"main","Synthetic main");
            Assert(!profile.MayStageHideActive,"Monitor profile ignored the active-preview preference.");
            var restored=System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(s));
            Assert(restored?.MayStageHideActive==false,"Active-preview preference did not persist.");
        });
        test("MayStage portrait, landscape and ultrawide previews keep individual source proportions without letterboxing",()=>
        {
            foreach(var source in new[]{new Size(1920,1080),new Size(600,1100),new Size(3440,1440),new Size(800,800)})
            foreach(bool left in new[]{false,true})
            {
                var layout=MayStageWindow.CardLayout.Create(200,left,source.Width,source.Height,700);
                Assert(Math.Abs(layout.Frame.Width/layout.Frame.Height-source.Width/source.Height)<.000001,"A source window was forced into a fixed aspect ratio.");
                var fit=NativeDockThumbnail.Fit(layout.Frame,(int)source.Width,(int)source.Height);
                Assert(Math.Abs(fit.Width-layout.Frame.Width)<.001&&Math.Abs(fit.Height-layout.Frame.Height)<.001,"Native preview leaves side bars inside the shaped frame.");
                Assert(layout.Frame.Width<=200&&layout.Frame.Height<=200&&!layout.Frame.IntersectsWith(layout.Badge)&&layout.Badge.Top-layout.Frame.Bottom>=4,"Preview exceeds its size limit or covers its app badge.");
                Assert(left?layout.Frame.Left==0&&layout.Badge.Left==0:layout.Frame.Right==layout.Width&&layout.Badge.Right==layout.Width,"Preview and badge are not aligned to their selected monitor edge.");
            }
        });
        test("MayStage mixed aspect pages fit the available monitor height and retain every window exactly once",()=>
        {
            var sizes=new[]{new Size(1920,1080),new Size(600,1100),new Size(3440,1440),new Size(800,800),new Size(1920,1080),new Size(600,1100),new Size(3440,1440)};
            var layouts=sizes.Select(s=>MayStageWindow.CardLayout.Create(200,false,s.Width,s.Height,400)).ToArray();
            var starts=MayStageWindow.Paginate(layouts,400,3);int total=0;
            for(int page=0;page<starts.Length;page++)
            {
                int end=page+1<starts.Length?starts[page+1]:layouts.Length;var group=layouts.Skip(starts[page]).Take(end-starts[page]).ToArray();
                Assert(group.Length>0&&group.Length<=3&&group.Sum(l=>l.Height)+(group.Length-1)*12<=400.001,"A page escapes monitor height or configured card count.");total+=group.Length;
            }
            Assert(total==layouts.Length&&starts.Length>1,"Paging lost a window or failed to create overflow pages.");
            var tiny=MayStageWindow.CardLayout.Create(280,true,600,1500,130,true);
            Assert(tiny.Height<=130.001&&tiny.Title.Width>0&&!tiny.Frame.IntersectsWith(tiny.Title),"Constrained-height portrait preview overflows or hides its optional caption.");
        });
        test("MayStage minimized source dimensions come from the restored window rather than the icon rectangle",()=>
        {
            var icon=new Native.Rect{Left=-32000,Top=-32000,Right=-31840,Bottom=-31968};
            var normal=new Native.Rect{Left=-1800,Top=100,Right=-1200,Bottom=1200};
            Assert(DockWindowCatalog.SourceDimensions(icon,normal,true,true)==(600,1100),"Minimized preview adopted the icon rectangle's aspect.");
            Assert(DockWindowCatalog.SourceDimensions(normal,default,false,false)==(600,1100),"Normal window dimensions changed unexpectedly.");
            var minimized=new DockWindow(new(41),1,@"C:\Fixture\Writer.exe","Writer","Synthetic minimized document","main",true,SourceWidth:600,SourceHeight:1100);
            var entry=new DockProjection().Build([],new System.Collections.Generic.Dictionary<string,string>(),[minimized],true).Single();
            Assert(entry.Windows.Single()==minimized&&entry.Windows[0].Minimized,"Minimized task window disappeared while building the dock/stage source catalog.");
        });
        test("Stage source geometry survives caption and foreground churn while detecting real source changes",()=>
        {
            var window=new DockWindow(new(41),1,@"C:\Fixture\Writer.exe","Writer","Document one","main",false,SourceWidth:600,SourceHeight:1100);
            Assert(MayStageWindow.SameSource(window,window with{Title="Document two",Name="New display name",Monitor="second"}),"Caption or monitor metadata invalidates the measured thumbnail ratio.");
            Assert(!MayStageWindow.SameSource(window,window with{Pid=2}),"A recycled source handle retained the previous process's dimensions.");
            Assert(!MayStageWindow.SameSource(window,window with{SourceWidth=900})&&!MayStageWindow.SameSource(window,window with{SourceHeight=700}),"A real source resize failed to invalidate its measured dimensions.");
            Assert(!MayStageWindow.SameSource(window,window with{Minimized=true}),"Minimizing a source failed to refresh its compositor dimensions.");
        });
        test("Dock catalog admits ordinary hidden-owner task windows while preserving auxiliary-window exclusions",()=>
        {
            Assert(DockWindowCatalog.EligibleStyle(0,false,false)&&DockWindowCatalog.EligibleStyle(0,true,false),"A normal task window was rejected because its owner is hidden.");
            Assert(!DockWindowCatalog.EligibleStyle(0,true,true)&&DockWindowCatalog.EligibleStyle(0x40000,true,true),"Visible auxiliary-owner or explicit taskbar-window policy changed.");
            Assert(!DockWindowCatalog.EligibleStyle(0x80,false,false)&&!DockWindowCatalog.EligibleStyle(0x08000000,true,false),"Tool or nonactivating windows entered the catalog.");
        });
        test("Stage clicks activate, minimize the active HWND and restore it using live state despite a stale catalog",()=>
        {
            var window=new DockWindow(new(41),1,@"C:\Fixture\Writer.exe","Writer","Synthetic document","main",false);
            var source=new WindowActions(window);
            var first=DockWindowActions.SelectAsync(window,true,default,source).GetAwaiter().GetResult();
            Assert(first.Status==DockWindowActionStatus.Activated&&source.Activations==1&&source.Minimizes==0,"An inactive preview did not activate its exact HWND.");
            var second=DockWindowActions.SelectAsync(window with{Minimized=true},true,default,source).GetAwaiter().GetResult();
            Assert(second.Status==DockWindowActionStatus.Minimized&&source.Minimizes==1,"Active preview click used a stale minimized snapshot.");
            source.RestoreAfterDelays=2;
            var third=DockWindowActions.SelectAsync(window,true,default,source).GetAwaiter().GetResult();
            Assert(third.Status==DockWindowActionStatus.Activated&&source.Restores==1&&!source.Iconic&&source.Minimizes==1,"A minimized preview was not restored and activated after its async restore completed.");
        });
        test("Explicit Open never toggles and fresh foreground identity wins over retained pre-click state",()=>
        {
            var window=new DockWindow(new(41),1,@"C:\Fixture\Writer.exe","Writer","Synthetic document","main",false);
            var identity=new DockWindowIdentity(window.Handle,window.Pid);
            var source=new WindowActions(window){Current=identity};
            var opened=DockWindowActions.SelectAsync(window,false,identity,source).GetAwaiter().GetResult();
            Assert(opened.Status==DockWindowActionStatus.Activated&&source.Minimizes==0,"Open window unexpectedly minimized the active window.");
            source.Current=new(new(42),1);
            var selected=DockWindowActions.SelectAsync(window,true,identity,source).GetAwaiter().GetResult();
            Assert(selected.Status==DockWindowActionStatus.Activated&&source.Minimizes==0,"Another real foreground HWND in the same process was confused with the selected window.");
            source.Current=new(new(500),999);
            var toggled=DockWindowActions.SelectAsync(window,true,identity,source).GetAwaiter().GetResult();
            Assert(toggled.Status==DockWindowActionStatus.Minimized,"WPF taking foreground on the click lost the verified pre-activation HWND.");
            Assert(!DockWindowActions.ShouldMinimize(window,true,false,new(new(500),999),true,new(window.Handle,2)),"A recycled handle with another PID used retained active state.");
        });
        test("A Stage press preserves exact pre-focus identity through the Stage HWND and temporary null foreground",()=>
        {
            var window=new DockWindow(new(41),1,@"C:\Fixture\Writer.exe","Writer","Synthetic document","main",false);
            var active=new DockWindowIdentity(window.Handle,window.Pid);
            var stage=new DockWindowIdentity(new(500),999);
            foreach(var focusAfterMouseDown in new[]{stage,default(DockWindowIdentity)})
            {
                // Mouse activation and WPF input occur before the routed click.
                var press=DockWindowPress.Capture(stage.Handle,focusAfterMouseDown,active);
                var source=new WindowActions(window){Current=focusAfterMouseDown};
                var result=DockWindowActions.SelectAsync(window,true,press.Foreground,source,pressSurface:press.Surface).GetAwaiter().GetResult();
                Assert(result.Status==DockWindowActionStatus.Minimized&&source.Minimizes==1&&source.Activations==0,"The real active HWND was lost between Stage mouse-down and click.");
            }
        });
        test("A Stage press cannot use another card, another owned window, stale PID, or newer foreground to minimize",()=>
        {
            var window=new DockWindow(new(41),1,@"C:\Fixture\Writer.exe","Writer","Synthetic document","main",false);
            var active=new DockWindowIdentity(window.Handle,window.Pid);
            var stage=new DockWindowIdentity(new(500),999);
            var otherWindow=new DockWindowIdentity(new(42),1);
            var settings=new DockWindowIdentity(new(501),999);
            var press=DockWindowPress.Capture(stage.Handle,otherWindow,active);
            Assert(press.Foreground==otherWindow,"The native mouse-down sample failed to replace a stale pre-activation identity.");
            foreach(var current in new[]{otherWindow,settings})
            {
                var source=new WindowActions(window){Current=current};
                var result=DockWindowActions.SelectAsync(window,true,active,source,pressSurface:stage.Handle).GetAwaiter().GetResult();
                Assert(result.Status==DockWindowActionStatus.Activated&&source.Minimizes==0,"A real foreground change during a held click minimized a different window.");
            }
            Assert(!DockWindowActions.ShouldMinimize(window,true,false,stage,true,otherWindow,stage.Handle),"A press on a different window minimized this card.");
            Assert(!DockWindowActions.ShouldMinimize(window,true,false,stage,true,new(window.Handle,2),stage.Handle),"A reused HWND failed exact PID validation.");
            Assert(!DockWindowActions.ShouldMinimize(window,true,true,stage,true,active,stage.Handle),"A genuinely minimized window was minimized again instead of restored.");
            Assert(!DockWindowActions.ShouldMinimize(window,true,false,stage,true,default,stage.Handle),"Keyboard/automation invocation inherited a prior mouse click.");
        });
        test("A confirmed physical Stage selection survives a transient Stage focus handoff but never overrides another task",()=>
        {
            var window=new DockWindow(new(41),1,@"C:\Fixture\Writer.exe","Writer","Synthetic document","main",false);
            var identity=new DockWindowIdentity(window.Handle,window.Pid);var stage=new DockWindowIdentity(new(500),999);
            var other=new DockWindowIdentity(new(42),window.Pid);
            foreach(var transient in new[]{stage,default(DockWindowIdentity)})
            {
                var second=DockWindowPress.Capture(stage.Handle,transient,default,identity);
                var source=new WindowActions(window){Current=transient};
                Assert(DockWindowActions.SelectAsync(window,true,second.Foreground,source,pressSurface:second.Surface).GetAwaiter().GetResult().Status==DockWindowActionStatus.Minimized,
                    "The second physical handoff lost a previously confirmed exact Stage target.");
                var changed=DockWindowPress.Capture(stage.Handle,transient,other,identity);
                Assert(changed.Foreground==other&&!DockWindowActions.ShouldMinimize(window,true,false,transient,true,changed.Foreground,changed.Surface),"A different live pre-click task was overridden by previous activation memory.");
            }
            Assert(DockWindowPress.Capture(stage.Handle,other,identity,identity).Foreground==other,"A newer actual window was ignored.");
            Assert(!DockWindowActions.ShouldMinimize(window,true,false,stage,true,default,stage.Handle),"A synthetic Click event inherited a physical handoff.");
        });
        test("The temporary active Stage chip minimizes only and never activates a stale target",()=>
        {
            var window=new DockWindow(new(41),1,@"C:\Fixture\Writer.exe","Writer","Synthetic document","main",false);
            var active=new DockWindowIdentity(window.Handle,window.Pid);var stage=new IntPtr(500);
            var source=new WindowActions(window){Current=active};
            var selected=DockWindowActions.SelectAsync(window,true,active,source,pressSurface:stage,minimizeOnly:true).GetAwaiter().GetResult();
            Assert(selected.Status==DockWindowActionStatus.Minimized&&source.Minimizes==1&&source.Activations==0,"Active chip did not minimize the exact task.");
            source=new WindowActions(window){Current=new(new(42),window.Pid)};
            var stale=DockWindowActions.SelectAsync(window,true,active,source,pressSurface:stage,minimizeOnly:true).GetAwaiter().GetResult();
            Assert(stale.Status==DockWindowActionStatus.Superseded&&source.Minimizes==0&&source.Activations==0&&source.Restores==0,"A stale minimize chip activated or changed an unrelated task.");
        });
        test("Stage waits for native minimize completion when Windows switches foreground before reporting IsIconic",()=>
        {
            var window=new DockWindow(new(41),1,@"C:\Fixture\Writer.exe","Writer","Synthetic document","main",false);
            var source=new WindowActions(window){Current=new(window.Handle,window.Pid),CompletesMinimize=false,AfterDelay=s=>{s.Current=new(new(42),2);if(s.Delays==2)s.Iconic=true;}};
            var result=DockWindowActions.SelectAsync(window,true,default,source).GetAwaiter().GetResult();
            Assert(result.Status==DockWindowActionStatus.Minimized&&source.Minimizes==1&&source.Activations==0,"Foreground transfer prematurely abandoned confirmation of an already-sent minimize request.");
        });
        test("Window activation reports refused foreground and unconfirmed restore instead of false success",()=>
        {
            var window=new DockWindow(new(41),1,"","Taskmgr","Synthetic protected window","main",false);
            var denied=new WindowActions(window){ForegroundAccepted=false};
            var result=DockWindowActions.SelectAsync(window,false,default,denied).GetAwaiter().GetResult();
            Assert(result.Status==DockWindowActionStatus.ActivationNotConfirmed&&!result.Succeeded&&denied.Activations==2&&denied.Elapsed==350,"A refused foreground request was reported as successful or retried without a bound.");
            var acceptedOnly=new WindowActions(window){CompletesActivation=false};
            Assert(!DockWindowActions.SelectAsync(window,false,default,acceptedOnly).GetAwaiter().GetResult().Succeeded,"An accepted API request without actual foreground was reported as success.");
            var restoreDenied=new WindowActions(window){Iconic=true,RestoreAccepted=false};
            var failedRestore=DockWindowActions.SelectAsync(window,false,default,restoreDenied).GetAwaiter().GetResult();
            Assert(failedRestore.Status==DockWindowActionStatus.RestoreNotConfirmed&&!failedRestore.Succeeded&&restoreDenied.Restores==1,"A window left minimized was reported as restored.");
            var minimizeDenied=new WindowActions(window){Current=new(window.Handle,window.Pid),CompletesMinimize=false};
            Assert(DockWindowActions.SelectAsync(window,true,default,minimizeDenied).GetAwaiter().GetResult().Status==DockWindowActionStatus.MinimizeNotConfirmed,"An unconfirmed minimize was reported as completed.");
        });
        test("Window actions stop at stale identities, newer clicks and a user choosing another foreground",()=>
        {
            var window=new DockWindow(new(41),1,@"C:\Fixture\Writer.exe","Writer","Synthetic document","main",false);
            var missing=new WindowActions(window){CurrentValid=false};
            Assert(DockWindowActions.SelectAsync(window,true,default,missing).GetAwaiter().GetResult().Status==DockWindowActionStatus.Unavailable&&missing.Activations==0&&missing.Restores==0&&missing.Minimizes==0,"A stale HWND reached a native mutation.");
            var recycled=new WindowActions(window){CompletesActivation=false,AfterDelay=s=>s.CurrentValid=false};
            Assert(DockWindowActions.SelectAsync(window,true,default,recycled).GetAwaiter().GetResult().Status==DockWindowActionStatus.Unavailable&&recycled.Activations==1,"A recycled target was activated again after the delayed identity check.");
            bool current=true;var newer=new WindowActions(window){CompletesActivation=false,AfterDelay=_=>current=false};
            Assert(DockWindowActions.SelectAsync(window,true,default,newer,()=>current).GetAwaiter().GetResult().Status==DockWindowActionStatus.Superseded&&newer.Activations==1,"An older click continued after a newer action.");
            var switched=new WindowActions(window){CompletesActivation=false,AfterDelay=s=>s.Current=new(new(66),3)};
            Assert(DockWindowActions.SelectAsync(window,true,default,switched).GetAwaiter().GetResult().Status==DockWindowActionStatus.Superseded&&switched.Activations==1,"The activation retry stole foreground back from the user's newer app selection.");
        });
        test("Unreadable executable metadata keeps independently addressable windows without phantom launch targets",()=>
        {
            var first=new DockWindow(new(41),1,"","Taskmgr","Synthetic protected task","main",true);
            var second=first with{Handle=new(42),Pid=2,Name="Other"};
            var entries=new DockProjection().Build([],new Dictionary<string,string>(),[first,second],true);
            Assert(entries.Length==2&&entries.Select(e=>e.Id).Distinct().Count()==2&&entries[0].Windows.Single()==first,"Pathless process windows were dropped or merged together.");
            Assert(first.Shortcut.Target==""&&!DockPinPolicy.Valid(first.Shortcut)&&!DockPinPolicy.Valid(second.Shortcut),"Unavailable executable metadata fabricated a launchable or pinnable target.");
        });
    }
}

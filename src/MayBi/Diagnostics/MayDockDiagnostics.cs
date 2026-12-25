using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class MayDockDiagnostics
{
    internal static Window? StageInputPrompt {get;private set;}

    private static async Task CheckListLabels(App app,string directory,Action<string,bool> check)
    {
        var settings=app.Settings;
        settings.MayDockEnabled=settings.MayDockLibraryEnabled=true;
        settings.MayDockLibraryInitialized=settings.MayDockLibraryPersonalInitialized=true;
        settings.MayDockLibraryMode="All";
        settings.MayDockLibraryView="List";
        settings.MayDockLibraryCatalog=Enumerable.Range(1,45).Select(i=>new Shortcut
        {Name=$"Synthetic application {i:00}",Target=$@"C:\Fixture\Labels{i:00}.lnk"}).ToList();
        foreach(var item in settings.MayDockLibraryCatalog)
            settings.MayDockCategoryOverrides[MayDockLibraryPolicy.Id(item)]="Utilities";
        app.ChangeSettings();
        using var manager=new MayDockCoordinator(app,true);
        manager.OpenLibrary();
        var library=manager.Library??throw new InvalidOperationException("Synthetic library did not open.");
        await Task.Delay(350);
        library.UpdateLayout();
        var label=Diagnostics.Descendants(library).OfType<TextBlock>().FirstOrDefault(t=>
            t.IsVisible&&t.FontSize==12&&t.Text==Localization.Text("Utilities")&&
            Ancestor<ScrollContentPresenter>(t)!=null);
        var viewport=label==null?null:Ancestor<ScrollContentPresenter>(label);
        var scrollbar=viewport==null?null:Ancestor<ScrollViewer>(viewport);
        check("List category is readable to the left of a visible scrollbar",label!=null&&viewport!=null&&
            scrollbar?.ComputedVerticalScrollBarVisibility==Visibility.Visible&&
            label.TransformToAncestor(viewport).TransformBounds(new Rect(label.RenderSize)).Right<=viewport.ActualWidth);
        StartVisualDiagnostics.Save(library,Path.Combine(directory,"maydock-library-labels.png"));

        static T? Ancestor<T>(DependencyObject child) where T:DependencyObject
        {
            for(var p=VisualTreeHelper.GetParent(child);p!=null;p=VisualTreeHelper.GetParent(p))
                if(p is T result)return result;
            return null;
        }
    }

    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Dock fixtures require isolated diagnostics.");
        if(Environment.GetCommandLineArgs().Contains("--library-labels-only"))
        {
            await CheckListLabels(app,directory,check);
            return;
        }
        if(Environment.GetCommandLineArgs().Contains("--dock-utility-artwork-only"))
        {
            await CheckUtilityArtwork(app,directory,check);
            return;
        }
        var s=app.Settings;s.MayDockEnabled=s.MayStageEnabled=true;s.MayDockVisibility=s.MayStageVisibility="Always";s.MayDockShowRunning=true;s.MayDockEdge="Bottom";s.MayStageEdge="Right";s.MayDockIconSize=46;s.MayStagePreviewSize=200;s.MayStageHideActive=false;
        s.MayDockPins=[new(){Name="Explorer",Target="explorer.exe"},new(){Name="Downloads",Target="%USERPROFILE%\\Downloads"},new(){Name="Windows settings",Target="ms-settings:"}];s.ReduceMotion=true;app.ChangeSettings();
        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];
        var visibility=VisibilityCoordinator.For(app);
        var clear=new VisibilitySnapshot(1,Environment.TickCount64,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,Rect.Empty,Rect.Empty,screen.DeviceName,false,false);
        visibility.DiagnosticPublish(clear);
        using var manager=new MayDockCoordinator(app,true);
        var sources=new List<Window>();var entries=new List<DockWindow>();
        try
        {
            foreach(var (name,color,caption,path) in new[]{("Studio","#244D68","Synthetic audio workspace",@"C:\Fixture\Studio.exe"),("Browser","#435A42","Synthetic information workspace",@"C:\Fixture\Browser.exe"),("Editor","#655170","Synthetic preview workspace",@"C:\Fixture\Editor.exe")})
            {
                var content=new StackPanel{Margin=new(22)};content.Children.Add(UI.Text(caption,20,Brushes.White));content.Children.Add(UI.Text("Generated fixture · no personal content",12,Brushes.White));
                for(int i=0;i<4;i++)content.Children.Add(new Border{Height=11,Width=230-25*i,Background=UI.Brush("#80FFFFFF"),HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new(4),Margin=new(0,8,0,0)});
                var window=new Window{Title=name+" synthetic window",Width=name=="Studio"?460:name=="Browser"?290:400,Height=name=="Browser"?485:name=="Editor"?310:225,ShowInTaskbar=false,ShowActivated=false,Background=UI.Brush(color),Content=content};
                sources.Add(window);window.Show();var handle=new WindowInteropHelper(window).Handle;
                entries.Add(new(handle,(uint)Environment.ProcessId,path,name,window.Title,screen.DeviceName,false,SourceWidth:(int)window.Width,SourceHeight:(int)window.Height));
            }
            manager.SetFixture(entries.ToArray());await Task.Delay(450);
            var dock=manager.Dock!;var stage=manager.Stage!;
            check("MayDock shows a real owned panel and groups pinned and running application entries",dock.IsVisible&&dock.TileCount==6);
            check("MayStage displays each synthetic open window and creates native compositor thumbnails",stage.IsVisible&&stage.WindowCount==3&&stage.VisibleCardCount==3&&stage.NativeThumbnailCount==3);
            check("MayStage uses a non-layered destination suitable for native thumbnails",!stage.AllowsTransparency&&new WindowInteropHelper(stage).Handle!=IntPtr.Zero);
            DwmFlush();await Task.Delay(180);
            var expected=new[]{Color.FromRgb(36,77,104),Color.FromRgb(67,90,66),Color.FromRgb(101,81,112)};
            int verified=0;var evidence=new List<string>();
            for(int n=0;n<entries.Count;n++)
            {
                if(stage.DiagnosticThumbnailPoint(entries[n].Handle) is not Point pixel)continue;
                var owner=new WindowInteropHelper(stage).Handle;var pos=new Native.Point{X=(int)Math.Round(pixel.X),Y=(int)Math.Round(pixel.Y)};
                // Never sample a different window or desktop. One synthetic
                // pixel establishes that DWM really paints, not just registers.
                if(WindowFromPoint(pos)!=owner)continue;
                var dc=GetDC(IntPtr.Zero);uint value;
                try{value=GetPixel(dc,pos.X,pos.Y);}finally{ReleaseDC(IntPtr.Zero,dc);}
                if(WindowFromPoint(pos)!=owner||value==uint.MaxValue)continue;
                int red=(int)(value&255),green=(int)((value>>8)&255),blue=(int)((value>>16)&255);
                evidence.Add($"{n}: {red},{green},{blue}");
                if(Math.Abs(red-expected[n].R)+Math.Abs(green-expected[n].G)+Math.Abs(blue-expected[n].B)<65)verified++;
            }
            File.WriteAllLines(Path.Combine(directory,"native-preview-pixel-evidence.txt"),evidence);
            check("Live DWM preview actually paints the synthetic source colors in the Stage window",verified>=2);
            using(var preview=new MayDockPreviewWindow(manager,()=>{}))
            {
                var entry=new DockEntry("synthetic-preview",entries[0].Shortcut,false,entries.Take(2).ToArray());
                var bounds=dock.DesiredPixels;var anchor=new Rect(bounds.X+bounds.Width/2-25,bounds.Y,50,50);
                preview.Present(entry,new Rect(screen.WorkingArea.X,screen.WorkingArea.Y,screen.WorkingArea.Width,screen.WorkingArea.Height),bounds,anchor,"Bottom",Native.Scale(screen));
                await Task.Delay(280);DwmFlush();await Task.Delay(80);
                check("Dock preview shows two native thumbnails on one shared glass panel",preview.VisibleCardCount==2&&preview.ThumbnailCount==2&&preview.DiagnosticSharedPanel());
                int live=0;
                for(int n=0;n<2;n++)
                {
                    if(preview.DiagnosticThumbnailPoint(entries[n].Handle) is not Point pixel)continue;
                    var pos=new Native.Point{X=(int)Math.Round(pixel.X),Y=(int)Math.Round(pixel.Y)};
                    var owner=new WindowInteropHelper(preview).Handle;if(WindowFromPoint(pos)!=owner)continue;
                    var dc=GetDC(IntPtr.Zero);uint value;try{value=GetPixel(dc,pos.X,pos.Y);}finally{ReleaseDC(IntPtr.Zero,dc);}
                    if(WindowFromPoint(pos)!=owner||value==uint.MaxValue)continue;
                    if(Math.Abs((int)(value&255)-expected[n].R)+Math.Abs((int)((value>>8)&255)-expected[n].G)+Math.Abs((int)((value>>16)&255)-expected[n].B)<65)live++;
                }
                check("Dock preview compositor paints actual synthetic contents",live==2);
                StartVisualDiagnostics.Save(preview,Path.Combine(directory,"dock-window-preview-native.png"));
                preview.Conceal();
                check("Closing a dock hover preview releases all native thumbnails",preview.ThumbnailCount==0&&!preview.IsVisible);
            }
            StartVisualDiagnostics.Save(dock,Path.Combine(directory,"maydock-horizontal.png"));
            StartVisualDiagnostics.Save(stage,Path.Combine(directory,"maystage-layout.png"));
            s.ReduceMotion=false;s.EcoMode=false;s.Performance="Balanced";s.AnimationMs=240;app.ChangeSettings();await Task.Delay(80);
            var idle=dock.DiagnosticLook(false);var hovered=dock.DiagnosticLook(true);
            check("Dock hover increases the focused icon and reveals the rail",idle.Rail==0&&idle.Scale==1&&hovered.Rail==1&&hovered.Scale>1.2);
            StartVisualDiagnostics.Save(dock,Path.Combine(directory,"maydock-hover.png"));dock.DiagnosticLook(false);
            if(Motion.Enabled&&!Motion.SimplifyEffects)
            {
                dock.DiagnosticAnimate(true);await Task.Delay(80);var moving=dock.DiagnosticMotion();
                check("Frame-coalesced dock magnification advances without jumping",moving.Scale>1&&moving.Scale<=hovered.Scale&&moving.Expanded);
                dock.DiagnosticAnimate(false);await Task.Delay(s.MayDockHoverAnimationMs*3+70);var settled=dock.DiagnosticMotion();
                check("Reversed dock magnification settles and stops its rendering subscription",Math.Abs(settled.Scale-1)<.001&&!settled.Animating&&!settled.Expanded);
                dock.DiagnosticExternalHover(true);await Task.Delay(120);var fileHover=dock.DiagnosticMotion();
                check("Dragging a desktop shortcut over the dock uses the same live hover magnification",fileHover.Scale>1&&fileHover.Expanded&&dock.Dragging);
                dock.DiagnosticExternalHover(false);await Task.Delay(s.MayDockHoverAnimationMs*3+70);var externalSettled=dock.DiagnosticMotion();
                check("Leaving a desktop drag resets the rail and stops magnification without a retained drag state",Math.Abs(externalSettled.Scale-1)<.001&&!externalSettled.Animating&&!dock.Dragging);
            }
            check("Stage cards leave transparent input gaps instead of a full-height rail",stage.DiagnosticTransparentGap());
            var originalDockTile=dock.DiagnosticTileRoot(entries[0].Key);
            var originalStageCard=stage.DiagnosticCardRoot(entries[0].Handle);
            manager.SetFixture(entries.Take(2).ToArray());
            check("Closing an unrelated window preserves the retained Dock and Stage icon/card controls",originalDockTile!=null&&originalStageCard!=null&&ReferenceEquals(dock.DiagnosticTileRoot(entries[0].Key),originalDockTile)&&ReferenceEquals(stage.DiagnosticCardRoot(entries[0].Handle),originalStageCard));
            await Task.Delay(s.MayDockHoverAnimationMs*3+70);
            check("Dock item insertion/removal reflow settles without a perpetual rendering subscription",!dock.DiagnosticHasReflow&&!dock.DiagnosticMotion().Animating);
            manager.SetFixture(entries.ToArray());await Task.Delay(s.MayDockHoverAnimationMs*3+70);
            check("Re-opening the unrelated window preserves existing Dock and Stage cards and all thumbnails",ReferenceEquals(dock.DiagnosticTileRoot(entries[0].Key),originalDockTile)&&ReferenceEquals(stage.DiagnosticCardRoot(entries[0].Handle),originalStageCard)&&stage.NativeThumbnailCount==3);
            int writes=stage.DiagnosticPropertyWrites;
            var renamed=entries.ToArray();renamed[0]=renamed[0] with{Title="Synthetic title churn"};
            manager.SetFixture(renamed);await Task.Delay(80);
            check("Changing a window caption does not recreate its Dock or Stage control",ReferenceEquals(dock.DiagnosticTileRoot(entries[0].Key),originalDockTile)&&ReferenceEquals(stage.DiagnosticCardRoot(entries[0].Handle),originalStageCard));
            check("Caption-only refresh does not resend unchanged DWM preview properties",stage.DiagnosticPropertyWrites==writes);
            manager.SetFixture(entries.ToArray());
            if(Motion.Enabled&&!Motion.SimplifyEffects)
            {
                dock.DiagnosticLook(true);dock.DiagnosticAnimate(true);
                check("A stationary dock pointer does not restart a settled animation",!dock.DiagnosticMotion().Animating);
                dock.DiagnosticLook(false);
                stage.SetVisible(false);await Task.Delay(60);stage.SetVisible(true);await Task.Delay(s.MayDockHideAnimationMs+130);
                check("Reversing the Stage slide preserves native thumbnails and restores the full shaped contour",stage.IsVisible&&stage.NativeThumbnailCount==3&&stage.DiagnosticTransparentGap());
            }
            // Stage actions in this suite may affect ONLY explicitly
            // registered synthetic HWNDs owned by the isolated test process.
            manager.DiagnosticEnableWindowActions(entries.ToArray());
            var stageClick=stage.DiagnosticCardRoot(entries[0].Handle) as Button;
            bool activatedFixture=sources[1].Activate();await Task.Delay(80);
            var actionEvidence=new List<string>{$"Fixture Activate returned {activatedFixture}; foreground={Native.GetForegroundWindow()}; expected={entries[1].Handle}"};
            if(Native.GetForegroundWindow()!=entries[1].Handle&&Environment.GetCommandLineArgs().Contains("--interactive-stage-test"))
            {
                // A genuine click in an isolated synthetic window gives this
                // process normal foreground permission (never attach input or
                // force a real user's foreground window).
                var ready=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var consent=new Button{Content="Нажми для теста переключения окон",Padding=new Thickness(20),FontSize=15};
                System.Windows.Automation.AutomationProperties.SetAutomationId(consent,"MayBiSyntheticStageActivationConsent");
                var prompt=new Window{Title="MayBi · synthetic activation test",Content=consent,Width=340,Height=115,WindowStartupLocation=WindowStartupLocation.CenterScreen,ShowInTaskbar=true,Topmost=true,ShowActivated=true};
                consent.Click+=(_,_)=>ready.TrySetResult(true);prompt.Closed+=(_,_)=>ready.TrySetResult(false);
                bool receivedInput=false;
                StageInputPrompt=prompt;
                try
                {
                    prompt.Show();receivedInput=await ready.Task.WaitAsync(TimeSpan.FromMinutes(2));
                    // Transfer focus while the process still owns the window
                    // that received the actual click.
                    if(receivedInput){sources[1].Activate();await Task.Delay(50);}
                }
                catch(TimeoutException){}
                finally{StageInputPrompt=null;if(prompt.IsLoaded)prompt.Close();}
                actionEvidence.Add($"After input foreground={Native.GetForegroundWindow()}; expected={entries[1].Handle}; input={receivedInput}");
            }
            bool activationReady=Native.GetForegroundWindow()==entries[1].Handle;
            check("Stage activation fixture acquires normal foreground permission before testing native window actions",activationReady);
            if(!activationReady)actionEvidence.Add("BLOCKED: Windows denied foreground before the first Stage click. No activate/minimize/restore sequence was verified; rerun --interactive-stage-test with genuine input in the synthetic prompt.");
            if(stageClick!=null&&activationReady)
            {
                async Task<DockWindowActionResult> ClickStage()
                {
                    stageClick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    return await (manager.DiagnosticLastWindowAction??throw new InvalidOperationException("Stage click did not invoke the fixture action."));
                }
                var opened=await ClickStage();actionEvidence.Add($"Open: {opened}; foreground={Native.GetForegroundWindow()}; target={entries[0].Handle}; iconic={Native.IsIconic(entries[0].Handle)}");
                check("Stage click activates its exact ordinary source HWND",opened.Succeeded&&opened.Status==DockWindowActionStatus.Activated&&Native.GetForegroundWindow()==entries[0].Handle);
                var hidden=await ClickStage();actionEvidence.Add($"Second: {hidden}; foreground={Native.GetForegroundWindow()}; iconic={Native.IsIconic(entries[0].Handle)}");
                check("Second Stage click on the active window minimizes the same source HWND",hidden.Succeeded&&hidden.Status==DockWindowActionStatus.Minimized&&Native.IsIconic(entries[0].Handle));
                var restoredStage=await ClickStage();actionEvidence.Add($"Restore: {restoredStage}; foreground={Native.GetForegroundWindow()}; iconic={Native.IsIconic(entries[0].Handle)}");
                check("Third Stage click restores the same minimized source and activates it",restoredStage.Succeeded&&restoredStage.Status==DockWindowActionStatus.Activated&&!Native.IsIconic(entries[0].Handle)&&Native.GetForegroundWindow()==entries[0].Handle);
            }
            else if(stageClick==null)check("Stage click can address a synthetic source",false);
            File.WriteAllLines(Path.Combine(directory,"stage-window-actions.txt"),actionEvidence);
            s.MayStageHideActive=true;app.ChangeSettings();stage.SetWindows(entries.ToArray(),entries[0].Handle);await Task.Delay(80);
            check("Active Stage window disappears from the full preview list, leaving a separate compact minimize chip",stage.WindowCount==2&&stage.NativeThumbnailCount==2&&stage.DiagnosticCardRoot(entries[0].Handle)==null&&stage.DiagnosticActiveChip(entries[0].Handle)!=null);
            StartVisualDiagnostics.Save(stage,Path.Combine(directory,"maystage-active-chip.png"));
            stage.SetWindows(entries.ToArray(),entries[1].Handle);await Task.Delay(60);
            check("Activating another local window restores the previous Stage preview and moves only the active chip",stage.DiagnosticCardRoot(entries[0].Handle)!=null&&stage.DiagnosticCardRoot(entries[1].Handle)==null&&stage.DiagnosticActiveChip(entries[1].Handle)!=null);
            s.MayStageHideActive=false;app.ChangeSettings();manager.SetFixture(entries.ToArray());
            var pathless=entries.Select(w=>w with{Path="",AppId=null}).ToArray();
            manager.SetFixture(pathless);
            check("Unreadable process path retains each distinct actual window in Dock and Stage without a fake launch target",stage.WindowCount==3&&pathless.All(w=>!DockPinPolicy.Valid(w.Shortcut)&&dock.DiagnosticTileRoot(w.Key)!=null)&&pathless.Select(w=>w.Key).Distinct().Count()==3);
            manager.SetFixture(entries.ToArray());
            s.MayDockLibraryEnabled=true;s.MayDockLibraryInitialized=true;s.MayDockLibraryPersonalInitialized=true;s.MayDockLibraryMode="All";
            s.MayDockLibraryCatalog=Enumerable.Range(1,125).Select(i=>new Shortcut{Name=$"Fixture application {i:00}",Target=$@"C:\Fixture\App{i:00}.lnk"}).ToList();
            s.MayDockLibraryCatalog.AddRange([new Shortcut{Name="Valheim",Target=@"C:\Fixture\SyntheticGame.lnk"},new Shortcut{Name="Firefox",Target=@"C:\Fixture\SyntheticBrowser.lnk"}]);
            s.MayDockLibraryApps=[s.MayDockLibraryCatalog[0],s.MayDockLibraryCatalog[3]];
            for(int j=0;j<7;j++)
            {
                const int size=96;var rgba=new byte[size*size*4];
                for(int y=0;y<size;y++)for(int x=0;x<size;x++)
                {
                    double radius=17+(j%3)*3;bool content=Math.Pow(x-48,2)+Math.Pow(y-48,2)<radius*radius;
                    bool outline=j==0&&x>=7&&x<=88&&y>=7&&y<=88&&(x==7||x==88||y==7||y==88);if(!content&&!outline)continue;
                    int k=(y*size+x)*4;rgba[k]=(byte)(outline?255:55+j*27);rgba[k+1]=(byte)(outline?255:185-j*18);rgba[k+2]=(byte)(outline?255:65+j*22);rgba[k+3]=255;
                }
                var image=BitmapSource.Create(size,size,96,96,PixelFormats.Bgra32,null,rgba,size*4);image.Freeze();
                s.MayDockCustomIcons[MayDockLibraryPolicy.Id(s.MayDockLibraryCatalog[j])]=DockPersonalization.SaveIcon(app.Store.DirectoryPath,image);
            }
            s.MayDockCustomNames[MayDockLibraryPolicy.Id(s.MayDockLibraryCatalog[0])]="Fixture renamed app";
            // Give the recommendation strip real synthetic usage, known game
            // categorization and actual supplied artwork, not placeholder glyphs.
            s.MayDockCustomIcons[MayDockLibraryPolicy.Id(s.MayDockLibraryCatalog[125])]=s.MayDockCustomIcons[MayDockLibraryPolicy.Id(s.MayDockLibraryCatalog[6])];
            for(int i=0;i<5;i++)MayDockLibraryExtras.RecordLaunch(s,s.MayDockLibraryCatalog[i],100+i);
            MayDockLibraryExtras.RecordLaunch(s,s.MayDockLibraryCatalog[0],200);
            app.ChangeSettings();
            manager.OpenLibrary();await Task.Delay(200);
            var library=manager.Library;
            if(library!=null&&library.IsVisible)
            {
                library.DiagnosticRibbonInstallDates(new Dictionary<string,long>{{s.MayDockLibraryCatalog[5].Name,300}});
                check("MayDock library opens and offers multiple application pages",library.PageCount>=2&&library.VisibleAppCount>0&&dock.IsVisible);
                library.DiagnosticSettings();await Task.Delay(80);
                check("All uses the compact settings panel behind its icon-only gear",library.DiagnosticSettingsOpen&&library.DiagnosticSettingsWidth<=340&&Diagnostics.Descendants(library).OfType<Button>().Any(b=>UI.Identity(b)=="Library layout"&&b.Content is not TextBlock));
                var allBoard=library.DiagnosticBoardSize();int allPages=library.PageCount;
                var smallAll=library.DiagnosticFieldResize(60,60);await Task.Delay(80);
                check("Changing All field size reflows actual pages without altering the independent personal library",smallAll.Width<allBoard.Width&&smallAll.Height<allBoard.Height&&library.PageCount>=allPages&&s.MayDockLibraryApps.Count==2);
                library.DiagnosticFieldResize(100,100);await Task.Delay(80);
                StartVisualDiagnostics.Save(library,Path.Combine(directory,"maydock-library-settings-all.png"));library.DiagnosticSettings();
                check("All layout sliders retain loaded controls and artwork when page membership stays the same",library.DiagnosticAllLayoutReuse());
                library.DiagnosticPage(1);check("Library navigates to its second page",library.CurrentPage==1&&library.VisibleAppCount>0);
                var originalDensity=library.DiagnosticDensity();int oldPersonalIcon=s.MayDockLibraryIconSize,oldAllIcon=s.MayDockLibraryAllIconSize;
                s.MayDockLibraryAllIconSize=52;app.ChangeSettings();await Task.Delay(160);var dense=library.DiagnosticDensity();
                check("All dynamically packs more rows and columns after reducing icon size without changing Mine",originalDensity.Rows>3&&dense.Rows>originalDensity.Rows&&dense.Columns>=originalDensity.Columns&&s.MayDockLibraryIconSize==oldPersonalIcon);
                StartVisualDiagnostics.Save(library,Path.Combine(directory,"maydock-all-dense.png"));s.MayDockLibraryAllIconSize=oldAllIcon;app.ChangeSettings();await Task.Delay(120);
                library.DiagnosticCategory("Games");check("All category sidebar filters the actual catalogue while preserving personal collection",library.VisibleAppCount==1&&s.MayDockLibraryApps.Count==2);
                StartVisualDiagnostics.Save(library,Path.Combine(directory,"maydock-all-games.png"));library.DiagnosticCategory(null);
                check("Sort control is an icon-only button with a localized tooltip",Diagnostics.Descendants(library).OfType<Button>().Any(b=>UI.Identity(b)=="Sort applications"&&b.Content is FrameworkElement&&b.Content is not TextBlock&&b.ToolTip!=null));
                library.DiagnosticPage(1);
                library.DiagnosticSearch("application 59");check("Library search finds a result from another page",library.PageCount==1&&library.VisibleAppCount==1);
                library.DiagnosticSearch("");check("Clearing search restores the previous page and full arrangement",library.PageCount>=2&&library.CurrentPage==1);
                library.DiagnosticPage(0);
                await Task.Delay(180);StartVisualDiagnostics.Save(library,Path.Combine(directory,"maydock-library.png"));
                library.DiagnosticMode(false);await Task.Delay(120);check("Mine shows only two manually curated items",library.PageCount==1&&library.VisibleAppCount==2);
                StartVisualDiagnostics.Save(library,Path.Combine(directory,"maydock-library-mine.png"));
                s.MayDockLibrarySearchAllApps=true;app.ChangeSettings();library.DiagnosticSearch("application 59");
                check("Global search finds catalogue applications from Mine",library.VisibleAppCount==1);
                StartVisualDiagnostics.Save(library,Path.Combine(directory,"maydock-library-global-search.png"));
                s.MayDockLibrarySearchAllApps=false;app.ChangeSettings();
                check("Local search limits Mine to personal applications",library.VisibleAppCount==0);
                library.DiagnosticSearch("");s.MayDockLibrarySearchAllApps=true;app.ChangeSettings();
                var gridBoard=library.DiagnosticBoardSize();s.MayDockLibrarySnapToGrid=false;app.ChangeSettings();await Task.Delay(120);var freeBoard=library.DiagnosticBoardSize();
                var far=library.DiagnosticPlace(MayDockLibraryPolicy.Id(s.MayDockLibraryApps[0]),.89,.79);await Task.Delay(80);
                check("Free library mode expands to the usable board and places the actual visual far from its default cell",freeBoard.Width>=gridBoard.Width&&freeBoard.Height>=gridBoard.Height&&far.X>freeBoard.Width*.65&&far.Y>freeBoard.Height*.5);
                StartVisualDiagnostics.Save(library,Path.Combine(directory,"maydock-library-free.png"));
                s.MayDockLibrarySnapToGrid=true;app.ChangeSettings();await Task.Delay(80);
                check("Library backdrop is clear by default",library.DiagnosticLibraryMaterial.Radius==0&&!library.DiagnosticLibraryMaterial.WallpaperOnly&&!MayFinderGlass.BackdropActive(library));
                s.MayDockLibraryBlur=0;app.ChangeSettings();await Task.Delay(100);check("Zero library blur removes the wallpaper effect and keeps native backdrop disabled",Math.Abs(library.DiagnosticLibraryMaterial.Radius)<.001&&!library.DiagnosticLibraryMaterial.WallpaperOnly&&!MayFinderGlass.BackdropActive(library));
                s.MayDockLibraryBlur=25;app.ChangeSettings();await Task.Delay(100);
                library.DiagnosticSearch("renamed");check("Mine search sees the personalized display name",library.VisibleAppCount==1);
                library.DiagnosticMode(true);library.DiagnosticSearch("application 59");check("All search finds applications that are absent from Mine",library.VisibleAppCount==1);
                library.DiagnosticSearch("");s.MayDockLibraryDim=25;s.GlassOpacity=.2;app.ChangeSettings();await Task.Delay(100);
                var low=library.DiagnosticLibraryMaterial.Material as GradientBrush;StartVisualDiagnostics.Save(library,Path.Combine(directory,"library-glass-low.png"));
                s.GlassOpacity=1;app.ChangeSettings();await Task.Delay(100);var high=library.DiagnosticLibraryMaterial.Material as GradientBrush;
                check("Global glass setting changes the open library's actual material without changing icon opacity",low!=null&&high!=null&&low.GradientStops[0].Color.A<high.GradientStops[0].Color.A&&library.Opacity==1);
                StartVisualDiagnostics.Save(library,Path.Combine(directory,"library-glass-high.png"));s.GlassOpacity=.65;app.ChangeSettings();
                library.DiagnosticMode(false);library.DiagnosticSearch("");library.DiagnosticEditing(true);
                int pageCount=library.PageCount;string firstId=MayDockLibraryPolicy.Id(s.MayDockLibraryApps[0]);library.DiagnosticSelect(firstId);
                await Task.Delay(100);check("Personal editor creates stable independent page records and selects an icon",s.MayDockLibraryPagesInitialized&&s.MayDockLibraryPages.Count==pageCount&&s.MayDockLibraryApps.Count==2);
                check("Personal editor slider resizes the selected icon without recreating loaded controls",library.DiagnosticResizeSelected(120));
                check("Personal settings remain compact and expose editing only through the gear",library.DiagnosticSettingsOpen&&library.DiagnosticSettingsWidth<=340&&!Diagnostics.Descendants(library).OfType<Button>().Any(b=>UI.Identity(b)=="Edit my pages"));
                check("Grid and Free placement toggles preserve the exact visual positions and retained icon controls",library.DiagnosticPlacementRoundTrip());
                check("Ctrl selection applies one shared icon size to multiple personal application tiles",library.DiagnosticBatchSelection(firstId,MayDockLibraryPolicy.Id(s.MayDockLibraryApps[1])));
                var fineBefore=library.DiagnosticGridCenters().Length;check("Personal grid precision increases the actual snap lattice without losing page apps",library.DiagnosticFinerGrid(fineBefore));
                var mineBoard=library.DiagnosticBoardSize();var smallMine=library.DiagnosticFieldResize(65,65);await Task.Delay(80);
                check("Personal field dimensions are adjustable independently of All",smallMine.Width<=mineBoard.Width&&smallMine.Height<=mineBoard.Height&&s.MayDockLibraryAllFieldWidth==100&&s.MayDockLibraryApps.Count==2);
                check("Personal grid editor locks an actual selected icon and Undo restores that lock",library.DiagnosticLockAndUndo(firstId));
                check("Personal grid controls update saved column count and hide the rendered guides",library.DiagnosticDensityAndGuides());
                StartVisualDiagnostics.Save(library,Path.Combine(directory,"maydock-library-editor.png"));
                library.DiagnosticCreatePage();await Task.Delay(100);
                check("Personal editor creates an actual empty persistent page without losing other apps",library.PageCount==pageCount+1&&library.VisibleAppCount==0&&s.MayDockLibraryApps.Count==2&&s.MayDockLibraryPages.Last().AppIds.Count==0);
                StartVisualDiagnostics.Save(library,Path.Combine(directory,"maydock-library-editor-empty.png"));
                library.DiagnosticEditing(false);check("Empty personal page remains a page when editing is finished",library.PageCount==pageCount+1);
                library.DiagnosticPage(0);
                await Task.Delay(180);
                check("Smart library ribbon has directly usable application artwork below page navigation, outside the application board",library.DiagnosticRibbonCount>=3&&library.DiagnosticRibbonAtBottom&&library.DiagnosticRibbonHasIcons);
                string[] recommendedRibbon=library.DiagnosticRibbonIds;
                library.DiagnosticRibbonKind("Games");check("Games ribbon shows only the verified game target, without changing Mine",library.DiagnosticRibbonIds.SequenceEqual(new[]{MayDockLibraryPolicy.Id(s.MayDockLibraryCatalog[125])})&&s.MayDockLibraryApps.Count==2);
                library.DiagnosticRibbonKind("Installed");check("Installation ribbon exposes the actual evidence-backed shortcut",library.DiagnosticRibbonIds.SequenceEqual(new[]{MayDockLibraryPolicy.Id(s.MayDockLibraryCatalog[5])}));
                library.DiagnosticRibbonKind("Frequent");check("Frequent ribbon preserves launch frequency order",library.DiagnosticRibbonIds.FirstOrDefault()==firstId);
                library.DiagnosticRibbonKind("Recommended");check("Changing ribbon modes preserves recommendation identity order",library.DiagnosticRibbonIds.SequenceEqual(recommendedRibbon));
                await Task.Delay(100);StartVisualDiagnostics.Save(library,Path.Combine(directory,"maydock-library-bottom-ribbon.png"));
                library.DiagnosticPage(0);library.DiagnosticEditing(true);
                var centres=library.DiagnosticGridCenters();var xs=centres.Select(p=>p.X).Distinct().Order().ToArray();var ys=centres.Select(p=>p.Y).Distinct().Order().ToArray();
                static bool Regular(double[] values)=>values.Length<3||values.Skip(2).Select((v,i)=>Math.Abs((v-values[i+1])-(values[i+1]-values[i]))<.001).All(v=>v);
                check("Library grid guides use a regular lattice for every artwork size",centres.Length>0&&Regular(xs)&&Regular(ys));
                library.DiagnosticCreatePage();
                var syntheticGroup=new MayDockAppGroup{Name="Fixture work folder",Kind=MayDockAppGroupKind.Folder,Items=s.MayDockLibraryCatalog.Take(2).Select(DockAppGroupPolicy.Copy).ToList()};
                s.MayDockAppGroups.Add(syntheticGroup);string groupIdentity=DockAppGroupPolicy.Identity(syntheticGroup);
                foreach(string kind in new[]{"Section","Label","Separator","Spacer"})library.DiagnosticAddPageElement(kind);
                library.DiagnosticAddPageElement("Group",groupIdentity);await Task.Delay(120);
                check("Expanded personal page editor creates four structural elements and a real group reference instead of fake applications",library.DiagnosticPageElements==5&&library.DiagnosticPageGroup(groupIdentity)&&s.MayDockLibraryApps.Count==2);
                StartVisualDiagnostics.Save(library,Path.Combine(directory,"maydock-library-custom-page-editor.png"));
                library.DiagnosticEditing(false);await Task.Delay(80);StartVisualDiagnostics.Save(library,Path.Combine(directory,"maydock-library-custom-page.png"));
                check("Real group tile remains usable on the personal page when editing stops; spacer is hidden",library.DiagnosticPageGroup(groupIdentity)&&library.DiagnosticPageElements==4);
                library.DiagnosticEditing(true);
                library.DiagnosticCreatePage();
                string[] originalWidgetKinds=["Clock","Notes","Calendar","Monitoring"];foreach(string kind in originalWidgetKinds)library.DiagnosticAddWidget(kind);
                await Task.Delay(100);
                check("Personal page supports clock notes calendar and monitoring widgets without adding catalog shortcuts",library.DiagnosticWidgetCount==4&&library.DiagnosticWidgetKinds.Order().SequenceEqual(originalWidgetKinds.Order())&&s.MayDockLibraryApps.Count==2);
                check("Monitoring page requests only the shared CPU and RAM streams",app.FinderWidgets?.DiagnosticLibraryWidgetDemand==(MayFinderEdgeDemand.Cpu|MayFinderEdgeDemand.Ram));
                StartVisualDiagnostics.Save(library,Path.Combine(directory,"maydock-library-page-widgets-editor.png"));library.DiagnosticEditing(false);await Task.Delay(80);
                StartVisualDiagnostics.Save(library,Path.Combine(directory,"maydock-library-page-widgets.png"));
                library.DiagnosticMode(true);check("All hides personal widgets and releases their shared monitoring demand",library.DiagnosticWidgetCount==0&&app.FinderWidgets?.DiagnosticLibraryWidgetDemand==MayFinderEdgeDemand.None);
                library.DiagnosticMode(false);library.DiagnosticPage(library.PageCount-1);
                check("Library visibility state is stable while layout, search and sort settings change",app.DesktopLibraryVisible);
                await library.DiagnosticAdvanced(directory,check);
                await library.DiagnosticNewWidgets(directory,check);
                library.Close();check("Closing the library clears the desktop visibility lease",!app.DesktopLibraryVisible);
                check("Closing the library releases every monitoring widget demand",app.FinderWidgets?.DiagnosticLibraryWidgetDemand==MayFinderEdgeDemand.None);
            }
            else check("MayDock library opens",false);
            s.MayDockHiddenUtilities=["utility:start","utility:recycle"];s.MayDockCustomNames["utility:library"]="Fixture library";app.ChangeSettings();await Task.Delay(120);
            check("Dock utility controls hide selected items without deleting pinned/running apps",dock.TileCount==6&&!Diagnostics.Descendants(dock).OfType<Button>().Any(b=>UI.Identity(b)=="MayBi Start"||UI.Identity(b)=="Recycle bin"));
            s.MayDockHiddenUtilities=[];s.MayDockCustomNames.Remove("utility:library");app.ChangeSettings();
            sources[1].WindowState=WindowState.Minimized;
            var minimized=entries.ToArray();
            minimized[1]=minimized[1] with{Minimized=true};
            manager.SetFixture(minimized);
            bool FallbackIsReady()=>stage.WindowCount==3&&stage.NativeThumbnailCount==2&&stage.DiagnosticCardRoot(entries[1].Handle)!=null;
            long fallbackDeadline=Environment.TickCount64+1500;
            while(!FallbackIsReady()&&Environment.TickCount64<fallbackDeadline)await Task.Delay(30);
            File.AppendAllLines(Path.Combine(directory,"stage-window-actions.txt"),[$"Minimized fallback: source iconic={Native.IsIconic(entries[1].Handle)}; windows={stage.WindowCount}; visible cards={stage.VisibleCardCount}; native thumbnails={stage.NativeThumbnailCount}"]);
            check("Minimized window remains represented in Stage with a fallback",Native.IsIconic(entries[1].Handle)&&FallbackIsReady());
            s.MayStageIncludeMinimized=false;app.ChangeSettings();await Task.Delay(120);
            check("Stage minimized-window filter removes only its card",stage.WindowCount==2&&stage.NativeThumbnailCount==2&&stage.DiagnosticCardRoot(entries[1].Handle)==null);
            sources[1].WindowState=WindowState.Normal;
            s.MayStageIncludeMinimized=true;s.ReduceMotion=true;s.MayStageVisibility="Smart";app.ChangeSettings();manager.SetFixture(entries.ToArray());
            var panel=stage.DesiredPixels;
            var source=entries[0].Handle;
            VisibilitySnapshot MoveForegroundFixture(long sequence,double x)
            {
                // Move only the fixture HWND without changing the user's focus.
                // The isolated coordinator receives its measured physical bounds.
                if(!Native.SetWindowPos(source,IntPtr.Zero,(int)x,(int)(panel.Top+12),0,0,0x15)||!Native.GetWindowRect(source,out var bounds))
                    throw new InvalidOperationException("The synthetic Stage foreground fixture could not be placed.");
                var frame=new Rect(bounds.Left,bounds.Top,bounds.Right-bounds.Left,bounds.Bottom-bounds.Top);
                return clear with{Sequence=sequence,Eligible=true,Foreground=source,ExternalForeground=source,RuleWindow=source,Frame=frame,WindowBounds=frame};
            }
            var normal=MoveForegroundFixture(2,stage.WorkPixels.Left+20);
            visibility.DiagnosticPublish(normal);await Task.Delay(120);
            check("Smart Stage stays visible when the ordinary foreground window leaves its edge clear",stage.IsVisible&&stage.NativeThumbnailCount==3);
            visibility.DiagnosticPublish(MoveForegroundFixture(3,panel.Left+12));await Task.Delay(120);
            check("Smart Stage hides and releases thumbnails when an ordinary foreground window overlaps it",!stage.IsVisible&&stage.NativeThumbnailCount==0);
            visibility.DiagnosticPublish(MoveForegroundFixture(4,stage.WorkPixels.Left+20));await Task.Delay(120);
            check("Smart Stage returns with live thumbnails when the same foreground window moves away",stage.IsVisible&&stage.NativeThumbnailCount==3);
            visibility.DiagnosticPublish(normal with{Sequence=5,Maximized=true,Frame=stage.WorkPixels,WindowBounds=stage.WorkPixels});await Task.Delay(120);
            check("Smart Stage hides over a maximized window and releases thumbnails",!stage.IsVisible&&stage.NativeThumbnailCount==0);
            visibility.DiagnosticPublish(clear with{Sequence=6});await Task.Delay(120);
            check("Smart Stage restores on the desktop after maximized window",stage.IsVisible&&stage.NativeThumbnailCount==3);
            var game=clear with{Sequence=7,Eligible=true,Game=true,Foreground=entries[0].Handle,ExternalForeground=entries[0].Handle,RuleWindow=entries[0].Handle,Frame=new Rect(200,200,600,450),WindowBounds=new Rect(200,200,600,450)};
            visibility.DiagnosticPublish(game);await Task.Delay(120);
            check("Foreground game immediately hides both new surfaces and frees compositor relationships",!dock.IsVisible&&!stage.IsVisible&&stage.NativeThumbnailCount==0);
            visibility.DiagnosticPublish(clear with{Sequence=8});await Task.Delay(240);
            check("Leaving game restores MayDock and native stage previews",dock.IsVisible&&stage.IsVisible&&stage.NativeThumbnailCount==3);
            s.ReduceMotion=false;s.EcoMode=false;s.Performance="Balanced";s.AnimationMs=240;app.ChangeSettings();await Task.Delay(100);
            if(Motion.Enabled)
            {
                var dockHandle=new WindowInteropHelper(dock).Handle;
                Native.GetWindowRect(dockHandle,out var initial);
                dock.SetVisible(false);await Task.Delay(60);Native.GetWindowRect(dockHandle,out var intermediate);
                check("Bottom dock slides downward before becoming hidden",dock.IsVisible&&intermediate.Top>initial.Top);
                await Task.Delay(s.MayDockHideAnimationMs+100);check("Dock animation ends with a genuinely hidden window",!dock.IsVisible);
                dock.SetVisible(true);await Task.Delay(s.MayDockHideAnimationMs+100);Native.GetWindowRect(dockHandle,out var restored);
                check("Dock slides back to its original location",dock.IsVisible&&Math.Abs(restored.Top-initial.Top)<=1);
            }
            s.ReduceMotion=true;app.ChangeSettings();
            s.MayDockEdge="Left";app.ChangeSettings();await Task.Delay(150);
            check("Vertical dock reflows on a different edge without deleting pinned items",dock.DesiredPixels.Height>dock.DesiredPixels.Width&&dock.TileCount==6);
            dock.UpdateLayout();var upright=dock.DiagnosticIconLine();
            check($"Vertical dock keeps every icon on one line with more room at the edge ({upright.Spread:0.##}, {upright.Inner:0.#}, {upright.Outer:0.#})",upright.Spread<.6&&upright.Outer>upright.Inner);
            StartVisualDiagnostics.Save(dock,Path.Combine(directory,"maydock-vertical.png"));
            await DockPanelOptionsDiagnostics.Run(app,manager,directory,check);
            var settings=new SettingsWindow(app){ShowActivated=false};settings.Show();
            try
            {
                settings.OpenCategory("MayDock");await Task.Delay(170);
                bool TogglePresent(string id)=>Diagnostics.LogicalDescendants(settings).OfType<CheckBox>().Any(x=>UI.Identity(x)==id);
                check("MayDock has its own real settings page",TogglePresent("Enable MayDock")&&!TogglePresent("Enable MayStage"));
                settings.OpenSettingsSearchResult(new("Allow hiding Windows taskbars","WindowsIntegration","Original Windows taskbars","general-control:windowsTaskbars",""));
                await Task.Delay(170);
                var taskbar=Diagnostics.Descendants(settings).OfType<CheckBox>().SingleOrDefault(x=>UI.Identity(x)=="general-control:windowsTaskbars");
                if(taskbar!=null){Diagnostics.ExpandSettingsAncestors(taskbar);await Task.Delay(100);}
                check("Windows taskbar option is visible and safely disabled in the isolated profile",taskbar is {IsVisible:true,IsChecked:false}&&app.WindowsShell==null);
                settings.OpenCategory("MayStage");await Task.Delay(170);
                check("MayStage has its own real settings page",TogglePresent("Enable MayStage")&&!TogglePresent("Enable MayDock"));
                var stageToggle=Diagnostics.LogicalDescendants(settings).OfType<CheckBox>().Single(x=>UI.Identity(x)=="Enable MayStage");
                Diagnostics.ExpandSettingsAncestors(stageToggle);
                check("The stage placement tile opens to the actual Stage switch",stageToggle.IsVisible);
                settings.OpenSettingsSearchResult(new("Glass opacity","Appearance","Theme","illustrated-control:glassOpacity",""));
                await Task.Delay(150);
                var slider=Diagnostics.Descendants(settings).OfType<Slider>().SingleOrDefault(x=>UI.Identity(x)=="illustrated-control:glassOpacity");
                if(slider!=null)Diagnostics.ExpandSettingsAncestors(slider);
                check("Appearance settings expose the shared glass slider",slider!=null&&slider.Minimum==20&&slider.Maximum==100);
                if(slider!=null)
                {
                    double previousOpacity=s.GlassOpacity;
                    double opacity=Math.Abs(previousOpacity-.3)<.001?40:30;
                    slider.Value=opacity;await Task.Delay(150);
                    var apply=Diagnostics.Descendants(settings).OfType<Button>().Single(b=>UI.Identity(b)=="Apply changes");
                    check("Moving the actual glass slider stages opacity without changing global glass",apply.IsEnabled&&s.GlassOpacity==previousOpacity);
                    apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(300);
                    check("Apply commits the actual glass slider value to the global glass setting",Math.Abs(s.GlassOpacity-opacity/100)<.001);
                }
            }
            finally{settings.Close();}
        }
        finally{manager.Dispose();foreach(var w in sources)w.Close();visibility.DiagnosticPublish(clear);}
    }

    private static async Task CheckUtilityArtwork(App app,string directory,Action<string,bool> check)
    {
        var s=app.Settings;
        s.MayDockEnabled=true;
        s.MayDockVisibility="Always";
        s.MayDockIconSize=46;
        s.MayDockPins=[];
        s.MayDockMagnify=true;
        s.MayDockMagnification=75;
        s.MayDockHideAnimationMs=0;
        s.ReduceMotion=false;
        s.EcoMode=false;
        s.AnimationMs=240;
        app.ChangeSettings();
        using var manager=new MayDockCoordinator(app,true);
        manager.SetFixture([]);
        var dock=manager.Dock!;
        foreach(string edge in DockPlacement.Edges)
        {
            s.MayDockEdge=edge;
            app.ChangeSettings();
            await Task.Delay(120);
            foreach(string id in new[]{"utility:library","utility:recycle"})
            {
                var button=Diagnostics.Descendants(dock).OfType<Button>().Single(item=>item.Tag as string==id);
                var artwork=(FrameworkElement)((Grid)button.Content).Children[0];
                dock.DiagnosticLook(false);
                double scale=dock.DiagnosticLook(true,id).Scale;
                dock.UpdateLayout();
                var relevant=new Rect(new Point(),artwork.RenderSize);
                relevant.Inflate(-relevant.Width*.08,-relevant.Height*.08);
                var clipped=new List<string>();
                for(Visual? node=artwork;node!=null;node=VisualTreeHelper.GetParent(node) as Visual)
                {
                    if(VisualTreeHelper.GetClip(node) is {} clip)
                    {
                        var pixels=ReferenceEquals(artwork,node)?relevant:artwork.TransformToAncestor(node).TransformBounds(relevant);
                        var fits=clip.FillContainsWithDetail(new RectangleGeometry(pixels))==IntersectionDetail.FullyContains;
                        if(!fits)clipped.Add($"{node.GetType().Name} {clip.Bounds} vs {pixels}");
                    }
                    if(ReferenceEquals(node,dock))break;
                }
                check($"{edge} {id} magnifies without cutting its painted area ({scale:0.00}) {string.Join(" | ",clipped)}",scale>1.5&&clipped.Count==0);
                var target=dock.DiagnosticTooltipAnchor(button);
                var hoverBounds=artwork.TransformToAncestor(button).TransformBounds(relevant);
                bool gap=DockPlacement.Horizontal(edge)
                    ?target.Top+3<=hoverBounds.Top&&target.Bottom-3>=hoverBounds.Bottom
                    :target.Left+3<=hoverBounds.Left&&target.Right-3>=hoverBounds.Right;
                check($"{edge} {id} tooltip anchor clears magnified artwork",gap);
            }
            StartVisualDiagnostics.Save(dock,Path.Combine(directory,$"dock-utility-hover-{edge}.png"));
        }
        dock.DiagnosticLook(false);
        if(Environment.GetCommandLineArgs().Contains("--dock-artwork-uia"))
        {
            s.MayDockEdge="Bottom";
            app.ChangeSettings();
            await Task.Delay(150);
            dock.DiagnosticLook(true,"utility:library");
            long handle=new WindowInteropHelper(dock).Handle.ToInt64();
            check("Dock artwork fixture publishes its own native window",handle!=0);
            File.WriteAllText(Path.Combine(directory,"uia-windows.json"),
                System.Text.Json.JsonSerializer.Serialize(new{ProcessId=Environment.ProcessId,Dock=handle}));
            await NativeSettingsAutomationFixture.WaitForDriver(directory,check);
        }
    }
    [DllImport("dwmapi.dll")]private static extern int DwmFlush();
    [DllImport("user32.dll")]private static extern IntPtr WindowFromPoint(Native.Point point);
    [DllImport("user32.dll")]private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")]private static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
    [DllImport("gdi32.dll")]private static extern uint GetPixel(IntPtr dc,int x,int y);
}

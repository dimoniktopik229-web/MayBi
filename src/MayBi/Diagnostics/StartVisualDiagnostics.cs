using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class StartVisualDiagnostics
{
    internal static BitmapSource SyntheticIcon()
    {
        var info=new Info{Size=40,Width=32,Height=-32,Planes=1,Bits=32};var bitmap=CreateDIBSection(IntPtr.Zero,ref info,0,out var pointer,IntPtr.Zero,0);
        if(bitmap==IntPtr.Zero)throw new InvalidOperationException("Synthetic bitmap creation failed.");
        try
        {
            var pixels=new byte[32*32*4];for(int y=0;y<32;y++)for(int x=0;x<32;x++){int i=(y*32+x)*4;if((x-16)*(x-16)+(y-16)*(y-16)>130)continue;pixels[i]=220;pixels[i+1]=155;pixels[i+2]=65;pixels[i+3]=255;if(x>=14&&x<=18&&y>=8&&y<=16)pixels[i]=pixels[i+1]=pixels[i+2]=255;}
            Marshal.Copy(pixels,0,pointer,pixels.Length);return AppIconCache.ReadBitmap(bitmap)??throw new InvalidOperationException("Synthetic bitmap decoding failed.");
        }
        finally{DeleteObject(bitmap);}
    }
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(Environment.GetCommandLineArgs().Contains("--start-blur-native-proof"))
        {await CheckNativeGlassPixels(app,directory,check);return;}
        app.Settings.StartMenuEnabled=app.Settings.StartMenuPhonePanel=true;app.Settings.ReduceMotion=false;app.Settings.StartMenuCorner="BottomRight";app.Settings.HideFullscreen=false;Motion.Configure(app.Settings);
        var menu=new CornerStartWindow(app,true);int executed=0;using var timer=new StartPowerTimer(_=>executed++,_=>{});
        var icon=SyntheticIcon();var bytes=new byte[32*32*4];icon.CopyPixels(bytes,32*4,0);check("Shell icon preserves transparency and opaque white",bytes[3]==0&&bytes[(10*32+16)*4+3]==255&&bytes[(10*32+16)*4]==255);
        var board=new Border{Width=80,Height=80,Background=UI.Brush("#161719"),Child=new Image{Source=icon,Width=48,Height=48}};board.Measure(new(80,80));board.Arrange(new(0,0,80,80));Save(board,Path.Combine(directory,"icon-alpha.png"));
        menu.SetRecentFixture(new[]{new StartRecentItem("Тестовый проводник",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"Recently installed",DateTime.Today),new StartRecentItem("Тестовый документ с очень длинным названием для проверки границ.pdf","C:/synthetic/report.pdf","Recently opened",DateTime.Now.AddMinutes(-25)),new StartRecentItem("Тестовое открытие","C:/synthetic/open.txt","Recently opened",DateTime.Today),new StartRecentItem("Дополнительный документ","C:/synthetic/extra.txt","Recently opened",DateTime.Now.AddMinutes(-25))});
        menu.SetPhoneFixture(new(true,"Тестовый телефон",IntPtr.Zero,Rect.Empty,""));
        try
        {
            menu.Show();menu.Open();await Task.Delay(650);Save(menu,Path.Combine(directory,"start-home.png"));Save(menu,Path.Combine(directory,"start-home-125.png"),1.25);Save(menu,Path.Combine(directory,"start-home-150.png"),1.5);
            {
                app.Productivity.AddTask("Купить молоко");app.Productivity.AddTask("Позвонить мастеру по поводу окна на кухне");app.Productivity.AddTask("Сделать резервную копию");
                var todo=new CustomWidgetDefinition{Name="Дела",Blocks=["tasks"],Width=280};var widget=new CustomWidgetWindow(app,todo){ShowActivated=false};
                try
                {
                    widget.Configure(todo);widget.UpdateValues();widget.Show();await Task.Delay(300);widget.UpdateValues();Save(widget,Path.Combine(directory,"widget-todo.png"),1.5,backdrop:UI.Brush("#2B3440"));
                    int open=app.Productivity.Tasks.Count(t=>!t.Done);
                    Diagnostics.Descendants(widget).OfType<Button>().First(button=>System.Windows.Automation.AutomationProperties.GetName(button).Contains("Купить молоко")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    check("To-do widget completes a task from the desktop",app.Productivity.Tasks.Count(t=>!t.Done)==open-1);
                }
                finally{widget.Close();}
            }
            {
                var light=new CustomWidgetDefinition{Name="Яркость",Blocks=["brightness"],Width=300};var widget=new CustomWidgetWindow(app,light){ShowActivated=false};
                try
                {
                    widget.Configure(light);widget.UpdateValues();widget.Show();await Task.Delay(300);widget.UpdateValues();Save(widget,Path.Combine(directory,"widget-brightness.png"),1.5,backdrop:UI.Brush("#2B3440"));
                    var slider=Diagnostics.Descendants(widget).OfType<Slider>().FirstOrDefault();
                    check("Brightness widget shows the fixture level and never writes in diagnostics",slider is {IsEnabled:true,Value:60});
                }
                finally{widget.Close();}
            }
            check("Monitor brightness converts its own range to percent and back",DisplayBrightness.ToPercent(20,60,100)==50 && DisplayBrightness.FromPercent(20,50,100)==60 && DisplayBrightness.ToPercent(5,5,5)==0);
            {
                // Real program icons are skipped elsewhere in diagnostics, so check their slots here.
                string system=Environment.GetFolderPath(Environment.SpecialFolder.System),windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                var samples=new[]{("Проводник",Path.Combine(windows,"explorer.exe")),("Блокнот с очень длинным названием программы",Path.Combine(system,"notepad.exe")),("Командная строка",Path.Combine(system,"cmd.exe")),("Диспетчер задач",Path.Combine(system,"Taskmgr.exe"))}
                    .Select(x=>new StartRecentItem(x.Item1,x.Item2,"Recently installed",DateTime.Now)).ToArray();
                var settings=new Settings{StartContentMode="Recent",StartRecommendedRows=2};
                foreach(double width in new[]{393d,700d})
                {
                    var host=new Window{ShowActivated=false,ShowInTaskbar=false,WindowStyle=WindowStyle.None,Width=width,SizeToContent=SizeToContent.Height,Background=UI.Brush("#1B1B1E"),Left=0,Top=0};
                    try
                    {
                        host.Content=new Border{Padding=new(12),Child=CornerStartWindow.StartContentVisual(samples,settings,MayFinderAppearance.Live,true)};
                        host.Show();await Task.Delay(1500);host.UpdateLayout();
                        Save(host,Path.Combine(directory,"start-recent-icons-"+(int)width+".png"),1.75);
                        var spilled=Diagnostics.Descendants(host).OfType<Image>().Where(image=>image.IsVisible&&image.Parent is ShortcutIcon slot&&(image.ActualWidth>slot.ActualWidth+.5||image.ActualHeight>slot.ActualHeight+.5)).Count();
                        int loaded=Diagnostics.Descendants(host).OfType<Image>().Count(image=>image.Parent is ShortcutIcon);
                        check("Program icons stay inside their slots at width "+(int)width+" ("+loaded+" loaded)",loaded>0&&spilled==0);
                    }
                    finally{host.Close();}
                }
            }
            {
                // The real menu with real icons, pins and recent apps at its smallest and a large size.
                string system=Environment.GetFolderPath(Environment.SpecialFolder.System),windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                var programs=new[]{("Проводник",Path.Combine(windows,"explorer.exe")),("Блокнот с очень длинным названием программы",Path.Combine(system,"notepad.exe")),("Командная строка",Path.Combine(system,"cmd.exe")),("Диспетчер задач",Path.Combine(system,"Taskmgr.exe"))};
                var pins=app.Settings.Shortcuts.ToList();app.Settings.Shortcuts.AddRange(programs.Select(x=>new Shortcut{Name=x.Item1,Target=x.Item2}));
                StartRecentItem[]? original=null;
                try
                {
                    foreach(var (name,w,h) in new[]{("min",480d,480d),("big",900d,900d)})
                    {
                        menu.ResizeTo(w,h);var previous=menu.ShowRecentSample(programs.Select(x=>new StartRecentItem(x.Item1,x.Item2,"Recently installed",DateTime.Now)).ToArray());original??=previous;
                        await Task.Delay(1200);menu.UpdateLayout();
                        Save(menu,Path.Combine(directory,"start-icons-"+name+".png"),1.75);
                        var slots=Diagnostics.Descendants(menu).OfType<ShortcutIcon>().Where(slot=>slot.IsVisible).ToArray();
                        check("Start icons stay inside their slots at "+name+" size ("+slots.Length+" shown)",slots.Length>0&&slots.All(slot=>slot.Children.OfType<Image>().All(image=>image.ActualWidth<=slot.ActualWidth+.5&&image.ActualHeight<=slot.ActualHeight+.5)));
                    }
                }
                finally{app.Settings.Shortcuts.Clear();app.Settings.Shortcuts.AddRange(pins);if(original!=null)menu.ShowRecentSample(original,false);}
            }
            if(menu.BackgroundMenu is {} quick){quick.IsOpen=true;await Task.Delay(400);Save(quick,Path.Combine(directory,"start-menu.png"),1.25);quick.IsOpen=false;await Task.Delay(200);}
            foreach(var (name,w,h) in new[]{("large",780d,700d),("small",480d,480d)})
            {menu.ResizeTo(w,h);await Task.Delay(500);Save(menu,Path.Combine(directory,"start-home-"+name+".png"));}
            app.Settings.StartMenuWidth=app.Settings.StartMenuHeight=0;menu.ResizeTo(580,520);app.Settings.StartMenuWidth=app.Settings.StartMenuHeight=0;await Task.Delay(300);
            CheckApprovedHome(menu,check);
            await CheckPairedGlass(app,menu,directory,check);
            await CheckBackgroundDraft(app,menu,directory,check);
            await CheckBackgroundPixels(app,menu,directory,check);
            await CheckStartAppearanceSettings(app,menu,directory,check);
            await CheckPhonePanel(app,directory,check);
            var all=Diagnostics.Descendants(menu).OfType<Button>().First(b=>UI.Identity(b)=="History");all.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(50);check("Recent expansion retains extra items",Diagnostics.Descendants(menu).OfType<TextBlock>().Any(t=>t.Text=="Дополнительный документ"));Diagnostics.Descendants(menu).OfType<Button>().First(b=>UI.Identity(b)=="Show less").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var power=Diagnostics.Descendants(menu).OfType<Button>().First(b=>UI.Identity(b)=="Power");var recentTitle=Diagnostics.Descendants(menu).OfType<TextBlock>().First(t=>t.Text==Localization.Text("Recently used"));check("Action icons stay above Recent",power.TranslatePoint(new Point(0,power.ActualHeight),menu).Y<=recentTitle.TranslatePoint(new Point(),menu).Y);
            ExternalAppIcons.DiagnosticIcon("Synthetic.Editor",icon);app.Notifications.ClearHistory();var noticeSettings=new Settings{NotificationDelivery="Notch",ExternalNotifications=true};for(int i=0;i<4;i++)app.Notifications.Post(noticeSettings,new("external","Согласование макета "+i,"Тестовое длинное уведомление. Это синтетический текст для проверки компактности и ограничения двух строк.",null,"Тестовое приложение","Synthetic.Editor"),false,_=>{},DateTimeOffset.UtcNow.AddMinutes(-i));
            var panel=new StartCompanionPanel(app,_=>{},()=>{},()=>{});try{panel.Select(CompanionPage.Notifications);panel.Place(80,80,1,536,1);await Task.Delay(150);Save(panel,Path.Combine(directory,"notifications-compact.png"));check("Notification source shows cached app image",Diagnostics.Descendants(panel).OfType<Image>().Any(i=>ReferenceEquals(i.Source,icon)));}finally{panel.Close();app.Notifications.Clear();app.Notifications.ClearHistory();}
            menu.DiagnosticShowPower(timer,false);await Task.Delay(500);Save(menu,Path.Combine(directory,"power-quick.png"),1.5);menu.HidePower(true);
            app.Settings.StartMenuKeepOpen=true;menu.ApplySettings();await Task.Delay(300);Save(menu,Path.Combine(directory,"start-kept-open.png"),1.5);app.Settings.StartMenuKeepOpen=false;menu.ApplySettings();await Task.Delay(200);
            menu.DiagnosticShowPower(timer);await Task.Delay(60);Save(menu,Path.Combine(directory,"start-power-060.png"));await Task.Delay(80);Save(menu,Path.Combine(directory,"start-power-140.png"));await Task.Delay(340);check("Power drop stays inside open Start",menu.PowerFlyoutOpen&&menu.IsOpen);Save(menu,Path.Combine(directory,"start-power.png"));Save(menu.PowerFlyoutVisual!,Path.Combine(directory,"power-layer.png"),backdrop:UI.Brush("#59616D"));foreach(double dpi in new[]{1d,1.25,1.5,2})Save(menu,Path.Combine(directory,$"power-menu-simulated-{dpi*100:0}.png"),dpi,backdrop:UI.Brush("#59616D"));
            menu.HidePower();await Task.Delay(390);check("Power drop closes without closing Start",!menu.PowerFlyoutOpen&&menu.IsOpen);
            {
                // Closing mid-animation and reopening must never throw from an animation frame.
                int failures=0;
                void Count(object sender,System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e){failures++;e.Handled=true;}
                app.DispatcherUnhandledException+=Count;
                try
                {
                    for(int i=0;i<24;i++){menu.DiagnosticShowPower(timer,i%2==0);await Task.Delay(8+i*7%90);menu.HidePower(i%5==0);await Task.Delay(i*11%60);}
                    await Task.Delay(500);
                }
                finally{app.DispatcherUnhandledException-=Count;}
                check("Power drop survives rapid opening and closing",failures==0&&!menu.PowerFlyoutOpen&&menu.IsOpen);
            }
            foreach(string corner in new[]{"TopRight","TopLeft","BottomLeft"})
            {
                menu.Collapse();app.Settings.StartMenuCorner=corner;menu.ApplySettings();menu.Open(false);await Task.Delay(450);menu.DiagnosticShowPower(timer);await Task.Delay(480);Save(menu,Path.Combine(directory,"power-"+corner+".png"));Save(menu.PowerFlyoutVisual!,Path.Combine(directory,"power-layer-"+corner+".png"),backdrop:UI.Brush("#59616D"));check("Power panel adapts to "+corner,menu.PowerFlyoutOpen);
                // Header and footer are fixed outside the options ScrollViewer.
                // Verify that scrolling options does not move or clip the footer.
                var flyout=(StartPowerFlyout)menu.PowerFlyoutVisual!;var view=flyout.PowerView;var powerScroll=view.OptionsScroll;
                var finalHint=Diagnostics.Descendants(view).OfType<TextBlock>().Single(t=>t.Text==Localization.Text("The timer runs while MayBi is open."));
                Rect HintBounds()=>finalHint.TransformToAncestor(flyout).TransformBounds(new Rect(finalHint.RenderSize));
                var beforeHint=HintBounds();powerScroll.ScrollToEnd();await Task.Delay(20);menu.UpdateLayout();var hintBounds=HintBounds();
                check("Power footer remains fully visible: "+corner,finalHint.IsVisible&&hintBounds.Width>0&&hintBounds.Height>0&&Math.Abs(hintBounds.Top-beforeHint.Top)<.5&&flyout.Clip?.FillContains(new RectangleGeometry(hintBounds))==true);
                var scrollBar=powerScroll.Template.FindName("PART_VerticalScrollBar",powerScroll) as System.Windows.Controls.Primitives.ScrollBar;
                check("Power options visibly indicate overflow: "+corner,powerScroll.ScrollableHeight<=0||scrollBar is {IsVisible:true,Opacity:>=.5});menu.HidePower(true);
            }
            app.Settings.ReduceMotion=true;Motion.Configure(app.Settings);menu.DiagnosticShowPower(timer);check("Power drop supports reduced motion",menu.PowerFlyoutOpen);menu.HidePower();check("Reduced-motion power close is immediate",!menu.PowerFlyoutOpen);check("Visual power checks perform no system action",executed==0);
        }
        finally{menu.DisposeMenu();}
    }
    private static async Task CheckNativeGlassPixels(App app,string directory,Action<string,bool> check)
    {
        if(!MayFinderCompositionDiagnostics.CanRunVisibleFixture(Environment.GetCommandLineArgs()))
            throw new InvalidOperationException("Native Start blur proof requires isolated diagnostics and the visible synthetic fixture flag.");
        var conditions=SettingsBackdrop.ReadConditions();
        if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,22000)||conditions.HighContrast||!conditions.Transparency||conditions.EnergySaver||conditions.Remote)
            throw new InvalidOperationException("Native Start blur proof requires available local Windows 11 transparency; no system setting will be changed.");
        foreach(Window window in Application.Current.Windows)window.Hide();
        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];
        double scale=Native.Scale(screen);var area=screen.WorkingArea;
        double width=Math.Min(610,area.Width/scale-32),height=Math.Min(510,area.Height/scale-32);
        var drawing=new DrawingGroup();using(var dc=drawing.Open())
        {
            dc.DrawRectangle(UI.Brush("#D5DDE5"),null,new Rect(0,0,width,height));
            for(int y=0;y<height;y+=12)for(int x=0;x<width;x+=12)
                if((x/12+y/12)%2==0)dc.DrawRectangle(UI.Brush("#30485D"),null,new Rect(x,y,12,12));
        }
        var fixture=new StableWindow{Title="MayBi synthetic Start glass proof",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            Left=(area.Right-width*scale-16)/scale,Top=(area.Top+16)/scale,Width=width,Height=height,
            Topmost=true,ShowInTaskbar=false,ShowActivated=false,Background=Brushes.White,
            Content=new System.Windows.Shapes.Rectangle{Fill=new DrawingBrush(drawing){Stretch=Stretch.Fill}}};
        var original=new SettingsDraft(app.Settings).Working;
        CornerStartWindow? menu=null;
        try
        {
            app.Settings.StartMenuEnabled=true;app.Settings.StartMenuPhonePanel=false;app.Settings.StartMenuCorner="TopLeft";
            app.Settings.StartMenuIconStyle=CornerStartIcon.SparkStyle;
            app.Settings.StartBackgroundOpacity=0;app.Settings.MayFinderStyle="Glass";app.Settings.GlassOpacity=.41;app.Settings.ReduceMotion=true;
            app.Settings.EcoMode=false;app.Settings.HideFullscreen=app.Settings.HideMaximized=false;
            Motion.Configure(app.Settings);app.ChangeSettings();
            fixture.Show();await Task.Delay(120);
            var fixtureHandle=new System.Windows.Interop.WindowInteropHelper(fixture).Handle;
            var physical=Bounds(fixture);
            menu=new CornerStartWindow(app,true);menu.SetRecentFixture(Array.Empty<StartRecentItem>());menu.Show();
            menu.DiagnosticCompositionFrame(new Rect(physical.Left+32*scale,physical.Top+32*scale,physical.Width-64*scale,physical.Height-64*scale),scale);
            menu.Open(false);await Task.Delay(160);
            async Task<System.Drawing.Bitmap> At(double amount,string name)
            {
                var draft=new SettingsDraft(app.Settings);draft.Working.StartBackdropBlur=amount;
                if(!app.ApplySettingsDraft(draft))throw new InvalidOperationException("Synthetic glass draft was rejected.");
                menu.DiagnosticCompositionFrame(new Rect(physical.Left+32*scale,physical.Top+32*scale,physical.Width-64*scale,physical.Height-64*scale),scale);
                await Task.Delay(180);DwmFlush();Guard(physical,fixtureHandle);
                var bitmap=new System.Drawing.Bitmap(physical.Width,physical.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                try
                {
                    using(var graphics=System.Drawing.Graphics.FromImage(bitmap))graphics.CopyFromScreen(physical.Left,physical.Top,0,0,physical.Size,System.Drawing.CopyPixelOperation.SourceCopy);
                    Guard(physical,fixtureHandle);bitmap.Save(Path.Combine(directory,name+".png"),System.Drawing.Imaging.ImageFormat.Png);return bitmap;
                }
                catch{bitmap.Dispose();throw;}
            }
            using var clear=await At(0,"start-native-glass-00");
            using var legacy=await At(.35,"start-native-glass-35");
            using var blurred=await At(1,"start-native-glass-100");
            var frame=Bounds(menu);frame.Offset(-physical.Left,-physical.Top);
            double Detail(System.Drawing.Bitmap bitmap)
            {
                double total=0;int samples=0;
                // A blank strip inside Start's right edge avoids all labels and
                // the top photo scrim. The checkerboard beneath it stays fixed.
                int x=frame.Right-(int)Math.Round(16*scale);
                for(int y=frame.Top+(int)(150*scale);y<frame.Bottom-(int)(68*scale);y++)
                {var a=bitmap.GetPixel(x,y);var b=bitmap.GetPixel(x,y+1);total+=Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B);samples+=3;}
                return total/Math.Max(1,samples);
            }
            double clearDetail=Detail(clear),legacyDetail=Detail(legacy),blurredDetail=Detail(blurred);
            double nativeOpacity=MayFinderGlass.DiagnosticBackdropOpacity(menu);
            File.WriteAllText(Path.Combine(directory,"start-native-glass-evidence.txt"),$"Clear detail: {clearDetail:F6}\nLegacy 35% detail: {legacyDetail:F6}\nFull blur detail: {blurredDetail:F6}\nRatio: {blurredDetail/Math.Max(.001,clearDetail):F6}\nNative active: {MayFinderGlass.BackdropActive(menu)}\nNative opacity at 100% Start blur and 41% theme opacity: {nativeOpacity:F6}\n");
            check("Native Start glass changes the visible synthetic desktop pixels after Apply",clearDetail>.5&&blurredDetail<clearDetail*.85);
            check("Native Start glass keeps the legacy midpoint between clear and full blur",legacyDetail<clearDetail&&legacyDetail>blurredDetail);
            check("Visible Start proof uses the real native compositor",MayFinderGlass.BackdropActive(menu)&&menu.IsOpen);
            check("100% Start blur reaches full native opacity with a translucent theme",Math.Abs(nativeOpacity-1)<.001);
        }
        finally
        {
            menu?.DisposeMenu();fixture.Close();
            app.Settings.StartMenuEnabled=original.StartMenuEnabled;app.Settings.StartMenuPhonePanel=original.StartMenuPhonePanel;
            app.Settings.StartMenuCorner=original.StartMenuCorner;app.Settings.StartMenuIconStyle=original.StartMenuIconStyle;
            app.Settings.StartBackgroundOpacity=original.StartBackgroundOpacity;app.Settings.GlassOpacity=original.GlassOpacity;
            app.Settings.MayFinderStyle=original.MayFinderStyle;app.Settings.ReduceMotion=original.ReduceMotion;
            app.Settings.EcoMode=original.EcoMode;app.Settings.HideFullscreen=original.HideFullscreen;app.Settings.HideMaximized=original.HideMaximized;
            app.Settings.StartBackdropBlur=original.StartBackdropBlur;Motion.Configure(app.Settings);app.ChangeSettings();
        }
        System.Drawing.Rectangle Bounds(Window window)
        {
            if(!Native.GetWindowRect(new System.Windows.Interop.WindowInteropHelper(window).Handle,out var r))throw new InvalidOperationException("Synthetic window has no bounds.");
            return new(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top);
        }
        void Guard(System.Drawing.Rectangle capture,IntPtr fixtureHandle)
        {
            if(!fixture.IsVisible||!Bounds(fixture).Contains(capture)||!screen.Bounds.Contains(capture))throw new InvalidOperationException("Synthetic opaque coverage is incomplete; capture refused.");
            bool reached=false,foreign=false;uint own=(uint)Environment.ProcessId;
            EnumWindows((window,_)=>
            {
                if(window==fixtureHandle){reached=true;return false;}
                if(!Native.IsWindowVisible(window)||!Native.GetWindowRect(window,out var r)||!new System.Drawing.Rectangle(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top).IntersectsWith(capture))return true;
                int cloaked=0;DwmGetWindowAttribute(window,14,out cloaked,4);if(cloaked!=0)return true;
                GetWindowThreadProcessId(window,out uint process);if(process!=own){foreign=true;return false;}return true;
            },IntPtr.Zero);
            if(foreign||!reached)throw new InvalidOperationException("Synthetic fixture is covered by another app; capture refused.");
        }
    }
    private static async Task CheckStartAppearanceSettings(App app,CornerStartWindow menu,string directory,Action<string,bool> check)
    {
        var before=new SettingsDraft(app.Settings).Working;
        var window=new SettingsWindow(app){Width=1040,Height=780,ShowActivated=false};
        try
        {
            var category=SettingsWindow.AuditCategories.Single(item=>item.Id=="StartMenuAppearance");
            check("Start appearance is listed under Start and launch and is searchable",category.Group=="MayBi Start"&&
                SettingsWindow.AuditSearchIndex().Any(item=>item.Category=="StartMenuAppearance"));
            window.OpenCategory("StartMenuAppearance");
            window.Show();
            await Task.Delay(180);
            window.UpdateLayout();
            var settings=SettingsWindow.SettingTree(window).OfType<FrameworkElement>().ToArray();
            var opacity=settings.OfType<Slider>().Single(control=>UI.Identity(control)=="StartBackgroundOpacity");
            var blur=settings.OfType<Slider>().Single(control=>UI.Identity(control)=="StartBackgroundBlur");
            var preview=settings.Single(control=>UI.Identity(control)=="start-appearance-preview");
            var glass=settings.OfType<Slider>().SingleOrDefault(control=>UI.Identity(control)=="StartBackdropBlur");
            check("Start appearance exposes separate image and native glass blur controls",glass is {IsVisible:true}&&blur.IsVisible);
            if(glass!=null)glass.Value=82;
            check("Start appearance opens directly with its native preview and both controls",
                settings.Any(control=>UI.Identity(control)=="start-appearance-page"&&control.IsVisible)&&
                preview.IsVisible&&opacity.IsVisible&&blur.IsVisible);
            string selectedImage=Path.Combine(directory,"synthetic-start-background.png");
            await window.StageStartAppearanceImage(selectedImage);
            opacity.Value=58;blur.Value=9;window.UpdateLayout();
            await Task.Delay(100);
            check("Settings preview updates Start photo opacity and blur without applying its draft",
                app.Settings.StartBackgroundPath==before.StartBackgroundPath&&app.Settings.StartBackgroundOpacity==before.StartBackgroundOpacity&&
                app.Settings.StartBackgroundBlur==before.StartBackgroundBlur&&
                Diagnostics.Descendants(preview).OfType<Image>().Any(photo=>Math.Abs(photo.Opacity-.58)<.001&&
                    photo.Effect is System.Windows.Media.Effects.BlurEffect {Radius:9}));
            Save(window,Path.Combine(directory,"start-appearance-settings.png"));
            Button Action(string id)=>Diagnostics.Descendants(window).OfType<Button>().Single(button=>UI.Identity(button)==id);
            Action("Apply changes").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(420);
            check("Applying Start appearance in Settings reaches the same live Start image",
                app.Settings.StartBackgroundOpacity==58&&app.Settings.StartBackgroundBlur==9&&
                app.Settings.StartBackgroundPath!=selectedImage&&File.Exists(app.Settings.StartBackgroundPath)&&
                menu.BackgroundImagePath==app.Settings.StartBackgroundPath&&
                menu.BackgroundVisual is Grid surface&&surface.Children.OfType<Image>().Any(photo=>
                    Math.Abs(photo.Opacity-.58)<.001&&photo.Effect is System.Windows.Media.Effects.BlurEffect {Radius:9}));
            check("Applying native Start glass blur reaches the existing live compositor and persisted settings",Math.Abs(MayFinderGlass.DiagnosticBlur(menu)-.82)<.001&&Math.Abs(app.Store.Load<Settings>("settings").StartBackdropBlur-.82)<.001);
            var published=SettingsWindow.SettingTree(window).OfType<Slider>().Single(control=>UI.Identity(control)=="StartBackgroundOpacity");
            published.Value=30;
            Action("Discard changes").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(140);
            check("Discard in Start appearance keeps the applied value",
                app.Settings.StartBackgroundOpacity==58&&SettingsWindow.SettingTree(window).OfType<Slider>()
                    .Single(control=>UI.Identity(control)=="StartBackgroundOpacity").Value==58);
            var reopened=new StartBackgroundWindow(menu,app);
            try
            {
                reopened.Show();await Task.Delay(100);reopened.UpdateLayout();
                var controls=Diagnostics.Descendants(reopened).OfType<Slider>().ToArray();
                check("The standalone editor exposes the independently applied native glass blur",controls.Any(slider=>UI.Identity(slider)=="Start glass blur"&&Math.Abs(slider.Value-82)<.001));
                controls.Single(slider=>UI.Identity(slider)=="Start glass blur").Value=16;
                check("Native Start glass blur remains unchanged while editing a standalone draft",Math.Abs(MayFinderGlass.DiagnosticBlur(menu)-.82)<.001);
                Diagnostics.Descendants(reopened).OfType<Button>().Single(button=>UI.Identity(button)=="Apply").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(160);
                check("Applying standalone glass blur reaches the live Start",Math.Abs(MayFinderGlass.DiagnosticBlur(menu)-.16)<.001);
                check("The standalone editor opens with the values saved in Settings",
                    controls.Single(slider=>UI.Identity(slider)=="Start background opacity").Value==58&&
                    controls.Single(slider=>UI.Identity(slider)=="Start background blur").Value==9);
            }
            finally{reopened.Close();}
        }
        finally
        {
            window.Close();
            var restore=new SettingsDraft(app.Settings);
            restore.Working.StartBackgroundPath=before.StartBackgroundPath;
            restore.Working.StartBackgroundOpacity=before.StartBackgroundOpacity;
            restore.Working.StartBackgroundBlur=before.StartBackgroundBlur;
            restore.Working.StartBackdropBlur=before.StartBackdropBlur;
            check("Start appearance diagnostic restores the original values",app.ApplySettingsDraft(restore));
        }
    }
    private static void CheckApprovedHome(CornerStartWindow menu,Action<string,bool> check)
    {
        var chips=new[]{"Notes","Timer","Clips","Every tool"}.Select(key=>Diagnostics.Descendants(menu).OfType<Button>().LastOrDefault(button=>UI.Identity(button)==Localization.Text(key))).OfType<Button>().ToArray();
        var positions=chips.Select(button=>button.TranslatePoint(new Point(),menu)).ToArray();
        check("Approved Start home keeps four quick tools in one row",chips.Length==4&&positions.Select(point=>Math.Round(point.Y)).Distinct().Count()==1);
        check("Approved Start tools fit inside the compact viewport",chips.All(button=>button.TranslatePoint(new Point(button.ActualWidth,button.ActualHeight),menu).Y<=menu.ActualHeight-8));
        check("Approved Start home shows recent items in two columns",Diagnostics.Descendants(menu).OfType<Grid>().Any(grid=>System.Windows.Automation.AutomationProperties.GetAutomationId(grid)=="StartRecommendations"&&grid.ColumnDefinitions.Count==2));
        check("Background configuration does not add a permanent hero button",!Diagnostics.Descendants(menu).OfType<Button>().Any(button=>UI.Identity(button)=="Customize Start background"));
    }

    private static async Task CheckPairedGlass(App app,CornerStartWindow menu,string directory,Action<string,bool> check)
    {
        var settings=app.Settings;
        var previous=(settings.MayFinderStyle,settings.GlassOpacity,settings.GlassPalette,settings.GlassTintColor,
            settings.GlassTintStrength,settings.AccessibilityHighContrast,settings.EcoMode);
        var phone=new StartCompanionPanel(app,_=>{},()=>{},()=>{},synthetic:true);
        var skin=((Grid)menu.Content).Children.OfType<System.Windows.Shapes.Path>().First(shape=>shape.Stroke!=null);
        var evidence=new System.Collections.Generic.List<object>();
        string[] startButtons=["Start home","Library","Documents","Power","Pin Start"];
        try
        {
            phone.UsePhoneOnly();
            phone.SetPhone(new(true,"Тестовый телефон",IntPtr.Zero,Rect.Empty,""));
            foreach(string variant in new[]{"Glass","Custom","Light","Dark","HighContrast","Eco"})
            {
                settings.MayFinderStyle=variant is "Light" or "Dark"?variant:"Glass";
                settings.GlassPalette=variant=="Custom"?"Custom":"Neutral";
                settings.GlassTintColor="#7389A6";settings.GlassTintStrength=.55;
                settings.GlassOpacity=variant=="Custom"?.46:GlassTransparency.DefaultOpacity;
                settings.AccessibilityHighContrast=variant=="HighContrast";settings.EcoMode=variant=="Eco";
                Motion.Configure(settings);Accessibility.Configure(settings);
                menu.ApplySettings();
                phone.Place(80,80,VisualTreeHelper.GetDpi(menu).DpiScaleX,menu.Height,1);
                await Task.Delay(180);
                menu.UpdateLayout();phone.UpdateLayout();

                var card=(Border)phone.Content;
                var preview=(Border)StartCompanionPanel.PhonePreview("Тестовый телефон",MayFinderAppearance.For(settings),menu.Height,settings);
                check(variant+" phone chrome and preview use the same fill and rim as Start",
                    BrushKey(skin.Fill)==BrushKey(card.Background)&&BrushKey(skin.Stroke)==BrushKey(card.BorderBrush)&&
                    BrushKey(card.Background)==BrushKey(preview.Background)&&BrushKey(card.BorderBrush)==BrushKey(preview.BorderBrush));

                var conditions=SettingsBackdrop.ReadConditions() with{HighContrast=Accessibility.HighContrast};
                bool allowed=MayFinderGlass.NativeAllowed(settings.MayFinderStyle,true,Motion.SimplifyEffects,conditions,OperatingSystem.IsWindowsVersionAtLeast(10,0,22000));
                bool startNative=MayFinderGlass.BackdropActive(menu),phoneNative=MayFinderGlass.BackdropActive(phone);
                double startBlur=MayFinderGlass.DiagnosticBlur(menu),phoneBlur=MayFinderGlass.DiagnosticBlur(phone);
                check(variant+" native blur stays behind the paired surfaces and respects the Windows policy",
                    (!startNative&&!phoneNative||allowed)&&(!allowed||startBlur>0&&startBlur<1&&Math.Abs(startBlur-phoneBlur)<.001));
                if(variant=="Custom"&&startNative&&phoneNative)
                    check("Start and Phone native blur strength stays independent of glass theme opacity",
                        Math.Abs(MayFinderGlass.DiagnosticBackdropOpacity(menu)-startBlur)<.001&&
                        Math.Abs(MayFinderGlass.DiagnosticBackdropOpacity(phone)-phoneBlur)<.001);
                evidence.Add(new{Theme=variant,Allowed=allowed,StartNative=startNative,PhoneNative=phoneNative,
                    StartBlur=startBlur,PhoneBlur=phoneBlur,StartStatus=MayFinderGlass.Status(menu),PhoneStatus=MayFinderGlass.Status(phone)});

                if(variant=="Glass")
                {
                    var icons=Diagnostics.Descendants(menu).OfType<Button>().Where(button=>startButtons.Contains(UI.Identity(button))).ToArray();
                    check("Start navigation and header glyphs are vector drawings with no bitmap masks",icons.Length>=startButtons.Length&&icons.All(button=>
                        button.Content is FrameworkElement glyph&&HasShape(VisualTreeHelper.GetDrawing(glyph))&&
                        !Diagnostics.Descendants(glyph).OfType<FrameworkElement>().Prepend(glyph).Any(element=>element.OpacityMask is ImageBrush||element.CacheMode is BitmapCache)));
                    var labels=Diagnostics.Descendants(menu).OfType<TextBlock>().Where(text=>text.IsVisible&&text.Text.Length>0).ToArray();
                    var phoneText=Diagnostics.Descendants(phone).OfType<TextBlock>().Single(text=>text.Text=="Тестовый телефон");
                    check("Start and Phone use transparent-surface text antialiasing without a blurred label effect",
                        labels.Count(text=>TextOptions.GetTextRenderingMode(text)==TextRenderingMode.Grayscale)>4&&
                        labels.Where(text=>text.Text.Length>0).All(text=>text.Effect==null)&&
                        TextOptions.GetTextRenderingMode(phoneText)==TextRenderingMode.Grayscale&&phoneText.Effect==null);
                    foreach(double scale in new[]{1d,1.25,1.5})SavePair(menu,phone,directory,"start-phone-paired-"+(int)(scale*100),scale);
                    // The phone follows the size of Start: a small and a large one.
                    foreach(var (size,wide,tall) in new[]{("small",480d,480d),("large",900d,900d)})
                    {
                        menu.ResizeTo(wide,tall);await Task.Delay(300);
                        phone.Place(80,80,VisualTreeHelper.GetDpi(menu).DpiScaleX,menu.Height-CornerStartVisual.PaneGap,1);await Task.Delay(180);
                        menu.UpdateLayout();phone.UpdateLayout();SavePair(menu,phone,directory,"start-phone-size-"+size,1);
                    }
                    app.Settings.StartMenuWidth=app.Settings.StartMenuHeight=0;menu.ResizeTo(580,520);app.Settings.StartMenuWidth=app.Settings.StartMenuHeight=0;await Task.Delay(300);
                    phone.Place(80,80,VisualTreeHelper.GetDpi(menu).DpiScaleX,menu.Height,1);await Task.Delay(180);
                }
                else if(variant is "Custom" or "Light" or "Dark" or "HighContrast")
                    SavePair(menu,phone,directory,"start-phone-paired-"+variant.ToLowerInvariant(),1);
            }
        }
        finally
        {
            phone.Close();
            (settings.MayFinderStyle,settings.GlassOpacity,settings.GlassPalette,settings.GlassTintColor,
                settings.GlassTintStrength,settings.AccessibilityHighContrast,settings.EcoMode)=previous;
            Accessibility.Configure(settings);Motion.Configure(settings);menu.ApplySettings();
            File.WriteAllText(Path.Combine(directory,"start-phone-backdrop.json"),System.Text.Json.JsonSerializer.Serialize(evidence,
                new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
        }

        static bool HasShape(Drawing? drawing)=>drawing switch
        {
            GeometryDrawing {Geometry:not null} shape=>shape.Pen!=null||shape.Brush!=null,
            DrawingGroup group=>group.Children.Any(HasShape),
            _=>false
        };
        static string BrushKey(Brush? brush)=>brush is GradientBrush gradient
            ?string.Join("|",gradient.GradientStops.Select(stop=>$"{stop.Offset}:{stop.Color}")) : brush?.ToString()??"";
    }

    private static void SavePair(FrameworkElement start,FrameworkElement phone,string directory,string name,double scale)
    {
        const double inset=10,gap=StartCompanionPanel.Gap;
        double width=start.ActualWidth+gap+phone.ActualWidth+2*inset;
        double height=Math.Max(start.ActualHeight,phone.ActualHeight)+2*inset;
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())
        {
            dc.DrawRectangle(PhoneBackdrop(),null,new Rect(0,0,width,height));
            Draw(start,inset);Draw(phone,inset+start.ActualWidth+gap);
            void Draw(FrameworkElement element,double x)=>dc.DrawRectangle(new VisualBrush(element)
            {
                ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(element.RenderSize),Stretch=Stretch.Fill
            },null,new Rect(x,inset,element.ActualWidth,element.ActualHeight));
        }
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(width*scale),(int)Math.Ceiling(height*scale),96*scale,96*scale,PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream=File.Create(Path.Combine(directory,name+".png"));png.Save(stream);
    }
    private static async Task CheckBackgroundDraft(App app,CornerStartWindow menu,string directory,Action<string,bool> check)
    {
        string before=System.Text.Json.JsonSerializer.Serialize(app.Settings);
        var original=new SettingsDraft(app.Settings).Working;
        string source=Path.Combine(directory,"synthetic-start-background.png");
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(SyntheticIcon()));using(var file=File.Create(source))encoder.Save(file);
        var editor=new StartBackgroundWindow(menu,app);
        try
        {
            editor.Show();await editor.StageImage(source);editor.UpdateLayout();
            Slider Control(Window window,string id)=>Diagnostics.Descendants(window).OfType<Slider>().Single(slider=>UI.Identity(slider)==id);
            Control(editor,"Saturation (%)").Value=35;
            Control(editor,"Start background opacity").Value=63;
            Control(editor,"Start background blur").Value=13;
            editor.UpdateLayout();
            check("Start image and sliders remain a draft before Apply",System.Text.Json.JsonSerializer.Serialize(app.Settings)==before);
            check("The editor preview changes only the image opacity and blur",
                Diagnostics.Descendants(editor).OfType<Image>().Any(photo=>Math.Abs(photo.Opacity-.63)<.001&&
                    photo.Effect is System.Windows.Media.Effects.BlurEffect {Radius:13}));
            using(var writable=new FileStream(source,FileMode.Open,FileAccess.ReadWrite,FileShare.None))check("Start image decoding releases its source file",writable.Length>0);
            Save(editor,Path.Combine(directory,"start-background-draft.png"));
            editor.Width=405;editor.Height=490;
            await Task.Delay(100);editor.UpdateLayout();
            var editorActions=Diagnostics.Descendants(editor).OfType<Button>()
                .Where(button=>UI.Identity(button) is "Apply" or "Cancel").ToArray();
            check("Start background editor keeps Apply and Cancel reachable at a narrow size",editorActions.Length==2&&
                editorActions.All(button=>button.Focusable&&button.IsVisible&&
                    new Rect(editor.RenderSize).Contains(button.TransformToAncestor(editor).TransformBounds(new Rect(button.RenderSize)))));
            Save(editor,Path.Combine(directory,"start-background-narrow.png"));
            var viewport=Diagnostics.Descendants(editor).OfType<ScrollViewer>().Single(v=>UI.Identity(v)=="StartBackgroundEditorViewport");
            viewport.ScrollToBottom();
            await Task.Delay(80);editor.UpdateLayout();
            var blurBounds=Control(editor,"Start background blur").TransformToAncestor(viewport)
                .TransformBounds(new Rect(Control(editor,"Start background blur").RenderSize));
            check("Start background editor can scroll to the blur control while its actions stay fixed",
                viewport.VerticalOffset>0&&blurBounds.Top>=0&&blurBounds.Bottom<=viewport.ActualHeight);
            Save(editor,Path.Combine(directory,"start-background-narrow-controls.png"));
            Diagnostics.Descendants(editor).OfType<Button>().Single(button=>UI.Identity(button)=="Restore default background").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("Restoring the default is also staged until Apply",System.Text.Json.JsonSerializer.Serialize(app.Settings)==before);
            Diagnostics.Descendants(editor).OfType<Button>().Single(button=>UI.Identity(button)=="Cancel").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("Cancelling Start background preserves saved preferences",System.Text.Json.JsonSerializer.Serialize(app.Settings)==before);
            string broken=Path.Combine(directory,"synthetic-start-corrupt.png");File.WriteAllText(broken,"synthetic invalid image");
            bool rejected=false;try{StartBackground.LoadFile(broken);}catch{rejected=true;}
            check("Corrupt Start image is rejected before committing a draft",rejected&&System.Text.Json.JsonSerializer.Serialize(app.Settings)==before);
            var applied=new StartBackgroundWindow(menu,app);
            try
            {
                applied.Show();await applied.StageImage(source);
                Control(applied,"Start background opacity").Value=41;
                Control(applied,"Start background blur").Value=16;
                Diagnostics.Descendants(applied).OfType<Button>().Single(button=>UI.Identity(button)=="Apply").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Until(()=>!applied.IsVisible);
                string saved=app.Settings.StartBackgroundPath;
                await Until(()=>menu.BackgroundImagePath==saved);
                check("Applying a Start background commits a separate image in MayBi data",!applied.IsVisible&&saved!=source&&saved.StartsWith(Path.Combine(app.Store.DirectoryPath,"start-backgrounds")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)&&File.Exists(saved)&&StartBackground.LoadFile(saved).PixelWidth==32);
                check("Applied Start background reaches the actual open surface",saved.Length>0&&menu.BackgroundImagePath==saved&&menu.BackgroundVisual is {IsVisible:true});
                check("Saved transparency and blur reach the real Start image without blurring the Start content",
                    app.Store.Load<Settings>("settings") is {StartBackgroundOpacity:41,StartBackgroundBlur:16}&&
                    menu.BackgroundVisual is Grid {Effect:null} panel&&
                    panel.Children.OfType<Image>().Any(photo=>Math.Abs(photo.Opacity-.41)<.001&&
                        photo.Effect is System.Windows.Media.Effects.BlurEffect {Radius:16}));
                var reset=new StartBackgroundWindow(menu,app);
                try
                {
                    reset.Show();Diagnostics.Descendants(reset).OfType<Button>().Single(button=>UI.Identity(button)=="Restore default background").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    check("Resetting an applied Start background waits for Apply",app.Settings.StartBackgroundPath==saved);
                    Diagnostics.Descendants(reset).OfType<Button>().Single(button=>UI.Identity(button)=="Apply").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await Until(()=>!reset.IsVisible&&menu.BackgroundImagePath.Length==0);
                    check("Applying reset restores the built-in Start image and its default effects",
                        !reset.IsVisible&&app.Settings.StartBackgroundPath.Length==0&&app.Settings.StartBackgroundOpacity==100&&
                        app.Settings.StartBackgroundBlur==0&&menu.BackgroundImagePath.Length==0&&File.Exists(source)&&File.Exists(saved));
                }
                finally{reset.Close();}
            }
            finally{applied.Close();}
            CheckBackgroundCodecs(directory,check);
        }
        finally
        {
            editor.Close();var restore=new SettingsDraft(app.Settings);
            restore.Working.StartBackgroundPath=original.StartBackgroundPath;restore.Working.StartBackgroundDim=original.StartBackgroundDim;
            restore.Working.StartBackgroundSaturation=original.StartBackgroundSaturation;restore.Working.StartBackgroundFit=original.StartBackgroundFit;
            restore.Working.StartBackgroundOpacity=original.StartBackgroundOpacity;restore.Working.StartBackgroundBlur=original.StartBackgroundBlur;
            check("Start background diagnostics restore their original preferences",app.ApplySettingsDraft(restore));
        }
        static async Task Until(Func<bool> condition)
        {for(int attempt=0;attempt<200&&!condition();attempt++)await Task.Delay(25);}
    }
    private static async Task CheckBackgroundPixels(App app,CornerStartWindow menu,string directory,Action<string,bool> check)
    {
        // A detailed original synthetic landscape exposes a no-op BlurEffect; a
        // 32px icon stretched across Start cannot reliably catch that failure.
        var original=new SettingsDraft(app.Settings).Working;
        const int width=960,height=400;var pixels=new byte[width*height*4];
        var random=new Random(8137);
        for(int y=0;y<height;y++)for(int x=0;x<width;x++)
        {
            int i=(y*width+x)*4;bool land=y>155+45*Math.Sin(x/103d)+20*Math.Cos(x/37d);
            double detail=land?22*Math.Sin(x*.73)*Math.Sin(y*.59)+random.Next(-15,16):5*Math.Sin(x*.17+y*.13);
            pixels[i]=(byte)Math.Clamp((land?44:190)-y*.1+detail,0,255);
            pixels[i+1]=(byte)Math.Clamp((land?104:167)-y*.04+detail,0,255);
            pixels[i+2]=(byte)Math.Clamp((land?66:113)+y*.03+detail,0,255);pixels[i+3]=255;
            if(land&&x%34<3){pixels[i]=170;pixels[i+1]=211;pixels[i+2]=226;}
        }
        var landscape=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,pixels,width*4);landscape.Freeze();
        string path=Path.Combine(directory,"synthetic-start-detailed-landscape.png");
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(landscape));using(var file=File.Create(path))encoder.Save(file);
        try
        {
            async Task SetBlur(double radius)
            {
                var previous=menu.BackgroundVisual;var draft=new SettingsDraft(app.Settings);
                draft.Working.StartBackgroundPath=path;draft.Working.StartBackgroundOpacity=100;draft.Working.StartBackgroundDim=0;
                draft.Working.StartBackgroundSaturation=100;draft.Working.StartBackgroundBlur=radius;
                if(!app.ApplySettingsDraft(draft))throw new InvalidOperationException("Synthetic Start background draft was rejected.");
                for(int attempt=0;attempt<200&&(menu.BackgroundVisual==previous||menu.BackgroundImagePath!=path);attempt++)await Task.Delay(25);
                await menu.Dispatcher.InvokeAsync(()=>{},System.Windows.Threading.DispatcherPriority.ApplicationIdle);menu.UpdateLayout();
            }
            await SetBlur(0);
            var sharp=Capture(menu.BackgroundVisual!);var sharpMenu=Capture(menu);
            Save(menu,Path.Combine(directory,"start-background-blur-00.png"));
            Save(menu.BackgroundVisual!,Path.Combine(directory,"start-background-photo-00.png"));
            await SetBlur(30);
            var blurred=Capture(menu.BackgroundVisual!);var blurredMenu=Capture(menu);
            Save(menu,Path.Combine(directory,"start-background-blur-30.png"));
            Save(menu.BackgroundVisual!,Path.Combine(directory,"start-background-photo-30.png"));
            double sharpDetail=Detail(sharp),blurredDetail=Detail(blurred);
            File.WriteAllText(Path.Combine(directory,"start-background-pixel-evidence.txt"),$"Sharp adjacent-pixel detail: {sharpDetail:F6}\nBlurred adjacent-pixel detail: {blurredDetail:F6}\nRatio: {blurredDetail/sharpDetail:F6}\n");
            check("Applied Start blur changes the actual open photo pixels",menu.IsOpen&&menu.BackgroundVisual is {IsVisible:true}&&!SamePixels(sharp,blurred)&&!SamePixels(sharpMenu,blurredMenu));
            check("Applied Start blur removes fine landscape detail instead of only changing a property",sharpDetail>.1&&blurredDetail<sharpDetail*.65);
            check("Background blur keeps Start labels and controls sharp",Diagnostics.Descendants(menu).OfType<TextBlock>().Where(text=>text.IsVisible).All(text=>text.Effect==null)&&((Grid)menu.Content).Children.OfType<Grid>().Where(grid=>grid!=menu.BackgroundVisual).All(grid=>grid.Effect==null));
        }
        finally
        {
            var restore=new SettingsDraft(app.Settings);
            restore.Working.StartBackgroundPath=original.StartBackgroundPath;restore.Working.StartBackgroundOpacity=original.StartBackgroundOpacity;
            restore.Working.StartBackgroundDim=original.StartBackgroundDim;restore.Working.StartBackgroundSaturation=original.StartBackgroundSaturation;
            restore.Working.StartBackgroundBlur=original.StartBackgroundBlur;
            check("Start pixel diagnostic restores its original isolated preferences",app.ApplySettingsDraft(restore));
        }
        static double Detail(BitmapSource image)
        {
            int stride=image.PixelWidth*4;var rgba=new byte[stride*image.PixelHeight];image.CopyPixels(rgba,stride,0);
            double total=0;int samples=0;
            // Avoid the fade boundary; measure the photo's interior only.
            for(int y=12;y<Math.Min(85,image.PixelHeight-1);y++)for(int x=image.PixelWidth/2;x<image.PixelWidth-12;x++)
            {int i=y*stride+x*4;for(int c=0;c<3;c++){total+=Math.Abs(rgba[i+c]-rgba[i+4+c]);samples++;}}
            return total/Math.Max(1,samples);
        }
    }
    private static void CheckBackgroundCodecs(string directory,Action<string,bool> check)
    {
        void Write(BitmapEncoder encoder,BitmapSource image,string path)
        {encoder.Frames.Add(BitmapFrame.Create(image));using var stream=File.Create(path);encoder.Save(stream);}
        var narrow=BitmapSource.Create(1,4000,96,96,PixelFormats.Bgra32,null,new byte[4000*4],4);narrow.Freeze();
        string portrait=Path.Combine(directory,"synthetic-start-thin.png");Write(new PngBitmapEncoder(),narrow,portrait);
        var bounded=StartBackground.LoadFile(portrait);
        check("Start source decoding bounds the long edge of thin portrait images",bounded.PixelWidth==1&&bounded.PixelHeight==1200&&bounded.IsFrozen);
        string small=Path.Combine(directory,"synthetic-start-small.jpg");Write(new JpegBitmapEncoder(),new FormatConvertedBitmap(SyntheticIcon(),PixelFormats.Bgr24,null,0),small);
        var jpeg=StartBackground.LoadFile(small);check("Start source decoding accepts real JPEG without upscaling",jpeg.PixelWidth==32&&jpeg.PixelHeight==32&&jpeg.IsFrozen);
        string disguised=Path.Combine(directory,"synthetic-start-disguised.png");Write(new BmpBitmapEncoder(),SyntheticIcon(),disguised);
        bool rejected=false;try{StartBackground.LoadFile(disguised);}catch{rejected=true;}
        check("Start image validation checks its actual codec rather than extension",rejected);
        Write(new PngBitmapEncoder(),SyntheticIcon(),portrait);
        check("Choosing the same image path decodes its fresh contents",StartBackground.LoadFile(portrait).PixelHeight==32);
    }
    private static async Task CheckPhonePanel(App app,string directory,Action<string,bool> check)
    {
        const string device="Тестовый телефон";
        string[] captions=["Messages","Calls","Photos","Send files"];
        var actions=new System.Collections.Generic.List<string>();
        var panel=new StartCompanionPanel(app,actions.Add,()=>{},()=>{},synthetic:true);
        try
        {
            panel.UsePhoneOnly();
            panel.SetPhone(new(true,device,IntPtr.Zero,Rect.Empty,""));
            panel.Place(80,80,1,536,1);
            await Task.Delay(100);
            panel.UpdateLayout();
            var elements=Diagnostics.Descendants(panel).ToArray();
            var name=elements.OfType<TextBlock>().Single(t=>t.Text==device);
            var status=elements.OfType<TextBlock>().Single(t=>t.Text==Localization.Text("Connected to this PC"));
            var hero=elements.OfType<Button>().Single(b=>UI.Identity(b)=="Open phone screen");
            var buttons=captions.Select(caption=>elements.OfType<Button>().Single(b=>UI.Identity(b)==caption)).ToArray();
            Rect Bounds(FrameworkElement element)=>element.TransformToAncestor(panel).TransformBounds(new Rect(element.RenderSize));
            var heroBounds=Bounds(hero);
            var actionBounds=buttons.Select(Bounds).ToArray();
            check("Start phone name and status sit above a large central device",Bounds(name).Bottom<=Bounds(status).Top&&Bounds(status).Bottom<heroBounds.Top&&heroBounds.Height>=210&&Math.Abs(heroBounds.Left+heroBounds.Right-panel.ActualWidth)<2);
            check("Start phone actions share one bottom row",actionBounds.All(b=>Math.Abs(b.Top-actionBounds[0].Top)<1&&b.Width>=32&&b.Height>=32&&b.Bottom<=panel.ActualHeight)&&actionBounds.Zip(actionBounds.Skip(1),(left,right)=>left.Right<=right.Left).All(x=>x)&&actionBounds[0].Top>heroBounds.Bottom&&panel.ActualHeight-actionBounds[0].Bottom<32);
            var peers=buttons.Select(button=>new ButtonAutomationPeer(button)).ToArray();
            check("Start phone actions expose semantic icons and accessible names",buttons.Zip(peers).Zip(captions,(control,caption)=>control.Second.GetName()==Localization.Text(caption)&&Equals(control.First.ToolTip,Localization.Text(caption))).All(x=>x));
            check("Start phone actions use native stroked vectors without raster masks",buttons.All(button=>button.Content is Viewbox viewbox&&Diagnostics.Descendants(viewbox).OfType<System.Windows.Shapes.Path>().Any(path=>path.Data!=null&&path.Stroke!=null&&path.StrokeThickness>=1)&&!Diagnostics.Descendants(viewbox).OfType<Image>().Any()&&!Diagnostics.Descendants(viewbox).OfType<FrameworkElement>().Prepend(viewbox).Any(element=>element.OpacityMask is ImageBrush||element.CacheMode is BitmapCache)));
            foreach(var peer in peers.Prepend(new ButtonAutomationPeer(hero)))
                ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
            await panel.Dispatcher.InvokeAsync(()=>{},System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            check("Start phone controls retain their existing destinations",actions.SequenceEqual(new[]{"mirror","messages","calls","photos","files"}));
            Save(panel,Path.Combine(directory,"start-phone.png"),backdrop:UI.Brush("#59616D"));
            Save(panel,Path.Combine(directory,"start-phone-125.png"),1.25,UI.Brush("#59616D"));
            Save(panel,Path.Combine(directory,"start-phone-150.png"),1.5,UI.Brush("#59616D"));
            const int capturePadding=8;
            var phoneRegion=new Int32Rect(capturePadding+(int)Math.Floor(heroBounds.Left),capturePadding+(int)Math.Floor(heroBounds.Top),(int)Math.Ceiling(heroBounds.Width),(int)Math.Ceiling(heroBounds.Height));
            BitmapSource CapturePhone()=>new CroppedBitmap(Capture(panel,backdrop:Brushes.Transparent),phoneRegion);
            var fallback=CapturePhone();
            Save(panel,Path.Combine(directory,"start-phone-fallback-segmented.png"),backdrop:PhoneBackdrop());
            Save(panel,Path.Combine(directory,"start-phone-fallback-segmented-simulated-125.png"),1.25,PhoneBackdrop());
            var rim=Diagnostics.Descendants(hero).ToArray();
            check("Start phone frame includes native curved vector geometry",rim.OfType<Border>().Any(border=>border.CornerRadius.TopLeft>0&&border.BorderThickness.Left>0&&border.BorderBrush!=null)||rim.OfType<System.Windows.Shapes.Rectangle>().Any(shape=>shape.RadiusX>0&&shape.RadiusY>0&&shape.Stroke!=null)||rim.OfType<System.Windows.Shapes.Path>().Any(shape=>shape.Stroke!=null&&shape.Data?.GetFlattenedPathGeometry().Figures.Any(figure=>figure.IsClosed)==true));
            check("Start phone panel curved corners retain partial alpha at the rim",HasTransparentRim(Capture(panel,backdrop:Brushes.Transparent)));

            panel.Place(80,80,1,322,1);
            panel.UpdateLayout();
            var compactHero=Bounds(hero);
            var compactActions=buttons.Select(Bounds).ToArray();
            check("Start phone scales down while keeping all actions available",compactHero.Height>64&&compactHero.Height<heroBounds.Height&&compactActions.All(b=>b.Bottom<=panel.ActualHeight&&b.Top>=compactHero.Bottom&&b.Height>=32));
            Save(panel,Path.Combine(directory,"start-phone-compact.png"),backdrop:UI.Brush("#59616D"));

            panel.Place(80,80,1,536,1);
            panel.UpdateLayout();
            Button PhoneHero()=>Diagnostics.Descendants(panel).OfType<Button>().Single(button=>UI.Identity(button)=="Open phone screen");
            async Task Supply(BitmapSource picture)
            {
                panel.SetPhone(new(true,device,IntPtr.Zero,Rect.Empty,"",PictureData:PictureData(picture)));
                panel.UpdateLayout();
                await panel.Dispatcher.InvokeAsync(()=>{},System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            }
            await Supply(SyntheticPhonePicture(60,128));
            var lowResolution=CapturePhone();
            check("Start phone rejects undersized 60x128 handset picture",!panel.PreviewAvailable);
            check("Start phone undersized picture preserves approved fallback pixels",SamePixels(fallback,lowResolution));
            Save(panel,Path.Combine(directory,"start-phone-low-source-fallback.png"),backdrop:UI.Brush("#59616D"));
            Save(panel,Path.Combine(directory,"start-phone-low-source-fallback-simulated-125.png"),1.25,PhoneBackdrop());

            await Supply(SyntheticPhonePicture(432,936));
            var highResolution=CapturePhone();
            check("Start phone accepts detailed handset picture without forced decode resizing",panel.PreviewAvailable&&Diagnostics.Descendants(PhoneHero()).OfType<Image>().Any(image=>image.Source is BitmapSource {PixelWidth:432,PixelHeight:936}));
            check("Start phone supplied handset visibly replaces the fallback",!SamePixels(fallback,highResolution));
            Save(panel,Path.Combine(directory,"start-phone-high-source.png"),backdrop:UI.Brush("#59616D"));
            Save(panel,Path.Combine(directory,"start-phone-high-source-segmented.png"),backdrop:PhoneBackdrop());
            Save(panel,Path.Combine(directory,"start-phone-high-source-segmented-simulated-125.png"),1.25,PhoneBackdrop());

            // Cache invalidation must also restore the illustration after a valid picture.
            await Supply(SyntheticPhonePicture(60,128));
            check("Start phone low source replaces a cached high source with fallback",!panel.PreviewAvailable&&SamePixels(fallback,CapturePhone()));
            panel.SetPhone(PhoneLinkState.Offline);
            panel.UpdateLayout();
            await panel.Dispatcher.InvokeAsync(()=>{},System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            check("Start phone disconnect clears its device picture",!panel.PreviewAvailable);

            var light=StartCompanionPanel.PhonePreview(device,MayFinderAppearance.For(new Settings{MayFinderStyle="Light"}),536);
            var previewSize=new Size(StartCompanionPanel.PanelWidth,536);
            light.Measure(previewSize);
            light.Arrange(new Rect(previewSize));
            Save(light,Path.Combine(directory,"start-phone-preview-light.png"),backdrop:UI.Brush("#BAC5D0"));
        }
        finally{panel.Close();}
    }
    private static string PictureData(BitmapSource picture)
    {
        using var buffer=new MemoryStream();
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(picture));png.Save(buffer);
        return "data:image/png;base64,"+Convert.ToBase64String(buffer.ToArray());
    }
    private static BitmapSource SyntheticPhonePicture(int width,int height)
    {
        // Original diagnostic artwork only; the narrow stripes expose forced downsampling.
        var drawing=new DrawingVisual();
        using(var dc=drawing.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(width/432d,height/936d));
            dc.DrawRoundedRectangle(UI.Brush("#596A82"),new Pen(UI.Brush("#DDEAF6"),3),new Rect(4,4,424,928),58,58);
            dc.DrawRoundedRectangle(UI.Brush("#13263D"),null,new Rect(20,20,392,896),45,45);
            dc.PushClip(new RectangleGeometry(new Rect(28,28,376,880),38,38));
            for(int y=100;y<850;y+=6)
                dc.DrawRectangle(UI.Brush(y%12==4?"#70C7E8":"#D3A2DA"),null,new Rect(40,y,352,3));
            for(int x=50;x<390;x+=16)
                dc.DrawRectangle(UI.Brush("#16344C"),null,new Rect(x,140,3,620));
            dc.DrawRoundedRectangle(UI.Brush("#101219"),null,new Rect(158,40,116,32),16,16);
            dc.DrawRoundedRectangle(UI.Brush("#F1F7FA"),null,new Rect(150,880,132,6),3,3);
            dc.Pop();dc.Pop();
        }
        var result=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);result.Render(drawing);result.Freeze();return result;
    }
    private static Brush PhoneBackdrop()
    {
        var drawing=new DrawingGroup();
        using(var dc=drawing.Open())
        {
            string[] colors=["#E0AE86","#618EA5","#556344","#D9D0BB","#72517F","#283B56"];
            for(int row=0;row<3;row++)for(int column=0;column<2;column++)
                dc.DrawRectangle(UI.Brush(colors[row*2+column]),null,new Rect(column*160,row*180,160,180));
            for(int y=0;y<540;y+=24)dc.DrawRectangle(UI.Brush("#55FFFFFF"),null,new Rect(0,y,320,2));
        }
        var brush=new DrawingBrush(drawing){Stretch=Stretch.Fill};brush.Freeze();return brush;
    }
    private static bool SamePixels(BitmapSource left,BitmapSource right)
    {
        if(left.PixelWidth!=right.PixelWidth||left.PixelHeight!=right.PixelHeight||left.Format!=right.Format)return false;
        int stride=left.PixelWidth*4;var leftPixels=new byte[stride*left.PixelHeight];var rightPixels=new byte[leftPixels.Length];
        left.CopyPixels(leftPixels,stride,0);right.CopyPixels(rightPixels,stride,0);return leftPixels.SequenceEqual(rightPixels);
    }
    private static bool HasTransparentRim(BitmapSource picture)
    {
        var pixels=new byte[picture.PixelWidth*picture.PixelHeight*4];picture.CopyPixels(pixels,picture.PixelWidth*4,0);
        int clear=0,partial=0;int band=picture.PixelWidth/6;
        for(int y=8;y<picture.PixelHeight-8;y++)
        {
            if(y>=band&&y<picture.PixelHeight-band)continue;
            int interior=pixels[(y*picture.PixelWidth+picture.PixelWidth/2)*4+3];
            for(int x=8;x<picture.PixelWidth-8;x++)
            {
                if(x>=band&&x<picture.PixelWidth-band)continue;
                byte alpha=pixels[(y*picture.PixelWidth+x)*4+3];
                if(alpha==0)clear++;else if(alpha>3&&alpha<interior-18)partial++;
            }
        }
        return clear>=20&&partial>=12;
    }
    private static RenderTargetBitmap Capture(FrameworkElement element,double scale=1,Brush? backdrop=null)
    {
        element.UpdateLayout();double pad=backdrop==null?0:8;var image=new RenderTargetBitmap(Math.Max(1,(int)Math.Ceiling((element.ActualWidth+pad*2)*scale)),Math.Max(1,(int)Math.Ceiling((element.ActualHeight+pad*2)*scale)),96*scale,96*scale,PixelFormats.Pbgra32);
        if(backdrop==null)image.Render(element);else{var visual=new DrawingVisual();using(var dc=visual.RenderOpen()){dc.DrawRectangle(backdrop,null,new Rect(0,0,element.ActualWidth+pad*2,element.ActualHeight+pad*2));dc.DrawRectangle(new VisualBrush(element){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,element.ActualWidth,element.ActualHeight),Stretch=Stretch.Fill},null,new Rect(pad,pad,element.ActualWidth,element.ActualHeight));}image.Render(visual);}
        return image;
    }
    internal static void Save(FrameworkElement element,string path,double scale=1,Brush? backdrop=null)
    {
        var image=Capture(element,scale,backdrop);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using var stream=File.Create(path);png.Save(stream);
    }
    private delegate bool WindowEnum(IntPtr window,IntPtr data);
    [DllImport("user32.dll")]private static extern bool EnumWindows(WindowEnum callback,IntPtr data);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    [DllImport("dwmapi.dll")]private static extern int DwmFlush();
    [DllImport("dwmapi.dll")]private static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out int value,int size);
    [StructLayout(LayoutKind.Sequential)]private struct Info{internal uint Size;internal int Width,Height;internal ushort Planes,Bits;internal uint Compression,ImageSize;internal int X,Y;internal uint Colors,Important;}
    [DllImport("gdi32.dll")]private static extern IntPtr CreateDIBSection(IntPtr dc,ref Info info,uint usage,out IntPtr pixels,IntPtr section,uint offset);
    [DllImport("gdi32.dll")]private static extern bool DeleteObject(IntPtr bitmap);
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Pictures of everything the person sees around the island, with the look from a copy of their own settings
// and sample content: --diagnostics <dir> --isolated-diagnostics --island-audit-only [--audit-settings <settings.json>]
// Default settings hide real problems: saved sizes, glass and palette change every one of these surfaces.
internal static class IslandAuditDiagnostics
{
    // Only looks and sizes are copied. Nothing that changes Windows, reads private data or registers hotkeys.
    private static readonly string[] Looks=["Glass","Liquid","Hover","Panel","Island","Preset","Accent","Opacity","Palette","Radius","Contrast","Width","Height","Theme","Category","AlbumTint","MayFinderStyle","Lyrics","CompactLayout","Navigation","FunctionIcons","BoldMediaTitle","Widgets","MayFinderLeftSlot","Closed","Waveform","Font","Ambient"];
    private static readonly string[] Never=["Wallpaper","Hotkey","Explorer","Dock","Start","Cursor","Desktop","Stage","Recent","Provider","Lock","Run","Monitor","Edge","AutoHide"];
    private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;

    private static int CopyLooks(Settings target,string path)
    {
        var source=JsonSerializer.Deserialize<Settings>(File.ReadAllText(path),new JsonSerializerOptions{PropertyNameCaseInsensitive=true});
        if(source==null)return 0;
        source.Normalize();int copied=0;
        foreach(var property in typeof(Settings).GetProperties(BindingFlags.Instance|BindingFlags.Public))
        {
            if(!property.CanRead||!property.CanWrite||property.GetIndexParameters().Length>0)continue;
            if(!Looks.Any(w=>property.Name.Contains(w,StringComparison.Ordinal))||Never.Any(w=>property.Name.Contains(w,StringComparison.Ordinal)))continue;
            property.SetValue(target,property.GetValue(source));copied++;
        }
        return copied;
    }

    private static ImageSource Cover()
    {
        var visual=new DrawingVisual();
        using(var draw=visual.RenderOpen())
        {
            draw.DrawRectangle(new LinearGradientBrush(Color.FromRgb(10,46,62),Color.FromRgb(38,122,140),60),null,new Rect(0,0,300,300));
            draw.DrawEllipse(UI.Brush("#F2C879"),null,new Point(205,95),38,38);
            draw.DrawRoundedRectangle(UI.Brush("#0B1E28"),null,new Rect(40,150,150,150),30,30);
        }
        var image=new RenderTargetBitmap(300,300,96,96,PixelFormats.Pbgra32);image.Render(visual);image.Freeze();return image;
    }

    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        string[] args=Environment.GetCommandLineArgs();
        if(!app.DiagnosticMode||!args.Contains("--isolated-diagnostics"))throw new InvalidOperationException("The island audit requires an isolated profile.");
        var s=app.Settings;int at=Array.IndexOf(args,"--audit-settings");
        if(at>=0&&at+1<args.Length)check("The audit uses the look from the given settings",CopyLooks(s,args[at+1])>20);
        s.UiLanguage="ru";Localization.Configure(s);s.ReduceMotion=true;s.HideFullscreen=s.HideMaximized=s.AlwaysTucked=false;s.SmartActivities=false;s.ClipboardHistory=true;s.LyricsEnabled=true;
        Motion.Configure(s);app.ChangeSettings();
        int shots=0;
        void Shot(Visual? visual,double width,double height,string name)
        {
            if(visual==null||width<2||height<2){check("Picture "+name,false);return;}
            const double scale=2,pad=14;
            var drawing=new DrawingVisual();
            using(var draw=drawing.RenderOpen())
            {
                var full=new Rect(0,0,width+2*pad,height+2*pad);
                draw.DrawRectangle(new VisualBrush(visual){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,width,height)},null,new Rect(pad,pad,width,height));
            }
            var image=new RenderTargetBitmap((int)Math.Ceiling((width+2*pad)*scale),(int)Math.Ceiling((height+2*pad)*scale),96*scale,96*scale,PixelFormats.Pbgra32);image.Render(drawing);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using var file=File.Create(Path.Combine(directory,name+".png"));encoder.Save(file);shots++;
        }
        void Window(Window? window,string name)
        {
            if(window is not {IsVisible:true}){check("Window for "+name+" is open",false);return;}
            window.UpdateLayout();Shot(window.Content as Visual,window.ActualWidth,window.ActualHeight,name);
        }
        void Island(string name)
        {
            island.UpdateLayout();double width=island.PaintedWidth,height=island.PaintedHeight;
            var visual=(FrameworkElement)island.Content;var drawing=new DrawingVisual();
            using(var draw=drawing.RenderOpen())draw.DrawRectangle(new VisualBrush(visual){Stretch=Stretch.None,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(Math.Max(0,(island.ActualWidth-width)/2),0,width,height)},null,new Rect(0,0,width,height));
            Shot(drawing,width,height,name);
        }
        async Task Step(string name,Func<Task> run)
        {
            try{await run();}catch(Exception error){check(name+": "+error.GetBaseException().Message,false);}
        }

        void Set(string property,object? value)=>typeof(MediaService).GetProperty(property)!.SetValue(app.Media,value);
        app.Media.DiagnosticFixture=true;app.Audio.DiagnosticPeak=()=>.35f;
        void Track(bool playing){app.Media.DiagnosticPlayback(playing);Set("Title","ЗУБАРЕВ СМОТРИТ ▶ «ЗВОНОК»");Set("Artist","Зубарев");Set("Artwork",Cover());app.ChangeSettings();}
        var p=app.Productivity;p.SetClipboardEnabled(true);p.ClipboardPaused=true;p.Clips.Clear();
        foreach(var (text,minutes) in new[]{("https://example.com/article",3),("Купить: кабель USB-C и коврик",12),("#7C5CFF",25),("dotnet build -c Release",48),("Привет! Скинь, пожалуйста, фото с выходных",90)})p.Clips.Add(new ClipItem{Text=text,Timestamp=DateTimeOffset.UtcNow.AddMinutes(-minutes)});
        p.Note="Идеи для островка\n• страницы в новом стиле";p.Tasks.Clear();p.Tasks.Add(new TaskItem{Text="Проверить трей"});p.Tasks.Add(new TaskItem{Text="Выбрать эскиз",Done=true});

        island.Show();await Task.Delay(600);
        app.Media.DiagnosticPlayback(false);await Task.Delay(300);Island("01-closed-paused");
        Track(true);await Task.Delay(500);Island("02-closed-music");
        await Step("Hover views",async()=>
        {
            island.PreviewActivity();await Task.Delay(900);Island("10-hover-media");
            var pages=(string[])typeof(OverlayWindow).GetMethod("PeekPages",Private)!.Invoke(island,null)!;
            foreach(string page in pages.Where(x=>x!="media")){island.SelectPeek(page);await Task.Delay(450);Island("11-hover-"+page);}
            island.Collapse();await Task.Delay(500);
        });
        await Step("Click without lyrics",async()=>{island.Reveal(false);island.SelectPage("media",false);await Task.Delay(1200);Island("20-click-no-lyrics");});
        await Step("Click with lyrics",async()=>
        {
            app.Lyrics.Import(app.Media.Title,app.Media.Artist,app.Media.Timeline().duration,string.Join("\n",Enumerable.Range(0,48).Select(i=>$"[{i*5/60:00}:{i*5%60:00}]Строка песни номер {i+1}")));
            app.ChangeSettings();await Task.Delay(1200);Island("21-click-lyrics");
        });
        await Step("Pages",async()=>
        {
            foreach(string page in IslandPanelPresentation.Pages(IslandPanelPresentation.Widgets(s)).Where(x=>x!="media"))
            {island.Reveal(false);island.SelectPage(page,false);await Task.Delay(800);Island("22-page-"+page);}
            // Pages the person has switched off still open from tools and hover, so they are drawn too.
            foreach(var widget in s.Widgets)widget.Enabled=true;app.ChangeSettings();await Task.Delay(400);
            foreach(string tool in new[]{"timer","stopwatch","tasks","calendar","files","battery","clock","power","awake","links","voice","shortcuts","volume","system"})
            {island.ShowTools(tool,false);await Task.Delay(700);Island("23-tool-"+tool);}
            island.Collapse();await Task.Delay(500);
        });
        await Step("Context menu",async()=>
        {
            var menus=new List<(string,ContextMenu)>();
            foreach(var element in Diagnostics.Descendants(island).OfType<FrameworkElement>())if(element.ContextMenu is {} found&&menus.All(m=>!ReferenceEquals(m.Item2,found)))menus.Add((menus.Count.ToString(),found));
            if(island.ContextMenu is {} own&&menus.All(m=>!ReferenceEquals(m.Item2,own)))menus.Add(("island",own));
            foreach(var (name,menu) in menus){menu.PlacementTarget=island;menu.IsOpen=true;await Task.Delay(450);menu.UpdateLayout();Shot(menu,menu.ActualWidth,menu.ActualHeight,"30-menu-"+name);menu.IsOpen=false;await Task.Delay(150);}
        });
        await Step("Notice banner",async()=>
        {
            island.DiagnosticBanners=true;
            foreach(var (id,notice) in new[]{("external",new InternalNotice("external","Анна","Привет! Ты сегодня свободен вечером?",null,"Telegram","Synthetic.App")),("timer",new InternalNotice("timer","Таймер закончился","Чай готов")),("updates",new InternalNotice("updates","Доступно обновление","MayBi 2.26.8 можно установить"))})
            {
                island.Collapse();app.Notifications.Clear();app.Notifications.Post(new Settings{NotificationDelivery="Notch",ExternalNotifications=true},notice,false,_=>{},DateTimeOffset.UtcNow);
                await Task.Delay(700);Island("40-notice-"+id);
            }
            app.Notifications.Clear();island.Collapse();island.DiagnosticBanners=false;await Task.Delay(400);
        });
        await Step("System hints",async()=>
        {
            var window=new ActionHintWindow();var bounds=new Rect(800,0,292,41);
            var hints=new[]
            {
                new ActionHint("service-copy","restart",Localization.Text("Update service"),Localization.Text("The MayBi service starts another copy of MayBi at Windows startup. Press Update: Windows asks permission once, then the service starts this copy."),Localization.Text("Update"),()=>{}),
                new ActionHint("update:2.26.8","downloads",Localization.Format("Update {0}","2.26.8"),Localization.Text("A new MayBi version is out. Open the Updates section: you will see what changed and can update from there."),Localization.Text("Open updates"),()=>{}),
                new ActionHint("scene-engine","gamepad",Localization.Text("Scene engine not found"),Localization.Text("Your scene wallpaper cannot play without the scene engine. Reinstall MayBi or choose the engine in Wallpapers."),Localization.Text("Open wallpapers"),()=>{}),
                new ActionHint("lock-service","lock",Localization.Text("Update service"),Localization.Text("The live wallpaper on the Windows lock screen needs an updated MayBi service. Press Update: Windows asks permission once."),Localization.Text("Update"),()=>{})
            };
            for(int i=0;i<hints.Length;i++)
            {
                window.Present(hints,i,false,bounds,"Top",Brushes.Black,[],false);await Task.Delay(250);Window(window,"50-hint-"+i+"-mini");
                typeof(ActionHintWindow).GetMethod("SetUnfolded",Private)!.Invoke(window,[true]);await Task.Delay(250);Window(window,"51-hint-"+i+"-open");
                window.Dismiss();
            }
            window.Close();
        });
        var finder=app.MayFinder;if(finder==null){check("Capsules were created",false);return;}
        await Step("Capsules",async()=>
        {
            s.MayFinderTrafficEnabled=true;app.ChangeSettings();await Task.Delay(700);
            foreach(string slot in MayFinderSlots()){s.MayFinderLeftSlot=slot;app.ChangeSettings();await Task.Delay(400);if(finder.TrafficWindow.IsVisible)Window(finder.TrafficWindow,"60-left-"+slot);}
            s.MayFinderLeftSlot="Network";app.ChangeSettings();await Task.Delay(300);Window(finder.ToolsWindow,"61-right");
        });
        await Step("Activity capsules",async()=>
        {
            var owner=new StableWindow{Width=200,Height=40,Left=400,Top=80,WindowStyle=WindowStyle.None,ShowActivated=false,ShowInTaskbar=false,Background=Brushes.Transparent,AllowsTransparency=true};owner.Show();
            using var surface=new ActivityCapsuleSurface(app,owner,app.Tools,_=>{});
            foreach(var (id,icon,value,detail,progress) in new (string,string,string,string,double?)[]{("audit-timer","timer","04:59","Чай",.4),("audit-power","power","12:00","Выключение",null),("audit-record","screen","00:18","Запись экрана",null),("audit-capture","settings-capture","Снимок","Ножницы",null),("audit-transfer","folder","62%","Копирование",.62),("audit-event","calendar","15 мин","Встреча",null)})
            {
                app.Tools.ActivityRegistry.Publish(id,detail,icon,value,detail,()=>{},null,progress);app.Tools.ActivityRegistry.Select(id);app.Tools.RaiseChanged();surface.Place(new Rect(400,80,200,40),new Rect(0,0,1280,900),true);
                await Task.Delay(200);Window(surface.FrontWindow,"62-activity-"+id[6..]);
            }
            surface.OpenReel();await Task.Delay(250);Window(surface.ReelWindow,"63-activity-reel");surface.CloseReel();owner.Close();
        });
        await Step("Volume and brightness",async()=>
        {
            foreach(string style in VolumeIndicatorStyles()){var window=new VolumeIndicatorWindow();window.Present(style,.62,false,new Rect(800,60,220,40),"Top",false);await Task.Delay(200);Window(window,"64-volume-"+style);window.Close();}
        });
        await Step("Panels",async()=>
        {
            foreach(string id in new[]{"widgets","widget-network","widget-ram","widget-cpu","widget-gpu","widget-disk-activity","widget-disk","tools-pc-health","control","wifi","bluetooth","sound","microphone","display","mirror","windows","desktop","language","tray","clipboard","tools"})
            {finder.ShowPanel(id);await Task.Delay(id=="widget-ram"?1300:500);if(finder.FlyoutWindow.IsVisible)Window(finder.FlyoutWindow,"70-panel-"+id);else check("Panel "+id+" opens",false);}
            finder.ShowPanel("notifications");await Task.Delay(600);Window(finder.NotificationWindow,"71-notifications");finder.HidePanel();
        });
        foreach(var (id,caption,percent) in new (string,string,double)[]{("cpu","Processor",34),("ram","Memory",61),("gpu","Graphics card",18),("network","Network",45),("disk-activity","Disk activity",8),("C:","C:",72)})
        {
            var pin=MayFinderEdgeMonitoring.PinPreview(s,id,Localization.Text(caption),percent,131072,1258291);
            pin.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));pin.Arrange(new Rect(pin.DesiredSize));pin.UpdateLayout();
            Shot(pin,pin.ActualWidth,pin.ActualHeight,"80-pin-"+id.Replace(":",""));
        }
        var icons=new WrapPanel{Width=900,Background=UI.Brush("#17181C")};
        foreach(string name in Icons.Names.OrderBy(x=>x,StringComparer.Ordinal))
        {
            var cell=new StackPanel{Width=90,Height=58,Margin=new(0,8,0,0)};var glyph=Icons.Create(name,22,Brushes.White);glyph.HorizontalAlignment=HorizontalAlignment.Center;cell.Children.Add(glyph);
            cell.Children.Add(new TextBlock{Text=name,FontSize=9,Foreground=Brushes.Gray,TextAlignment=TextAlignment.Center,Margin=new(2,6,2,0),TextTrimming=TextTrimming.CharacterEllipsis});icons.Children.Add(cell);
        }
        icons.Measure(new Size(900,double.PositiveInfinity));icons.Arrange(new Rect(icons.DesiredSize));icons.UpdateLayout();Shot(icons,icons.ActualWidth,icons.ActualHeight,"90-icons");
        check("The audit saved "+shots+" pictures",shots>40);
    }
    private static string[] MayFinderSlots()=>MayFinderSlotSettings.Sources.Where(x=>x!="Hidden").ToArray();
    private static string[] VolumeIndicatorStyles()=>["Seam"];
}

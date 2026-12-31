using System;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Shapes;

namespace MayBi;

internal static partial class PanelSettingPreviewScene
{
    private static Brush Wall=>Accessibility.HighContrast?SystemColors.WindowBrush:SettingsTheme.Card;
    private static Brush Ink=>Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Bone;
    private static Brush Edge=>Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Line;
    private static Brush Accent=>Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.NeutralAccent;
    private static Brush WindowFill=>Accessibility.HighContrast?SystemColors.WindowBrush:SettingsTheme.FloatingSurface;

    // Marks a scene that already is a whole desktop: the card shows it edge to edge under the floating caption.
    internal const string CardBleed="card-bleed";

    internal static FrameworkElement Create(PanelSettingPreview entry,Settings shared,IMayDockSurfaceSettings surface,object? value,Control source,
        Size viewport=default)
    {
        if(entry.Category=="MayFinder"&&entry.Key is "MayFinderMonitoringDirection" or "MayFinderMonitoringJoined")
            return MonitoringLayoutPreview.Create(shared);
        if(entry.Section=="Floating widget visibility")return VisibilityScene(shared);
        var panel=new StackPanel();
        bool nativePanel=(entry.Category is "MayDock" or "MayStage")&&
            entry.Key is not ("MayDockFileDropEnabled" or "MayDockLibraryAutoRefresh" or "MayStageAppPreferences");
        bool stage=entry.Category=="MayStage";
        bool desktopScene=entry.Section=="Application library"||entry.Key is "MayDockEnabled" or "MayDockEdge" or "MayDockOffsetX" or "MayDockOffsetY" or
            "MayDockZonePercent" or "MayDockRespectTaskbar" or "MayDockIndependentDisplays" or "DisplayProfile" or
            "MayDockMonitor" or "MayDockVisibility" or "MayStageEnabled" or "MayStageEdge" or "MayStageMonitor" or "MayStageVisibility" or "MayStageMaxCards" or "MayStageArrange" or "MayStageArrangeGap";
        double width=nativePanel?(stage?(desktopScene?930:570):desktopScene?780:510):280;
        double height=nativePanel?(stage?(desktopScene?485:300):desktopScene?345:270):103;
        bool startDesktop=entry.Category=="StartMenu"&&entry.Key is
            "StartMenuEnabled" or "StartMenuIconStyle" or "StartMenuCorner" or "StartMenuPlayful" or "StartMenuPhonePanel" or "TryStart";
        bool finderDesktop=entry.Category=="MayFinder"&&(entry.Key is "MayFinderStyle" or "MayFinderLeftSlot"||
            entry.Key.Contains("Capsule",StringComparison.Ordinal));
        bool dockItems=entry.Category=="MayDock"&&entry.Section is ("Utility icons" or "Pinned items");
        bool dockDetail=entry.Category=="MayDock"&&nativePanel&&!desktopScene;
        bool expandable=viewport.Width>0 && viewport.Height>0 && (startDesktop||finderDesktop||dockItems||dockDetail||
            nativePanel&&entry.Key is "MayDockEnabled" or "MayDockEdge" or "MayDockOffsetX" or "MayDockOffsetY" or "MayDockZonePercent" or
                "MayStageEnabled" or "MayStageEdge");
        double scale=expandable?Math.Min(startDesktop||finderDesktop?1.65:1.25,viewport.Width/width):1;
        if(expandable)height=Math.Clamp(viewport.Height/scale,80,850);
        bool libraryPreview=entry.Section=="Application library"&&entry.Key!="MayDockLibraryEnabled";
        var picture=new Canvas{Width=width,Height=height,ClipToBounds=true,Background=Wall,IsHitTestVisible=libraryPreview};
        // In the preview card the desktop runs edge to edge; the card is already the frame.
        seamlessDesktop=expandable;
        if(nativePanel)AutomationProperties.SetAutomationId(picture,stage?"MayStageSettingsSample":"MayDockSettingsSample");
        string detail=entry.Key switch
        {
            _ when entry.Category=="MayFinder"=>DrawFinder(picture,entry.Key,shared,value),
            _ when entry.Category is "StartMenu" or "StartPet"=>DrawStart(picture,entry.Key,shared,value,source),
            _ when entry.Category=="Notifications"=>DrawNotification(picture,entry,shared,value),
            "CaptureRecordingReserveMiB" or "CaptureRecordingWarningMinutes"=>DrawRecordingSpace(picture,entry.Key,shared),
            "MayDockIndependentDisplays" or "DisplayProfile" or "MayDockMonitor" or "MayStageMonitor"=>DrawDisplays(picture,entry,shared,surface,source),
            "MayDockVisibility" or "MayStageVisibility"=>DrawVisibility(picture,shared,surface,entry.Category=="MayStage"),
            _ when entry.Section=="Pinned items"=>DrawPinnedDock(picture,entry.Key,shared,surface,value),
            "MayDockFileDropEnabled" or "MayDockLibraryAutoRefresh" or "MayStageAppPreferences"=>Flow(entry.Key,value),
            "MayDockLibraryEnabled"=>DrawDock(picture,"utility:library",shared,surface),
            _ when entry.Section=="Application library"=>DrawLibrary(picture,entry.Key,shared,source),
            _ when entry.Category=="MayStage"=>DrawStage(picture,entry.Key,shared,surface,fixedPreviewScale:expandable),
            _=>DrawDock(picture,entry.Key,shared,surface,fixedPreviewScale:expandable&&!dockItems),
        };
        seamlessDesktop=false;
        if(picture.Children.Count>0&&expandable)
        {
            // The splitter moves the desktop boundary. An explicit layout scale
            // keeps the elements stable even when WPF rounds the new height.
            picture.LayoutTransform=new ScaleTransform(scale,scale);
            picture.Clip=new RectangleGeometry(new Rect(0,0,picture.Width,picture.Height),12/scale,12/scale);
            picture.HorizontalAlignment=HorizontalAlignment.Center;
            panel.Children.Add(picture);
            panel.Tag=CardBleed;
        }
        else if(picture.Children.Count>0)
        {
            bool scalable=nativePanel||entry.Category is "MayFinder" or "StartMenu";
            panel.Children.Add(new Viewbox{Child=picture,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.Both,HorizontalAlignment=HorizontalAlignment.Center,
                MaxWidth=scalable?double.PositiveInfinity:392,MaxHeight=scalable?450:145});
        }
        string selected=value switch
        {
            _ when source is CheckBox check=>L(check.IsChecked==true?"On":"Off"),
            int number=>number.ToString(CultureInfo.CurrentCulture)+(entry.Key.EndsWith("Ms",StringComparison.Ordinal)?" ms":string.Empty),
            _ when source is ComboBox {SelectedItem:ComboBoxItem item}=>item.Content?.ToString()??string.Empty,
            _ when source is ComboBox box=>L(box.SelectedItem?.ToString()??string.Empty),
            _=>string.Empty,
        };
        string text=string.Join(" · ",new[]{L("Sample only"),selected,detail}.Where(part=>part.Length>0).Distinct());
        // The card caption already names the setting and its value; a line stays only
        // for an extra detail from the scene. The full text is kept for screen readers.
        AutomationProperties.SetHelpText(panel,text);
        // "Sample only" stays for screen readers; on screen only a real detail is written under the scene.
        string shown=expandable||nativePanel?detail:string.Join(" · ",new[]{selected,detail}.Where(part=>part.Length>0).Distinct());
        if(shown.Length>0)panel.Children.Add(UI.Text(shown,11,Ink));
        return panel;
    }

    private static string DrawPinnedDock(Canvas canvas,string action,Settings shared,IMayDockSurfaceSettings surface,object? value)
    {
        DrawDock(canvas,"PinnedItems",shared,surface);
        return Flow(action,value);
    }

    private static string DrawNotification(Canvas canvas,PanelSettingPreview entry,Settings settings,object? value)
    {
        bool enabled=entry.Key=="NotificationDelivery"||value is true;
        bool island=enabled&&settings.NotificationDelivery is "Notch" or "Both";
        bool windows=enabled&&settings.NotificationDelivery is "Windows" or "Both";
        string example=L(entry.Key=="NotificationDelivery"?"Timer finished":entry.Control);
        Box(canvas,new(7,7,126,87),Wall,Edge,6);
        Box(canvas,new(147,7,126,87),Wall,Edge,6);
        Label(canvas,L("Island"),new(15,14),10,Ink);
        Label(canvas,"Windows",new(155,14),10,Ink);
        Box(canvas,new(40,31,69,15),WindowFill,island?Accent:Edge,7);
        if(island){Box(canvas,new(14,48,111,34),WindowFill,Accent,7);Label(canvas,example,new(19,59),8.5,Ink);}
        else Label(canvas,L("No alert"),new(18,62),10,Ink);
        if(windows){Box(canvas,new(155,48,110,34),WindowFill,Accent,6);Label(canvas,example,new(160,59),8.5,Ink);}
        else Label(canvas,L("No alert"),new(159,62),10,Ink);
        return string.Empty;
    }

    private static string DrawRecordingSpace(Canvas canvas,string key,Settings settings)
    {
        const long mib=RecordingSpaceTracker.Mebibyte;
        var tracker=new RecordingSpaceTracker();
        tracker.Observe(new(0,1600*mib,0),false,settings.CaptureRecordingReserveMiB,settings.CaptureRecordingWarningMinutes);
        tracker.Observe(new(3,1600*mib,6*mib),false,settings.CaptureRecordingReserveMiB,settings.CaptureRecordingWarningMinutes);
        var status=tracker.Observe(new(6,1600*mib,12*mib),false,settings.CaptureRecordingReserveMiB,settings.CaptureRecordingWarningMinutes);
        Box(canvas,new(16,13,248,76),WindowFill,Edge,9);
        Label(canvas,status.Caption,new(28,21),10,Ink);
        Box(canvas,new(28,48,224,11),Wall,Edge,4);
        double reserve=Math.Min(1,settings.CaptureRecordingReserveMiB/1600d);
        Box(canvas,new(28,48,224*reserve,11),Accent,null,4);
        if(key=="CaptureRecordingWarningMinutes")
        {
            double marker=28+224*Math.Min(1,reserve+settings.CaptureRecordingWarningMinutes*120/1600d);
            Segment(canvas,new(marker,43),new(marker,64),Ink,1.5);
        }
        if(status.Warn)Label(canvas,L("Stop and save"),new(28,68),9,Ink);
        return status.Detail;
    }

    private static string DrawDisplays(Canvas canvas,PanelSettingPreview entry,Settings shared,IMayDockSurfaceSettings surface,Control source)
    {
        bool dual=entry.Key=="MayDockIndependentDisplays";
        bool stage=entry.Category=="MayStage";
        if(dual)
        {
            Monitor(0,2,true,Localization.Format("Display {0}",1));
            Monitor(1,2,shared.MayDockIndependentDisplays,Localization.Format("Display {0}",2));
        }
        else
        {
            var box=(ComboBox)source;
            string caption=box.SelectedItem is ComboBoxItem item?item.Content?.ToString()??"":box.SelectedItem?.ToString()??"";
            bool connected=!caption.Contains(L("Disconnected display"),StringComparison.CurrentCulture);
            Monitor(0,1,connected,caption);
        }
        return dual?L(shared.MayDockIndependentDisplays?"Independent panels on every display":"Primary display"):string.Empty;

        void Monitor(int index,int count,bool visible,string caption)
        {
            double width=canvas.Width/count-22,height=canvas.Height-60;
            var frame=new Canvas{Width=width,Height=height,ClipToBounds=true};
            string key=stage?(visible?"MayStageEdge":"MayStageEnabled"):(visible?"MayDockEdge":"MayDockEnabled");
            if(visible)
            {
                var preview=new Canvas{Width=stage?930:780,Height=stage?485:345,ClipToBounds=true};
                if(stage)DrawStage(preview,key,shared,surface);else DrawDock(preview,key,shared,surface);
                var view=new Viewbox{Width=width,Height=height,Child=preview,Stretch=Stretch.UniformToFill};
                frame.Children.Add(view);
            }
            else PanelDesktop(frame,new Rect(0,0,width,height));
            At(canvas,frame,new(index*(canvas.Width/count)+11,9));
            var label=UI.Text(caption,20,Ink);label.Width=width;label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;
            label.TextAlignment=TextAlignment.Center;
            At(canvas,label,new(index*(canvas.Width/count)+11,canvas.Height-42));
        }
    }

    private static string DrawVisibility(Canvas canvas,Settings shared,IMayDockSurfaceSettings settings,bool stage)
    {
        string mode=stage?settings.MayStageVisibility:settings.MayDockVisibility;
        string edge=stage?settings.MayStageEdge:settings.MayDockEdge;
        string[] captions=stage?["Desktop","Window","Overlapping","Maximized"]:["Desktop","Window","Maximized"];
        double cellWidth=canvas.Width/captions.Length;
        double previewHeight=canvas.Height-70;
        for(int index=0;index<captions.Length;index++)
        {
            double left=index*cellWidth+4,width=cellWidth-8;
            var scene=new Rect(left,8,width,previewHeight);
            PanelDesktop(canvas,scene);
            bool maximized=index==captions.Length-1,overlap=stage&&index==2;
            Rect window=maximized?new(scene.Left+6,scene.Top+6,scene.Width-12,scene.Height-30):
                new(scene.Left+(overlap&&edge=="Left"?6:scene.Width*.2),scene.Top+scene.Height*.18,overlap?scene.Width*.74:scene.Width*.60,scene.Height*.49);
            if(index>0)
            {
                var content=PanelSampleBody(1,L("Browser"));
                content.Width=window.Width;content.Height=window.Height;At(canvas,content,window.Location);
            }
            var snapshot=index==0?VisibilitySnapshot.Empty:new(1,0,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,window,window,"sample",maximized,true);
            bool horizontal=DockPlacement.Horizontal(edge);
            var panel=DockPlacement.Place(scene,horizontal?scene.Width*.65:scene.Width*.22,horizontal?scene.Height*.13:scene.Height*.62,edge,6);
            bool show=stage?DockPlacement.StageNormallyVisible(mode,snapshot,"sample",scene,scene,panel,index==0):
                DockPlacement.NormallyVisible(mode,snapshot,"sample",panel,index==0);
            if(show)
            {
                var visual=new Canvas{Width=stage?930:780,Height=stage?485:345};
                if(stage)DrawStage(visual,"MayStageShowWindowTitle",shared,settings,drawDesktop:false);
                else DrawDock(visual,"MayDockEdge",shared,settings,drawDesktop:false);
                double factor=Math.Min(scene.Width/visual.Width,scene.Height/visual.Height);
                visual.RenderTransform=new ScaleTransform(factor,factor);
                At(canvas,visual,new(scene.Left+(scene.Width-visual.Width*factor)/2,scene.Top+(scene.Height-visual.Height*factor)/2));
            }
            else if(mode=="Hover")Box(canvas,DockPlacement.Wake(panel,scene,edge,3),Accent,null,1);
            var caption=UI.Text(L(captions[index]),20,Ink);caption.Width=width;
            caption.TextAlignment=TextAlignment.Center;At(canvas,caption,new(left,canvas.Height-49));
        }
        return mode=="Hover"?L("Show at edge"):string.Empty;
    }

    private static readonly Dictionary<int,BitmapSource> panelSampleIcons=new();
    private sealed record SampleApp(string Title,string Glyph,string Color,string Name);
    private static readonly SampleApp[] panelApps=
    [
        new("Files","folder","#E7A852","sample-files"),
        new("Browser","search","#439DCB","sample-browser"),
        new("Notes","file-text","#8974CC","sample-notes"),
        new("Downloads","downloads","#41A388","sample-downloads"),
        new("Music","music","#C16783","sample-music")
    ];

    private static BitmapSource PanelSampleIcon(int index)
    {
        var app=panelApps[index];
        // The icon represents a fictional app with transparent source pixels.
        // The real Dock icon renderer applies its rounded/monochrome rules.
        if(panelSampleIcons.TryGetValue(index,out var source))return source;
        var artwork=new Border
        {
            Width=86,Height=86,CornerRadius=new(21),
            Background=new LinearGradientBrush((Color)ColorConverter.ConvertFromString(app.Color),Color.FromRgb(35,51,78),62),
            BorderBrush=UI.Brush("#99FFFFFF"),BorderThickness=new(2),
            Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=10,ShadowDepth=3,Opacity=.45},
            Child=Icons.Create(app.Glyph,49,Brushes.White),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center
        };
        var image=new Grid{Width=128,Height=128};image.Children.Add(artwork);
        image.Measure(new Size(128,128));image.Arrange(new Rect(0,0,128,128));image.UpdateLayout();
        var bitmap=new RenderTargetBitmap(128,128,96,96,PixelFormats.Pbgra32);bitmap.Render(image);bitmap.Freeze();
        panelSampleIcons.Add(index,bitmap);
        return bitmap;
    }

    private static DockWindow PanelSampleWindow(int id,int app,string title,bool minimized=false,int width=1280,int height=800)
    {
        var sample=panelApps[app];
        return new(new IntPtr(id),(uint)(app+1),"",L(sample.Title),title,"settings-sample",minimized,
            "MayBi.Sample."+sample.Name+"!Preview",width,height);
    }

    private static FrameworkElement PanelSampleBody(int app,string title)
    {
        var content=new Canvas{Width=256,Height=158,Background=UI.Brush("#F0F5F7")};
        Box(content,new(0,0,256,24),UI.Brush("#263B4C"),null,0);
        Label(content,title,new(14,5),12,Brushes.White);
        foreach(double x in new[]{222d,233,244})Box(content,new(x,10,4,4),UI.Brush("#86A5BA"),null,2);
        if(app is 0 or 3)
        {
            Box(content,new(0,24,58,134),UI.Brush("#DCE7EB"),null,0);
            for(int row=0;row<4;row++)
            {
                Box(content,new(9,34+row*21,37,4),UI.Brush(row==0?"#5589AD":"#96ADB9"),null,2);
                Box(content,new(72,35+row*27,12,12),UI.Brush(row%2==0?"#DCA447":"#6493AC"),null,3);
                Box(content,new(97,39+row*27,54+row*13,4),UI.Brush("#9EB2BF"),null,2);
            }
        }
        else if(app==1)
        {
            Box(content,new(10,30,236,17),UI.Brush("#CEDAE2"),null,7);
            Box(content,new(16,58,224,48),UI.Brush("#6D9DB3"),null,5);
            for(int col=0;col<3;col++)Box(content,new(16+col*77,116,70,25),UI.Brush(col%2==0?"#CDDAE2":"#DCE9EA"),null,4);
        }
        else
        {
            Box(content,new(15,39,110,7),UI.Brush("#687D97"),null,2);
            for(int row=0;row<5;row++)Box(content,new(15,63+row*15,181-row%3*24,4),UI.Brush("#ADBCCA"),null,2);
        }
        return new Viewbox{Stretch=Stretch.Fill,Child=content,IsHitTestVisible=false};
    }

    internal static Brush PanelPreviewBackdrop=>Accessibility.HighContrast?Wall:
        new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill};

    [ThreadStatic] private static bool seamlessDesktop;
    private static void PanelDesktop(Canvas canvas,Rect display,bool taskbar=true)
    {
        bool seamless=seamlessDesktop&&display.Width>=canvas.Width-40;
        if(seamless)display=new Rect(0,0,canvas.Width,canvas.Height);
        var picture=new Border{Width=display.Width,Height=display.Height,CornerRadius=new(seamless?0:13),BorderThickness=new(seamless?0:1),BorderBrush=Edge,
            Background=PanelPreviewBackdrop};
        At(canvas,picture,display.Location);
        if(taskbar)
        {
            Box(canvas,new(display.Left,display.Bottom-24,display.Width,24),Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#DC17242F"),null,3);
            double center=display.Left+display.Width/2;
            Brush taskbarInk=Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White;
            string[] glyphs=["grid","search","folder","settings"];
            for(int i=0;i<glyphs.Length;i++)At(canvas,Icons.Create(glyphs[i],13,taskbarInk),new(center-35+i*21,display.Bottom-19));
        }
    }

    private static void DemoFrames(FrameworkElement host,Settings shared,Func<double,bool> advance)
    {
        bool animate=!shared.ReduceMotion&&shared.AnimationMs>0&&!MonitoringPolicy.SimplifyEffects(shared)&&SystemParameters.ClientAreaAnimation;
        if(!animate){advance(double.PositiveInfinity);return;}
        var watch=new Stopwatch();
        var ticker=new DispatcherTimer(DispatcherPriority.Background,host.Dispatcher){Interval=TimeSpan.FromMilliseconds(1000d/30)};
        void Stop()
        {
            ticker.Stop();watch.Reset();
        }
        void Start()
        {
            if(!host.IsLoaded||!host.IsVisible||watch.IsRunning)return;
            watch.Restart();
            if(advance(0))ticker.Start();else Stop();
        }
        ticker.Tick+=(_,_)=>{if(!host.IsLoaded||!host.IsVisible||!advance(watch.Elapsed.TotalMilliseconds))Stop();};
        host.Loaded+=(_,_)=>Start();
        host.IsVisibleChanged+=(_,_)=>{if(host.IsVisible)Start();else Stop();};
        host.Unloaded+=(_,_)=>Stop();
    }

    internal sealed record DockDraftItem(string Id,Shortcut? App=null,MayDockAppGroup? Group=null,string? UtilityCaption=null,bool Running=false);
    internal sealed record DockDraftContent(DockDraftItem[] Items,int Separator);
    internal static DockDraftContent DescribeDock(Settings shared,IMayDockSurfaceSettings surface,bool showSampleRunning=false)
    {
        var items=new Dictionary<string,DockDraftItem>(StringComparer.OrdinalIgnoreCase);
        void Utility(string id,string caption)
        {
            if(!surface.MayDockHiddenUtilities.Contains(id,StringComparer.OrdinalIgnoreCase))items[id]=new(id,UtilityCaption:caption);
        }
        Utility("utility:start","MayBi Start");
        if(StartDockLayout.SearchInDock(shared))Utility(DockLayoutPolicy.Search,"Search");
        if(shared.MayDockLibraryEnabled)Utility("utility:library","Application library");
        foreach(var group in shared.MayDockAppGroups.Where(group=>group.ShowInDock))
        {
            string id=DockAppGroupPolicy.Identity(group);
            items[id]=new(id,Group:group);
        }
        foreach(var app in surface.MayDockPins.Where(DockPinPolicy.Valid))
        {
            string id=DockPinPolicy.Identity(app);
            items[id]=new(id,App:app);
        }
        if(showSampleRunning&&surface.MayDockShowRunning)
        {
            var app=PanelSampleWindow(1,3,L("Downloads")).Shortcut;
            string id=DockPinPolicy.Identity(app);
            if(!items.ContainsKey(id))items[id]=new(id,App:app,Running:true);
        }
        Utility("utility:add","Add item to MayDock");
        Utility("utility:recycle","Recycle bin");
        Utility("utility:settings","MayDock settings");
        var running=items.Values.Where(item=>item.Running).Select(item=>item.Id).ToArray();
        var order=DockGroupingLayout.Arrange(DockLayoutPolicy.Arrange(surface.MayDockItemOrder,items.Keys),running,surface.MayDockSeparateRunning);
        return new(order.Select(id=>items[id]).ToArray(),DockGroupingLayout.SeparatorIndex(order,running,surface.MayDockSeparateRunning));
    }

    private static bool LooksLikeFolder(Shortcut shortcut)
    {
        if(shortcut.AppId!=null)return false;
        var target=Environment.ExpandEnvironmentVariables(shortcut.Target);
        return System.IO.Path.IsPathFullyQualified(target)&&!target.StartsWith(@"\\",StringComparison.Ordinal)&&
            System.IO.Path.GetExtension(target).Length==0;
    }

    private static readonly ConditionalWeakTable<Settings,MayDockLibraryArtworkCache> settingsArtwork=new();

    private static void BindPreviewArtwork(FrameworkElement visual,Settings draft,Shortcut? shortcut,string? custom,
        Action<BitmapSource,bool> apply)
    {
        if(shortcut==null&&custom==null)return;
        var cache=settingsArtwork.GetValue(draft,_=>new());
        bool loading=false,attempted=false;
        visual.Loaded+=async(_,_) =>
        {
            if(loading||attempted)return;
            loading=true;
            try
            {
                const int pixels=256;
                var request=shortcut??new Shortcut{Target=custom!};
                var key=custom==null&&System.IO.Path.GetExtension(request.Target)!=".url"
                    ? MayDockLibraryPolicy.Id(request)+"|"+pixels
                    : await Task.Run(()=>MayDockLibraryIcons.ArtworkKey(request,custom,pixels));
                if(!visual.IsLoaded)return;
                var source=custom==null?null:await cache.GetAsync(key+"|replacement",()=>DockFiles.Icon(custom,pixels));
                bool replaced=source!=null;
                if(source==null&&shortcut!=null)source=await cache.GetAsync(key,()=>MayDockLibraryIcons.GetAsync(shortcut,pixels));
                if(!visual.IsLoaded)return;
                if(source!=null)apply(source,replaced);
                attempted=true;
            }
            catch(Exception){attempted=true;}
            finally{loading=false;}
        };
    }

    private static Border SafeGroupIcon(Settings settings,IMayDockSurfaceSettings surface,MayDockAppGroup group,double size)
    {
        var frame=DockAppGroupArtwork.CreateVisual(settings,surface,group,size,(item,width)=>
        {
            var tile=DockIconVisual.Create(width,true,"nav-launch",MayFinderAppearance.Ink);
            BindPreviewArtwork(tile,settings,item,DockPersonalization.Icon(surface,DockPinPolicy.Identity(item)),
                (source,_)=>DockIconVisual.SetImage(tile,source,width,true));
            return tile;
        });
        DockIconVisual.ApplyShape(frame,size,surface.MayDockIconStyle);
        var id=DockAppGroupPolicy.Identity(group);
        BindPreviewArtwork(frame,settings,null,DockPersonalization.Icon(surface,id),(source,_)=>
        {
            DockIconVisual.SetImage(frame,source,size,true);
            DockAppearancePolicy.ApplyArtwork(frame,DockAppearancePolicy.Get(surface,id),DockPlacement.Horizontal(surface.MayDockEdge));
        });
        return frame;
    }

    // The draft's own dock without a desktop, for scenes that paint their own wallpaper.
    internal static FrameworkElement DockOverlay(Settings draft)
    {
        var canvas=new Canvas{Width=780,Height=345};
        if(draft.MayDockEnabled)DrawDock(canvas,"MayDockEdge",draft,draft,drawDesktop:false);
        return new Viewbox{Child=canvas,Stretch=Stretch.Uniform,IsHitTestVisible=false};
    }

    // Draws the draft's dock straight onto a desktop-sized canvas (the full-screen studio).
    internal static void DrawDockOn(Canvas canvas,Settings draft,IMayDockSurfaceSettings dock,bool sampleDock=false)=>
        DrawDock(canvas,"MayDockEdge",draft,dock,drawDesktop:false,sampleDock:sampleDock);

    private static string DrawDock(Canvas canvas,string key,Settings shared,IMayDockSurfaceSettings s,bool drawDesktop=true,
        bool fixedPreviewScale=false,double? previewScale=null,bool sampleWindow=true,bool sampleDock=false)
    {
        var display=new Rect(10,8,canvas.Width-20,canvas.Height-16);
        if(drawDesktop)PanelDesktop(canvas,display,taskbar:key=="MayDockRespectTaskbar");
        if(key=="MayDockEnabled"&&!s.MayDockEnabled)return L("Hidden");

        bool horizontal=DockPlacement.Horizontal(s.MayDockEdge);
        bool idle=key is "MayDockIdleMonochrome" or "MayDockIdleOpacity" or "MayDockIdleRail";
        bool wave=key is "MayDockMagnify" or "MayDockMagnification" or "MayDockWaveWidth" or "MayDockHoverAnimationMs";
        bool targetsWave=wave&&(s.MayDockMagnify||key is "MayDockMagnification" or "MayDockWaveWidth" or "MayDockHoverAnimationMs");
        bool utility=key.StartsWith("utility:",StringComparison.Ordinal);
        bool runningExample=key is "MayDockShowRunning" or "MayDockSeparateRunning" or "MayDockRunningSizePercent";
        var content=DescribeDock(shared,s,runningExample);
        bool utilityVisible=utility&&content.Items.Any(item=>item.Id==key);
        bool windowExample=key.StartsWith("MayDockIndicator",StringComparison.Ordinal)||
            key is "MayDockClickMinimize" or "MayDockHoverPreviews" or "MayDockPreviewDelayMs";
        var work=s.MayDockRespectTaskbar?new Rect(display.Left,display.Top,display.Width,display.Height-24):display;
        double iconSize=s.MayDockIconSize;
        // A taller example is represented at a smaller scale so left/right
        // panels and captions retain the same proportions as bottom docks.
        double scale=horizontal?(canvas.Width>=700?.86:1):canvas.Width>=700?.65:.70;
        var host=new Canvas{Background=Brushes.Transparent};
        host.RenderTransform=new ScaleTransform(scale,scale);
        AutomationProperties.SetAutomationId(host,"MayDockSettingsRail");
        var panelItems=new List<(MayDockWindow.DockMotionItem Item,bool Divider)>();
        double restLength=0,restCross=0,inner=0,outer=0;
        var sample=PanelSampleWindow(1,1,L("Design notes"));
        FrameworkElement? activeWindow=null;
        if(key=="MayDockClickMinimize")
        {
            activeWindow=PanelSampleBody(1,sample.Title);
            activeWindow.Width=220;activeWindow.Height=136;
            At(canvas,activeWindow,new(work.X+(work.Width-activeWindow.Width)/2,work.Y+17));
        }

        var hoverSample=s.MayDockLabelMode=="Hover"&&!idle?content.Items.FirstOrDefault(item=>item.App!=null||item.Group!=null):null;
        MayDockWindow.DockMotionItem Tile(DockDraftItem item,bool emphasized)
        {
            var shortcut=item.App!;
            double size=iconSize*(item.Running?s.MayDockRunningSizePercent:s.MayDockPinnedSizePercent)/100d;
            DockWindow[] windows=emphasized
                ?Enumerable.Range(1,3).Select(id=>PanelSampleWindow(id,1,L("Design notes"))).ToArray()
                :item.Running?[PanelSampleWindow(1,3,L("Downloads"))]:[];
            string caption=DockPersonalization.Name(s,item.Id,shortcut.Name);
            var entry=new DockEntry(item.Id,shortcut,!item.Running,windows);
            var visual=new MayDockWindow.DockTile(shared,s,entry,size,caption,item==hoverSample);
            visual.Root.Focusable=false;
            var appearance=DockAppearancePolicy.Get(s,item.Id);
            bool folderStyle=LooksLikeFolder(shortcut)&&appearance.FolderStyle!="Mosaic";
            bool tiled=DockIconVisual.Tiled(s.MayDockIconStyle!="Original",appearance);
            if(folderStyle)DockAppearancePolicy.FolderArtwork(visual.Artwork,appearance.FolderStyle,size,tiled);
            DockAppearancePolicy.ApplyArtwork(visual.Artwork,appearance,horizontal);
            var custom=DockPersonalization.Icon(s,item.Id);
            bool unified=shared.MayDockSharedAppIcons&&DockIconVisual.SharedAppEligible(shortcut,custom!=null,appearance);
            if(item.Running)DockIconVisual.SetImage(visual.Artwork,PanelSampleIcon(3),size,s.MayDockIconStyle,unified,s.MayDockIconColor,DockIconVisual.TintAccent(shared),tile:tiled);
            else BindPreviewArtwork(visual.Root,shared,folderStyle?null:shortcut,custom,(source,replaced)=>
            {
                bool useShared=shared.MayDockSharedAppIcons&&DockIconVisual.SharedAppEligible(shortcut,replaced,appearance);
                DockIconVisual.SetImage(visual.Artwork,source,size,s.MayDockIconStyle,useShared,s.MayDockIconColor,DockIconVisual.TintAccent(shared),tile:tiled,kind:DockTileLook.Kind(shortcut));
                DockAppearancePolicy.ApplyArtwork(visual.Artwork,appearance,horizontal);
                DockIconVisual.SetIdle(visual.Artwork,idle&&s.MayDockIdleMonochrome&&!Accessibility.HighContrast,0);
            });
            visual.Update(entry,emphasized?sample.Handle:IntPtr.Zero);
            return visual.MotionItem;
        }

        MayDockWindow.DockMotionItem OtherTile(DockDraftItem item)
        {
            bool group=item.Group!=null;
            double size=group?iconSize*s.MayDockPinnedSizePercent/100d:MayDockWindow.UtilitySize(s);
            string caption=DockPersonalization.Name(s,item.Id,item.Group?.Name??L(item.UtilityCaption??""));
            var button=MayDockWindow.CreateTileButton(caption,group?DockTileAir.Width(s,size):size+5,
                group?DockTileAir.Height(s,size):size+6,horizontal,s.MayDockSpacing);
            button.Focusable=false;
            var glyph=new Grid{Width=size,Height=size};
            if(item.Group is {} appGroup)glyph.Children.Add(SafeGroupIcon(shared,s,appGroup,size));
            else
            {
                var artwork=DockIconVisual.Create(size,s.MayDockIconStyle,"nav-tools",MayFinderAppearance.Ink);
                var appearance=DockAppearancePolicy.Get(s,item.Id);bool tiled=DockIconVisual.Tiled(s.MayDockIconStyle!="Original",appearance);
                DockIconVisual.SetUtility(artwork,DockUtilityArtwork.Face(item.Id,shared),size,tiled);glyph.Children.Add(artwork);
                DockAppearancePolicy.ApplyArtwork(artwork,appearance,horizontal);
                BindPreviewArtwork(button,shared,null,DockPersonalization.Icon(s,item.Id),(source,_)=>
                {
                    DockIconVisual.SetImage(artwork,source,size,s.MayDockIconStyle,false,s.MayDockIconColor,DockIconVisual.TintAccent(shared),tile:tiled);
                    DockAppearancePolicy.ApplyArtwork(artwork,appearance,horizontal);
                    DockIconVisual.SetIdle(artwork,idle&&s.MayDockIdleMonochrome&&!Accessibility.HighContrast,0);
                });
            }
            button.Content=group?DockTileAir.Group(s,glyph,size,caption,button,item==hoverSample):glyph;
            var motion=new MayDockWindow.DockMotionItem(button,glyph,size,s.MayDockEdge);
            if(group)motion.SetCrossRoom(DockTileAir.Room(s));
            return motion;
        }

        void Add(MayDockWindow.DockMotionItem item,bool divider=false)
        {
            var child=item.Element;
            var margin=child.Margin;
            item.Length=horizontal?child.Width+margin.Left+margin.Right:child.Height+margin.Top+margin.Bottom;
            item.Center=restLength+item.Length/2;
            restLength+=item.Length;
            var air=item.CrossRoom(horizontal);inner=Math.Max(inner,air.Inner);outer=Math.Max(outer,air.Outer);
            panelItems.Add((item,divider));
        }

        var firstApp=content.Items.FirstOrDefault(item=>item.App!=null);
        var firstFolder=content.Items.FirstOrDefault(item=>item.App is {} app&&LooksLikeFolder(app));
        // Keep the overview's marks while trying appearance controls, without changing the user's pin order.
        sampleDock|=key is "MayDockIconSize" or "MayDockSpacing" or "MayDockIconStyle" or "MayDockIconColor"
            or "MayDockLabelMode" or "MayDockMaterial" or "MayDockOpacity" or "MayDockCornerRadius";
        int sampleDivider=sampleDock&&s.MayDockDividers.Count==0
            ?Array.FindIndex(content.Items,item=>item.Id is "utility:recycle" or "utility:settings"):-1;
        MayDockWindow.DockMotionItem? anchorItem=null,folderItem=null;
        var (leading,trailing)=DockGroupingLayout.UtilityEdges(content.Items.Select(item=>item.Id).ToArray(),StartDockLayout.InDock(shared));
        for(int index=0;index<content.Items.Length;index++)
        {
            var item=content.Items[index];
            bool hasDivider=s.MayDockDividers.TryGetValue(item.Id,out var kind);
            if(index>0&&index==sampleDivider)
            {
                var line=MayDockWindow.CreateDockSeparator(s,horizontal,iconSize,MayDockDividerKind.Line);
                if(horizontal)line.Height=iconSize;else line.Width=iconSize;
                Add(new(line,null,0,s.MayDockEdge),true);
            }
            else if(hasDivider||index==content.Separator||index==leading||index==trailing)
            {
                var separator=MayDockWindow.CreateDockSeparator(s,horizontal,iconSize,hasDivider?kind:null);
                Add(new(separator,null,0,s.MayDockEdge),true);
            }
            var visual=item.App!=null?Tile(item,windowExample&&item==firstApp):OtherTile(item);
            visual.Element.Tag=item.Id;
            AutomationProperties.SetAutomationId(visual.Element,"MayDockSampleTile:"+index);
            Add(visual);
            if(item==firstApp)anchorItem=visual;
            if(item==firstFolder)folderItem=visual;
        }
        anchorItem??=panelItems.FirstOrDefault(pair=>!pair.Divider).Item;
        host.Tag=content;

        bool motionEnabled=!shared.ReduceMotion&&shared.AnimationMs>0&&!MonitoringPolicy.SimplifyEffects(shared)&&SystemParameters.ClientAreaAnimation;
        double maximum=(targetsWave||s.MayDockMagnify)&&motionEnabled?s.MayDockMagnification/100d:0;
        double reserve=8+Math.Ceiling(iconSize*maximum*2.2);
        restLength=Math.Max(64,restLength);
        restCross=Math.Max(24,inner+outer);
        var screens=System.Windows.Forms.Screen.AllScreens;
        var screen=screens.FirstOrDefault(candidate=>candidate.DeviceName.Equals(s.MayDockMonitor,StringComparison.OrdinalIgnoreCase))
            ??screens.FirstOrDefault(candidate=>candidate.Primary);
        var bounds=screen==null?System.Drawing.Rectangle.Empty:s.MayDockRespectTaskbar?screen.WorkingArea:screen.Bounds;
        double physicalAxis=screen==null?(horizontal?1440:900):(horizontal?bounds.Width:bounds.Height)/Native.Scale(screen);
        double available=Math.Max(1,physicalAxis-20)*s.MayDockZonePercent/100d;
        double length=Math.Min(restLength+2*reserve,available);
        double cross=restCross+MayDockWindow.HopRoom+4+Math.Ceiling(iconSize*maximum);
        // Compute the rail from the configured monitor budget before fitting the whole
        // surface in the settings scene. The preview's own height is not a monitor.
        double fitHeight=fixedPreviewScale?345:work.Height;
        double fitted=Math.Min((horizontal?work.Width:fitHeight)/(length+16),(horizontal?fitHeight:work.Width)/(cross+16));
        scale=Math.Min(scale,fitted);host.RenderTransform=new ScaleTransform(scale,scale);
        double railLength=Math.Max(1,Math.Min(restLength+8,length)),railCross=DockMaterial.RailDepth(restCross);
        bool near=s.MayDockEdge is "Top" or "Left";
        double railAxis=(length-railLength)/2,railDepth=near?1:cross-railCross-1;
        double trackLength=length;
        double contentStart=Math.Max(reserve,(trackLength-restLength)/2);
        double crossStart=near?4:cross-restCross-4;

        var railSlots=panelItems.Select(pair=>new MayDockWindow.RailSlot(pair.Item.Center,pair.Item.Length,pair.Divider)).ToArray();
        var rail=new Path{Data=MayDockWindow.CreateRailGeometry(s,horizontal,railLength,railCross,contentStart-railAxis,railSlots),
            Fill=DockMaterial.Rail(s.MayDockOpacity,shared,s.MayDockMaterial),Stroke=DockMaterial.RailOutline(shared),StrokeThickness=.65,
            Stretch=Stretch.None,Width=horizontal?railLength:railCross,Height=horizontal?railCross:railLength,
            Opacity=idle&&!Accessibility.HighContrast?(s.MayDockIdleRail?.52:0):1};
        var railTransform=new ScaleTransform(1,1);
        rail.RenderTransformOrigin=new(.5,.5);rail.RenderTransform=railTransform;
        Point Axis(double a,double b)=>horizontal?new(a,b):new(b,a);
        Point railOrigin=Axis(railAxis,railDepth);
        At(host,rail,railOrigin);
        var tileHost=new Canvas{Width=horizontal?length:cross,Height=horizontal?cross:length};
        tileHost.Clip=new RectangleGeometry(horizontal?new(0,0,trackLength,cross):new(0,0,cross,trackLength));
        host.Children.Add(tileHost);
        foreach(var (item,_) in panelItems)
        {
            var child=item.Element;
            child.Margin=new(0);
            var point=Axis(contentStart+item.Center-(horizontal?child.Width:child.Height)/2,
                crossStart+(near?outer-item.CrossRoom(horizontal).Outer:inner-item.CrossRoom(horizontal).Inner));
            At(tileHost,child,point);
            item.FrameOpacity=idle&&!Accessibility.HighContrast?s.MayDockIdleOpacity/100d:1;
            item.SetFrame(0,horizontal);
        }

        if(sampleDock&&s.MayDockShowRunning&&s.MayDockIndicatorStyle!="None")
        {
            var pins=content.Items.Where(item=>item.App!=null).Take(3).Select(item=>item.Id).ToHashSet();
            foreach(var (item,_) in panelItems)
                if(item.Element.Tag is string id&&pins.Contains(id))
                {
                    // A line under the program as the real dock draws it, a dot for the other shapes.
                    bool line=s.MayDockIndicatorStyle=="Line";
                    double along=line?Math.Min(s.MayDockIndicatorLength,iconSize*.6):4,thick=line?Math.Max(2,s.MayDockIndicatorThickness):4;
                    At(tileHost,new System.Windows.Shapes.Rectangle{Width=horizontal?along:thick,Height=horizontal?thick:along,RadiusX=thick/2,RadiusY=thick/2,Fill=Brushes.White,Opacity=s.MayDockIndicatorOpacity/100d,
                        IsHitTestVisible=false},Axis(contentStart+item.Center-along/2,railDepth+railCross-6));
                }
        }
        host.Width=horizontal?length:cross;host.Height=horizontal?cross:length;
        var visible=DockPlacement.Place(work,host.Width*scale,host.Height*scale,s.MayDockEdge,8*scale);
        visible=DockPanelOptions.Offset(visible,work,s.MayDockOffsetX*scale,s.MayDockOffsetY*scale,8*scale);
        if(key=="MayDockZonePercent")
        {
            double zoneWidth=horizontal?Math.Min(work.Width,available*scale):work.Width,
                zoneHeight=horizontal?work.Height:Math.Min(work.Height,available*scale);
            Box(canvas,new(work.X+(work.Width-zoneWidth)/2,work.Y+(work.Height-zoneHeight)/2,zoneWidth,zoneHeight),
                null,Accent,6);
        }
        At(canvas,host,visible.Location);

        if(wave&&maximum>0&&anchorItem!=null)
        {
            double spread=Math.Max(12,iconSize*s.MayDockWaveWidth/100d);
            double cursor=anchorItem.Center;
            foreach(var (item,_) in panelItems)
            {
                item.TargetScale=item.Size>0?DockMotionMath.TargetScale(cursor,item.Center,spread,maximum):1;
                Panel.SetZIndex(item.Element,(int)Math.Round((item.TargetScale-1)*100));
            }
            void Frame(double blend)
            {
                double total=0;
                foreach(var (item,_) in panelItems)
                {
                    item.FrameScale=1+(item.TargetScale-1)*blend;
                    total+=item.Size*(item.FrameScale-1);
                }
                double offset=-total/2;
                foreach(var (item,_) in panelItems)
                {
                    double growth=item.Size*(item.FrameScale-1);
                    item.SetFrame(offset+growth/2,horizontal);
                    offset+=growth;
                }
                double stretch=Math.Max(1,Math.Min(railLength+total,length)/railLength);
                railTransform.ScaleX=horizontal?stretch:1;railTransform.ScaleY=horizontal?1:stretch;
            }
            if(key=="MayDockHoverAnimationMs")
            {
                int duration=s.MayDockHoverAnimationMs;
                DemoFrames(canvas,shared,milliseconds=>
                {
                    double progress=duration<=0||milliseconds>=duration?1:1-Math.Exp(-milliseconds*4.8/duration);
                    Frame(progress);
                    return progress<1;
                });
            }
            else Frame(1);
        }

        if(activeWindow!=null&&anchorItem!=null)
        {
            var window=activeWindow;
            var shrink=new ScaleTransform(1,1);
            window.RenderTransformOrigin=new(.5,.9);
            window.RenderTransform=shrink;
            var pointer=Icons.Create("mouse",18,MayFinderAppearance.Ink);
            var anchor=Axis(contentStart+anchorItem.Center,crossStart+restCross/2);
            At(canvas,pointer,new(visible.X+anchor.X*scale,visible.Y+anchor.Y*scale));
            DemoFrames(canvas,shared,milliseconds=>
            {
                if(!s.MayDockClickMinimize)return false;
                double progress=Math.Clamp((milliseconds-240)/220,0,1);
                shrink.ScaleX=shrink.ScaleY=1-progress*.85;
                window.Opacity=1-progress;
                window.Visibility=progress>=1?Visibility.Hidden:Visibility.Visible;
                return progress<1;
            });
            return L(s.MayDockClickMinimize?"Minimized":"Active");
        }

        if(key=="MayDockHideAnimationMs")
        {
            var hidden=DockPlacement.Hidden(visible,display,s.MayDockEdge);
            int duration=s.MayDockHideAnimationMs;
            DemoFrames(canvas,shared,milliseconds=>
            {
                if(!double.IsFinite(milliseconds)||duration<=0){Canvas.SetLeft(host,visible.X);Canvas.SetTop(host,visible.Y);return false;}
                double elapsed=milliseconds-170;
                var frame=elapsed<0?visible:elapsed<duration?DockPlacement.Interpolate(visible,hidden,elapsed/duration):
                    elapsed<duration+240?hidden:DockPlacement.Interpolate(hidden,visible,(elapsed-duration-240)/duration);
                Canvas.SetLeft(host,frame.X);Canvas.SetTop(host,frame.Y);
                return elapsed<duration*2+240;
            });
        }

        if(key is "MayDockHoverPreviews" or "MayDockPreviewDelayMs" or "MayDockFolderHoverPreview" or "MayDockFolderStacks")
        {
            bool folder=key is "MayDockFolderHoverPreview" or "MayDockFolderStacks";
            bool show=folder?(key=="MayDockFolderHoverPreview"?s.MayDockFolderHoverPreview:s.MayDockFolderStacks):s.MayDockHoverPreviews;
            var anchorVisual=folder?folderItem:anchorItem;
            if(show&&anchorVisual!=null)
            {
                var itemPoint=Axis(contentStart+anchorVisual.Center,crossStart+restCross/2);
                var anchor=new Rect(visible.X+itemPoint.X*scale-10,visible.Y+itemPoint.Y*scale-10,20,20);
                FrameworkElement popover;
                if(folder)popover=PanelFolderExample(key=="MayDockFolderStacks");
                else
                {
                    var dimensions=MayStageWindow.CardLayout.Create(200,true,sample.SourceWidth,sample.SourceHeight,220);
                    popover=MayDockPreviewWindow.CreateSampleCard(sample,dimensions,PanelSampleBody(1,sample.Title),PanelSampleIcon(1));
                }
                var popup=DockPlacement.Preview(display,visible,anchor,popover.Width*scale,popover.Height*scale,s.MayDockEdge,8*scale);
                popover.RenderTransform=new ScaleTransform(scale,scale);
                At(canvas,popover,popup.Location);
                if(key=="MayDockPreviewDelayMs")
                    DemoFrames(canvas,shared,milliseconds=>
                    {
                        bool ready=milliseconds>=s.MayDockPreviewDelayMs;
                        popover.Visibility=ready?Visibility.Visible:Visibility.Hidden;
                        return !ready;
                    });
            }
        }

        if(utility)return L(utilityVisible?"Visible":"Hidden");
        if(key=="MayDockSeparateRunning")return L(!s.MayDockShowRunning?"Running applications are hidden.":
            s.MayDockSeparateRunning?"Unpinned running apps are shown after the gap.":"Pinned and unpinned running apps share the same row.");
        if(key=="MayDockRunningSizePercent"&&!s.MayDockShowRunning)return L("Running applications are hidden.");
        if(targetsWave&&!s.MayDockMagnify&&key!="MayDockMagnify")return L("Magnify icons on hover");
        return string.Empty;
    }

    private static Border PanelFolderExample(bool stack)
    {
        var panel=new StackPanel{Margin=new(12,10,12,10)};
        var title=UI.Text(L(stack?"Open folder":"Application folder"),14,MayFinderAppearance.Ink);
        panel.Children.Add(title);
        foreach(var (label,glyph) in new[]{("Open folder","folder"),("Plan.pdf","file-text"),("Notes.txt","file-text")})
        {
            var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,9,0,0)};
            var icon=Icons.Create(glyph,15,MayFinderAppearance.Ink);icon.Margin=new(0,0,9,0);row.Children.Add(icon);
            row.Children.Add(UI.Text(L(label),12,MayFinderAppearance.Ink));panel.Children.Add(row);
        }
        return new SurfaceBorder{Width=198,Height=114,CornerRadius=new(12),BorderThickness=new(.7),
            BorderBrush=MayFinderAppearance.Line,Background=MayFinderAppearance.Surface,Child=panel};
    }

    // The page's own desktop: a work window, a chat with two windows, notes, and what is minimized.
    private const string StagePageKey="MayStagePage";

    private static string DrawStage(Canvas canvas,string key,Settings shared,IMayDockSurfaceSettings s,bool drawDesktop=true,
        bool fixedPreviewScale=false,double? previewScale=null,bool sampleWindow=true)
    {
        var display=new Rect(10,8,canvas.Width-20,canvas.Height-16);
        if(drawDesktop)PanelDesktop(canvas,display);
        if(key is "MayStageEnabled" or StagePageKey&&!s.MayStageEnabled)return L("Hidden");

        double scale=previewScale??(canvas.Width>=700?.53:.87);
        bool left=s.MayStageEdge=="Left";
        var work=new Rect(display.Left,display.Top,display.Width,display.Height-24);
        // On the page's desktop the caption and the preview buttons float over the top corners.
        const double pageTop=58;
        if(key==StagePageKey)work=new(work.Left,work.Top+pageTop,work.Width,work.Height-pageTop);
        double available=(fixedPreviewScale?445:work.Height)/scale-20,availableWidth=work.Width/scale-20;
        bool groupBy=key=="MayStageGroupByApp",compact=key=="MayStageCompactStack",paginate=key=="MayStageMaxCards";
        var look=StageLook.From(shared);
        var files=PanelSampleWindow(1,0,L("Project files"));
        var notes=PanelSampleWindow(2,2,L("Design notes"));
        var other=PanelSampleWindow(3,0,L("Reference files"),false,1100,750);
        var minimized=PanelSampleWindow(4,3,L("Downloads"),true);
        DockWindow[] catalog=key switch
        {
            StagePageKey=>new[]{PanelSampleWindow(1,1,L("Plan.pdf¦window")),PanelSampleWindow(2,0,L("Project files"),false,1100,750),PanelSampleWindow(3,2,L("Design notes")),
                PanelSampleWindow(5,3,L("Downloads"),true)}
                .Where(window=>window.Minimized?s.MayStageIncludeMinimized:s.MayStageIncludeOpen).ToArray(),
            "MayStagePreviewSize" or "MayStageLivePreviews" or "MayStageShowWindowTitle"=>[files],
            "MayStageOrder"=>shared.MayStageOrder=="Recent"?[other,notes,files]:[files,notes,other],
            "MayStageIncludeMinimized"=>s.MayStageIncludeMinimized?[files,minimized]:[files],
            "MayStageGroupByApp" or "MayStageCompactStack"=>[files,other,notes],
            "MayStageMaxCards"=>Enumerable.Range(0,12).Select(index=>PanelSampleWindow(index+1,index%panelApps.Length,
                L(panelApps[index%panelApps.Length].Title)+" "+(index+1),false,1280,530)).ToArray(),
            _=>[files,notes,other]
        };
        // An explicit sample group isolates the compact-stack switch even if
        // automatic grouping is disabled in the current monitor profile.
        var groupPolicy=new Settings{MayStageGroupByApp=compact||(groupBy||key==StagePageKey)&&shared.MayStageGroupByApp};
        var active=MayStageWindow.ActivePreviewToHide(catalog,files.Handle,"settings-sample",s.MayStageHideActive&&key is "MayStageHideActive" or StagePageKey&&s.MayStageHideActive);
        var groups=MayStagePolicy.Collections(groupPolicy,catalog.Where(w=>w!=active).ToArray(),new());
        bool stack=shared.MayStageCompactStack&&(compact||key==StagePageKey);
        var entries=groups.SelectMany(group=>group.Windows.Take(stack&&group.Windows.Length>1?1:group.Windows.Length).Select(window=>(Window:window,Group:group))).ToArray();
        double budget=Math.Max(1,available-(active!=null?MayStageWindow.ActiveChipSize+MayStageWindow.CardGap:0)-
            MayStageWindow.PageHeight-MayStageWindow.CardGap);
        // On the page-limit row use a roomy desktop so the configured
        // limit, rather than the Stage height, determines the page count.
        // The page's own picture (mockup v3-9) keeps the chosen size and shrinks as a whole, so the thumbnails stay readable.
        if(paginate||key==StagePageKey)budget=2040;
        double max=MayStagePolicy.AdaptiveSize(s.MayStagePreviewSize,budget,Math.Min(entries.Length,s.MayStageMaxCards),shared.MayStageAutoSize);
        double groupWidth=Math.Min(availableWidth,Math.Max(272,max*1.65+2*MayStageWindow.GroupPadding+MayStageWindow.GroupCardGap));
        double groupPreviewSize=Math.Max(1,Math.Min(max*.82,(groupWidth-2*MayStageWindow.GroupPadding-MayStageWindow.GroupCardGap)/2));
        var windowGroups=entries.Select(entry=>entry.Group.Windows.Length>1&&!stack?entry.Group:null).ToArray();
        var dimensions=entries.Select((entry,index)=>
        {
            bool beside=windowGroups[index]!=null,collapsed=stack&&entry.Group.Windows.Length>1;
            var window=entry.Window;
            bool pinnedTitle=s.MayStageShowWindowTitle||beside||collapsed;
            var layout=MayStageWindow.CardLayout.Create(beside?groupPreviewSize:max,left,window.SourceWidth,window.SourceHeight,
                beside?budget-MayStageWindow.GroupPadding-MayStageWindow.GroupHeaderHeight:budget,true);
            return layout with{Stack=collapsed,StackCount=entry.Group.Windows.Length,GroupFrame=beside,TitleOnHover=!pinnedTitle&&look.TitlesOnHover,TitleWidth=beside?Math.Min(112,(groupWidth-2*MayStageWindow.GroupPadding-MayStageWindow.GroupCardGap)/2):128};
        }).ToArray();
        var rows=MayStageWindow.StageRows(dimensions,windowGroups,groupWidth,s.MayStageMaxCards);
        var starts=MayStageWindow.PaginateRows(rows,budget,s.MayStageMaxCards);
        int limit=starts.Length>1?starts[1]:rows.Length,count=limit<rows.Length?rows[limit].Start:entries.Length;
        bool navigation=starts.Length>1;
        double minimum=Math.Max(active!=null?MayStageWindow.ActiveChipSize:1,navigation?MayStageWindow.PageWidth:1);
        var page=MayStageWindow.PlaceStageRows(rows[..limit],dimensions,left,minimum);
        var host=new Canvas{Width=page.Width};
        AutomationProperties.SetAutomationId(host,"MayStageSettingsCards");
        foreach(var group in page.Groups)host.Children.Add(MayStageWindow.CreateGroupFrame(group));
        for(int i=0;i<count;i++)
        {
            var (window,group)=entries[i];
            var dimensionsForCard=dimensions[i];
            var sample=dimensionsForCard.Stack?window with{Title=group.Name}:window;
            int iconIndex=Math.Clamp((int)sample.Pid-1,0,panelApps.Length-1);
            // The page's own picture is drawn as the mockup has it: rounded sketches with a name, no program marks below.
            FrameworkElement thumbnail=key==StagePageKey
                ?new Viewbox{Stretch=Stretch.Uniform,IsHitTestVisible=false,Child=SketchWindow(i,L(i%3==0?"Browser¦stage":i%3==1?"Chat¦stage":"Notes¦stage"),134,134*window.SourceHeight/Math.Max(1d,window.SourceWidth),i==0&&shared.MayStageHighlightActive)}
                :PanelSampleBody(iconIndex,window.Title);
            var card=new MayStageWindow.StageCard(s,sample,dimensionsForCard,thumbnail,PanelSampleIcon(iconIndex),look);
            if(key==StagePageKey)card.Bare();
            card.Root.Focusable=false;
            card.Update(sample,(key is "MayStageHideActive" or "MayStageHighlightActive" or "MayStageCardStyle")&&sample==files||key==StagePageKey&&shared.MayStageHighlightActive&&window.Handle==files.Handle);
            // The hover row shows a pointer resting on the second card.
            if(key is "MayStageTitlesOnHover" or "MayStageMiddleClick"&&i==Math.Min(1,count-1))card.Highlight(true);
            AutomationProperties.SetAutomationId(card.Root,"MayStageSampleWindow:"+i);
            At(host,card.Root,page.Positions[i]);
        }
        double height=page.Height;
        if(navigation)
        {
            height+=MayStageWindow.CardGap;
            var controls=MayStageWindow.CreateNavigation(_=>{},out var back,out var next,out var total,out var dots);
            back.IsEnabled=false;next.Focusable=false;MayStageWindow.ShowPages(total,dots,0,starts.Length);
            At(host,controls,new((page.Width-controls.Width)/2,height));
            height+=controls.Height;
        }
        // The page's own picture shows the thumbnails alone: no small icon under them (owner, mockup 9).
        if(active!=null&&key!=StagePageKey)
        {
            height+=MayStageWindow.CardGap;
            var icon=new Grid();
            icon.Children.Add(new Image{Width=18,Height=18,Source=PanelSampleIcon(0)});
            var minimize=Icons.Create("minus",8,MayFinderAppearance.Ink);minimize.HorizontalAlignment=HorizontalAlignment.Right;
            minimize.VerticalAlignment=VerticalAlignment.Bottom;minimize.Margin=new(0,0,3,3);icon.Children.Add(minimize);
            var badge=MayStageWindow.CreateActiveBadge(icon);
            badge.Width=badge.Height=MayStageWindow.ActiveChipSize;
            AutomationProperties.SetAutomationId(badge,"MayStageSampleActiveBadge");
            At(host,badge,new(left?0:page.Width-badge.Width,height));
            height+=badge.Height;
        }

        host.Height=Math.Max(1,height);
        double factor=paginate||key==StagePageKey?Math.Min(scale,(work.Height-16)/host.Height):scale;
        host.RenderTransform=new ScaleTransform(factor,factor);
        var bounds=DockPlacement.Place(work,host.Width*factor,host.Height*factor,s.MayStageEdge,8*factor);
        if(sampleWindow&&(key=="MayStageEdge"||key=="MayStageEnabled"))
        {
            const double appWidth=330,appHeight=204;
            var desktopWindow=PanelSampleBody(0,files.Title);
            desktopWindow.Width=appWidth;desktopWindow.Height=appHeight;
            At(canvas,desktopWindow,new(work.Left+(work.Width-appWidth)/2,work.Top+(work.Height-appHeight)/2));
        }
        if(sampleWindow&&key==StagePageKey)
        {
            // The window in front stands in the free space beside the stage, under the island.
            double free=work.Width-bounds.Width-8*factor,appWidth=free*.72,appHeight=work.Height-116+pageTop;
            var desktopWindow=SketchWindow(0,L("Browser — Plan.pdf¦window"),appWidth,appHeight);
            AutomationProperties.SetAutomationId(desktopWindow,"MayStagePageWindow");
            At(canvas,desktopWindow,new((left?bounds.Right:work.Left)+(free-appWidth)/2,work.Top+62-pageTop));
        }
        if(sampleWindow&&key is "MayStageArrange" or "MayStageArrangeGap")
        {
            // A window opened under the Stage, and where arranging puts it.
            double appWidth=Math.Min(430,work.Width*.5),appHeight=Math.Min(250,work.Height*.62);
            var frame=new Rect(left?work.Left+16:work.Right-appWidth-16,work.Top+(work.Height-appHeight)/2,appWidth,appHeight);
            var target=MayStageArrange.Target(frame,work,bounds,left,shared.MayStageArrange,shared.MayStageArrangeGap*factor,true)??frame;
            var desktopWindow=PanelSampleBody(0,files.Title);
            desktopWindow.Width=target.Width;desktopWindow.Height=target.Height;
            AutomationProperties.SetAutomationId(desktopWindow,"MayStageArrangeSample");
            At(canvas,desktopWindow,target.Location);
        }
        At(canvas,host,bounds.Location);
        return compact||groupBy&&shared.MayStageGroupByApp?L(stack?"One compact stack with two windows":"Two separate windows in the same group"):string.Empty;
    }

    internal sealed record LibraryDraftTile(string Id,string Caption,Shortcut Shortcut,MayDockLibraryPolicy.TilePlacement Placement);
    internal sealed record LibraryDraftPage(int Index,int Count,bool All,bool Snap,MayDockLibraryPageSettings? Page,
        MayDockLibraryPolicy.BoardLayout Layout,LibraryDraftTile[] Tiles,Rect[] Widgets,Rect[] Decorations);
    internal static LibraryDraftPage DescribeLibrary(Settings settings,double width,double height,int index,bool all)
    {
        var basis=MayDockLibraryPolicy.Layout(settings,width,height,all);
        int capacity=!all&&settings.MayDockLibraryPagesInitialized?settings.MayDockLibraryPageCapacity:basis.Columns*basis.Rows;
        var pages=!all&&settings.MayDockLibraryPagesInitialized?MayDockLibraryPolicy.SavedPages(settings):
            MayDockLibraryPolicy.Pages(settings,capacity,all:all,categoriesReady:MayDockCategorization.IsReady);
        index=Math.Clamp(index,0,pages.Count-1);
        var items=pages[index];
        var page=all?null:MayDockLibraryPolicy.PageSettings(settings,items,index:index);
        var layout=MayDockLibraryPolicy.ResolvePageLayout(settings,basis,page,width,height,items,all,false);
        bool snap=MayDockLibraryPolicy.Snap(settings,items,index);
        var grid=!all&&snap?MayDockLibraryPolicy.GridLocations(settings,items,layout.Columns,layout.Rows):null;
        var tiles=items.Select((item,position)=>
        {
            string id=MayDockLibraryPolicy.Id(item);
            return new LibraryDraftTile(id,DockPersonalization.Name(settings,id,item.Name),item,
                MayDockLibraryPolicy.PlaceTile(settings,layout,item,position,all,false,snap,grid));
        }).ToArray();
        var widgets=(page?.Widgets??[]).Select(widget=>MayDockLibraryCustomization.WidgetBounds(widget,layout.Width,layout.Height)).ToArray();
        var decorations=(page?.Decorations??[]).Where(decoration=>decoration.Kind!="Spacer")
            .Select(decoration=>MayDockLibraryCustomization.DecorationBounds(decoration,layout.Width,layout.Height)).ToArray();
        return new(index,pages.Count,all,snap,page,layout,tiles,widgets,decorations);
    }

    private sealed class LibraryViewState { internal int Page;internal bool? All;internal bool Enlarged; }
    private static readonly ConditionalWeakTable<Control,LibraryViewState> libraryViewStates=new();

    internal static FrameworkElement CreateWidgetLibraryBackdrop(Settings draft, Control source, Size workArea)
    {
        var canvas = new Canvas
        {
            Width = 780,
            Height = Math.Clamp(780 * workArea.Height / Math.Max(1, workArea.Width), 345, 690),
            Background = Wall,
            ClipToBounds = true
        };
        DrawLibrary(canvas, "WidgetBuilderLibrary", draft, source, workArea, overview: true);
        return new Viewbox { Child = canvas, Stretch = Stretch.Uniform };
    }

    private static string DrawLibrary(Canvas canvas,string key,Settings shared,Control source,Size? workArea=null,bool overview=false)
    {
        double workWidth=workArea?.Width??1500,workHeight=workArea?.Height??770;
        var view=libraryViewStates.GetValue(source,_=>new());
        bool mineSetting=key is "MayDockLibraryColumns" or "MayDockLibraryRows" or "MayDockLibraryIconSize" or
            "MayDockLibraryHorizontalSpacing" or "MayDockLibraryVerticalSpacing" or "MayDockLibrarySnapToGrid";
        bool preferredAll=key.StartsWith("MayDockLibraryAll",StringComparison.Ordinal)||(!mineSetting&&shared.MayDockLibraryMode!="Mine");
        bool all=view.All??preferredAll;
        Render();
        return string.Empty;

        void Render()
        {
            canvas.Children.Clear();
            var presentation=DescribeLibrary(shared,workWidth,workHeight,view.Page,all);
            view.Page=presentation.Index;
            var page=presentation.Page;
            var layout=presentation.Layout;
            var desktop=new Rect(10,8,canvas.Width-20,canvas.Height-16);
            double areaWidth=desktop.Width-28,areaHeight=desktop.Height-95;
            double fit=Math.Min((areaWidth-6)/Math.Max(1,layout.Width),(areaHeight-6)/Math.Max(1,layout.Height));
            bool enlarged=!overview&&view.Enlarged;
            double scale=enlarged?Math.Min(.9,fit*2.2):fit;
            double blurStrength=page?.Blur??shared.MayDockLibraryBlur;
            var background=new Border{Width=desktop.Width,Height=desktop.Height,CornerRadius=new(10),Background=PanelPreviewBackdrop};
            if(blurStrength>0&&!Accessibility.HighContrast&&!MonitoringPolicy.SimplifyEffects(shared))
                background.Effect=new System.Windows.Media.Effects.BlurEffect{Radius=blurStrength*.22};
            var library=new Canvas{Width=desktop.Width,Height=desktop.Height,ClipToBounds=true};
            library.Children.Add(background);
            Box(library,new(0,0,desktop.Width,desktop.Height),MayDockLibraryWindow.PageMaterialBrush(shared,page?.Material??"Inherit",page?.MaterialOpacity??55),Edge,10);
            At(canvas,library,desktop.Location);

            var mode=new StackPanel{Orientation=Orientation.Horizontal,Height=32};
            foreach(string tab in new[]{"Mine","All"})
            {
                var caption=UI.Text(L(tab),17,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White);
                bool selected=tab==(all?"All":"Mine");
                var button=UI.Button(L(tab),()=>
                {
                    view.All=all=tab=="All";view.Page=0;Render();
                });
                button.Height=32;button.Padding=new(14,3,14,3);button.Margin=new(0,0,8,0);
                button.Background=selected?MayFinderAppearance.Tile:MayFinderAppearance.Surface;
                button.BorderBrush=selected?Accent:Edge;button.Content=caption;
                AutomationProperties.SetAutomationId(button,"MayDockLibrarySampleMode:"+tab);
                mode.Children.Add(button);
            }
            At(library,mode,new(25,12));

            string pageTitle=page?.Name??"";
            if(page?.PageIcon is {Length:>0} icon)pageTitle=(icon+" "+pageTitle).Trim();
            var heading=UI.Text(pageTitle.Length>0?pageTitle:Localization.Format("{0} · {1}",L("Application page"),presentation.Index+1),18,Brushes.White);
            heading.TextWrapping=TextWrapping.NoWrap;heading.TextTrimming=TextTrimming.CharacterEllipsis;
            heading.Width=Math.Max(90,desktop.Width-446);
            At(library,heading,new(206,17));

            var zoom=UI.CaptionButton(view.Enlarged?"Fit":"Click to enlarge",()=>
            {
                view.Enlarged=!view.Enlarged;Render();
                canvas.Children.OfType<Canvas>().SelectMany(layer=>layer.Children.OfType<Button>())
                    .FirstOrDefault(button=>UI.Identity(button)=="MayDockLibrarySampleZoom")?.Focus();
            });
            zoom.Height=30;zoom.Width=202;zoom.Margin=new(0);
            AutomationProperties.SetAutomationId(zoom,"MayDockLibrarySampleZoom");
            AutomationProperties.SetItemStatus(zoom,L(view.Enlarged?"Expanded":"Overview"));
            if(!overview)At(library,zoom,new(desktop.Width-222,12));

            var board=new Canvas{Width=layout.Width,Height=layout.Height,ClipToBounds=true,
                RenderTransform=new ScaleTransform(scale,scale),Tag=presentation};
            AutomationProperties.SetAutomationId(board,"MayDockLibrarySettingsBoard");
            var boardExtent=new Canvas{Width=layout.Width*scale,Height=layout.Height*scale};
            boardExtent.Children.Add(board);
            var scroll=new ScrollViewer
            {
                Width=areaWidth,Height=areaHeight,Content=boardExtent,Focusable=enlarged,
                HorizontalScrollBarVisibility=enlarged?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility=enlarged?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled,
                HorizontalContentAlignment=enlarged?HorizontalAlignment.Left:HorizontalAlignment.Center,
                VerticalContentAlignment=enlarged?VerticalAlignment.Top:VerticalAlignment.Center,
                Padding=new(0),CanContentScroll=false
            };
            if(enlarged)
            {
                AutomationProperties.SetAutomationId(scroll,"MayDockLibrarySampleZoomViewport");
                scroll.Loaded+=(_,_)=>scroll.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>
                {
                    var first=presentation.Tiles.FirstOrDefault();
                    if(first!=null)
                    {
                        scroll.ScrollToHorizontalOffset(Math.Max(0,first.Placement.Bounds.X*scale-18));
                        scroll.ScrollToVerticalOffset(Math.Max(0,first.Placement.Bounds.Y*scale-18));
                    }
                });
            }
            At(library,scroll,new(14,47));
            if(key=="MayDockLibrarySnapToGrid"&&presentation.Snap)
            {
                var fine=MayDockLibraryExtras.FineGrid(layout.Columns,layout.Rows,page?.GridPrecision??3);
                foreach(var point in MayDockLibraryExtras.GridCenters(fine.Columns,fine.Rows,layout.Width,layout.Height,layout.TileWidth,layout.TileHeight))
                    Box(board,new(point.X-2,point.Y-2,4,4),Edge,null,2);
            }

            double slot=presentation.Tiles.Length==0?0:presentation.Tiles.Max(t=>t.Placement.Icon);
            foreach(var tile in presentation.Tiles)
            {
                var visual=MayDockLibraryWindow.CreateLibrarySampleTile(tile.Caption,tile.Id,tile.Placement,shared,page,out var artwork,slot);
                visual.IsHitTestVisible=false;
                string? custom=DockPersonalization.Icon(shared,tile.Id);
                BindPreviewArtwork(visual,shared,tile.Shortcut,custom,(source,replaced)=>
                {
                    bool unified=shared.MayDockSharedAppIcons&&DockIconVisual.SharedAppEligible(tile.Shortcut,replaced,DockAppearancePolicy.Get(shared,tile.Id));
                    DockIconVisual.SetImage(artwork,source,tile.Placement.Icon,true,shared:unified);
                    MayDockLibraryWindow.ApplySettingsTileArtwork(artwork,tile.Id,shared,page);
                });
                At(board,visual,tile.Placement.Bounds.Location);
            }
            int widgetIndex=0;
            foreach(var widget in page?.Widgets??[])
            {
                var bounds=presentation.Widgets[widgetIndex++];
                var visual=MayDockLibraryWindow.CreateSettingsWidget(widget,shared);
                AutomationProperties.SetAutomationId(visual,"MayDockLibrarySampleWidget:"+(widgetIndex-1));
                visual.Width=bounds.Width;visual.Height=bounds.Height;
                At(board,visual,bounds.Location);
            }
            int decorationIndex=0;
            foreach(var decoration in (page?.Decorations??[]).Where(decoration=>decoration.Kind!="Spacer"))
            {
                var bounds=presentation.Decorations[decorationIndex++];
                var visual=MayDockLibraryWindow.CreateDecorationVisual(shared,decoration,bounds,false,
                    (group,size)=>SafeGroupIcon(shared,shared,group,size));
                At(board,visual,bounds.Location);
            }
            if(presentation.Tiles.Length==0&&presentation.Widgets.Length==0&&presentation.Decorations.Length==0)
            {
                var empty=UI.Text(L(all?"No installed applications were found.":"This page is empty. Add an application or drag one from another page."),16,Ink);
                empty.Width=Math.Max(1,desktop.Width-72);empty.TextAlignment=TextAlignment.Center;
                At(library,empty,new(36,desktop.Height*.43));
            }

            var navigation=new StackPanel{Orientation=Orientation.Horizontal,Height=30};
            var previous=PageButton(-1,"Previous application page","back");
            var next=PageButton(1,"Next application page","chevron-right");
            previous.IsEnabled=presentation.Index>0;next.IsEnabled=presentation.Index+1<presentation.Count;
            navigation.Children.Add(previous);
            var pageCounter=UI.Text($"{presentation.Index+1}/{presentation.Count}",16,Brushes.White);
            pageCounter.Margin=new(10,3,10,0);navigation.Children.Add(pageCounter);navigation.Children.Add(next);
            At(library,navigation,new((desktop.Width-126)/2,desktop.Height-36));

            Button PageButton(int step,string caption,string glyph)
            {
                var button=Icons.Button(glyph,caption,()=>{view.Page+=step;Render();},false,27);
                AutomationProperties.SetAutomationId(button,"MayDockLibrarySamplePage:"+(step<0?"Previous":"Next"));
                return button;
            }
        }
    }

    private static string Flow(string key,object? value)
    {
        string[] steps=key switch
        {
            "MayDockFileDropEnabled"=>["Files","Drop",value is true?"Open":"Disabled"],
            "AddInstalled"=>["Applications","Choose","Pinned items"],
            "AddFile"=>["Files","Choose file","Pinned items"],
            "AddFolder"=>["Downloads","Choose folder","Pinned items"],
            "NewFolder"=>["New application folder","Applications","Pinned items"],
            "LaunchSet"=>["New launch set","Applications","Launch app set"],
            "ManageGroups"=>["Application folder","Manage app folders and launch sets","Launch set"],
            "SavedLayouts"=>["Pinned items","Saved dock layouts…","Restore"],
            "MayDockLibraryAutoRefresh"=>["New applications","All",value is true?"Automatically update All catalog":"Refresh"],
            "MayStageAppPreferences"=>["MayStage app rules","Restore defaults","Stage · normal"],
            _=>[],
        };
        return string.Join(" → ",steps.Select(L));
    }

    private static string L(string label)=>Localization.Text(label);
    private static void At(Canvas canvas,FrameworkElement element,Point topLeft)
    {Canvas.SetLeft(element,topLeft.X);Canvas.SetTop(element,topLeft.Y);canvas.Children.Add(element);}
    private static void Label(Canvas canvas,string text,Point point,double size,Brush ink)
        =>At(canvas,new TextBlock{Text=text,FontSize=size,Foreground=ink},point);
    private static void Box(Canvas canvas,Rect rect,Brush? fill,Brush? stroke,double radius,double opacity=1)
        =>At(canvas,new Border{Width=rect.Width,Height=rect.Height,Background=fill,BorderBrush=stroke,BorderThickness=new(stroke==null?0:1),CornerRadius=new(radius),Opacity=opacity},rect.TopLeft);
    private static void Segment(Canvas canvas,Point from,Point to,Brush stroke,double thickness)
        =>canvas.Children.Add(new Line{X1=from.X,Y1=from.Y,X2=to.X,Y2=to.Y,Stroke=stroke,StrokeThickness=thickness});
}

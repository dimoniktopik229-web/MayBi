using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace MayBi;

internal sealed partial class MayDockLibraryWindow
{
    private readonly Grid libraryScene=new(){Background=Brushes.Black,ClipToBounds=true};
    private readonly Border libraryWallpaper=new(){IsHitTestVisible=false,ClipToBounds=true};
    private readonly BlurEffect libraryWallpaperBlur=new(){KernelType=KernelType.Gaussian,RenderingBias=RenderingBias.Performance};
    private Image? libraryWallpaperVideo;
    private LatestWallpaperWork<LibraryWallpaperRequest,LibraryWallpaperResult>? wallpaperWork;
    private string wallpaperKey="",wallpaperMonitor="",wallpaperOrigin="Fallback";
    private bool wallpaperInvalidated=true,wallpaperRefreshQueued;

    internal (string Origin,bool Opaque,bool NativeBackdrop,bool Video) DiagnosticBackdropState=>
        (wallpaperOrigin,!AllowsTransparency&&Background is SolidColorBrush {Color.A:255}&&libraryScene.Background!=null,
            MayFinderGlass.BackdropActive(this),libraryWallpaperVideo!=null);

    private void InitializeLibraryBackdrop()
    {
        AllowsTransparency=false;Background=Brushes.Black;
        libraryWallpaper.Background=NeutralLibraryWallpaper();
        libraryScene.Children.Add(libraryWallpaper);libraryScene.Children.Add(root);Content=libraryScene;
        AutomationProperties.SetAutomationId(libraryWallpaper,"LibraryWallpaperOnly");
        AutomationProperties.SetName(libraryWallpaper,Localization.Text("Wallpaper background"));
        wallpaperWork=new(MayDockLibraryWallpaper.LoadAsync,ApplyLibraryWallpaper);
        // Fixtures never subscribe to Windows or inspect real wallpaper metadata.
        if(coordinator.Fixture)return;
        if(app.Wallpapers!=null)app.Wallpapers.Changed+=LibraryWallpaperChanged;
        SystemEvents.UserPreferenceChanged+=LibraryWallpaperPreferenceChanged;
        SystemEvents.DisplaySettingsChanged+=LibraryWallpaperDisplayChanged;
        SystemParameters.StaticPropertyChanged+=LibraryWallpaperSystemChanged;
    }

    private static Brush NeutralLibraryWallpaper()
    {
        var brush=new LinearGradientBrush();brush.StartPoint=new(0,0);brush.EndPoint=new(1,1);
        brush.GradientStops.Add(new(Color.FromRgb(31,48,58),0));
        brush.GradientStops.Add(new(Color.FromRgb(58,65,70),.48));
        brush.GradientStops.Add(new(Color.FromRgb(17,31,42),1));brush.Freeze();return brush;
    }

    private void LibraryWallpaperPreferenceChanged(object sender,UserPreferenceChangedEventArgs args)
    {if(args.Category is UserPreferenceCategory.Desktop or UserPreferenceCategory.Accessibility)LibraryWallpaperChanged();}
    private void LibraryWallpaperDisplayChanged(object? sender,EventArgs args)=>LibraryWallpaperChanged();
    private void LibraryWallpaperSystemChanged(object? sender,PropertyChangedEventArgs args)
    {if(args.PropertyName==nameof(SystemParameters.HighContrast))LibraryWallpaperChanged();}
    private void LibraryWallpaperChanged()
    {
        if(closed||Dispatcher.HasShutdownStarted)return;
        // Windows events can arrive on a worker thread. Coalesce them without a timer.
        _=Dispatcher.BeginInvoke(new Action(()=>
        {
            if(closed||wallpaperRefreshQueued)return;
            wallpaperRefreshQueued=true;
            _=Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>
            {
                wallpaperRefreshQueued=false;if(closed)return;
                wallpaperInvalidated=true;ConfigureLibraryBackdrop(screen);
            }));
        }));
    }

    internal (double Radius,bool WallpaperOnly,Brush Material) DiagnosticLibraryMaterial=>
        (libraryWallpaperBlur.Radius,ReferenceEquals(libraryWallpaper.Effect,libraryWallpaperBlur)&&root.Effect==null&&libraryScene.Effect==null,root.Background);

    private void ApplyLibraryWallpaperBlur(int percent)
    {
        double radius=Accessibility.HighContrast||MonitoringPolicy.SimplifyEffects(app.Settings)?0:Math.Clamp(percent/100d,0,1)*22;
        if(libraryWallpaperBlur.Radius!=radius)libraryWallpaperBlur.Radius=radius;
        var effect=radius>0?libraryWallpaperBlur:null;
        if(!ReferenceEquals(libraryWallpaper.Effect,effect))libraryWallpaper.Effect=effect;
    }

    private void ConfigureLibraryBackdrop(Forms.Screen target)
    {
        ApplyPageAppearance();
        // Screenshots may read the wallpaper file (never change it) to show the real background.
        if(coordinator.Fixture&&!Array.Exists(Environment.GetCommandLineArgs(),arg=>arg=="--preview-real-wallpaper"))
        {
            if(wallpaperOrigin!="Fixture")SetLibraryWallpaperFallback("Fixture");
            return;
        }
        if(Accessibility.HighContrast)
        {
            wallpaperWork?.Cancel();libraryWallpaperVideo=null;libraryWallpaper.Child=null;
            libraryWallpaper.Background=SystemColors.WindowBrush;wallpaperKey="";wallpaperOrigin="HighContrast";
            wallpaperInvalidated=true;return;
        }
        var active=app.Wallpapers?.LibraryBackdrop(target.Bounds);
        if(active is {} video)
        {
            wallpaperWork?.Cancel();wallpaperInvalidated=true;
            if(libraryWallpaperVideo is {} presenter&&ReferenceEquals(presenter.Source,video.Image))
                presenter.Stretch=LibraryWallpaperStretch(video.Placement);
            else
            {
                libraryWallpaperVideo=new Image{Source=video.Image,IsHitTestVisible=false,Stretch=LibraryWallpaperStretch(video.Placement)};
                libraryWallpaper.Child=libraryWallpaperVideo;
            }
            libraryWallpaper.Background=Brushes.Black;wallpaperOrigin="MayBiVideo";
            AutomationProperties.SetItemStatus(libraryWallpaper,wallpaperOrigin);
            return;
        }
        if(libraryWallpaperVideo!=null)
        {
            libraryWallpaperVideo.Source=null;libraryWallpaperVideo=null;libraryWallpaper.Child=null;
            wallpaperKey="";wallpaperInvalidated=true;
        }
        string monitorKey=$"{target.DeviceName}/{target.Bounds}";
        if(!wallpaperInvalidated&&wallpaperMonitor==monitorKey)return;
        wallpaperMonitor=monitorKey;wallpaperInvalidated=false;
        // Shell COM, file metadata and WIC decode all run away from the WPF thread.
        // The queue permits one running job and one replaceable latest request.
        wallpaperWork!.Submit(new(target,wallpaperKey));
    }

    private static Stretch LibraryWallpaperStretch(string placement)=>placement switch
    {"Fit"=>Stretch.Uniform,"Stretch"=>Stretch.Fill,"Center"=>Stretch.None,_=>Stretch.UniformToFill};

    private void ApplyLibraryWallpaper(LibraryWallpaperRequest request,LibraryWallpaperResult result)
    {
        if(closed||Accessibility.HighContrast||libraryWallpaperVideo!=null)return;
        if(result.Unchanged)return;
        wallpaperKey=result.Key;
        libraryWallpaper.Background=result.Source==null?NeutralLibraryWallpaper():new SolidColorBrush(result.Source.Background);
        libraryWallpaper.Child=result.Image is {} image&&result.Source is {} source?new LibraryWallpaperImage(source,image,result.Natural):null;
        wallpaperOrigin=result.Failed?"Fallback":result.Source?.Origin??"Fallback";
        if(result.Failed)libraryWallpaper.Background=NeutralLibraryWallpaper();
        AutomationProperties.SetItemStatus(libraryWallpaper,wallpaperOrigin);
        // A failed decode may be retried by the next real wallpaper event. The
        // same unchanged file is not repeatedly retried by sliders or rendering.
        if(result.Failed)wallpaperKey="";
    }

    private void SetLibraryWallpaperFallback(string origin)
    {
        wallpaperWork?.Cancel();libraryWallpaperVideo=null;libraryWallpaper.Child=null;
        libraryWallpaper.Background=NeutralLibraryWallpaper();wallpaperOrigin=origin;
        AutomationProperties.SetItemStatus(libraryWallpaper,origin);
    }

    private void DisposeLibraryBackdrop()
    {
        if(!coordinator.Fixture)
        {
            if(app.Wallpapers!=null)app.Wallpapers.Changed-=LibraryWallpaperChanged;
            SystemEvents.UserPreferenceChanged-=LibraryWallpaperPreferenceChanged;
            SystemEvents.DisplaySettingsChanged-=LibraryWallpaperDisplayChanged;
            SystemParameters.StaticPropertyChanged-=LibraryWallpaperSystemChanged;
        }
        wallpaperWork?.Dispose();wallpaperWork=null;
        // Detach the borrowed image only. Desktop owns its player and lifetime.
        if(libraryWallpaperVideo!=null)libraryWallpaperVideo.Source=null;
        libraryWallpaperVideo=null;libraryWallpaper.Child=null;
    }
}

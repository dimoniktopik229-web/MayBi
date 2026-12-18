using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;

namespace MayBi;
public sealed partial class SettingsWindow
{
    private readonly TextBlock materialStatus=UI.Text(Localization.Text(""),11,UI.Muted);
    private readonly DispatcherTimer materialTimer=new(){Interval=TimeSpan.FromSeconds(3)};
    private (string Requested,string Style,bool Light,SettingsBackdrop.Conditions Conditions,double GlassOpacity,string GlassPalette)? materialKey;
    internal SettingsBackdrop.Result MaterialResult {get;private set;}
    private void InitializeMaterial()
    {
        SourceInitialized+=(_,_)=>{ApplyMaterial();ApplyWindowTransparency();};
        // Poll system material conditions only while the window is actually on screen; catch up once when it returns.
        materialTimer.Tick+=(_,_)=>ApplyMaterial();
        void Sync(){bool shown=IsLoaded&&IsVisible&&WindowState!=WindowState.Minimized;if(shown&&!materialTimer.IsEnabled){ApplyMaterial();materialTimer.Start();}else if(!shown)materialTimer.Stop();}
        Loaded+=(_,_)=>Sync();IsVisibleChanged+=(_,_)=>Sync();StateChanged+=(_,_)=>Sync();Closed+=(_,_)=>materialTimer.Stop();
    }
    internal void ApplyMaterial()
    {
        var hwnd=new WindowInteropHelper(this).Handle;if(hwnd==IntPtr.Zero)return;
        var applied=app.Settings;
        string requested=SettingsBackdrop.Requested(applied);var conditions=SettingsBackdrop.ReadConditions() with{HighContrast=Accessibility.HighContrast};
        if(materialKey is {} key && key==(requested,applied.MayFinderStyle,MayFinderAppearance.Light,conditions,GlassTransparency.Level(applied),GlassTransparency.PaletteKey(applied)))return;materialKey=(requested,applied.MayFinderStyle,MayFinderAppearance.Light,conditions,GlassTransparency.Level(applied),GlassTransparency.PaletteKey(applied));
        SettingsBackdrop.ApplyColorMode(hwnd,!MayFinderAppearance.Light);
        MaterialResult=SettingsBackdrop.Resolve(requested,conditions,type=>SettingsBackdrop.Apply(hwnd,type));
        if(!MaterialResult.Native)SettingsBackdrop.Apply(hwnd,1);
        // Apply only the final frame state. Cycling through full glass for a solid
        // surface needlessly discards retained WPF client resources.
        var chrome=WindowChrome.GetWindowChrome(this);chrome.GlassFrameThickness=MaterialResult.Native?new Thickness(-1):new Thickness(0);
        var source=HwndSource.FromHwnd(hwnd);if(source?.CompositionTarget!=null)source.CompositionTarget.BackgroundColor=MaterialResult.Native?Colors.Transparent:MayFinderAppearance.Light?Colors.White:Color.FromRgb(17,18,20);
        // Retain native blur beneath a dark client tint so secondary text stays readable.
        Background=MayFinderAppearance.Surface;if(preview!=null)preview.Tag="MayFinderPreserve";MayFinderAppearance.Apply(this);SettingsTheme.UseNeutralControls(Resources);
        SettingsTheme.UpdateChromeResources(Resources,applied);
        SettingsTheme.UpdateChromeResources(settingsMainChrome,applied);
        SettingsChoiceMenu.UpdateColors(Resources);
        ApplySettingsReadingMaterials();
        materialStatus.Text=Localization.Format("Requested: {0}. Actual: {1}. {2}",Localization.Text(MaterialResult.Requested),Localization.Text(MaterialResult.Actual),Localization.Text(MaterialResult.Reason))+Localization.Text(" Native materials apply to Settings only. The island preview keeps its existing material.");
        // Repaint retained examples once after the HWND composition change settles;
        // do not rebuild controls or attach a continuous rendering callback.
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,()=>{if(IsVisible)foreach(var scene in settingExamples)scene.InvalidateVisual();});
    }
    private readonly Border settingsReadingSurface=new(){IsHitTestVisible=false};
    private readonly Border settingsSidebarTop=new(){IsHitTestVisible=false,HorizontalAlignment=HorizontalAlignment.Left,BorderThickness=new(0,0,1,0)};

    private void ApplySettingsReadingMaterials()
    {
        settingsReadingSurface.Background=null;
        ApplyNavigationReadingMaterial();
        if(Accessibility.HighContrast)
        {
            if(settingsChromeFrame!=null)settingsChromeFrame.Background=SystemColors.WindowBrush;
            if(settingsFooter!=null)settingsFooter.Background=SystemColors.WindowBrush;
            settingsSidebarTop.Background=SystemColors.WindowBrush;settingsSidebarTop.BorderBrush=SystemColors.WindowTextBrush;
            return;
        }
        bool light=MayFinderAppearance.Light;
        // Only the chrome reveals the compositor. Keep a solid backing under the form and editor.
        if(settingsChromeFrame!=null)settingsChromeFrame.Background=SettingsWindowPaint(light,MaterialResult.Native,MaterialResult.Native);
        if(MaterialResult.Native)settingsReadingSurface.Background=SettingsWindowPaint(light,true);
        Background=Brushes.Transparent;
        var side=MaterialResult.Native?Brushes.Transparent:SettingsTheme.Sidebar;
        settingsNavigationBar.Background=side;
        // The sidebar runs up to the window's top edge, behind the brand.
        settingsSidebarTop.Background=side;
        settingsNavigationBar.BorderBrush=settingsSidebarTop.BorderBrush=SettingsTheme.LineSoft;
        if(settingsFooter!=null){settingsFooter.Background=MaterialResult.Native?Brushes.Transparent:SettingsTheme.Void;settingsFooter.BorderBrush=SettingsTheme.LineSoft;}
    }

    internal static Brush SettingsWindowPaint(bool light,bool glass,bool native=false)
    {
        // One flat graphite page (mockups v3); only a system backdrop keeps its tinted glass.
        if(!native&&!glass)return SettingsTheme.Paint(SettingsTheme.Tone("#20201F","#F6F3EE",.008));
        var area=new RectangleGeometry(new Rect(0,0,1,1));
        var drawing=new DrawingGroup();
        // The accent lights the upper left, its neighbouring hue the right edge.
        var signal=SettingsTheme.Signal;
        var neighbour=Color.FromRgb(signal.B,signal.R,signal.G);
        var start=SettingsTheme.Tone("#222221","#F8F5F0",glass?.03:.012);
        var end=SettingsTheme.Tone("#1E1E1D","#EAE5DD",.008);
        var ambient=SettingsTheme.Mix(signal,light?Colors.White:Color.FromRgb(0x30,0x2E,0x2C),light?.55:.30);
        var secondary=SettingsTheme.Mix(neighbour,light?Colors.White:Color.FromRgb(0x24,0x23,0x22),light?.60:.45);
        void Paint(Brush brush)=>drawing.Children.Add(new GeometryDrawing(brush,null,area));
        Paint(new LinearGradientBrush(start,end,119));
        void Glow(Color color,Point center,double width,double height,double opacity)
        {
            var glow=new RadialGradientBrush(color,Color.FromArgb(0,color.R,color.G,color.B))
                {Center=center,GradientOrigin=center,RadiusX=width,RadiusY=height,Opacity=opacity};
            Paint(glow);
        }
        Glow(ambient,new(.1,-.12),1.04,.80,glass?.07:.08);
        Glow(secondary,new(.94,.45),.61,.62,0);
        var result=new DrawingBrush(drawing){Stretch=Stretch.Fill,Opacity=native?.75:1};
        result.Freeze();
        return result;
    }
    private void MaterialControls()
    {
        var choice=new ComboBox{ItemTemplate=Localization.OptionTemplate,ItemsSource=SettingsBackdrop.Choices,SelectedItem=SettingsBackdrop.Requested(Draft)};UI.LocalizedName(choice,"Settings material");
        choice.SelectionChanged+=(_,_)=>{Draft.SettingsMaterial=choice.SelectedItem?.ToString()??"";Save();};
        page.Children.Add(Section("Settings material",choice,materialStatus,UI.Caption("Open the native preview to compare the Windows backdrop.",11,UI.Muted)));
    }
}

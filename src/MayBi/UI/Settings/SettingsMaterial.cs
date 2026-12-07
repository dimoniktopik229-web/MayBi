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
        SourceInitialized+=(_,_)=>ApplyMaterial();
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
        Background=MayFinderAppearance.Surface;if(preview!=null)preview.Tag="MayFinderPreserve";MayFinderAppearance.Apply(this);
        if(!Accessibility.HighContrast&&applied.MayFinderStyle=="Glass")Background=GlassTransparency.Apply(UI.Brush("#D2172D3D"),applied,.45);
        ApplySettingsReadingMaterials();
        materialStatus.Text=Localization.Format("Requested: {0}. Actual: {1}. {2}",Localization.Text(MaterialResult.Requested),Localization.Text(MaterialResult.Actual),Localization.Text(MaterialResult.Reason))+Localization.Text(" Native materials apply to Settings only. The island preview keeps its existing material.");
        // Repaint retained examples once after the HWND composition change settles;
        // do not rebuild controls or attach a continuous rendering callback.
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,()=>{if(IsVisible)foreach(var scene in settingExamples)scene.InvalidateVisual();});
    }
    private void ApplySettingsReadingMaterials()
    {
        bool transparent=MaterialResult.Native||MaterialResult.Actual=="Simulated glass";
        if(Accessibility.HighContrast){Background=SystemColors.WindowBrush;ApplySidebarReadingMaterial();return;}
        if(transparent && app.Settings.MayFinderStyle!="Glass")
        {
            Background=UI.Brush(MayFinderAppearance.Light?"#E6FFFFFF":"#B0030506");
            if(sidebarReadingSurface!=null)sidebarReadingSurface.Background=UI.Brush(MayFinderAppearance.Light?"#80FFFFFF":"#90030506");
            foreach(var card in page.Children.OfType<Border>().Where(b=>b.Tag is string))card.Background=UI.Brush(MayFinderAppearance.Light?"#70EDF1F4":"#7015191D");
        }
        else ApplySidebarReadingMaterial();
    }
    private void MaterialControls()
    {
        var choice=new ComboBox{ItemTemplate=Localization.OptionTemplate,ItemsSource=SettingsBackdrop.Choices,SelectedItem=SettingsBackdrop.Requested(Draft)};UI.LocalizedName(choice,"Settings material");
        choice.SelectionChanged+=(_,_)=>{Draft.SettingsMaterial=choice.SelectedItem?.ToString()??"";ApplyMaterial();Save();};
        page.Children.Add(Section("Settings material",choice,materialStatus,UI.Text(Localization.Text("Mica is an opaque wallpaper/theme-based foundation. Acrylic is a translucent system blur. This illustration is schematic; see the Settings window itself for the active material. Island glass and its shaped corners remain unchanged."),11,UI.Muted)));
    }
}

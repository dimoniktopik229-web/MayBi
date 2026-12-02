using System;
using System.Linq;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void MayDockAdvancedOptions(Panel dock,IMayDockSurfaceSettings s)
    {
        var options=new StackPanel();
        options.Children.Add(UI.Caption("The selected screen edge chooses the dock orientation automatically.",11,UI.Muted));
        AddSlider(options,"Dock horizontal offset",s.MayDockOffsetX,-2000,2000,v=>s.MayDockOffsetX=(int)v," px",5);
        AddSlider(options,"Dock vertical offset",s.MayDockOffsetY,-2000,2000,v=>s.MayDockOffsetY=(int)v," px",5);
        AddSlider(options,"Dock screen zone",s.MayDockZonePercent,20,100,v=>s.MayDockZonePercent=(int)v,"%",5);
        options.Children.Add(UI.Caption("The dock stays inside this portion of the screen. Long docks scroll.",11,UI.Muted));
        options.Children.Add(Check("Segmented dock",s.MayDockSegmented,v=>s.MayDockSegmented=v));
        options.Children.Add(UI.Caption("Separators divide the rail into independent glass sections.",11,UI.Muted));
        AddSlider(options,"Separator and gap size",s.MayDockSeparatorSize,4,60,v=>s.MayDockSeparatorSize=(int)v," px",2);
        AddSlider(options,"Pinned section icon size",s.MayDockPinnedSizePercent,65,100,v=>s.MayDockPinnedSizePercent=(int)v,"%",5);
        AddSlider(options,"Running section icon size",s.MayDockRunningSizePercent,65,100,v=>s.MayDockRunningSizePercent=(int)v,"%",5);
        AddSlider(options,"Utility section icon size",s.MayDockUtilitySizePercent,65,100,v=>s.MayDockUtilitySizePercent=(int)v,"%",5);
        AddSlider(options,"Hover wave width",s.MayDockWaveWidth,40,300,v=>s.MayDockWaveWidth=(int)v,"%",10);
        SelectPanelOption(options,"Running indicator shape",[("Line","Line"),("Dot","Dot"),("Square","Square"),("Count","Window count"),("Halo","Soft halo"),("None","Hidden")],s.MayDockIndicatorStyle,value=>s.MayDockIndicatorStyle=value);
        AddSlider(options,"Running indicator length",s.MayDockIndicatorLength,4,30,v=>s.MayDockIndicatorLength=(int)v," px",1);
        AddSlider(options,"Running indicator thickness",s.MayDockIndicatorThickness,1,6,v=>s.MayDockIndicatorThickness=(int)v," px",1);
        AddSlider(options,"Running indicator opacity",s.MayDockIndicatorOpacity,20,100,v=>s.MayDockIndicatorOpacity=(int)v,"%",5);
        options.Children.Add(Check("Recent files arrow addon",s.MayDockRecentFilesEnabled,v=>s.MayDockRecentFilesEnabled=v));
        var edge=SelectPanelOption(options,"Recent arrow position",[("Dock","Attached to dock"),("Left","Left"),("Right","Right"),("Top","Top"),("Bottom","Bottom")],s.MayDockRecentAddonEdge,value=>s.MayDockRecentAddonEdge=value);
        var side=SelectPanelOption(options,"Recent arrow dock side",[("End","End of dock"),("Start","Start of dock")],s.MayDockRecentDockSide,value=>s.MayDockRecentDockSide=value);
        side.IsEnabled=s.MayDockRecentAddonEdge=="Dock";
        edge.SelectionChanged+=(_,_)=>side.IsEnabled=s.MayDockRecentAddonEdge=="Dock";
        options.Children.Add(UI.Caption("The compact arrow opens recent local documents toward the free side of the dock. Files are read only when opened.",11,UI.Muted));
        options.Children.Add(Check("Preview folders on hover",s.MayDockFolderHoverPreview,v=>s.MayDockFolderHoverPreview=v));
        dock.Children.Add(Advanced("Dock sections and addons",options));
    }
}

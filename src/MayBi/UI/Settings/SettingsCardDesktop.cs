using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// The overview card of the desktop pages: one clean desktop across the whole card with the person's
// island and dock, plus the page's own element (MayStage, MayFinder or Start) where it really sits.
public sealed partial class SettingsWindow
{
    private static bool UsesCardDesktop(string category)=>category is "MayStage" or "MayFinder" or "StartMenu";

    private FrameworkElement CardDesktop(string category)
    {
        double width=Math.Max(appearanceRailScroll?.ActualWidth??0,appearanceRail?.ActualWidth??0)-24;
        if(width<300)width=Math.Max(600,ActualWidth-300);
        double height=appearanceRailScroll is {ActualHeight:>80} scroll?scroll.ActualHeight-33:CardSceneHeight;
        var desk=new StudioDesktop(false,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter,new Size(width,height)){Height=height};
        var surface=category=="MayStage"?panelPreviewSettings??Draft:Draft;
        desk.Decorate=(layer,s)=>
        {
            switch(category)
            {
                case "MayStage":PanelSettingPreviewScene.DrawStageOn(layer,s,surface);break;
                case "MayFinder":PanelSettingPreviewScene.DrawFinderOn(layer,s,desk.IslandBounds);break;
                case "StartMenu":PanelSettingPreviewScene.DrawStartOn(layer,s);break;
            }
        };
        desk.Paint(Draft);
        var frame=new Border{Child=desk,CornerRadius=new(12),ClipToBounds=true,Height=height};
        frame.SizeChanged+=(_,_)=>frame.Clip=new RectangleGeometry(new Rect(frame.RenderSize),12,12);
        return frame;
    }
}

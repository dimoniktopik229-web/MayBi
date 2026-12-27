using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// The overview card of the desktop pages: one clean desktop across the whole card with the person's
// island and dock, plus the page's own element (MayStage, MayFinder or Start) where it really sits.
public sealed partial class SettingsWindow
{
    // Illustrated pages whose overview is the card desktop with the page's own element on it.
    private static readonly System.Collections.Generic.HashSet<string> CardDesktopPages=["Application",WindowsIntegrationCategory];

    private static bool UsesCardDesktop(string category)=>category is "MayDock" or "MayStage" or "MayFinder" or "StartMenu" or "StartPet" or "OrganizationTools"
        or "Clipboard" or "DesktopTools" or "ActivityCapsules" or "Wallpapers";

    private double CardDesktopHeight=>appearanceRailScroll is {ActualHeight:>80} scroll?scroll.ActualHeight:CardSceneHeight;

    internal static IMayDockSurfaceSettings CardSurface(string category,Settings draft,IMayDockSurfaceSettings? selected)
        =>category is "MayDock" or "MayStage" && draft.MayDockIndependentDisplays ? selected??draft : draft;

    private FrameworkElement CardDesktop(string category)
    {
        double height=CardDesktopHeight;
        var desk=CardDesktopScene(height,category=="MayDock"?820:1280);desk.Height=height;
        desk.CapsuleIsland=category is "Wallpapers" or "DesktopTools";
        // The dock page shows the dock alone: no old black capsule over it (mockup v3-1).
        desk.NoIsland=category=="MayDock";
        desk.OwnElement=category=="MayStage";
        if(category=="MayStage")desk.MinimumHeight=400;
        // The icon size is outlined only on the tab that sets it.
        desk.ShowDockSize=category=="MayDock"&&dockTab==0;
        var surface=CardSurface(category,Draft,panelPreviewSettings);
        desk.DockSurface=surface;
        desk.Decorate=(layer,s)=>
        {
            switch(category)
            {
                case "MayStage":PanelSettingPreviewScene.DrawStageOn(layer,s,surface);break;
                case "Clipboard":PanelSettingPreviewScene.DrawClipboardOn(layer,s,desk.IslandBounds);break;
                case "DesktopTools":PanelSettingPreviewScene.DrawNotesOn(layer,s);break;
                case "ActivityCapsules":PanelSettingPreviewScene.DrawFinderOn(layer,s,desk.IslandBounds);break;
                case "StartPet":PanelSettingPreviewScene.DrawStartOpenOn(layer,s);break;
                case WindowsIntegrationCategory:PanelSettingPreviewScene.DrawWindowsOn(layer,s,desk.IslandBounds);break;
                case "Performance":PanelSettingPreviewScene.DrawEconomyOn(layer,s,desk.IslandBounds);break;
                case "Application":PanelSettingPreviewScene.DrawAppOn(layer,s,desk.IslandBounds);break;
                case "OrganizationTools":PanelSettingPreviewScene.DrawHistoryOn(layer,s,desk.IslandBounds);break;
            }
        };
        desk.Paint(Draft);
        return Framed(desk);
    }

    private StudioDesktop CardDesktopScene(double height,double screen=1280)
    {
        double width=Math.Max(appearanceRailScroll?.ActualWidth??0,appearanceRail?.ActualWidth??0)-2;
        if(width<300)width=Math.Max(600,ActualWidth-300);
        return new StudioDesktop(false,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter,new Size(width,height),screen);
    }

    // Exactly as tall as the card's viewport, so the scene never scrolls inside the card.
    private Border Framed(StudioDesktop desk)
    {
        desk.ClearValue(HeightProperty);
        var frame=new Border{Child=desk,ClipToBounds=true};
        if(appearanceRailScroll!=null)frame.SetBinding(HeightProperty,new System.Windows.Data.Binding(nameof(ActualHeight)){Source=appearanceRailScroll});
        frame.SizeChanged+=(_,_)=>frame.Clip=new RectangleGeometry(new Rect(frame.RenderSize),12,12);
        return frame;
    }
}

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
    private static readonly System.Collections.Generic.HashSet<string> CardDesktopPages=["Application","Notifications",WindowsIntegrationCategory,"Performance"];

    private static bool UsesCardDesktop(string category)=>category is "MayDock" or "MayStage" or "MayFinder" or "StartMenu" or "StartPet" or "OrganizationTools"
        or "SmartWarnings" or "Clipboard" or "DesktopTools" or "ActivityCapsules" or "Wallpapers";

    private double CardDesktopHeight=>appearanceRailScroll is {ActualHeight:>80} scroll?scroll.ActualHeight-2:CardSceneHeight;

    internal static IMayDockSurfaceSettings CardSurface(string category,Settings draft,IMayDockSurfaceSettings? selected)
        =>category is "MayDock" or "MayStage" && draft.MayDockIndependentDisplays ? selected??draft : draft;

    private FrameworkElement CardDesktop(string category)
    {
        double height=CardDesktopHeight;
        var desk=CardDesktopScene(height,category=="MayDock"?640:1280);desk.Height=height;
        desk.CapsuleIsland=category is "MayDock" or "MayStage" or "Wallpapers" or "DesktopTools";
        desk.ShowDockSize=category=="MayDock";
        var surface=CardSurface(category,Draft,panelPreviewSettings);
        desk.DockSurface=surface;
        desk.Decorate=(layer,s)=>
        {
            switch(category)
            {
                case "MayStage":PanelSettingPreviewScene.DrawStageOn(layer,s,surface);break;
                case "SmartWarnings":PanelSettingPreviewScene.DrawWarningsOn(layer,s,desk.IslandBounds);break;
                case "Clipboard":PanelSettingPreviewScene.DrawClipboardOn(layer,s,desk.IslandBounds);break;
                case "DesktopTools":PanelSettingPreviewScene.DrawNotesOn(layer,s);break;
                case "ActivityCapsules":
                case "MayFinder":PanelSettingPreviewScene.DrawFinderOn(layer,s,desk.IslandBounds);break;
                case "StartMenu":PanelSettingPreviewScene.DrawStartOpenOn(layer,s);break;
                case "StartPet":PanelSettingPreviewScene.DrawStartOpenOn(layer,s);break;
                case "Notifications":PanelSettingPreviewScene.DrawNotificationsOn(layer,s,desk.IslandBounds);break;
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

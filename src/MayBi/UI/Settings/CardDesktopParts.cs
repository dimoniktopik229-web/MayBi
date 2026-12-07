using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

// Page elements for the preview card's desktop, drawn at real size on a screen-sized canvas.
// Each element carries "card-part:<category>" so a click in the card opens its settings.
internal static partial class PanelSettingPreviewScene
{
    internal const string CardPartPrefix="card-part:";

    private static DockDisplaySnapshot CardDisplay(Canvas canvas)
    {
        var area=new Rect(0,0,canvas.Width,canvas.Height);
        return new("MayBiCard",area,area,1,true);
    }

    private static void CardPart(Canvas canvas,FrameworkElement visual,Point at,string category)
    {
        AutomationProperties.SetAutomationId(visual,CardPartPrefix+category);
        PlaceFinderVisual(canvas,visual,at,1);
    }

    internal static void DrawStageOn(Canvas canvas,Settings shared,IMayDockSurfaceSettings surface,double scale=.75)
    {
        DrawStage(canvas,"MayStageEnabled",shared,surface,drawDesktop:false,previewScale:scale,sampleWindow:false);
        foreach(var child in canvas.Children.OfType<FrameworkElement>())
            if(AutomationProperties.GetAutomationId(child)=="MayStageSettingsCards")
                AutomationProperties.SetAutomationId(child,CardPartPrefix+"MayStage");
    }

    internal static void DrawStartOn(Canvas canvas,Settings s)
    {
        if(!s.StartMenuEnabled)return;
        var size=StartPreviewFaceSize(s);
        var at=CornerStartLayout.Position(new Rect(0,0,canvas.Width,canvas.Height),1,StartPreviewWidth(s,size,false),size.Height,s.StartMenuCorner);
        CardPart(canvas,StartDrop(s,size,0,0,false),at,"StartMenu");
    }

    // Start as it looks when opened from its corner: the pet sits in the menu's lane.
    internal static void DrawStartOpenOn(Canvas canvas,Settings s)
    {
        if(!s.StartMenuEnabled)return;
        var size=CornerStartVisual.MaximumViewport;
        double width=StartPreviewWidth(s,size,true);
        double zoom=Math.Min(1,Math.Min(canvas.Height*.78/size.Height,canvas.Width*.55/width));
        var at=CornerStartLayout.Position(new Rect(0,0,canvas.Width,canvas.Height),zoom,width,size.Height,s.StartMenuCorner);
        var drop=StartDrop(s,size,1,0,false);
        AutomationProperties.SetAutomationId(drop,CardPartPrefix+"StartPet");
        PlaceFinderVisual(canvas,drop,at,zoom);
    }

    internal static void DrawFinderOn(Canvas canvas,Settings s,Rect island)
    {
        var palette=MayFinderAppearance.For(s);
        var work=new Rect(0,0,canvas.Width,canvas.Height);
        string source=MayFinderSlotSettings.ActiveSource(s);
        var left=FinderPreviewLeft(s,work,source,palette);
        var right=FinderPreviewRight(s,work,palette);
        var positions=MayFinderCapsulePlacement.Place(island,work,Measure(left,work.Size),Measure(right,work.Size));
        if(source!="Hidden")CardPart(canvas,left,positions.Traffic,"MayFinder");
        if(s.MayFinderRightCapsuleEnabled)CardPart(canvas,right,positions.Tools,"MayFinder");
        var display=CardDisplay(canvas);
        foreach(var pin in FinderPreviewPins(s,display,[display]))
            CardPart(canvas,ExamplePin(s,pin.Id),pin.Bounds.TopLeft,"MayFinder");
    }
}

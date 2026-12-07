using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

// The preview card as a map of the desktop: pointing at the island, the dock or another page's element
// (MayStage, MayFinder, Start) outlines it, and a click opens that element's own settings.
public sealed partial class SettingsWindow
{
    private const string PickIsland="island",PickDock="dock";
    private readonly System.Windows.Shapes.Rectangle pickOutline=new()
    {
        Stroke=UI.Brush("#9FD3FF"),StrokeThickness=2,RadiusX=12,RadiusY=12,IsHitTestVisible=false,
        StrokeDashArray=new DoubleCollection{4,3},Visibility=Visibility.Collapsed,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top
    };
    private Point pickPress;
    private string? pickPressed;

    // Called once the card exists: the outline floats over the scene host without taking clicks.
    private void InitializePreviewPicking(Grid host)
    {
        Grid.SetRowSpan(pickOutline,Math.Max(1,host.RowDefinitions.Count));
        host.Children.Add(pickOutline);
        appearancePreviewBody.PreviewMouseMove+=(_,e)=>
        {
            var hit=Pick(e.GetPosition(appearancePreviewBody));
            appearancePreviewBody.Cursor=hit==null?null:Cursors.Hand;
            if(hit is {} found)
            {
                var bounds=found.Element.TransformToAncestor(host).TransformBounds(new Rect(found.Element.RenderSize));
                bounds.Inflate(4,4);
                pickOutline.Margin=new(bounds.X,bounds.Y,0,0);pickOutline.Width=bounds.Width;pickOutline.Height=bounds.Height;
                pickOutline.ToolTip=null;
                pickOutline.Visibility=Visibility.Visible;
            }
            else pickOutline.Visibility=Visibility.Collapsed;
        };
        appearancePreviewBody.MouseEnter+=(_,_)=>pickScene=null;
        appearancePreviewBody.MouseLeave+=(_,_)=>{pickOutline.Visibility=Visibility.Collapsed;appearancePreviewBody.Cursor=null;};
        appearancePreviewBody.PreviewMouseLeftButtonDown+=(_,e)=>
        {
            pickPress=e.GetPosition(appearancePreviewBody);
            pickPressed=Pick(pickPress)?.Part;
        };
        appearancePreviewBody.PreviewMouseLeftButtonUp+=(_,e)=>
        {
            var point=e.GetPosition(appearancePreviewBody);
            string? part=pickPressed;pickPressed=null;
            if(part==null||(point-pickPress).Length>6||Pick(point)?.Part!=part)return;
            pickOutline.Visibility=Visibility.Collapsed;
            OpenPickedSettings(part);
            e.Handled=true;
        };
    }

    private object? pickScene;
    private (string Part,FrameworkElement Element)[] pickTargets=[];

    // The island or dock under the pointer. Scenes often draw them with hit testing off,
    // so the pick is geometric: the drawn island surfaces and dock rails of the current scene.
    private (string Part,FrameworkElement Element)? Pick(Point point)
    {
        if(appearancePreviewBody.Child is not {} scene)return null;
        if(!ReferenceEquals(scene,pickScene)){pickScene=scene;pickTargets=PickTargets(scene).ToArray();}
        foreach(var target in pickTargets)
        {
            if(target.Part==PickDock&&current=="MayDock"||target.Part==PickIsland&&current=="Layout"||target.Part==current)continue;
            if(!target.Element.IsVisible)continue;
            try
            {
                var bounds=target.Element.TransformToAncestor(appearancePreviewBody).TransformBounds(new Rect(target.Element.RenderSize));
                if(bounds.Width>4&&bounds.Height>4&&bounds.Contains(point))return target;
            }
            catch(InvalidOperationException){}
        }
        return null;
    }

    private static System.Collections.Generic.IEnumerable<(string,FrameworkElement)> PickTargets(DependencyObject root)
    {
        int count=VisualTreeHelper.GetChildrenCount(root);
        for(int i=0;i<count;i++)
        {
            var child=VisualTreeHelper.GetChild(root,i);
            if(child is IslandSurface surface){yield return (PickIsland,surface);continue;}
            string id=child is FrameworkElement tagged?AutomationProperties.GetAutomationId(tagged):"";
            if(child is FrameworkElement element&&id=="MayDockSettingsRail")
            {
                yield return (PickDock,DockRail(element)??element);
                continue;
            }
            if(child is FrameworkElement part&&id.StartsWith(PanelSettingPreviewScene.CardPartPrefix,StringComparison.Ordinal))
            {
                yield return (id[PanelSettingPreviewScene.CardPartPrefix.Length..],part);
                continue;
            }
            foreach(var nested in PickTargets(child))yield return nested;
        }
    }

    private static FrameworkElement? DockRail(FrameworkElement host)=>
        (host as Panel)?.Children.OfType<System.Windows.Shapes.Path>().FirstOrDefault();

    private void OpenPickedSettings(string part)
    {
        if(part is not (PickIsland or PickDock)){Navigate(part);return;}
        var index=BuildSettingsSearchIndex();
        var target=part==PickIsland
            ?index.FirstOrDefault(item=>item.Category=="Layout"&&item.Control=="layout-row:width")
            :index.FirstOrDefault(item=>item.Category=="MayDock"&&item.Control.Contains("MayDockEdge",StringComparison.Ordinal))
             ??index.FirstOrDefault(item=>item.Category=="MayDock");
        if(target!=null)OpenSettingsSearchResult(target);
        else Navigate(part==PickIsland?"Layout":"MayDock");
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// The island's own transfer rows and closed line, drawn for a settings preview. No window and no live source is needed.
public sealed partial class OverlayWindow
{
    private static Brush SampleBrush(ProgressOperationState state,Settings settings)=>state is ProgressOperationState.Running or ProgressOperationState.Completed
        ?ThemePalette.LiveAccentBrush(ThemeSurface.Island,settings):UI.Brush(state switch{ProgressOperationState.Paused=>"#E8C468",ProgressOperationState.Cancelled=>"#A9AFB9",_=>"#E58B8B"});

    // What the pointer opens over the island while something is downloading.
    internal static StackPanel TransferSample(IReadOnlyList<ProgressOperation> operations,Settings settings)
    {
        var rows=new StackPanel{IsHitTestVisible=false};
        if(operations.Count>1)
        {
            var count=UI.Text(Localization.Format("In progress: {0}",operations.Count(item=>item.State!=ProgressOperationState.Completed)),10.5,UI.Muted);count.Margin=new(2,3,0,7);
            rows.Children.Add(count);
        }
        foreach(var operation in operations)
        {
            // The owner is only asked to open a transfer on a click, and a sample takes no clicks.
            var view=new TransferView(null!,false);view.Show(operation,SampleBrush(operation.State,settings));
            view.Root.Margin=new(0,ReferenceEquals(operation,operations[0])?0:5,0,0);
            rows.Children.Add(view.Root);
        }
        return rows;
    }

    // The closed island while something is downloading: an icon, a short label and the thin line. "reserve" is what the pet takes.
    internal static Grid ClosedTransferSample(IReadOnlyList<ProgressOperation> operations,Settings settings,Size size,bool notch,double reserve)
    {
        var layer=new Grid{Width=size.Width,Height=size.Height,IsHitTestVisible=false};
        if(Headline(operations) is not {} head)return layer;
        double inset=notch?32:20;reserve=Math.Max(inset,reserve);
        var icon=Icons.Create(StateIcon(head),15);icon.VerticalAlignment=VerticalAlignment.Center;icon.Margin=new(0,0,8,0);
        var label=UI.Text(ClosedTransferText(operations),12);label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;label.VerticalAlignment=VerticalAlignment.Center;
        var line=new DockPanel{Margin=new(inset,0,reserve,0)};DockPanel.SetDock(icon,Dock.Left);line.Children.Add(icon);line.Children.Add(label);
        layer.Children.Add(line);
        if(head.Fraction is double share)
        {
            double width=Math.Max(24,size.Width-inset-reserve);
            layer.Children.Add(new Border{Width=width,Height=2,CornerRadius=new(1),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new(inset,Math.Max(0,size.Height-5),0,0),Background=UI.Brush("#26FFFFFF"),
                Child=new Border{Width=width*Math.Clamp(share,0,1),Height=2,CornerRadius=new(1),HorizontalAlignment=HorizontalAlignment.Left,Background=SampleBrush(head.State,settings)}});
        }
        return layer;
    }

    // The ring of a running transfer, for a row outside the island.
    internal static (FrameworkElement View,Action<double> Set) TransferRing(Brush brush,double size)
    {
        var ring=new ProgressRing{Width=size,Height=size,Brush=brush};
        return(ring,ring.Set);
    }
}

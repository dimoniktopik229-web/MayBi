using System;
using System.Collections.Generic;
using System.Windows;

namespace MayBi;

// The windows behind the front one of a stack (approved mockup wn-stage). The compositor draws pictures over everything
// WPF draws and does not promise their order, so each of these shows only the two edges that stick out.
internal sealed partial class MayStageWindow
{
    private readonly Dictionary<(IntPtr Front,int Layer,bool Side),(IntPtr Source,NativeDockThumbnail Thumbnail)> stackLayers=[];
    internal int DiagnosticStackEdges=>coordinator.Fixture?stackLayers.Count:0;
    private void UpdateStackLayers(IntPtr destination,IntPtr front,StageCard card,double dpi,double dpiY,HashSet<(IntPtr,int,bool)> used)
    {
        int live=0;var layout=card.Dimensions;int layers=layout.Layers.Length;
        if(layers>0&&collections.TryGetValue(front,out var group)&&!MayStagePolicy.Private(app.Settings,card.Window))
        for(int index=0;index<layers;index++)
        {
            int depth=layers-index;if(depth>=group.Windows.Length||card.Layer(index) is not {} layer||!MayStageLiveSource(group.Windows[depth]))continue;
            var source=group.Windows[depth].Handle;Point origin;
            try{origin=layer.TranslatePoint(new(0,0),this);}catch(InvalidOperationException){continue;}
            byte shade=depth==1?(byte)219:(byte)184;bool shown=true;
            foreach(bool side in new[]{false,true})
            {
                var key=(front,index,side);
                if(stackLayers.TryGetValue(key,out var old)&&old.Source!=source){old.Thumbnail.Dispose();stackLayers.Remove(key);}
                if(!stackLayers.TryGetValue(key,out var entry))
                {
                    var made=new NativeDockThumbnail(destination,source);if(!made.Active){made.Dispose();shown=false;break;}
                    stackLayers[key]=entry=(source,made);
                }
                used.Add(key);
                var edge=StackEdge(layout.PreviewWidth,layout.PreviewHeight,layout.LayerStep,look.ThumbnailInset,layout.BadgeLeft,side);
                shown&=entry.Thumbnail.Crop(new((origin.X+edge.X)*dpi,(origin.Y+edge.Y)*dpiY,edge.Width*dpi,edge.Height*dpiY),
                    size=>StackSource(edge,layout.PreviewWidth,layout.PreviewHeight,size),shade);
            }
            if(shown)live|=1<<index;
        }
        card.LayersLive(live);
    }
    // The strip along the top, or the one along the side that looks towards the desktop, inside a layer of the given size.
    internal static Rect StackEdge(double width,double height,double step,double inset,bool left,bool side)
        =>!side?new(inset,inset,Math.Max(0,width-2*inset),Math.Max(0,step-inset-1)):
            new(left?width-step+1:inset,step-1,Math.Max(0,step-inset-1),Math.Max(0,height-step-inset+1));
    // The same strip in the window itself, scaled to cover the layer from its top left corner.
    internal static Rect StackSource(Rect edge,double width,double height,Size window)
    {
        double scale=Math.Min(window.Width/width,window.Height/height);
        return new(edge.X*scale,edge.Y*scale,edge.Width*scale,edge.Height*scale);
    }
}

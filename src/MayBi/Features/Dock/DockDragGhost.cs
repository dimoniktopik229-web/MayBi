using System;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class DockDragGhost
{
    private const string GripFormat="MayBi.LocalDock.DragGrip";
    internal static Point ReadDropGrip(IDataObject data)
    {
        try
        {
            if(data.GetDataPresent(GripFormat,false)&&data.GetData(GripFormat,false) is string value)
            {
                var parts=value.Split('|');
                if(parts.Length==2&&double.TryParse(parts[0],NumberStyles.Float,CultureInfo.InvariantCulture,out double x)&&double.TryParse(parts[1],NumberStyles.Float,CultureInfo.InvariantCulture,out double y)&&double.IsFinite(x)&&double.IsFinite(y))
                    return new(Math.Clamp(x,0,1),Math.Clamp(y,0,1));
            }
        }
        catch{}
        return new(.5,.5);
    }
    // Render only the authored icon; native presentation is independent of
    // WPF's OLE event loop and reads the actual pointer at display frequency.
    // A dock icon in the hand is a tenth larger, raised and casts a shadow
    // (approved mockup dk-drag).
    private static void Lift(BitmapSource icon,ref byte[] pixels,ref int pw,ref int ph,ref double w,ref double h,ref Point grip)
    {
        const double grow=1.1,room=20,raise=6,limit=512;
        double iw=w*grow,ih=h*grow,fw=iw+room*2,fh=ih+room*2,density=Math.Min(pw/w,limit/Math.Max(fw,fh));
        int nw=(int)Math.Ceiling(fw*density),nh=(int)Math.Ceiling(fh*density);
        var visual=new DrawingVisual{Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=12,ShadowDepth=8,Direction=270,Opacity=.5,Color=Colors.Black}};
        using(var context=visual.RenderOpen())context.DrawImage(icon,new Rect(room,room,iw,ih));
        var lifted=new RenderTargetBitmap(nw,nh,nw*96/fw,nh*96/fh,PixelFormats.Pbgra32);lifted.Render(visual);lifted.Freeze();
        pixels=new byte[nw*nh*4];lifted.CopyPixels(pixels,nw*4,0);pw=nw;ph=nh;
        grip=new((room+grip.X*iw)/fw,(room+raise+grip.Y*ih)/fh);w=fw;h=fh;
    }
    internal static DragDropEffects Run(FrameworkElement source,DataObject payload,DragDropEffects effects,FrameworkElement? artwork=null,Action? started=null,bool lift=false)
    {
        NativeDockDragGhost? ghost=null;FrameworkElement? hiddenArtwork=null;double originalOpacity=1;
        try
        {
            var element=artwork??source;
            if(element.ActualWidth>=1&&element.ActualHeight>=1)
            {
                var dpi=VisualTreeHelper.GetDpi(element);double w=element.ActualWidth,h=element.ActualHeight;
                var origin=element.PointToScreen(new Point(0,0));var opposite=element.PointToScreen(new Point(w,h));
                var settings=(Application.Current as App)?.Settings;
                bool battery=System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus==System.Windows.Forms.PowerLineStatus.Offline;
                double cpu=(Application.Current as App)?.Usage.cpu??0;
                var screens=System.Windows.Forms.Screen.AllScreens.Select(screen=>new DockDragScreen(screen.Bounds,Native.Scale(screen),
                    DockDragGeometry.FrameRate(settings?.Performance??"Auto",(int)Native.RefreshRate(screen),battery,cpu))).ToArray();
                var initial=Native.GetCursorPos(out var cursor)?cursor:new Native.Point{X=(int)origin.X,Y=(int)origin.Y};
                var grip=DockDragGeometry.Grip(initial.X,initial.Y,origin.X,origin.Y,opposite.X-origin.X,opposite.Y-origin.Y);
                var sourceOrigin=source.PointToScreen(new Point(0,0));var sourceEnd=source.PointToScreen(new Point(source.ActualWidth,source.ActualHeight));
                var dropGrip=DockDragGeometry.Grip(initial.X,initial.Y,sourceOrigin.X,sourceOrigin.Y,sourceEnd.X-sourceOrigin.X,sourceEnd.Y-sourceOrigin.Y);
                payload.SetData(GripFormat,Math.Clamp(dropGrip.X,0,1).ToString("R",CultureInfo.InvariantCulture)+"|"+Math.Clamp(dropGrip.Y,0,1).ToString("R",CultureInfo.InvariantCulture));
                int pw=Math.Clamp((int)Math.Ceiling(w*Math.Max(2,dpi.DpiScaleX)),1,512),ph=Math.Clamp((int)Math.Ceiling(h*Math.Max(2,dpi.DpiScaleY)),1,512);
                var bitmap=new RenderTargetBitmap(pw,ph,pw*96/w,ph*96/h,PixelFormats.Pbgra32);bitmap.Render(element);bitmap.Freeze();
                var pixels=new byte[pw*ph*4];bitmap.CopyPixels(pixels,pw*4,0);
                w=Math.Abs(opposite.X-origin.X)/dpi.DpiScaleX;h=Math.Abs(opposite.Y-origin.Y)/dpi.DpiScaleY;
                if(lift)Lift(bitmap,ref pixels,ref pw,ref ph,ref w,ref h,ref grip);
                ghost=NativeDockDragGhost.Start(pixels,pw,ph,w,h,grip,screens,initial);
                if(ghost!=null)
                {
                    // No duplicate artwork during drag; preserve the source's
                    // layout footprint and restore it on success or cancellation.
                    hiddenArtwork=element;originalOpacity=element.Opacity;element.SetCurrentValue(UIElement.OpacityProperty,0d);
                }
            }
        }
        catch{Cleanup();}
        void Cleanup(){ghost?.Dispose();ghost=null;if(hiddenArtwork!=null){hiddenArtwork.SetCurrentValue(UIElement.OpacityProperty,originalOpacity);hiddenArtwork=null;}}
        try{started?.Invoke();return DragDrop.DoDragDrop(source,payload,effects);}
        finally{Cleanup();}
    }
}

// Where the icons stand while one of them, or a new one, is held over the dock.
internal static class DockDragReflow
{
    // The slot for an icon taken from place `from`: the place under the pointer.
    internal static int Slot((double Center,double Length)[] slots,int from,double axis)
    {
        int place=Array.FindIndex(slots,s=>axis<s.Center+s.Length/2);if(place<0)place=slots.Length-1;
        return place>from?place+1:place;
    }
    // Offsets from the resting places. `items` are all elements of the line,
    // dividers included (Icon false); `slot` counts icons only. `from` -1: a new item.
    internal static double[] Offsets((double Length,bool Icon)[] items,int from,int slot,double gap)
    {
        var offsets=new double[items.Length];
        if(from<0)
        {
            int icons=0;
            for(int i=0;i<items.Length;i++)
            {
                // A divider moves with the icon that follows it.
                offsets[i]=icons<slot?-gap/2:gap/2;
                if(items[i].Icon)icons++;
            }
            return offsets;
        }
        int own=0;for(int i=0;i<from;i++)if(items[i].Icon)own++;
        if(slot==own||slot==own+1)return offsets;
        double length=items[from].Length;int count=0;
        for(int i=0;i<items.Length;i++)
        {
            int index=count;if(items[i].Icon)count++;
            if(i==from)continue;
            if(slot<=own){if(i<from&&index>=slot&&(items[i].Icon||index>slot))offsets[i]=length;}
            else if(i>from&&index<slot)offsets[i]=-length;
        }
        return offsets;
    }
}

internal static class DockDragGeometry
{
    // The island's idle budget is not the drag budget: active drag follows the
    // destination display refresh, while economy/battery/load caps still apply.
    internal static int FrameRate(string profile,int refresh,bool battery,double cpu)=>OverlayWindow.FrameLimitFor(profile,refresh<2?60:refresh,true,battery,cpu);
    internal static int ScreenAt(DockDragScreen[] screens,int previous,Native.Point pointer)
    {
        if(previous>=0&&previous<screens.Length&&screens[previous].Bounds.Contains(pointer.X,pointer.Y))return previous;
        int best=-1;long minimum=long.MaxValue;
        for(int i=0;i<screens.Length;i++)
        {
            var bounds=screens[i].Bounds;if(bounds.IsEmpty)continue;
            long dx=(long)pointer.X-Math.Clamp(pointer.X,bounds.Left,bounds.Right-1),dy=(long)pointer.Y-Math.Clamp(pointer.Y,bounds.Top,bounds.Bottom-1),distance=dx*dx+dy*dy;
            if(distance<minimum){minimum=distance;best=i;}if(distance==0)break;
        }
        return best;
    }
    // Resample only on start or DPI crossing, preserving premultiplied color
    // and alpha. Cursor frames reuse the same DIB without any image allocation.
    internal static byte[] ResizePremultiplied(byte[] source,int sw,int sh,int width,int height)
    {
        if(sw==width&&sh==height)return source;
        var result=new byte[checked(width*height*4)];
        var columns=new (int Left,int Right,double Weight)[width];
        for(int x=0;x<width;x++)
        {
            double from=Math.Clamp((x+.5)*sw/width-.5,0,sw-1);int left=(int)from;columns[x]=(left,Math.Min(sw-1,left+1),from-left);
        }
        for(int y=0;y<height;y++)
        {
            double from=Math.Clamp((y+.5)*sh/height-.5,0,sh-1);int top=(int)from,bottom=Math.Min(sh-1,top+1);double wy=from-top;
            for(int x=0;x<width;x++)
            {
                var (left,right,wx)=columns[x];int tl=(top*sw+left)*4,tr=(top*sw+right)*4,bl=(bottom*sw+left)*4,br=(bottom*sw+right)*4,dst=(y*width+x)*4;
                for(int c=0;c<4;c++){double a=source[tl+c]*(1-wx)+source[tr+c]*wx,b=source[bl+c]*(1-wx)+source[br+c]*wx;result[dst+c]=(byte)Math.Clamp((int)Math.Round(a*(1-wy)+b*wy),0,255);}
            }
        }
        return result;
    }
    internal static Point Grip(double pointerX,double pointerY,double left,double top,double width,double height)=>
        new(width>0?(pointerX-left)/width:.5,height>0?(pointerY-top)/height:.5);
    internal static Native.Point Position(int pointerX,int pointerY,int width,int height,Point grip)=>
        new(){X=(int)Math.Round(pointerX-width*grip.X),Y=(int)Math.Round(pointerY-height*grip.Y)};
}

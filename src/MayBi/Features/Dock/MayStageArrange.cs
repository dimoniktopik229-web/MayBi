using System;
using System.Runtime.InteropServices;
using System.Windows;

namespace MayBi;

// How MayStage cards look. The style changes corner shapes and outlines
// only; card geometry, paging and compositor previews stay the same.
internal readonly record struct StageLook(string Style,bool HighlightActive,bool TitlesOnHover)
{
    internal static StageLook Default=>new("Glass",true,false);
    internal static StageLook From(Settings? settings)=>settings==null?Default:
        new(MayStagePolicy.Choice(settings.MayStageCardStyle,MayStagePolicy.CardStyles),settings.MayStageHighlightActive,settings.MayStageTitlesOnHover&&!settings.MayStageShowWindowTitle);
    internal double Radius=>Style switch{"Soft"=>10,"Framed"=>7,_=>5};
    internal double BadgeRadius=>Style=="Soft"?12:9;
    internal double TitleRadius=>Style=="Soft"?9:7;
    internal bool AlwaysOutline=>Style=="Framed";
    internal double OutlineThickness=>Style=="Framed"?1.5:2;
    // DWM paints a plain rectangle above WPF. Keep its corners inside the
    // rounded frame: a corner needs about 0.3 × radius plus a pixel of rounding.
    internal double ThumbnailInset=>Radius<=5?2:Math.Ceiling(Radius*.3)+1;
}

// Places a window that was opened from MayStage so it does not sit under the
// Stage. Everything is in physical pixels of one monitor's work area.
internal static class MayStageArrange
{
    internal static readonly string[] Modes=["Off","Aside","Center","Fill"];
    internal const double MinimumFreeWidth=320;
    internal static string Choice(string? mode)=>MayStagePolicy.Choice(mode,Modes);

    internal static Rect FreeArea(Rect work,Rect stage,bool stageLeft,double gap)
    {
        double left=stageLeft?Math.Max(work.Left,stage.Right+gap):work.Left;
        double right=stageLeft?work.Right:Math.Min(work.Right,stage.Left-gap);
        return new(left,work.Top,Math.Max(0,right-left),work.Height);
    }

    internal static bool Overlaps(Rect frame,Rect stage,bool stageLeft,double gap)
    {
        bool vertical=frame.Top<stage.Bottom&&frame.Bottom>stage.Top;
        return vertical&&(stageLeft?frame.Left<stage.Right+gap:frame.Right>stage.Left-gap);
    }

    // Returns the new visible frame, or null when the window can stay as it is
    // or there is no sensible place for it.
    internal static Rect? Target(Rect frame,Rect work,Rect stage,bool stageLeft,string mode,double gap,bool resizable)
    {
        if(mode is not ("Aside" or "Center" or "Fill")||frame.IsEmpty||work.IsEmpty||stage.IsEmpty||frame.Width<1||frame.Height<1)return null;
        gap=Math.Max(0,gap);
        var free=FreeArea(work,stage,stageLeft,gap);
        if(free.Width<MinimumFreeWidth||free.Height<200)return null;
        Rect target;
        if(mode=="Aside")
        {
            if(!Overlaps(frame,stage,stageLeft,gap))return null;
            double width=resizable?Math.Min(frame.Width,free.Width):frame.Width;
            double height=resizable?Math.Min(frame.Height,work.Height):frame.Height;
            if(width>free.Width+.5)return null;
            double x=stageLeft?Math.Max(frame.Left,free.Left):Math.Min(frame.Left,free.Right-width);
            x=Math.Clamp(x,free.Left,Math.Max(free.Left,free.Right-width));
            double y=Math.Clamp(frame.Top,work.Top,Math.Max(work.Top,work.Bottom-height));
            target=new(x,y,width,height);
        }
        else if(mode=="Fill"&&resizable)
        {
            double outer=stageLeft?0:gap,inner=stageLeft?gap:0;
            target=new(free.Left+outer,free.Top+gap,Math.Max(1,free.Width-outer-inner),Math.Max(1,free.Height-2*gap));
        }
        else
        {
            double width=resizable?Math.Min(frame.Width,free.Width-2*gap):frame.Width;
            double height=resizable?Math.Min(frame.Height,free.Height-2*gap):frame.Height;
            if(width>free.Width+.5||height>free.Height+.5)return null;
            target=new(free.Left+(free.Width-width)/2,free.Top+(free.Height-height)/2,width,height);
        }
        target=new(Math.Round(target.X),Math.Round(target.Y),Math.Round(target.Width),Math.Round(target.Height));
        bool same=Math.Abs(target.X-frame.X)<1&&Math.Abs(target.Y-frame.Y)<1&&Math.Abs(target.Width-frame.Width)<1&&Math.Abs(target.Height-frame.Height)<1;
        return same?null:target;
    }

    // Moves a real top-level window. Maximized, minimized, full-screen and
    // child windows are left alone, and so are windows on another monitor.
    internal static bool Apply(IntPtr window,Rect work,Rect stage,bool stageLeft,string mode,double gap)
    {
        try
        {
            if(window==IntPtr.Zero||!IsWindow(window)||IsIconic(window)||IsZoomed(window)||work.IsEmpty||stage.IsEmpty)return false;
            long style=GetWindowLongPtr(window,-16).ToInt64();
            if((style&0x40000000L)!=0||(style&0x00C00000L)==0)return false; // WS_CHILD, no WS_CAPTION
            if(!GetWindowRect(window,out var outerNative))return false;
            var outer=new Rect(outerNative.Left,outerNative.Top,outerNative.Right-outerNative.Left,outerNative.Bottom-outerNative.Top);
            var frame=DwmGetWindowAttribute(window,9,out var visibleNative,Marshal.SizeOf<NativeRect>())==0
                ?new Rect(visibleNative.Left,visibleNative.Top,visibleNative.Right-visibleNative.Left,visibleNative.Bottom-visibleNative.Top):outer;
            var center=new Point(frame.X+frame.Width/2,frame.Y+frame.Height/2);
            var monitor=new Rect(work.X-1,work.Y-1,work.Width+2,work.Height+2);
            if(!monitor.Contains(center))return false;
            if(frame.Width>=work.Width-1&&frame.Height>=work.Height-1)return false; // full screen or covering the work area
            bool resizable=(style&0x00040000L)!=0; // WS_THICKFRAME
            if(Target(frame,work,stage,stageLeft,mode,gap,resizable) is not {} target)return false;
            // Windows reports invisible resize borders in GetWindowRect only.
            double left=frame.Left-outer.Left,top=frame.Top-outer.Top,right=outer.Right-frame.Right,bottom=outer.Bottom-frame.Bottom;
            int x=(int)Math.Round(target.X-left),y=(int)Math.Round(target.Y-top);
            int width=(int)Math.Round(target.Width+left+right),height=(int)Math.Round(target.Height+top+bottom);
            uint flags=0x0004|0x0010|0x0200; // NOZORDER | NOACTIVATE | NOOWNERZORDER
            if(!resizable)flags|=0x0001; // NOSIZE
            return SetWindowPos(window,IntPtr.Zero,x,y,width,height,flags);
        }
        catch(Exception ex) when(ex is DllNotFoundException or EntryPointNotFoundException){return false;}
    }

    // Gives a window exactly this visible frame; Windows counts invisible resize borders in as well.
    internal static bool MoveTo(IntPtr window,Rect target)
    {
        if(!IsWindow(window)||!GetWindowRect(window,out var outer))return false;
        if(DwmGetWindowAttribute(window,9,out var frame,Marshal.SizeOf<NativeRect>())!=0)frame=outer;
        int left=frame.Left-outer.Left,top=frame.Top-outer.Top;
        return SetWindowPos(window,IntPtr.Zero,(int)Math.Round(target.X)-left,(int)Math.Round(target.Y)-top,
            (int)Math.Round(target.Width)+left+outer.Right-frame.Right,(int)Math.Round(target.Height)+top+outer.Bottom-frame.Bottom,0x0004|0x0010|0x0200);
    }

    [StructLayout(LayoutKind.Sequential)]private struct NativeRect{public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")]private static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")]private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")]private static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll")]private static extern bool GetWindowRect(IntPtr window,out NativeRect rect);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]private static extern IntPtr GetWindowLongPtr(IntPtr window,int index);
    [DllImport("user32.dll")]private static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
    [DllImport("dwmapi.dll")]private static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out NativeRect value,int size);
}

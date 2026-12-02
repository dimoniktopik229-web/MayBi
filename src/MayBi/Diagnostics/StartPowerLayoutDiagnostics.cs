using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

internal static class StartPowerLayoutDiagnostics
{
    internal static async Task Run(CornerStartWindow window,StartPowerFlyout flyout,string style,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Power layout checks require isolated diagnostics.");
        var view=flyout.PowerView;view.UpdateLayout();
        var schedule=Diagnostics.Descendants(view).OfType<Button>().Single(button=>UI.Identity(button) is "Schedule action" or "Run now");
        bool Complete(Button button)
        {
            if(!button.IsVisible||button.ActualHeight<20||button.ActualWidth<10)return false;
            var region=CreateRectRgn(0,0,0,0);var hwnd=new WindowInteropHelper(window).Handle;
            try
            {
                if(GetWindowRgn(hwnd,region)<=0||!Native.GetWindowRect(hwnd,out var native))return false;
                foreach(var local in new[]{new Point(5,5),new Point(button.ActualWidth-5,5),new Point(5,button.ActualHeight-5),new Point(button.ActualWidth-5,button.ActualHeight-5),new Point(button.ActualWidth/2,button.ActualHeight/2)})
                {
                    var host=button.TranslatePoint(local,window);var drop=button.TranslatePoint(local,flyout);var screen=button.PointToScreen(local);
                    if(!window.Contour.FillContains(host)||flyout.Clip?.FillContains(drop)!=true||!PtInRegion(region,(int)Math.Round(screen.X-native.Left),(int)Math.Round(screen.Y-native.Top)))return false;
                    var hit=window.InputHitTest(host) as DependencyObject;bool reached=false;
                    for(var node=hit;node!=null;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node))if(node==button){reached=true;break;}
                    if(!reached)return false;
                }
                return true;
            }
            finally{MayFinderGlass.DeleteObject(region);}
        }
        check(style+" power primary action is complete inside the actual native region and hit contour",Complete(schedule));
        var expander=Diagnostics.Descendants(view).OfType<Expander>().FirstOrDefault();
        if(expander!=null){expander.IsExpanded=true;await Task.Delay(20);view.UpdateLayout();check(style+" expanding power actions keeps the primary button fully available",Complete(schedule));}
        bool reachable=true;
        foreach(var button in Diagnostics.Descendants(view).OfType<Button>().Where(button=>button.IsVisible&&button.IsEnabled).ToArray())
        {
            button.BringIntoView();await Task.Delay(10);view.UpdateLayout();reachable&=Complete(button);
        }
        check(style+" every visible power button can be fully reached without being clipped or losing its hit target",reachable);
        if(expander!=null)expander.IsExpanded=false;view.OptionsScroll.ScrollToTop();await Task.Delay(20);view.UpdateLayout();
        check(style+" power primary action remains complete after restoring the options viewport",Complete(schedule));
    }
    [DllImport("gdi32.dll")]private static extern IntPtr CreateRectRgn(int left,int top,int right,int bottom);
    [DllImport("gdi32.dll")]private static extern bool PtInRegion(IntPtr region,int x,int y);
    [DllImport("user32.dll")]private static extern int GetWindowRgn(IntPtr window,IntPtr region);
}

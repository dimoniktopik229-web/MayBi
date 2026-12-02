using System;
using System.Windows;

namespace MayBi;

internal static class MayFinderPinHideTests
{
    internal static void Run(Action<string,bool> test)
    {
        foreach(double scale in new[]{1d,1.25,1.5,2d})
        {
            var display=new Rect(-2560,-1440,2560,1440);var size=new Size(36,36);double side=36*scale,gap=20*scale;
            foreach(var item in new[]{(MonitoringPinHideMode.Left,new Rect(display.Left+gap,display.Top+500,side,side)),(MonitoringPinHideMode.Right,new Rect(display.Right-gap-side,display.Top+500,side,side)),(MonitoringPinHideMode.Top,new Rect(display.Left+1000,display.Top+gap,side,side)),(MonitoringPinHideMode.Bottom,new Rect(display.Left+1000,display.Bottom-gap-side,side,side))})
            {
                var plan=MayFinderMonitoringHide.Plan(display,item.Item2,scale,size);var presentation=MayFinderMonitoringHide.Presentation(item.Item2,display,scale,plan);var hidden=item.Item2;hidden.Offset(plan.Offset.X*scale,plan.Offset.Y*scale);hidden.Intersect(display);
                bool horizontal=item.Item1 is MonitoringPinHideMode.Left or MonitoringPinHideMode.Right;
                test("Pin hide nearest edge reaches the physical monitor frame with a finite three DIP peek at mixed DPI",plan.Mode==item.Item1&&display.Contains(presentation)&&presentation.Contains(item.Item2)&&Math.Abs((horizontal?hidden.Width:hidden.Height)-3*scale)<.001&&(horizontal?plan.Offset.Y==0:plan.Offset.X==0));
            }
            var center=new Rect(display.Left+1200,display.Top+600,side,side);var fade=MayFinderMonitoringHide.Plan(display,center,scale,size);
            test("Pin hide center fades without moving or expanding its saved rectangle",fade.Mode==MonitoringPinHideMode.Fade&&fade.Offset==new Vector()&&MayFinderMonitoringHide.Presentation(center,display,scale,fade)==center);
            test("Pin hide corner ties choose the same nearest horizontal edge",MayFinderMonitoringHide.Plan(display,new(display.Left+gap,display.Top+gap,side,side),scale,size).Mode==MonitoringPinHideMode.Left&&MayFinderMonitoringHide.Plan(display,new(display.Right-gap-side,display.Bottom-gap-side,side,side),scale,size).Mode==MonitoringPinHideMode.Right);
        }
        var bounds=new Rect(0,0,1920,1080);
        test("Pin hide 64 DIP threshold does not slide a detached desktop pin",MayFinderMonitoringHide.Plan(bounds,new(64,400,36,36),1,new(36,36)).Mode==MonitoringPinHideMode.Left&&MayFinderMonitoringHide.Plan(bounds,new(65,400,36,36),1,new(36,36)).Mode==MonitoringPinHideMode.Fade);
    }
}

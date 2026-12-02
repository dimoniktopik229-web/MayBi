using System;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace MayBi;

internal static class CornerStartTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string reason){if(!value)throw new Exception(reason);}
        test("Corner Start settings persist and invalid corners recover",()=>
        {
            foreach(string corner in CornerStartLayout.Corners)
            {
                var original=new Settings{StartMenuEnabled=false,StartMenuPlayful=false,StartMenuCorner=corner,StartMenuMonitor="synthetic-monitor"};
                var copy=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(original))!;copy.Normalize();
                Assert(!copy.StartMenuPlayful && !copy.StartMenuEnabled && copy.StartMenuCorner==corner && copy.StartMenuMonitor=="synthetic-monitor","Settings lost their stored identity.");
            }
            var invalid=new Settings{StartMenuCorner="bad",StartMenuMonitor=null!};invalid.Normalize();
            Assert(invalid.StartMenuCorner=="BottomRight" && invalid.StartMenuMonitor=="","Invalid settings were not repaired.");
        });
        test("Corner Start monitoring retains clickable tiles through changing measurements",()=>
        {
            var panel=new StackPanel();string? opened=null;FrameworkElement? anchor=null;
            var view=new MayFinderWidgets.StartWidgetsView(panel,new[]{"cpu","ram","network","disk-activity"},true,(id,source)=>{opened=id;anchor=source;});
            var grid=(UniformGrid)panel.Children[2];var cpu=(Button)grid.Children[0];var ram=(Button)grid.Children[1];
            var ramBody=(StackPanel)((Border)ram.Content).Child;var detail=(TextBlock)ramBody.Children[2];
            view.Update(key=>key=="cpu"?"5%":"Unavailable",_=>null);
            Assert(detail.Visibility==Visibility.Collapsed,"Unknown RAM total should not occupy layout.");
            view.Update(key=>key=="cpu"?"95%":"8 GB",key=>key=="ram"?"of 16 GB":"Synthetic detail");
            Assert(ReferenceEquals(panel.Children[2],grid)&&ReferenceEquals(grid.Children[0],cpu)&&ReferenceEquals(grid.Children[1],ram),"A measurement replaced a clickable tile.");
            Assert(((TextBlock)((StackPanel)((Border)cpu.Content).Child).Children[1]).Text=="95%"&&detail.Text=="of 16 GB"&&detail.Visibility==Visibility.Visible,"Retained readings did not update.");
            cpu.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(opened=="widget-cpu"&&ReferenceEquals(anchor,cpu),"Retained navigation anchor or target changed.");
            view.Update(_=>"Unavailable",_=>null);
            Assert(detail.Visibility==Visibility.Collapsed,"A missing RAM total kept its previous detail.");
        });
        test("Corner Start geometry stays attached and transparent outside the drop",()=>
        {
            foreach(string corner in CornerStartLayout.Corners)
            foreach(double p in new[]{0d,.1,.5,.95,1})
            {
                var frame=CornerStartLayout.Frame(354,480,p,0,corner);var g=CornerStartLayout.Contour(frame,p,corner);
                Assert(g.Bounds.Left>=-.01 && g.Bounds.Top>=-.01 && g.Bounds.Right<=354.01 && g.Bounds.Bottom<=480.01,"Contour escaped its window.");
                var anchor=new Point(CornerStartLayout.Left(corner)?1:353,CornerStartLayout.Top(corner)?1:479);
                Assert(g.FillContains(anchor),"Attached corner detached during morph.");
                if(p==0)Assert(!g.FillContains(new Point(177,240)),"Collapsed window blocks the desktop.");
                Assert(Math.Abs((CornerStartLayout.Left(corner)?frame.Left:frame.Right)-(CornerStartLayout.Left(corner)?0:354))<.01,"Horizontal attachment drifted.");
            }
        });
        test("Corner Start physical anchors handle negative origins and mixed DPI",()=>
        {
            var workArea=new Rect(-2560,-1440,2560,1400);
            foreach(double scale in new[]{1d,1.25,1.5,2})foreach(string corner in CornerStartLayout.Corners)
            {
                var point=CornerStartLayout.Position(workArea,scale,354,480,corner);
                Assert(point.X>=workArea.Left && point.Y>=workArea.Top,"Window escaped work area.");
                Assert(CornerStartLayout.Left(corner)?point.X==workArea.Left:point.X+Math.Ceiling(354*scale)==workArea.Right,"Horizontal DPI anchor is wrong.");
                Assert(CornerStartLayout.Top(corner)?point.Y==workArea.Top:point.Y+Math.Ceiling(480*scale)==workArea.Bottom,"Vertical DPI anchor is wrong.");
            }
        });
    }
}

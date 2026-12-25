using System;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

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
        test("Corner Start icon choices survive save, older profiles and category reset",()=>
        {
            foreach(string style in CornerStartIcon.Styles)
            {
                var original=new Settings{StartMenuIconStyle=style,StartMenuCorner="TopLeft",MayDockEnabled=false};
                var copy=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(original))!;copy.Normalize();
                Assert(copy.StartMenuIconStyle==style&&copy.StartMenuCorner=="TopLeft"&&!copy.MayDockEnabled,"Saving the icon changed another desktop preference.");
                var reset=PreferenceReset.ResetCandidate(copy,"StartPet");
                Assert(reset.StartMenuIconStyle=="Concept10"&&reset.StartMenuCorner=="TopLeft"&&!reset.MayDockEnabled&&copy.StartMenuIconStyle==style,"Resetting Start changed another module or the input profile.");
            }
            var older=JsonSerializer.Deserialize<Settings>("{\"StartMenuEnabled\":false,\"StartMenuCorner\":\"TopLeft\"}")!;older.Normalize();
            Assert(older.StartMenuIconStyle=="Concept10"&&!older.StartMenuEnabled&&older.StartMenuCorner=="TopLeft","An older profile did not retain its existing settings.");
            foreach(string? invalid in new string?[]{null,"", "unknown"})
            {
                var recovered=new Settings{StartMenuIconStyle=invalid!};recovered.Normalize();
                Assert(recovered.StartMenuIconStyle=="Concept10","An unsupported icon was not repaired.");
            }
            var legacyWindows=new Settings{StartMenuIconStyle="Windows"};legacyWindows.Normalize();
            Assert(legacyWindows.StartMenuIconStyle=="WindowsBlue","The earlier Windows identity did not retain a Windows icon.");
            var route=PanelSettingPreviews.All.Single(entry=>entry.Key==nameof(Settings.StartMenuIconStyle));
            Assert(route.Category=="StartPet"&&route.Section=="Start mascot","Icon previews are registered under the wrong settings category.");
        });
        test("Windows Start materials render distinct colors with the same transparent silhouette",()=>
        {
            byte[]? contour=null,firstMaterial=null;
            foreach(string style in CornerStartIcon.Styles.Where(style=>style.StartsWith("Windows",StringComparison.Ordinal)))
            {
                var visual=CornerStartIcon.Create(new Settings{StartMenuIconStyle=style},48,Brushes.White);
                Assert(!visual.IsHitTestVisible&&AutomationProperties.GetAutomationId(visual)=="MayBiStartIcon:"+style,"The icon blocks the trigger or loses its identity.");
                visual.Measure(new Size(48,48));visual.Arrange(new Rect(0,0,48,48));
                var bitmap=new RenderTargetBitmap(48,48,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);
                var pixels=new byte[48*48*4];bitmap.CopyPixels(pixels,48*4,0);
                var alpha=Enumerable.Range(0,48*48).Select(index=>(byte)(pixels[index*4+3]>0?1:0)).ToArray();
                Assert(alpha.Any(value=>value==1)&&pixels[(24*48+24)*4+3]==0,"The standard four-pane cross is not transparent.");
                if(contour!=null)Assert(contour.SequenceEqual(alpha),"Changing the material changed the Windows silhouette.");
                if(firstMaterial!=null&&!Accessibility.HighContrast)Assert(!firstMaterial.SequenceEqual(pixels),"Windows materials are visually identical.");
                contour=alpha;firstMaterial=pixels;
            }
            var approved=CornerStartIcon.Create(new Settings{StartMenuIconStyle="Concept10"},48,Brushes.White);
            Assert(approved is Image{Source:BitmapSource{PixelWidth:>0,PixelHeight:>0}},"The approved concept 10 artwork did not load.");
        });
        test("Spark is a distinct Start icon with a transparent painted footprint",()=>
        {
            Assert(CornerStartIcon.Styles.Contains("Spark"),"The Spark choice is missing.");
            var visual=CornerStartIcon.Create(new Settings{StartMenuIconStyle="Spark"},48,Brushes.White);
            Assert(visual is CornerStartSpark&&!visual.IsHitTestVisible&&AutomationProperties.GetAutomationId(visual)=="MayBiStartIcon:Spark",
                "The Spark renderer misplaced activation or automation identity.");
            visual.Measure(new Size(48,48));visual.Arrange(new Rect(0,0,48,48));
            var bitmap=new RenderTargetBitmap(48,48,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);
            var pixels=new byte[48*48*4];bitmap.CopyPixels(pixels,48*4,0);
            Assert(Enumerable.Range(0,48*48).Any(index=>pixels[index*4+3]>0)&&pixels[3]==0,
                "The Spark launcher is blank or has an opaque rectangular background.");
        });
        test("Corner Start monitoring retains clickable readings through changing measurements",()=>
        {
            var panel=new StackPanel();string? opened=null;FrameworkElement? anchor=null;
            var view=new MayFinderWidgets.StartWidgetsView(panel,new[]{"cpu","ram","network","disk-activity"},true,(id,source)=>{opened=id;anchor=source;});
            var card=panel.Children[0];var cpu=view["cpu"];
            view.Update(key=>key=="cpu"?"5%":"Unavailable",_=>null);
            Assert(view.Percent("cpu")==5&&view.Percent("ram")==0,"An unavailable reading must leave an empty bar.");
            view.Update(key=>key=="cpu"?"95%":"62%",key=>key=="ram"?"10 / 16 GB":null);
            Assert(ReferenceEquals(panel.Children[0],card)&&ReferenceEquals(view["cpu"],cpu)&&panel.Children.Count==1,"A measurement replaced a clickable reading.");
            Assert(view.Reading("cpu")=="95%"&&view.Percent("cpu")==95&&view.Percent("ram")==62&&view.Percent("network")==null&&Equals(view["ram"].ToolTip,"10 / 16 GB"),"Retained readings did not update.");
            cpu.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(opened=="widget-cpu"&&ReferenceEquals(anchor,cpu),"Retained navigation anchor or target changed.");
            view.Update(_=>"Unavailable",_=>null);
            Assert(view["ram"].ToolTip==null&&view.Percent("ram")==0,"A missing RAM total kept its previous detail.");
        });
        test("Corner Start geometry stays attached and transparent outside the drop",()=>
        {
            foreach(string corner in CornerStartLayout.Corners)
            foreach(double p in new[]{0d,.1,.5,.95,1})
            {
                var frame=CornerStartLayout.Frame(354,480,p,0,corner);var g=CornerStartLayout.Contour(frame,p,corner);
                Assert(g.Bounds.Left>=-.01 && g.Bounds.Top>=-.01 && g.Bounds.Right<=354.01 && g.Bounds.Bottom<=480.01,"Contour escaped its window.");
                var anchor=new Point(CornerStartLayout.Left(corner)?1:353,CornerStartLayout.Top(corner)?1:479);
                // Closed, the drop fills the screen corner; open, all four corners of the floating pane are round.
                if(p<=.1)Assert(g.FillContains(anchor),"The closed drop left the screen corner.");
                if(p==1)foreach(var tip in new[]{new Point(1,1),new Point(353,1),new Point(1,479),new Point(353,479)})Assert(!g.FillContains(tip),"The open pane has a square corner.");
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

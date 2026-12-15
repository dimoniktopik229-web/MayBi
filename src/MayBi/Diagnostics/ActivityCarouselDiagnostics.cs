using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class ActivityCarouselDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Activity carousel fixtures require isolated synthetic diagnostics.");
        island.Hide();app.MayFinder?.HidePanel();app.StartMenu?.Hide();
        var s=app.Settings;s.ReduceMotion=true;s.EcoMode=false;s.MayFinderStyle="Glass";Motion.Configure(s);
        var owner=new StableWindow{Title="MayBi synthetic carousel owner",Width=200,Height=40,Left=400,Top=80,WindowStyle=WindowStyle.None,ShowActivated=false,ShowInTaskbar=false,Background=Brushes.Transparent,AllowsTransparency=true};
        var ownerLabel=UI.Text("Synthetic island",12,MayFinderAppearance.Ink);ownerLabel.HorizontalAlignment=HorizontalAlignment.Center;ownerLabel.VerticalAlignment=VerticalAlignment.Center;owner.Content=MayFinderAppearance.Card(ownerLabel,18,true);
        new WindowInteropHelper(owner).EnsureHandle();owner.Show();await Task.Delay(80);
        using var surface=new ActivityCapsuleSurface(app,owner,app.Tools,_=>{});
        var evidence=new List<object>();
        int opened=0;
        var ids=new[]{"carousel-event","carousel-power","carousel-record","workspace-restore","carousel-transfer","carousel-event-two"};
        var fixtures=new[]{(Icon:"timer",Value:"04:59",Detail:"Встреча · длинное описание события"),(Icon:"power",Value:"12:00",Detail:"Выключение · длинное описание"),(Icon:"screen",Value:"00:18",Detail:"Запись экрана · длинное описание"),(Icon:"windows",Value:"68%",Detail:"Восстановление рабочего пространства"),(Icon:"phone",Value:"12 MB",Detail:"Передача файла · длинное описание"),(Icon:"timer",Value:"03:17",Detail:"Второе событие")};
        void Seed(int count)
        {
            foreach(var id in ids)app.Tools.ActivityRegistry.Remove(id);
            for(int i=0;i<count;i++)app.Tools.ActivityRegistry.Publish(ids[i],"Synthetic long activity caption "+i,fixtures[i].Icon,fixtures[i].Value,fixtures[i].Detail,()=>opened++,null,null);
            app.Tools.RaiseChanged();surface.Place(new Rect(400,80,200,40),new Rect(0,0,1280,900),true);
        }
        async Task Settle(){await Task.Delay(90);surface.FrontWindow.UpdateLayout();surface.ReelWindow.UpdateLayout();}
        try
        {
            foreach(var retired in new[]{"download-arrival","maybi-url-download"})
                app.Tools.ActivityRegistry.Publish(retired,"Removed fixture","download","1","save.zip",()=>{},null,1);
            app.Tools.RaiseChanged();surface.Place(new Rect(400,80,200,40),new Rect(0,0,1280,900),true);
            await Settle();
            check("An old download publisher cannot make the capsule appear",!surface.FrontWindow.IsVisible&&!surface.ReelWindow.IsVisible);
            foreach(var retired in new[]{"download-arrival","maybi-url-download"})app.Tools.ActivityRegistry.Remove(retired);
            foreach(int count in new[]{1,2,3,6})
            {
                Seed(count);surface.OpenReel();await Settle();
                var buttons=Diagnostics.Descendants(surface.ReelWindow).OfType<Button>().ToArray();
                var visible=buttons.Where(button=>button.IsVisible&&button.TransformToAncestor((Visual)surface.ReelWindow.Content).TransformBounds(new Rect(0,0,button.ActualWidth,button.ActualHeight)).IntersectsWith(new Rect(0,0,surface.ReelWindow.Width,surface.ReelWindow.Height))).ToArray();
                evidence.Add(new{Stage="Cards",Count=count,VisibleIds=visible.Select(AutomationProperties.GetAutomationId).ToArray(),surface.ReelWindow.Height});
                StartVisualDiagnostics.Save(surface.ReelWindow,Path.Combine(directory,$"carousel-{count}-open.png"));
                CaptureComposite(owner,surface,Path.Combine(directory,$"carousel-{count}-anchor.png"));
                check("Synthetic carousel exposes only distinct visible activities: "+count,visible.Select(button=>AutomationProperties.GetAutomationId(button).Split(':')[1]).Distinct().Count()==visible.Length&&visible.Length==Math.Min(3,count));
                check("Opening the carousel replaces its front capsule instead of duplicating the selected activity: "+count,!surface.FrontWindow.IsVisible);
                surface.CloseReel();StartVisualDiagnostics.Save(surface.FrontWindow,Path.Combine(directory,$"carousel-{count}-front.png"));
            }
            Seed(6);surface.OpenReel();await Settle();
            var retained=Diagnostics.Descendants(surface.ReelWindow).OfType<Button>().First();
            int beforeShape=MayFinderGlass.ShapeUpdateCount(surface.FrontWindow)+MayFinderGlass.ShapeUpdateCount(surface.ReelWindow);
            int previousContentUpdates=surface.DiagnosticContentUpdates;
            var nativeBefore=MayFinderGlass.NativePositionCounts(surface.FrontWindow);long allocated=GC.GetAllocatedBytesForCurrentThread();var process=Process.GetCurrentProcess();var cpu=process.TotalProcessorTime;var watch=Stopwatch.StartNew();
            for(int i=0;i<100;i++){app.Tools.RaiseChanged();surface.Place(new Rect(400,80,200,40),new Rect(0,0,1280,900),true);if(i%10==0)await Task.Delay(1);}
            await Settle();watch.Stop();int shapeDelta=MayFinderGlass.ShapeUpdateCount(surface.FrontWindow)+MayFinderGlass.ShapeUpdateCount(surface.ReelWindow)-beforeShape;
            var nativeAfter=MayFinderGlass.NativePositionCounts(surface.FrontWindow);
            evidence.Add(new{Stage="100 identical producer/placement updates",ElapsedMs=watch.Elapsed.TotalMilliseconds,CpuMs=(process.TotalProcessorTime-cpu).TotalMilliseconds,AllocatedBytes=GC.GetAllocatedBytesForCurrentThread()-allocated,ShapeUpdates=shapeDelta,ContentUpdates=surface.DiagnosticContentUpdates-previousContentUpdates,NativeRequests=nativeAfter.Requests-nativeBefore.Requests,NativePositionUpdates=nativeAfter.Updates-nativeBefore.Updates});
            check("Identical producer observations retain carousel buttons and keyboard focus targets",Diagnostics.Descendants(surface.ReelWindow).OfType<Button>().Contains(retained));
            check("Identical producer observations do not rebuild native capsule regions",shapeDelta==0);
            check("Unchanged producer observations skip all retained activity content updates",surface.DiagnosticContentUpdates==previousContentUpdates);
            int contentRefreshes=surface.DiagnosticRefreshCount;
            for(int i=0;i<100;i++)surface.Place(new Rect(400+i%2,80,200,40),new Rect(0,0,1280,900),true);
            check("Pure anchor movement does not refresh activity content",surface.DiagnosticRefreshCount==contentRefreshes);
            var selectedActivity=app.Tools.ActivityRegistry.Front(s)!;
            var selectedCard=Diagnostics.Descendants(surface.ReelWindow).OfType<Button>().Single(button=>AutomationProperties.GetItemStatus(button)==Localization.Text("Selected"));
            app.Tools.ActivityRegistry.Publish(selectedActivity.Id,selectedActivity.Title,selectedActivity.Icon,selectedActivity.Value,"Synthetic updated detail",selectedActivity.Open,selectedActivity.Cancel,selectedActivity.Progress);
            app.Tools.RaiseChanged();
            check("A detail-only update refreshes the tooltip on the retained carousel card",selectedCard.ToolTip is string tooltip&&tooltip.EndsWith("Synthetic updated detail",StringComparison.Ordinal)&&Diagnostics.Descendants(surface.ReelWindow).OfType<Button>().Contains(selectedCard));
            string selected=app.Tools.ActivityRegistry.Front(s)!.Id;
            surface.Wheel(30);surface.Wheel(30);surface.Wheel(30);check("High resolution wheel input accumulates one physical notch before selecting",app.Tools.ActivityRegistry.Front(s)!.Id==selected);
            surface.Wheel(30);check("A completed high resolution wheel notch selects the next activity",app.Tools.ActivityRegistry.Front(s)!.Id!=selected);
            surface.ReelWindow.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(surface.ReelWindow)!,Environment.TickCount,Key.Down){RoutedEvent=Keyboard.PreviewKeyDownEvent});
            check("Keyboard Down reverses one preceding wheel Up selection",app.Tools.ActivityRegistry.Front(s)!.Id==selected);
            var burstOrder=app.Tools.ActivityRegistry.Ordered(s);
            string OffsetSelection(int steps){int index=Array.FindIndex(burstOrder,activity=>activity.Id==app.Tools.ActivityRegistry.Front(s)!.Id);return burstOrder[(index+steps+burstOrder.Length)%burstOrder.Length].Id;}
            string expectedBurst=OffsetSelection(-3);surface.Wheel(360);
            check("Multi-notch wheel events preserve every selection step",app.Tools.ActivityRegistry.Front(s)!.Id==expectedBurst);
            check("Clipped buffer rows cannot treat an outside click as inside the carousel",!surface.ContainsScreenPoint(surface.ReelWindow.PointToScreen(new Point(48,-24)))&&!surface.ContainsScreenPoint(surface.ReelWindow.PointToScreen(new Point(48,surface.ReelWindow.Height+18))));
            s.ReduceMotion=false;Motion.Configure(s);surface.Cycle(1);var animationRetained=Diagnostics.Descendants(surface.ReelWindow).OfType<Button>().First();
            for(int i=0;i<10;i++)app.Tools.RaiseChanged();
            check("Live producer ticks retain controls and the active carousel animation when system motion is allowed",surface.SlideActive==Motion.Enabled&&Diagnostics.Descendants(surface.ReelWindow).OfType<Button>().Contains(animationRetained));
            expectedBurst=OffsetSelection(3);
            surface.Wheel(-120);surface.Wheel(-240);
            check("Rapid wheel events commit every step without leaving an obsolete animation",app.Tools.ActivityRegistry.Front(s)!.Id==expectedBurst&&!surface.SlideActive);
            surface.Cycle(1);check("A single notch still animates after a rapid wheel burst when system motion is allowed",surface.SlideActive==Motion.Enabled);
            var removed=app.Tools.ActivityRegistry.Ordered(s).First(activity=>activity.Id!=app.Tools.ActivityRegistry.Front(s)!.Id);
            app.Tools.ActivityRegistry.Remove(removed.Id);app.Tools.RaiseChanged();
            check("A producer removal preserving the same card count cancels obsolete slide geometry",!surface.SlideActive&&Diagnostics.Descendants(surface.ReelWindow).OfType<Button>().Contains(animationRetained));
            app.Tools.ActivityRegistry.Publish(removed.Id,removed.Title,removed.Icon,removed.Value,removed.Detail,removed.Open,removed.Cancel,removed.Progress);app.Tools.RaiseChanged();
            surface.Cycle(1);
            s.ReduceMotion=true;app.ChangeSettings();
            var track=(FrameworkElement)((Canvas)surface.ReelWindow.Content).Children[0];
            check("Enabling reduced motion immediately removes the active carousel animation clock",!surface.SlideActive&&!track.RenderTransform.HasAnimatedProperties);
            foreach(double top in new[]{0d,860d})
            {
                owner.Top=top;surface.Place(new Rect(400,top,200,40),new Rect(0,0,1280,900),true);await Settle();
                check("Open carousel remains inside the synthetic monitor at its "+(top==0?"top":"bottom")+" edge",new Rect(0,0,1280,900).Contains(new Rect(surface.ReelWindow.Left,surface.ReelWindow.Top,surface.ReelWindow.Width,surface.ReelWindow.Height)));
                CaptureComposite(owner,surface,Path.Combine(directory,top==0?"carousel-top-edge.png":"carousel-bottom-edge.png"));
            }
            owner.Top=80;surface.Place(new Rect(400,80,200,40),new Rect(0,0,1280,900),true);
            surface.CloseReel();beforeShape=MayFinderGlass.ShapeUpdateCount(surface.FrontWindow);cpu=process.TotalProcessorTime;watch.Restart();
            for(int i=0;i<40;i++){surface.SetVisible(false);surface.SetVisible(true);if(i%5==0)await Task.Delay(1);}await Settle();watch.Stop();
            evidence.Add(new{Stage="40 hide/show cycles",ElapsedMs=watch.Elapsed.TotalMilliseconds,CpuMs=(process.TotalProcessorTime-cpu).TotalMilliseconds,ShapeUpdates=MayFinderGlass.ShapeUpdateCount(surface.FrontWindow)-beforeShape});
            check("Repeated hide/show preserves the existing native shape",MayFinderGlass.ShapeUpdateCount(surface.FrontWindow)==beforeShape);
            var frontButton=Diagnostics.Descendants(surface.FrontWindow).OfType<Button>()
                .Single(button=>UI.Identity(button).StartsWith("ActivityCapsule:",StringComparison.Ordinal));
            s.ActivityDoubleClick="Open";frontButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));surface.DoubleClick();await Task.Delay(System.Windows.Forms.SystemInformation.DoubleClickTime+50);
            check("Configured double-click Open invokes the producer exactly once and cancels pending single-click unfolding",opened==1&&!surface.ReelOpen&&surface.FrontWindow.IsVisible);
            var order=app.Tools.ActivityRegistry.Ordered(s);string expectedNext=order[(Array.FindIndex(order,activity=>activity.Id==app.Tools.ActivityRegistry.Front(s)!.Id)+1)%order.Length].Id;
            s.ActivityDoubleClick="Next";frontButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));surface.DoubleClick();await Task.Delay(System.Windows.Forms.SystemInformation.DoubleClickTime+50);
            check("Configured double-click Next advances exactly once without a delayed carousel open",app.Tools.ActivityRegistry.Front(s)!.Id==expectedNext&&!surface.ReelOpen&&opened==1);
            s.ActivityDoubleClick="None";frontButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));check("A single click unfolds immediately when no double-click action is configured",surface.ReelOpen);surface.CloseReel();
            Seed(1);owner.Top=860;surface.Place(new Rect(400,860,200,40),new Rect(0,0,1280,900),true);surface.OpenReel();await Settle();
            for(int i=1;i<3;i++)app.Tools.ActivityRegistry.Publish(ids[i],"Synthetic new activity "+i,fixtures[i].Icon,fixtures[i].Value,fixtures[i].Detail,()=>opened++,null,null);
            app.Tools.RaiseChanged();
            check("New activities expand and reposition the open picker immediately at the bottom edge",surface.ReelOpen&&surface.ReelWindow.Height==120&&new Rect(0,0,1280,900).Contains(new Rect(surface.ReelWindow.Left,surface.ReelWindow.Top,surface.ReelWindow.Width,surface.ReelWindow.Height)));
            surface.CloseReel();

            const string timerId="carousel-named-timer-fixture";
            int toggles=0,cancels=0;
            app.Tools.ActivityRegistry.Publish(timerId,"Synthetic named timer","timer","04:52","Synthetic only",()=>opened++,()=>cancels++,null,
                new ActivityTimerControls(DateTimeOffset.UtcNow.AddMinutes(5),true,()=>toggles++));
            try
            {
                app.Tools.ActivityRegistry.Select(timerId);app.Tools.RaiseChanged();await Settle();
                Button Named(string id)=>Diagnostics.Descendants(surface.FrontWindow).OfType<Button>().Single(button=>UI.Identity(button)==id);
                var pause=Named("ActivityTimerToggle:"+timerId);var cancel=Named("ActivityTimerCancel:"+timerId);
                check("Named timers expose separately labelled pause and cancel controls in the front capsule",
                    AutomationProperties.GetName(pause).StartsWith(Localization.Text("Pause"),StringComparison.Ordinal)
                    &&AutomationProperties.GetName(cancel).StartsWith(Localization.Text("Cancel"),StringComparison.Ordinal));
                pause.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                check("Named timer hover action buttons use independent producer actions without unfolding the carousel",
                    toggles==1&&cancels==1&&opened==1&&!surface.ReelOpen);
            }
            finally{app.Tools.ActivityRegistry.Remove(timerId);app.Tools.RaiseChanged();}
        }
        finally
        {
            foreach(var id in ids)app.Tools.ActivityRegistry.Remove(id);app.Tools.RaiseChanged();owner.Close();
            File.WriteAllText(Path.Combine(directory,"activity-carousel-proof.json"),JsonSerializer.Serialize(evidence,new JsonSerializerOptions{WriteIndented=true}));
        }
    }
    private static void CaptureComposite(Window owner,ActivityCapsuleSurface surface,string path)
    {
        static Rect Bounds(Window window){var dpi=VisualTreeHelper.GetDpi(window);return new Rect(window.PointToScreen(new Point()),new Size(window.ActualWidth*dpi.DpiScaleX,window.ActualHeight*dpi.DpiScaleY));}
        var windows=new[]{owner,surface.FrontWindow,surface.ReelWindow}.Where(window=>window.IsVisible).ToArray();
        var total=windows.Select(Bounds).Aggregate(Rect.Union);total.Inflate(12,12);var drawing=new DrawingVisual();
        using(var context=drawing.RenderOpen())
        {
            context.DrawRectangle(UI.Brush("#536F79"),null,new Rect(0,0,total.Width,total.Height));
            foreach(var window in windows){var bounds=Bounds(window);bounds.Offset(-total.X,-total.Y);context.DrawRectangle(new VisualBrush(window){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,window.ActualWidth,window.ActualHeight),Stretch=Stretch.Fill},null,bounds);}
        }
        var image=new RenderTargetBitmap((int)Math.Ceiling(total.Width),(int)Math.Ceiling(total.Height),96,96,PixelFormats.Pbgra32);image.Render(drawing);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using(var file=File.Create(path))encoder.Save(file);
        File.WriteAllText(Path.ChangeExtension(path,"json"),JsonSerializer.Serialize(new{Note="Actual owned WPF fixture windows at measured physical positions on a synthetic background; no desktop capture.",Owner=Bounds(owner),Front=Bounds(surface.FrontWindow),Reel=Bounds(surface.ReelWindow),FrontVisible=surface.FrontWindow.IsVisible,ReelVisible=surface.ReelWindow.IsVisible},new JsonSerializerOptions{WriteIndented=true}));
    }
}

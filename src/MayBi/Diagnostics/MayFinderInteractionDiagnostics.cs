using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class MayFinderInteractionDiagnostics
{
    internal static async Task Run(App app,MayFinderWindow finder,string directory,Action<string,bool> check)
    {
        if(!finder.Diagnostics || !Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--isolated-diagnostics"))throw new InvalidOperationException("Interaction checks require isolated synthetic diagnostics.");
        Directory.CreateDirectory(directory);
        await MayFinderReadingDiagnostics.Run(app,finder,directory,check);
        var fixtures=new MayFinderAdapter[]{new MayFinderAdapter("eth","Ethernet · пример",1,6,5,true,true,true,344*1024,1024*1024),new("wifi","Wi-Fi · пример",2,71,5,true,true,true,48*1024,16*1024),new("vpn","VPN · пример",3,131,0,true,true,true,200*1024,800*1024)}
            .Concat(Enumerable.Range(0,20).Select(i=>new MayFinderAdapter("filter"+i,"WFP / QoS · пример",(uint)(i+4),6,7,true,true,true,344*1024,1024*1024))).ToArray();
        var applications=new MayFinderNetworkApp[]{new MayFinderNetworkApp("OBS Studio · пример",1,3,820*1024,16*1024),new("Браузер · пример",2,2,112*1024,220*1024),new("Мессенджер · пример",3,2,null,null,true)};
        finder.Widgets.SetNetworkFixture(fixtures,applications);finder.ShowPanel("widget-network");await Task.Delay(380);var window=finder.FlyoutWindow;window.UpdateLayout();
        var connections=Diagnostics.Descendants(window).OfType<Grid>().Where(g=>System.Windows.Automation.AutomationProperties.GetAutomationId(g).StartsWith("NetworkConnection:",StringComparison.Ordinal)).ToArray();
        check("Network overview lists three real interfaces at once and hides twenty driver filters",connections.Length==3&&!Diagnostics.Descendants(window).OfType<ComboBox>().Any());
        check("Network physical aggregate excludes duplicate VPN payload",finder.Widgets.NetworkRates.Upload==1040*1024 && finder.Widgets.NetworkRates.Download==392*1024);
        check("Network app traffic remains reachable in a bounded scrolling panel",window.ActualHeight<=window.MaxHeight+.5&&Diagnostics.Descendants(window).OfType<ScrollViewer>().Any(scroll=>scroll.VerticalScrollBarVisibility==ScrollBarVisibility.Auto)&& Diagnostics.Descendants(window).OfType<TextBlock>().Any(t=>t.IsVisible&&t.Text.Contains("OBS Studio",StringComparison.Ordinal)));
        var row=Diagnostics.Descendants(window).OfType<TextBlock>().Single(t=>t.Text=="OBS Studio · пример");
        finder.Widgets.SetNetworkFixture(fixtures,applications.Select(a=>a with{Upload=(a.Upload??0)+1024}).ToArray());
        check("Network polling preserves existing app row visuals",Diagnostics.Descendants(window).OfType<TextBlock>().Any(t=>ReferenceEquals(t,row)));
        var vpn=connections.SingleOrDefault(g=>System.Windows.Automation.AutomationProperties.GetAutomationId(g)=="NetworkConnection:vpn");
        check("Network VPN row shows its own rate and is marked as already in the total",vpn!=null&&Diagnostics.Descendants(vpn).OfType<TextBlock>().Any(t=>t.Text.Contains("800",StringComparison.Ordinal))&&Diagnostics.Descendants(vpn).OfType<TextBlock>().Any(t=>t.Text.Contains(Localization.Text("already included in total"),StringComparison.Ordinal)));
        Capture(window,directory,"interaction-network-compact");
        finder.ShowPanel("widgets");await Task.Delay(350);window.UpdateLayout();
        var hub=Diagnostics.Descendants(window).OfType<TextBlock>().Where(t=>t.IsVisible).ToArray();
        check("Monitoring hub has a single Start row, five detail links and a TCP scope note",hub.Any(t=>t.Text==Localization.Text("Monitoring"))
            &&hub.Count(t=>t.Text==Localization.Text("Show in Start"))==1&&hub.Any(t=>t.Text.Contains("TCP IPv4",StringComparison.Ordinal))
            &&Diagnostics.Descendants(window).OfType<Button>().Count(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b).StartsWith("MonitoringHub:",StringComparison.Ordinal))==5
            &&!Diagnostics.Descendants(window).OfType<CheckBox>().Any());
        var choices=Diagnostics.Descendants(window).OfType<Button>().Where(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b).StartsWith("StartChoice:",StringComparison.Ordinal)).ToArray();
        check("Start choices share a single line",choices.Length==3&&choices.All(b=>Math.Abs(b.TranslatePoint(new Point(),window).Y-choices[0].TranslatePoint(new Point(),window).Y)<1));
        bool savedRam=app.Settings.MayFinderRamEnabled,savedCpu=app.Settings.MayFinderCpuEnabled,savedNetwork=app.Settings.MayFinderNetworkEnabled;
        try
        {
            choices.Single(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)=="StartChoice:ram").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("Inline RAM choice only changes the RAM setting",app.Settings.MayFinderRamEnabled!=savedRam&&app.Settings.MayFinderCpuEnabled==savedCpu&&app.Settings.MayFinderNetworkEnabled==savedNetwork);
        }
        finally{app.Settings.MayFinderRamEnabled=savedRam;app.ChangeSettings();}
        finder.ShowPanel("language");await Task.Delay(350);var captions=Diagnostics.Descendants(window).OfType<TextBlock>().Select(t=>t.Text).ToArray();
        check("Russian keyboard names use application display language",Localization.Language!="ru" || captions.Any(t=>t.Contains("русский",StringComparison.OrdinalIgnoreCase))&&captions.All(t=>!t.Contains("Russian (Russia)",StringComparison.Ordinal)));
        var toolButtons=Diagnostics.Descendants(finder.ToolsWindow).OfType<Button>().ToArray();
        check("All four capsule actions have visible glyph or language caption",toolButtons.Length==4 && toolButtons.All(b=>b.Content is FrameworkElement e&&e.IsVisible&&e.ActualWidth>0));
        try
        {
            Motion.Configure(new Settings{AnimationMs=400,ReduceMotion=false,InteractionMotion="Subtle"});
            bool enabled=MayFinderPopupMotion.Active;var previousSurface=window.Content;
            var frames=new List<(double Milliseconds,double Scale,double Opacity,double Offset)>();var clock=System.Diagnostics.Stopwatch.StartNew();
            void Sample(object? sender,EventArgs args)
            {
                if(window.Content is FrameworkElement current&&!ReferenceEquals(current,previousSurface))
                    frames.Add((clock.Elapsed.TotalMilliseconds,Scale(current),current.Opacity,current.RenderTransform is TransformGroup g&&g.Children.Count>1&&g.Children[1] is TranslateTransform move?move.Y:0));
            }
            // The immediate getter after BeginAnimation can still expose its destination
            // base value before WPF's first clock tick. Measure the rendered animation,
            // including an actual intermediate frame, instead of assuming that getter is .78.
            CompositionTarget.Rendering+=Sample;
            try{finder.ShowPanel("control");for(int frame=0;frame<20;frame++)await Task.Delay(25);}
            finally{CompositionTarget.Rendering-=Sample;}
            File.WriteAllText(Path.Combine(directory,"interaction-popup-motion.json"),System.Text.Json.JsonSerializer.Serialize(frames.Select(f=>new{f.Milliseconds,f.Scale,f.Opacity,f.Offset}),new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
            var surface=(FrameworkElement)window.Content;double minimum=frames.Count>0?frames.Min(f=>f.Scale):1;
            check("Popup finite reveal advances from its capsule anchor",!enabled || frames.Count>1&&minimum<.98&&Scale(surface)>minimum+.05&&Math.Abs(Scale(surface)-1)<.001);
            var button=Diagnostics.Descendants(window).OfType<Button>().First(b=>b.IsVisible&&Diagnostics.Descendants(b).OfType<TextBlock>().Any(t=>t.Text=="Wi-Fi"));
            button.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){RoutedEvent=UIElement.PreviewMouseLeftButtonDownEvent});await Task.Delay(110);
            check("Control button press has finite feedback",!Motion.Enabled || Scale(button)<1);
            button.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){RoutedEvent=UIElement.PreviewMouseLeftButtonUpEvent});
            finder.HidePanel();await Task.Delay(210);check("Popup reverse close finishes by hiding HWND",!window.IsVisible);
            Motion.Configure(new Settings{ReduceMotion=true});finder.ShowPanel("control");check("Reduced motion shows the popup without a scale transition",Scale((FrameworkElement)window.Content)==1);finder.HidePanel();check("Reduced motion closes immediately",!window.IsVisible);
            finder.ShowPanel("tray");await Task.Delay(30);check("Diagnostic tray page contains no fabricated application list",!Diagnostics.Descendants(window).OfType<TextBlock>().Any(t=>t.Text.Contains("Firefox",StringComparison.Ordinal)));Capture(window,directory,"interaction-tray-diagnostic");
        }
        finally{Motion.Configure(app.Settings);finder.HidePanel();}
    }
    private static double Scale(FrameworkElement element)=>element.RenderTransform is TransformGroup g&&g.Children[0] is ScaleTransform s?s.ScaleX:1;
    private static void Capture(Window window,string directory,string name)
    {
        window.UpdateLayout();var dpi=VisualTreeHelper.GetDpi(window);var bitmap=new RenderTargetBitmap(Math.Max(1,(int)Math.Ceiling(window.ActualWidth*dpi.DpiScaleX)),Math.Max(1,(int)Math.Ceiling(window.ActualHeight*dpi.DpiScaleY)),dpi.PixelsPerInchX,dpi.PixelsPerInchY,PixelFormats.Pbgra32);bitmap.Render(window);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var file=File.Create(Path.Combine(directory,name+".png"));encoder.Save(file);
    }
}

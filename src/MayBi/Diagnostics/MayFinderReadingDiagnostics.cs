using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MayBi;

internal static class MayFinderReadingDiagnostics
{
    internal static async Task Run(App app,MayFinderWindow finder,string directory,Action<string,bool> check)
    {
        if(!finder.Diagnostics||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Reading checks require isolated synthetic diagnostics.");
        var panels=(MayFinderPanels)typeof(MayFinderWindow).GetField("panels",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(finder)!;
        var names=Enumerable.Range(1,16).Select(index=>$"Synthetic endpoint {index:00} · very long studio microphone and multichannel headphones name for wrapping").ToArray();
        var evidence=new List<object>();int writes=panels.NativeWriteCount;
        async Task Settle(){finder.FlyoutWindow.UpdateLayout();await finder.FlyoutWindow.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);await Task.Delay(70);}
        try
        {
            panels.SetAudioPickerFixture(names);
            foreach(string id in new[]{"microphone","sound"})
            {
                finder.ShowPanel(id);await Settle();
                for(int attempt=0;attempt<20&&!Diagnostics.Descendants(finder.FlyoutWindow).OfType<ComboBox>().Any(combo=>combo.Items.Count==names.Length);attempt++)await Task.Delay(50);
                var picker=Diagnostics.Descendants(finder.FlyoutWindow).OfType<ComboBox>().Single(combo=>combo.IsVisible);
                picker.IsDropDownOpen=true;await Settle();var popup=MayFinderDevicePicker.PopupSurface(picker)??throw new InvalidOperationException("Synthetic picker did not open.");
                var labels=Diagnostics.Descendants(popup).OfType<TextBlock>().Where(text=>text.Text.StartsWith("Synthetic endpoint",StringComparison.Ordinal)).ToArray();
                check(id+" picker keeps long endpoint names inside its own wrapped popup",picker.Items.Count==16&&labels.Length>0&&labels.All(text=>text.TextWrapping==TextWrapping.Wrap&&text.ActualWidth<=popup.ActualWidth));
                check(id+" picker uses a dense readable fill instead of the underlying page fill",MayFinderDevicePicker.ReadingFill is SolidColorBrush brush&&brush.Color.A>=200&&popup.Effect==null);
                var scroll=Diagnostics.Descendants(popup).OfType<ScrollViewer>().First();scroll.ScrollToBottom();await Settle();
                check(id+" picker scrolls a long endpoint list",scroll.ScrollableHeight>0&&scroll.VerticalOffset>0);
                for(int scaleIndex=0;scaleIndex<4;scaleIndex++)Capture(popup,directory,id+"-picker-raster-"+new[]{100,125,150,200}[scaleIndex],new[]{1d,1.25,1.5,2d}[scaleIndex]);
                evidence.Add(new{id,material=MayFinderDevicePicker.MaterialStatus(picker),native=MayFinderDevicePicker.MaterialActive(picker),popup=MayFinderDevicePicker.PopupHandle(picker).ToInt64(),backdrop=MayFinderDevicePicker.BackdropHandle(picker).ToInt64(),width=popup.ActualWidth,height=popup.ActualHeight,scroll=scroll.VerticalOffset});
                void Key(Key key)=>picker.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(picker)!,Environment.TickCount,key){RoutedEvent=Keyboard.KeyDownEvent});
                Key(System.Windows.Input.Key.End);Key(System.Windows.Input.Key.Enter);await Settle();
                check(id+" picker keyboard commits the last endpoint without changing the OS",picker.SelectedIndex==names.Length-1&&!picker.IsDropDownOpen&&panels.NativeWriteCount==writes);
                picker.IsDropDownOpen=true;await Settle();Key(System.Windows.Input.Key.Escape);await Settle();
                check(id+" picker Escape closes and releases its native popup material",!picker.IsDropDownOpen&&MayFinderDevicePicker.PopupHandle(picker)==IntPtr.Zero&&MayFinderDevicePicker.BackdropHandle(picker)==IntPtr.Zero);
            }
            finder.Widgets.SetNetworkFixture(new[]{new MayFinderAdapter("synthetic-network","Synthetic Ethernet adapter with a long readable connection name",1,6,5,true,true,true,90000000000,120000000000)},
                new[]{new MayFinderNetworkApp("Synthetic application with a long readable title",2101,3,123456789012,98765432109),new MayFinderNetworkApp("Synthetic unavailable TCP counters",2102,2,null,null,true)});
            var narrow=finder.Widgets.Build("widget-network");MayFinderAppearance.Apply(narrow);narrow.Measure(new Size(230,double.PositiveInfinity));narrow.Arrange(new Rect(0,0,230,narrow.DesiredSize.Height));narrow.UpdateLayout();
            var overview=Diagnostics.Descendants(narrow).OfType<Border>().Single(border=>UI.Identity(border)=="Network overview");
            var rates=Diagnostics.Descendants(narrow).OfType<TextBlock>().Where(text=>text.Text.Contains(Localization.Text("GB/s"),StringComparison.Ordinal)).ToArray();
            check("Internet overview retains explicit inner spacing at a narrow width",overview.Padding==new Thickness(12,10,12,10));
            check("Internet session pill names the connection and its traffic since MayBi started",Diagnostics.Descendants(narrow).OfType<Border>().Any(border=>UI.Identity(border)=="Session traffic")&&Diagnostics.Descendants(narrow).OfType<TextBlock>().Any(text=>text.Text==Localization.Format("{0} · this session","Synthetic Ethernet adapter with a long readable connection name")));
            check("Internet long rates stay on one line with tabular numerals",rates.Length>=2&&rates.All(text=>text.TextWrapping==TextWrapping.NoWrap&&Typography.GetNumeralAlignment(text)==FontNumeralAlignment.Tabular&&text.TransformToAncestor(narrow).TransformBounds(new Rect(text.RenderSize)).Right<=230.5));
            var appRows=Diagnostics.Descendants(narrow).OfType<Grid>().Where(row=>System.Windows.Automation.AutomationProperties.GetAutomationId(row).StartsWith("NetworkApplication:",StringComparison.Ordinal)).ToArray();
            check("Internet unknown TCP rates remain unavailable and partial measurement stays in the row tooltip",Diagnostics.Descendants(narrow).OfType<TextBlock>().Any(text=>text.Text=="↑ —")&&appRows.Any(row=>row.ToolTip is string detail&&detail.Contains(Localization.Text("Partial data. Some connections have not been measured yet. Unknown rates are not treated as zero."),StringComparison.Ordinal)));
            Rect Bounds(FrameworkElement element)=>element.TransformToAncestor(narrow).TransformBounds(new Rect(element.RenderSize));
            var chart=Diagnostics.Descendants(overview).OfType<MayFinderWidgets.NetworkChart>().Single();
            var axis=Diagnostics.Descendants(overview).OfType<TextBlock>().Where(t=>t.Text==Localization.Text("1 min ago")||t.Text==Localization.Text("now")).OrderBy(t=>Bounds(t).Left).ToArray();
            var readings=Diagnostics.Descendants(overview).OfType<TextBlock>().Where(t=>t.FontSize>=18).ToArray();
            check("Internet chart sits right of both readings with a minute axis below",chart.PointCount>1&&chart.ActualWidth>80&&readings.Length==2
                &&readings.All(t=>Bounds(t).Right<=Bounds(chart).Left)&&axis.Length==2&&axis.All(t=>Bounds(t).Top>=Bounds(chart).Bottom&&Bounds(t).Left>=Bounds(chart).Left-.5)
                &&axis[0].Text==Localization.Text("1 min ago")&&Bounds(axis[0]).Right<=Bounds(axis[1]).Left+.5&&Bounds(axis[1]).Right<=Bounds(chart).Right+.5);
            var tracks=appRows.SelectMany(row=>Diagnostics.Descendants(row).OfType<MayFinderWidgets.ShareTrack>()).ToArray();
            check("Internet app icons and rows keep their size and aligned tracks at narrow widths",appRows.Length==2&&tracks.Length==2
                &&tracks.All(t=>t.ActualWidth>0&&Math.Abs(Bounds(t).Left-Bounds(tracks[0]).Left)<.5&&Math.Abs(t.ActualWidth-tracks[0].ActualWidth)<.5)
                &&tracks[0].ColumnDefinitions[0].ActualWidth>0&&tracks[1].ColumnDefinitions[0].ActualWidth==0
                &&appRows.All(row=>row.ActualHeight==64&&row.ColumnDefinitions[4].ActualWidth<=row.ColumnDefinitions[2].ActualWidth+.5
                    &&Diagnostics.Descendants(row).OfType<MayFinderNetworkIcon>().SingleOrDefault() is {ActualWidth:40,ActualHeight:40}
                    &&Diagnostics.Descendants(row).OfType<TextBlock>().All(text=>text.TextWrapping==TextWrapping.NoWrap)));
            check("Internet shows units per app and keeps the online badge",appRows.SelectMany(row=>Diagnostics.Descendants(row).OfType<TextBlock>()).Any(t=>t.Text.Contains(Localization.Text("GB/s"),StringComparison.Ordinal))
                &&Diagnostics.Descendants(narrow).OfType<TextBlock>().Any(t=>t.Text==Localization.Text("online")));
            var history=new MonitoringSampleCache();
            foreach(long time in new long[]{0,5000,59000,63000})history.AddHistory(time,1,2);
            check("Network chart bounds history by elapsed time, including slower sampling",history.NetworkHistory.Count==3&&history.NetworkHistory[0].At==5000);
            void LayoutAndCapture(FrameworkElement content,string name)
            {
                MayFinderAppearance.Apply(content);
                content.Measure(new Size(286,double.PositiveInfinity));
                content.Arrange(new Rect(0,0,286,content.DesiredSize.Height));content.UpdateLayout();
                Capture(content,directory,name,1);
            }
            var memory=finder.Widgets.Build("widget-ram");
            LayoutAndCapture(memory,"memory-detail");
            var ring=Diagnostics.Descendants(memory).OfType<MayFinderWidgets.UsageRing>().SingleOrDefault();
            var snapshot=finder.Widgets.LatestMonitoringSnapshot;
            check("Memory shows a usage ring, memory modules and process icons",ring?.Percent is double occupied
                &&snapshot?.Total is ulong total&&snapshot.Available is ulong available&&Math.Abs(occupied-100d*(total-available)/total)<.01
                &&Diagnostics.Descendants(memory).OfType<TextBlock>().Any(t=>t.Text==Localization.Format("of {0}",MayFinderRateText.Capacity(total)))
                &&!Diagnostics.Descendants(memory).OfType<ProgressBar>().Any()&&Diagnostics.Descendants(memory).OfType<TextBlock>().Count(t=>t.Text.Contains("DDR5",StringComparison.Ordinal))==2
                &&Diagnostics.Descendants(memory).OfType<MayFinderNetworkIcon>().Count()==2);
            var health=finder.Widgets.BuildHealthView();LayoutAndCapture(health,"pc-health");
            check("PC health shows CPU, RAM and GPU rings",Diagnostics.Descendants(health).OfType<MayFinderWidgets.UsageRing>().Count(t=>t.Percent.HasValue)>=3);
            bool automaticBefore=app.Settings.NetworkCountersAutomatic;
            check("MayBi service setup lives in Settings and the Internet panel keeps only the manual fallback",!Diagnostics.Descendants(narrow).OfType<Button>().Any(button=>UI.Identity(button) is "Install MayBi service" or "Remove MayBi service" or "Update MayBi service")&&!finder.Widgets.NetworkServiceActionEnabled&&app.Settings.NetworkCountersAutomatic==automaticBefore&&Diagnostics.Descendants(narrow).OfType<Button>().Any(button=>UI.Identity(button)=="Allow traffic counting"));
            var legacyTask=new NetworkCounterAutomaticState(true,true,false,false,"Task fixture");var stoppedService=legacyTask with{ServiceInstalled=true,ServiceRunning=false};
            check("A legacy automatic task still offers installing the real service and an installed stopped service offers removal",MayFinderWidgets.NetworkServiceAction(legacyTask)=="Install MayBi service"&&MayFinderWidgets.NetworkServiceAction(stoppedService)=="Remove MayBi service");            check("An installed stopped service suppresses the obsolete manual permission action while the legacy fallback keeps it",!MayFinderWidgets.NetworkAccessPresentation(true,false,stoppedService.ServiceInstalled).ShowPermission&&MayFinderWidgets.NetworkAccessPresentation(true,false,legacyTask.ServiceInstalled).ShowPermission);
            foreach(double scale in new[]{1d,1.25,1.5,2d})Capture(narrow,directory,"internet-narrow-raster-"+(int)(scale*100),scale);
            finder.HidePanel();string savedStyle=app.Settings.MayFinderStyle;bool followsTheme=true;
            try
            {
                foreach(string style in new[]{"Glass","Light","Dark","Glass"})
                {
                    app.Settings.MayFinderStyle=style;app.ChangeSettings();
                    var current=Diagnostics.Descendants(narrow).OfType<Border>().Single(border=>UI.Identity(border)=="Network overview");
                    var expected=MayFinderAppearance.Tile;
                    followsTheme&=ReferenceEquals(current.Background,expected)||current.Background is SolidColorBrush actual&&expected is SolidColorBrush target&&actual.Color==target.Color;
                }
                check("Internet overview follows Glass Light Dark and back on settings refresh",followsTheme);
            }
            finally{app.Settings.MayFinderStyle=savedStyle;app.ChangeSettings();await Settle();}
        }
        finally{panels.SetAudioPickerFixture(null);finder.HidePanel();File.WriteAllText(Path.Combine(directory,"reading-fixtures.json"),JsonSerializer.Serialize(evidence,new JsonSerializerOptions{WriteIndented=true}));}
    }
    private static void Capture(FrameworkElement surface,string directory,string name,double scale)
    {
        var image=new RenderTargetBitmap(Math.Max(1,(int)Math.Ceiling(surface.ActualWidth*scale)),Math.Max(1,(int)Math.Ceiling(surface.ActualHeight*scale)),96*scale,96*scale,PixelFormats.Pbgra32);image.Render(surface);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using var file=File.Create(Path.Combine(directory,name+".png"));encoder.Save(file);
    }
}

using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal static class RecordingBarTests
{
    internal static void Run(Action<string,bool> test)
    {
        test("The recording clock shows hours only when there are some",MayBiTools.RecordingClock(TimeSpan.FromSeconds(42))=="00:42"&&MayBiTools.RecordingClock(new TimeSpan(1,4,42))=="1:04:42");
        var bar=new RecordingBar(_=>{},()=>{},()=>{});
        bar.Show(new("00:42",false,"1080p · 30",true,null),Brushes.White);
        Button Find(string id)=>bar.Children.OfType<Button>().Single(button=>AutomationProperties.GetAutomationId(button)==id);
        test("A track the video does not have cannot be switched on",Find("RecordingSound").IsEnabled&&!Find("RecordingMicrophone").IsEnabled);
        string pause=AutomationProperties.GetName(Find("RecordingPause")),sound=AutomationProperties.GetName(Find("RecordingSound"));
        bar.Show(new("00:43",true,"1080p · 30",false,null),Brushes.White);
        test("The buttons say what a press will do",AutomationProperties.GetName(Find("RecordingPause"))!=pause&&AutomationProperties.GetName(Find("RecordingSound"))!=sound);
        double need=bar.Need();bar.Width=need;bar.Height=32;bar.Measure(new Size(need,32));bar.Arrange(new Rect(0,0,need,32));bar.UpdateLayout();
        var stop=Find("RecordingStop");
        test("The island makes room for every recording control",need>200&&stop.TranslatePoint(new Point(stop.ActualWidth,0),bar).X<=need+.5&&Math.Abs(bar.Need()-need)<.5);
        test("A picture of the recording cannot be pressed",!RecordingBar.Preview(new("00:42",false,"1080p · 30",true,true)).IsHitTestVisible);
    }
}

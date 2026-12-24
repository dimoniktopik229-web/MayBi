using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace MayBi;

internal static class WidgetLookTests
{
    internal static void Run(Action<string,bool> test)
    {
        // A profile saved before these choices existed keeps every look; only a new install starts with the new ones.
        var old=JsonSerializer.Deserialize<Settings>("""{"MayFinderMonitoringAppearance":{"cpu":{"Style":"Standard"},"gpu":{"Style":"GlassFill"}},"CustomIslandWidgets":[{"Blocks":["clock"]}]}""")!;old.Normalize();
        test("Widget looks stay as they were in a saved profile",old.MiniWidgetLook=="Classic"&&!old.MiniWidgetValuesBelow&&old.NoteLook=="Classic"&&old.FloatingNoteEnabled&&old.CustomIslandWidgets[0].Background==""&&
            MayFinderMonitoringPlacement.Size(old,"ram")==new Size(36,36)&&MayFinderMonitoringPlacement.Size(old,"network")==new Size(64,36));
        var fresh=FactoryDefaults.Create();
        test("A new install starts with dark squares, numbers under them and notes switched off",fresh.MiniWidgetLook=="Tile"&&fresh.MiniWidgetValuesBelow&&fresh.NoteLook=="Widget"&&!fresh.FloatingNoteEnabled&&
            MayFinderEdgePolicy.Configured(fresh)==MayFinderEdgeDemand.None);
        old.MiniWidgetLook="Tile";old.MiniWidgetValuesBelow=true;
        test("A style chosen for one tile wins over the common look",MiniWidgets.Style(old,"cpu")=="Standard"&&MiniWidgets.Style(old,"gpu")=="GlassFill"&&MiniWidgets.IsTile(old,"ram")&&MiniWidgets.IsTile(old,"clock"));
        test("The number adds its own height and the network becomes a square",MayFinderMonitoringPlacement.Size(old,"network")==new Size(36,52)&&MayFinderMonitoringPlacement.Size(old,"ram")==new Size(36,52));
        old.MayFinderMonitoringScaleOverrides["ram"]=1.8;old.MiniWidgetSize="Large";
        test("The common size leaves a tile resized on its own alone",MayFinderMonitoringPlacement.Scale(old,"cpu")==1.4&&MayFinderMonitoringPlacement.Scale(old,"ram")==1.8);
        MiniWidgets.SetSize(old,"Small");
        test("Choosing the common size puts every tile at it",MayFinderMonitoringPlacement.Scale(old,"ram")==.8&&old.MayFinderMonitoringScaleOverrides.Count==0);

        var broken=new Settings{MiniWidgetLook="?",MiniWidgetSize="?",NoteLook="?",CustomIslandWidgets=[new(){Background="?",TextColor="?"}]};broken.Normalize();
        test("Unknown widget looks return to the usual ones",broken.MiniWidgetLook=="Classic"&&broken.MiniWidgetSize=="Medium"&&broken.NoteLook=="Classic"&&broken.CustomIslandWidgets[0] is {Background:"",TextColor:"White"});

        var pins=new Settings{MayFinderEdgeBatteryEnabled=true,MayFinderEdgeClockEnabled=true};var demand=MayFinderEdgePolicy.Configured(pins);
        test("Battery and clock are pins of their own and wake no shared sampler",MayFinderEdgeMonitoring.RailOptions(demand,[]).Select(pin=>pin.Id).SequenceEqual(new[]{"battery","clock"})&&
            (demand&~MayFinderEdgePolicy.Unsampled)==MayFinderEdgeDemand.None&&MayFinderMonitoringPlacement.ValidPinId("battery")&&MayFinderMonitoringPlacement.ValidPinId("clock"));

        double Level(double bytes)=>MiniWidgets.NetworkLevel(0,bytes)!.Value;
        test("The network level grows with speed and stays inside the square",Level(0)==0&&Level(10240)==0&&Level(1024*1024) is >40 and <60&&Level(1e8)<=100&&Level(1e12)==100&&MiniWidgets.NetworkLevel(null,null)==null);
        var noon=new DateTime(2026,12,22,12,30,0);
        test("Numbers under the squares read as percent, speed and time",MiniWidgets.Caption("cpu",34.4,null,null,noon,true)=="34\u00A0%"&&MiniWidgets.Caption("cpu",null,null,null,noon,true)=="—"&&
            MiniWidgets.Caption("clock",100,null,null,noon,true)=="12:30"&&MiniWidgets.Caption("network",null,null,null,noon,true)=="—"&&MiniWidgets.Caption("network",null,0,1572864,noon,true).StartsWith("1",StringComparison.Ordinal));

        foreach(string id in new[]{"cpu","ram","gpu","network","disk-activity","disk","disk:D:","battery","clock"})
        {
            var pin=(Button)MayFinderEdgeMonitoring.PinPreview(new Settings{MiniWidgetLook="Tile",MiniWidgetValuesBelow=true},id,id,50,0,1048576);
            Arrange(pin,36,52);
            var nodes=CompactWidgetStyleTests.Descendants(pin).OfType<FrameworkElement>().ToArray();
            var caption=nodes.OfType<TextBlock>().SingleOrDefault(node=>AutomationProperties.GetAutomationId(node)=="MonitoringCaption");
            var fill=nodes.OfType<Border>().SingleOrDefault(node=>AutomationProperties.GetAutomationId(node)=="MonitoringFill:"+id);
            test("The dark square of "+id+" keeps its number below and its level inside",caption is {Text.Length:>0}&&caption.TranslatePoint(new Point(),pin).Y>=36&&fill is {Height:>0 and <=36}&&pin.Width==36&&pin.Height==52);
        }

        foreach(string background in WidgetLook.Backgrounds.Where(id=>id.Length>0))
        {
            var spec=new CustomWidgetDefinition{Name="Компьютер",Blocks=["cpu","ram","gpu"],Background=background,MetricFill=true,Width=220};
            var card=(SurfaceBorder)CustomWidgetBuilderPreview.Card(new Settings{MayFinderStyle="Light"},spec);Arrange(card,220);
            var nodes=CompactWidgetStyleTests.Descendants(card).OfType<FrameworkElement>().ToArray();
            test("The "+background+" widget draws its own surface and one level per reading",card.CornerRadius.TopLeft==WidgetLook.Radius&&nodes.OfType<WidgetLevelBar>().Count()==3&&nodes.OfType<WidgetLevelBar>().All(bar=>bar.ActualWidth>40)&&
                nodes.OfType<TextBlock>().Any(text=>text.Text=="Компьютер")&&(card.Background is LinearGradientBrush)==(background=="Color"));
        }
        var clock=CustomWidgetBuilderPreview.Card(new Settings(),new CustomWidgetDefinition{Name="Часы",Blocks=["clock"],Background="Dark"});Arrange(clock,220);
        var lines=CompactWidgetStyleTests.Descendants(clock).OfType<TextBlock>().Where(text=>text.Visibility==Visibility.Visible).ToArray();
        test("A clock shows the time and the day without its name",lines.Length==2&&lines[0].FontSize==40&&lines.All(line=>line.Text.Length>0&&line.Text!="Часы"));

        var words=CustomWidgetBuilderPreview.Card(new Settings(),new CustomWidgetDefinition{Name="Сеть",Blocks=["network","upload","uptime"],Background="Dark"});Arrange(words,220);
        test("Speeds and the uptime are never cut off",CompactWidgetStyleTests.Descendants(words).OfType<TextBlock>().Where(text=>AutomationProperties.GetAutomationId(text).StartsWith("custom-widget-value:",StringComparison.Ordinal)).All(text=>
        {
            var free=new TextBlock{Text=text.Text,FontSize=text.FontSize,FontFamily=text.FontFamily,FontWeight=text.FontWeight};free.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            return text.ActualWidth>=free.DesiredSize.Width-1;
        }));

        var note=new TextBlock();WidgetLook.NoteText(note,"Покупки\r\nМолоко, хлеб","Sheet");
        test("A note shows its first line as the title",note.Inlines.OfType<Run>().Select(run=>run.Text).SequenceEqual(new[]{"Покупки","\nМолоко, хлеб"})&&note.Inlines.OfType<Run>().First().FontWeight==FontWeights.Bold);
    }

    private static void Arrange(FrameworkElement element,double width,double height=double.PositiveInfinity)
    {
        element.Measure(new Size(width,height));element.Arrange(new Rect(0,0,width,double.IsFinite(height)?height:element.DesiredSize.Height));element.UpdateLayout();
    }
}

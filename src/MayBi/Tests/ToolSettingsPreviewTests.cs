using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

internal static class ToolSettingsPreviewTests
{
    internal static void Run(Action<string,Action> test)
    {
        test("All volume styles use the shared HUD visual without enabling feedback in the draft",()=>
        {
            foreach(string style in VolumeIndicatorVisual.Styles)
            {
                var draft=new SettingsDraft(new Settings{VolumeIndicatorStyle=style,ReactiveFeedback=false,VolumeFeedback=false});
                var source=new ComboBox();UI.LocalizedName(source,"Volume indicator style");
                var preview=GeneralSettingsPreview.TryCreate("Audio","Live feedback",source,draft.Working);
                var visual=Elements(preview).OfType<VolumeIndicatorVisual>().Single();
                var size=VolumeIndicatorVisual.SizeFor(style);
                visual.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                Require(visual.DesiredSize==size&&!visual.IsHitTestVisible&&!draft.Working.VolumeFeedback&&!draft.Working.ReactiveFeedback&&!draft.IsDirty);
            }
        });

        test("Weather preview uses the draft city and converts units without a forecast service",()=>
        {
            var source=new ComboBox();
            UI.LocalizedName(source,"Weather temperature units");
            var celsius=new Settings{WeatherCity="MayBi Test City",WeatherUnits="Celsius"};
            var fahrenheit=new Settings{WeatherCity="MayBi Second City",WeatherUnits="Fahrenheit"};
            var a=Text(ToolSettingsPreview.TryCreate("Weather","Weather",source,celsius)).ToArray();
            var b=Text(ToolSettingsPreview.TryCreate("Weather","Weather",source,fahrenheit)).ToArray();
            Require(a.Contains("MayBi Test City")&&a.Contains("21°C")&&b.Contains("MayBi Second City")&&b.Contains("70°F"));
        });
        test("Screen recording preview calculates before-reserve estimates from the actual draft reserve",()=>
        {
            var source=new Slider();
            UI.LocalizedName(source,"Recording space reserve");
            var a=Text(ToolSettingsPreview.TryCreate("CaptureTools","Screen recording",source,new(){CaptureRecordingReserveMiB=512}));
            var b=Text(ToolSettingsPreview.TryCreate("CaptureTools","Screen recording",source,new(){CaptureRecordingReserveMiB=2048}));
            Require(a.Contains(Localization.Format("About {0} before reserve",Countdown.FormatSeconds(768)))&&
                    b.Contains(Localization.Format("About {0} before reserve",Countdown.FormatSeconds(0))));
        });
        test("Tool preview example never displays a connection secret or endpoint",()=>
        {
            var source=UI.Input("API base URL","https://private.example.invalid");
            var preview=ToolSettingsPreview.TryCreate("AI","AI companion",source,new());
            Require(preview!=null&&!Text(preview).Any(text=>text.Contains("private.example.invalid")));
        });
        test("Disabled Stopwatch opens its own island page in an otherwise untouched draft",()=>
        {
            var draft=new SettingsDraft(new Settings());
            var source=new CheckBox();
            AutomationProperties.SetAutomationId(source,"widget-order:widgets:stopwatch");
            var preview=ToolSettingsPreview.TryCreate("Content","Enabled widgets & order",source,draft.Working);
            Require(Elements(preview).Any(item=>AutomationProperties.GetAutomationId(item)=="IslandProfilePanel:stopwatch"));
            Require(Text(preview).Contains("00:00")&&Text(preview).Contains(Localization.Text(ToolSettingsPreview.WidgetPreviewOnly)));
            Require(!draft.Working.Widgets.Single(widget=>widget.Id=="stopwatch").Enabled&&!draft.IsDirty);
        });
        test("Quick access preview inserts the selected disabled tile in draft order without applying it",()=>
        {
            var settings=new Settings{QuickAccessTiles=[new(){Id="tools-phone"},new(){Id="tools-record",Enabled=false},new(){Id="tools-ocr"}]};
            var draft=new SettingsDraft(settings);
            var source=new CheckBox();
            AutomationProperties.SetAutomationId(source,"widget-order:quick-access:tools-record");
            var preview=ToolSettingsPreview.TryCreate("Content","Quick access tiles",source,draft.Working);
            var ids=Elements(preview).Select(AutomationProperties.GetAutomationId)
                .Where(id=>id.StartsWith("quick-access-tile:",StringComparison.Ordinal));
            Require(ids.SequenceEqual(new[]{"quick-access-tile:tools-phone","quick-access-tile:tools-record","quick-access-tile:tools-ocr"}));
            Require(!draft.Working.QuickAccessTiles[1].Enabled&&!draft.IsDirty);
        });
    }

    private static IEnumerable<DependencyObject> Elements(DependencyObject? visual)
    {
        if(visual==null)yield break;
        yield return visual;
        foreach(var child in LogicalTreeHelper.GetChildren(visual).OfType<DependencyObject>())
            foreach(var element in Elements(child))yield return element;
    }

    private static IEnumerable<string> Text(DependencyObject? visual)
    {
        if(visual==null)yield break;
        if(visual is TextBlock block)yield return block.Text;
        foreach(var child in LogicalTreeHelper.GetChildren(visual).OfType<DependencyObject>())
            foreach(string text in Text(child))yield return text;
    }

    private static void Require(bool expected)
    {
        if(!expected)throw new InvalidOperationException("The setting did not produce the expected profile preview.");
    }
}

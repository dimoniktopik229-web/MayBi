using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private FrameworkElement WeatherSettingsOverview()
    {
        // Reuse the real weather presentation, with local sample data only.
        // Save() invalidates this overview when the draft city or units change.
        var now=DateTimeOffset.UtcNow;
        var summary=new WeatherSummary(Draft,true) { IsHitTestVisible=false };
        summary.Update(WeatherPresentation.Sample(Draft,now),
            Draft.WeatherCity.Length>0?Draft.WeatherCity:Localization.Text("Your daily outlook"),now);
        var scene=new StackPanel();
        AutomationProperties.SetAutomationId(scene,"settings-weather-preview");
        scene.Children.Add(summary);
        var note=UI.Caption("Sample forecast. Apply to save weather settings.",11,SettingsTheme.Quiet);
        note.Margin=new(0,8,0,0);note.Tag=GeneralSettingsPreview.PreviewDetailTag;note.HorizontalAlignment=HorizontalAlignment.Center;
        scene.Children.Add(note);
        return scene;
    }
}

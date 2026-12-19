using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
namespace MayBi;
public sealed partial class SettingsWindow
{
    private TextBlock? featureUsageSummary;
    private void RefreshFeatureUsage(){if(featureUsageSummary!=null)featureUsageSummary.Text=Draft.Widgets.Count(w=>w.Enabled)+Localization.Text(" widgets enabled · choose only what you use");}
    private void FeatureResourceSettings()
    {
        var s=Draft;var body=new StackPanel();
        // v3 row: icon, name, the live count and what Essentials keeps; both actions on the right.
        var summary=UI.Caption(s.Widgets.Count(w=>w.Enabled)+Localization.Text(" widgets enabled · choose only what you use"),12,SettingsTheme.Quiet);featureUsageSummary=summary;
        summary.Margin=new(0,3,0,0);summary.TextWrapping=TextWrapping.Wrap;
        var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        actions.Children.Add(UI.CaptionButton("Use essentials",()=>
        {
            string[] keep={"media","clock","timer","focus"};
            foreach(var widget in s.Widgets)widget.Enabled=keep.Contains(widget.Id);
            foreach(var view in s.HoverViews)view.Enabled=keep.Contains(view.Id);
            s.HoverFollowsWidgets=true;Save();Navigate("Content");SetSaveFeedback("Essentials selected · music, clock, timer and focus. Saved content and running sessions are preserved.");
        }));
        actions.Children.Add(UI.CaptionButton("Customize",()=>
        {
            var target=page.Children.OfType<Border>().FirstOrDefault(b=>b.Tag as string=="Enabled widgets & order");target?.BringIntoView();
        }));
        foreach(var action in actions.Children.OfType<Button>())action.Margin=new(8,0,0,0);
        var essentialsHeading=RowHeading(RowBadge("Use essentials",()=>Icons.Create("sparkles",16,Accessibility.HighContrast?System.Windows.SystemColors.WindowTextBrush:System.Windows.Media.Brushes.White)),RowTitle("Use essentials"),
            "Essentials shows music, clock, timer and focus. Other widgets stay off until you enable them. Animation quality stays the same.");
        ((Panel)essentialsHeading.Children[1]).Children.Insert(1,summary);
        body.Children.Add(RowFrame(RowLayout(essentialsHeading,actions)));
        body.Children.Add(Check("Connect to music apps",s.MediaIntegrationEnabled,v=>s.MediaIntegrationEnabled=v));
        body.Children.Add(UI.Text(Localization.Text("Off disconnects Windows media sessions and releases track artwork. It leaves playback in your music app untouched."),12,UI.Muted));
        var links=new WrapPanel{Margin=new(RowTextInset+2,10,0,2)};links.Children.Add(UI.CaptionButton("Clipboard capture",()=>Navigate("Clipboard")));links.Children.Add(UI.CaptionButton("Voice & wake word",()=>Navigate("AI")));body.Children.Add(links);
        body.Children.Add(UI.Text(Localization.Text("Clipboard capture and voice listening have separate switches. Turning a widget off preserves your notes, files and timers. Hidden weather and system pages stop their work; audio capture is released when no visual needs it."),12,UI.Muted));
        page.Children.Add(Section("Feature usage",body));
    }
}

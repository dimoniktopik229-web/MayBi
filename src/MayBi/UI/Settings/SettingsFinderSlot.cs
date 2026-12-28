using System;
using System.Windows;
using System.Windows.Controls;
namespace MayBi;
public sealed partial class SettingsWindow
{
    private void FinderSlotSettings()
    {
        var body=new StackPanel();body.Children.Add(UI.Caption("Choose what appears in the capsule to the left of the island. Click the capsule to open its related controls.",11,UI.Muted));
        var choice=new ComboBox{SelectedValuePath="Tag"};
        foreach(var source in MayFinderSlotSettings.Sources)choice.Items.Add(new ComboBoxItem{Tag=source,Content=Localization.Text(MayFinderSlotSettings.Caption(source))});
        choice.SelectedValue=MayFinderSlotSettings.ActiveSource(Draft);UI.LocalizedName(choice,"Left capsule content");
        AppearanceOptions.Decorate(choice,"finder-content",Draft,MayFinderSlotSettings.Sources);
        choice.SelectionChanged+=(_,_)=>{if(choice.SelectedValue is not string source)return;MayFinderSlotSettings.Select(Draft,source);Save();};body.Children.Add(choice);
        body.Children.Add(UI.Caption("Timer, focus, media, reminders and clipboard use MayBi's existing data. Downloads shows detected arrivals, not browser progress. Weather uses the latest forecast for your saved city.",11,UI.Muted));
        page.Children.Add(Section("Left capsule",body));
    }
}

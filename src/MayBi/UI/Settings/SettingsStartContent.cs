using System;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private FrameworkElement StartContentOptions()
    {
        var s=Draft;var content=new StackPanel();var preview=new StartSectionsPreview(s,()=>app.StartMenu?.RecentItems??Array.Empty<StartRecentItem>());content.Children.Add(preview);
        CornerStartWindow? observedStart=null;
        preview.Loaded+=(_,_)=>
        {
            observedStart=app.StartMenu;
            if(observedStart!=null)observedStart.RecentItemsChanged+=preview.InvalidateVisual;
            preview.InvalidateVisual();
        };
        preview.Unloaded+=(_,_)=>
        {
            if(observedStart!=null)observedStart.RecentItemsChanged-=preview.InvalidateVisual;
            observedStart=null;
        };
        content.Children.Add(Check("Show menu content section",s.StartContentEnabled,value=>{s.StartContentEnabled=value;preview.InvalidateVisual();}));
        content.Children.Add(UI.Caption("Menu content",12,UI.Muted));
        var mode=new ComboBox{SelectedValuePath="Tag"};foreach(var item in new[]{("Recent","Recent"),("Recommended","Recommended")})mode.Items.Add(new ComboBoxItem{Tag=item.Item1,Content=Localization.Text(item.Item2)});mode.SelectedValue=s.StartContentMode;UI.LocalizedName(mode,"Menu content");
        mode.SelectionChanged+=(_,_)=>{if(mode.SelectedValue is string value){s.StartContentMode=value;Save();preview.InvalidateVisual();}};content.Children.Add(mode);
        content.Children.Add(UI.Caption("Recent and recommended items come from local data on this PC.",11,UI.Muted));
        content.Children.Add(Check("Show apps in menu content",s.StartRecommendedApps,value=>{s.StartRecommendedApps=value;preview.InvalidateVisual();}));
        content.Children.Add(Check("Show files in menu content",s.StartRecommendedFiles,value=>{s.StartRecommendedFiles=value;preview.InvalidateVisual();}));
        content.Children.Add(UI.Caption("Recommended rows",12,UI.Muted));
        var rows=new ComboBox{ItemsSource=new[]{1,2,3},SelectedItem=s.StartRecommendedRows};UI.LocalizedName(rows,"Recommended rows");rows.SelectionChanged+=(_,_)=>{if(rows.SelectedItem is int value){s.StartRecommendedRows=value;Save();preview.InvalidateVisual();}};content.Children.Add(rows);
        content.Children.Add(UI.Caption("Sections",12,UI.Muted));
        content.Children.Add(Check("Show greeting and date",s.StartShowGreeting,value=>{s.StartShowGreeting=value;preview.InvalidateVisual();}));
        content.Children.Add(Check("Show pinned apps",s.StartShowPinned,value=>{s.StartShowPinned=value;preview.InvalidateVisual();}));
        content.Children.Add(Check("Show tool row",s.StartShowTools,value=>{s.StartShowTools=value;preview.InvalidateVisual();}));
        content.Children.Add(Check("Hide empty sections",s.StartHideEmpty,value=>{s.StartHideEmpty=value;preview.InvalidateVisual();}));
        content.Children.Add(Check("Phone panel: open Phone Link button",s.StartPhoneOpenApp,value=>{s.StartPhoneOpenApp=value;preview.InvalidateVisual();}));
        content.Children.Add(Check("Phone panel: Windows phone settings button",s.StartPhoneWindowsSettings,value=>{s.StartPhoneWindowsSettings=value;preview.InvalidateVisual();}));
        var heading=new StackPanel();var title=UI.Caption("Start menu content",17);title.Margin=new(0,0,0,12);heading.Children.Add(title);heading.Children.Add(content);
        return new Border{Child=heading,Padding=new(16),Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),CornerRadius=new(12),Margin=new(0,12,0,12)};
    }
}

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
        var mode=new ComboBox{SelectedValuePath="Tag"};foreach(var item in new[]{("Recent","Recent"),("Recommended","Recommended")})mode.Items.Add(new ComboBoxItem{Tag=item.Item1,Content=Localization.Text(item.Item2)});mode.SelectedValue=s.StartContentMode;UI.LocalizedName(mode,"Menu content");
        mode.SelectionChanged+=(_,_)=>{if(mode.SelectedValue is string value){s.StartContentMode=value;Save();preview.InvalidateVisual();}};content.Children.Add(RowFrame(RowLayout(RowHeading(RowBadge("Menu content"),RowTitle("Menu content"),"Recent and recommended items come from local data on this PC."),mode)));
        content.Children.Add(Check("Show apps in menu content",s.StartRecommendedApps,value=>{s.StartRecommendedApps=value;preview.InvalidateVisual();}));
        content.Children.Add(Check("Show files in menu content",s.StartRecommendedFiles,value=>{s.StartRecommendedFiles=value;preview.InvalidateVisual();}));
        var rows=new ComboBox{ItemsSource=new[]{1,2,3},SelectedItem=s.StartRecommendedRows};UI.LocalizedName(rows,"Recommended rows");rows.SelectionChanged+=(_,_)=>{if(rows.SelectedItem is int value){s.StartRecommendedRows=value;Save();preview.InvalidateVisual();}};rows.Width=120;content.Children.Add(RowFrame(RowLayout(RowHeading(RowBadge("Recommended rows"),RowTitle("Recommended rows"),""),rows)));
        var sectionsLabel=UI.Caption("Sections",13,SettingsTheme.Bone);sectionsLabel.FontWeight=FontWeights.SemiBold;sectionsLabel.Margin=new(2,16,0,2);content.Children.Add(sectionsLabel);
        content.Children.Add(Check("Show greeting and date",s.StartShowGreeting,value=>{s.StartShowGreeting=value;preview.InvalidateVisual();}));
        content.Children.Add(Check("Show pinned apps",s.StartShowPinned,value=>{s.StartShowPinned=value;preview.InvalidateVisual();}));
        content.Children.Add(Check("Show tool row",s.StartShowTools,value=>{s.StartShowTools=value;preview.InvalidateVisual();}));
        content.Children.Add(Check("Hide empty sections",s.StartHideEmpty,value=>{s.StartHideEmpty=value;preview.InvalidateVisual();}));
        content.Children.Add(Check("Phone panel: open Phone Link button",s.StartPhoneOpenApp,value=>{s.StartPhoneOpenApp=value;preview.InvalidateVisual();}));
        content.Children.Add(Check("Phone panel: Windows phone settings button",s.StartPhoneWindowsSettings,value=>{s.StartPhoneWindowsSettings=value;preview.InvalidateVisual();}));
        // Template v3: a plain group of rows under a quiet heading, the sample menu as a small card where row names start.
        preview.HorizontalAlignment=HorizontalAlignment.Left;preview.MaxWidth=360;preview.Margin=new(RowTextInset+2,0,0,10);
        var heading=new StackPanel();var title=UI.Caption("Start menu content",15,SettingsTheme.Bone);title.FontWeight=FontWeights.SemiBold;title.Margin=new(2,18,0,10);heading.Children.Add(title);heading.Children.Add(content);
        return new Border{Child=heading,Margin=new(0,0,0,12)};
    }
}

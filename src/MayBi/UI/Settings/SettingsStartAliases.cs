using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void StartCommandAliasSettings()
    {
        var prefs=Draft;
        var body=new StackPanel();
        var aliases=new StackPanel();body.Children.Add(aliases);
        var phrase=UI.Input("Search phrase","");phrase.MaxLength=64;phrase.Width=280;phrase.Margin=new(0);
        // Template v3: the phrase and what it opens are two rows with their inputs on the right.
        body.Children.Add(RowFrame(RowLayout(RowHeading(RowBadge("Search phrase",()=>Icons.Create("search",16,Accessibility.HighContrast?SystemColors.WindowTextBrush:System.Windows.Media.Brushes.White)),RowTitle("Search phrase"),
            "Type your saved phrase in MayBi Start to find the section it opens."),phrase)));
        var choices=StartUniversalSearch.AliasDestinations().OrderBy(option=>Localization.Text(option.Title),StringComparer.CurrentCultureIgnoreCase).ToArray();
        var destination=new ComboBox{ItemsSource=choices.Select(item=>Localization.Text(item.Title)).ToArray(),Width=280};
        UI.LocalizedName(destination,"Search destination");body.Children.Add(RowFrame(RowLayout(RowHeading(RowBadge("Search destination",()=>Icons.Create("link",16,Accessibility.HighContrast?SystemColors.WindowTextBrush:System.Windows.Media.Brushes.White)),RowTitle("Search destination"),""),destination)));
        var previewInput=UI.Text("",12,SettingsTheme.Quiet);
        var previewResult=UI.Text("",15);
        var previewBody=new StackPanel();
        previewBody.Children.Add(UI.Caption("MayBi Start",10,SettingsTheme.Quiet));
        previewInput.Margin=new(0,5,0,4);previewBody.Children.Add(previewInput);previewBody.Children.Add(previewResult);
        body.Children.Add(new Border{Background=SettingsTheme.Void,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1),CornerRadius=new(14),Padding=new(14,10,14,10),Margin=new(RowTextInset+2,10,0,8),MaxWidth=360,HorizontalAlignment=HorizontalAlignment.Left,Child=previewBody});
        void RefreshPreview()
        {
            previewInput.Text=phrase.Text.Trim().Length>0?phrase.Text.Trim():Localization.Text("my shelf");
            previewResult.Text=destination.SelectedIndex>=0?Localization.Text(choices[destination.SelectedIndex].Title):Localization.Text("Downloads");
        }
        phrase.TextChanged+=(_,_)=>RefreshPreview();destination.SelectionChanged+=(_,_)=>RefreshPreview();RefreshPreview();
        var status=UI.Text("",11,SettingsTheme.Quiet);Accessibility.Live(status);
        body.Children.Add(UI.CaptionButton("Save search phrase",()=>
        {
            if(!StartUniversalSearch.ValidAliasPhrase(phrase.Text)||destination.SelectedIndex<0)
            {status.Text=Localization.Text("Enter a phrase and choose what it opens.");return;}
            string name=phrase.Text.Trim();
            int existing=prefs.StartCommandAliases.FindIndex(item=>item.Phrase.Equals(name,StringComparison.OrdinalIgnoreCase));
            if(existing<0&&prefs.StartCommandAliases.Count>=32){status.Text=Localization.Text("Remove a saved phrase before adding another.");return;}
            var item=new StartCommandAlias(name,choices[destination.SelectedIndex].Id);
            if(existing<0)prefs.StartCommandAliases.Add(item);else prefs.StartCommandAliases[existing]=item;
            Save();DrawAliases();status.Text=Localization.Text("Search phrase saved.");
        }));
        body.Children.Add(status);
        void DrawAliases()
        {
            aliases.Children.Clear();
            foreach(var item in prefs.StartCommandAliases)
            {
                var target=choices.FirstOrDefault(option=>option.Id==item.CommandId);
                if(target==null)continue;
                var remove=GeneralAction("Remove search phrase","Remove",()=>{prefs.StartCommandAliases.Remove(item);Save();DrawAliases();status.Text=Localization.Text("Search phrase removed.");});
                System.Windows.Automation.AutomationProperties.SetName(remove,Localization.Format("Remove search phrase {0}",item.Phrase));
                var name=UI.Button(item.Phrase,()=>{phrase.Text=item.Phrase;destination.SelectedIndex=Array.IndexOf(choices,target);phrase.Focus();});
                name.ToolTip=Localization.Text(target.Title);
                // A saved phrase is a row: its words, what it opens, and Remove on the right. A click on the words edits it.
                var words=RowTitle(item.Phrase);words.Text=item.Phrase;
                name.Content=words;name.Background=System.Windows.Media.Brushes.Transparent;name.BorderThickness=new(0);name.Padding=new(0);name.HorizontalAlignment=HorizontalAlignment.Left;name.MinHeight=0;
                aliases.Children.Add(RowFrame(RowLayout(RowHeading(RowBadge("Search phrases",()=>Icons.Create("search",16,Accessibility.HighContrast?SystemColors.WindowTextBrush:System.Windows.Media.Brushes.White)),name,Localization.Text(target.Title)),remove)));
            }
        }
        DrawAliases();
        page.Children.Add(Section("Search phrases",body,UI.Caption("Type your saved phrase in MayBi Start to find the section it opens.",11,SettingsTheme.Quiet)));
    }
}

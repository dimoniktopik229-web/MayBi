using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private FrameworkElement FunctionIconEditor()
    {
        // Template v3: the function is one row, its symbols one rounded track under a row named after the function.
        var root=new StackPanel();
        var entries=QuickAccessCatalog.Entries.ToArray();
        var choice=new ComboBox{ItemsSource=entries.Select(x=>Localization.Text(x.Title)).ToArray(),SelectedIndex=0};
        UI.LocalizedName(choice,"Choose function");
        root.Children.Add(RowFrame(RowLayout(RowHeading(RowBadge("Choose function"),RowTitle("Choose function"),
            "Choose an outline symbol for Quick access and the corresponding activity capsule."),choice)));
        var badgeHost=new ContentControl{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,Focusable=false};
        var current=RowTitle("");
        var symbols=new WrapPanel();
        var track=new Border{Child=symbols,CornerRadius=new(18),Padding=new(3,3,1,1),BorderThickness=new(1),HorizontalAlignment=HorizontalAlignment.Left};
        track.SetResourceReference(Border.BackgroundProperty,"SettingsChoiceSurface");track.SetResourceReference(Border.BorderBrushProperty,"SettingsChoiceBorder");
        var restore=GeneralAction("Restore default icon","Restore default icon",()=>{if(choice.SelectedIndex<0)return;Draft.FunctionIcons.Remove(entries[choice.SelectedIndex].Id);Save();Update();});
        var symbolRow=RowLayout(RowHeading(badgeHost,current,""),new Grid{Children={track}},below:true);
        var symbolBody=new StackPanel{Children={symbolRow}};
        restore.Margin=new(RowTextInset,10,0,0);symbolBody.Children.Add(restore);
        root.Children.Add(RowFrame(symbolBody));
        void Update()
        {
            if(choice.SelectedIndex<0)return;
            var item=entries[choice.SelectedIndex];
            string chosen=FunctionIconCatalog.Resolve(Draft,item.Id,FunctionIconCatalog.Default(item));
            badgeHost.Content=SettingsRowIcons.SectionBadge(item.Title,Icons.Create(chosen,16,Accessibility.HighContrast?SystemColors.WindowTextBrush:System.Windows.Media.Brushes.White));
            current.Text=Localization.Text(item.Title);
            symbols.Children.Clear();
            foreach(var glyph in FunctionIconCatalog.Icons)
            {
                bool on=chosen==glyph.Id;
                var button=UI.CaptionButton(glyph.Caption,()=>{Draft.FunctionIcons[item.Id]=glyph.Id;Save();Update();});
                button.Content=Icons.Create(glyph.Id,17,on?SettingsTheme.Bone:SettingsTheme.Quiet);button.ToolTip=Localization.Text(glyph.Caption);
                button.Width=36;button.Height=32;button.Padding=new(4);button.Margin=new(0,0,2,2);button.BorderThickness=new(0);button.Tag=new CornerRadius(15);
                button.SetResourceReference(Control.BackgroundProperty,on?"SettingsChoiceSelected":"SettingsChoiceSurface");
                System.Windows.Automation.AutomationProperties.SetItemStatus(button,on?Localization.Text("Selected"):"");
                symbols.Children.Add(button);
            }
        }
        choice.SelectionChanged+=(_,_)=>Update();Update();return root;
    }
}

using System.Windows;
using System.Windows.Controls;
namespace MayBi;

public sealed partial class SettingsWindow
{
    private ComboBox? modeMenu;

    // Top-bar Mode dropdown: essentials or every setting. Replaces the page-header switch.
    private FrameworkElement ModeMenu()
    {
        modeMenu=new ComboBox{Width=196,Margin=new(12,0,0,0),VerticalAlignment=VerticalAlignment.Center,
            ItemsSource=new[]{Localization.Text("Mode: Essentials"),Localization.Text("Mode: All settings")},
            SelectedIndex=Draft.SettingsShowAll?1:0};
        UI.LocalizedName(modeMenu,"Settings mode");
        modeMenu.SelectionChanged+=(_,_)=>
        {
            bool all=modeMenu.SelectedIndex==1;
            if(all!=Draft.SettingsShowAll)SetShowAllSettings(all);
        };
        Grid.SetColumn(modeMenu,3);
        return modeMenu;
    }

    private void RefreshModeMenu()
    {
        if(modeMenu!=null && modeMenu.SelectedIndex!=(Draft.SettingsShowAll?1:0))
            modeMenu.SelectedIndex=Draft.SettingsShowAll?1:0;
    }
}

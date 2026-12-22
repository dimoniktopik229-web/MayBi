using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private readonly ContentControl featureSwitchHost=new(){VerticalAlignment=VerticalAlignment.Center,IsTabStop=false};

    // The mockups put the page's own on/off switch beside its title. It mirrors the row below,
    // so saving, preview and undo stay with that one control.
    private void ShowFeatureSwitch()
    {
        featureSwitchHost.Content=null;
        // The first row of the Start page is that switch already (mockup v3-05).
        if(current is "StartMenu" or StartMenuAppearanceCategory)return;
        var main=SettingTree(page).OfType<CheckBox>().FirstOrDefault(box=>UI.Identity(box).StartsWith("Enable May",System.StringComparison.Ordinal));
        if(main==null)return;
        var mirror=new CheckBox{Width=44,Margin=new(12,0,0,0)};
        mirror.SetResourceReference(StyleProperty,"SettingsSwitch");
        mirror.SetBinding(ToggleButton.IsCheckedProperty,new Binding(nameof(CheckBox.IsChecked)){Source=main,Mode=BindingMode.TwoWay});
        mirror.SetBinding(IsEnabledProperty,new Binding(nameof(IsEnabled)){Source=main});
        AutomationProperties.SetName(mirror,AutomationProperties.GetName(main));
        mirror.ToolTip=AutomationProperties.GetName(main);
        featureSwitchHost.Content=mirror;
    }
}

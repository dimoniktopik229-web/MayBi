using System.Windows;
namespace MayBi;
public sealed partial class SettingsWindow
{
    private void SmartWarningsSettings()=>page.Children.Add(Section("Smart warnings",app.Tools.WarningsPage(draft:Draft,stage:Save)));
    private void ActivityCapsulesSettings()=>page.Children.Add(Section("Activity capsules",app.Tools.ActivityPage(draft:Draft,stage:Save,refresh:()=>Navigate(current))));
}

using System.Windows.Controls;

namespace MayBi;

internal sealed partial class MayFinderPanels
{
    private void DesktopPanel(Panel root)
    {
        var actual=desktop.Read();var status=Text(actual.Status,11,true);CheckBox? icons=null;
        icons=CompactToggle("Показывать значки рабочего стола",actual.IconsVisible,value=>
        {
            var result=desktop.ShowIcons(value);icons!.IsChecked=result.IconsVisible;icons.IsEnabled=result.Available;status.Text=result.Status;
        });icons.IsEnabled=actual.Available;
        root.Children.Add(ToggleLine("Показывать значки рабочего стола",icons));
        root.Children.Add(MayFinderDesktopIconLayoutsPanel.Build(desktopApp,()=>desktopIconLayouts.Value,lifetime.Token));
        root.Children.Add(BorderedAction("image","Обои MayBi",openWallpapers));
        root.Children.Add(Text("Библиотека обоев и параметры воспроизведения находятся в настройках MayBi.",11,true));
        root.Children.Add(status);
    }
}

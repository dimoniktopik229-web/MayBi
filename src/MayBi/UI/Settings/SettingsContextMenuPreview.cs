using System.Windows;
using System.Windows.Automation;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private FrameworkElement ContextMenuStyleExample()
    {
        var sample = DesktopMenuLivePreview(Draft, useMayBi: true, maxHeight: 212);
        AutomationProperties.SetAutomationId(sample, "context-menu-style-preview");
        AutomationProperties.SetName(sample, Localization.Text("Right-click menu style"));
        return AppearanceStage(sample, 245);
    }
}

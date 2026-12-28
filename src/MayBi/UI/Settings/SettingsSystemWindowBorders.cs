using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void AddSystemBorderControls(string id, Dictionary<string, Control> controls,
        Dictionary<string, FrameworkElement> supplements)
    {
        var enabled = GeneralSwitch(Draft.InvisibleWindowBordersEnabled, value =>
        {
            Draft.InvisibleWindowBordersEnabled = value;
            app.WindowBorders?.UpdatePreview(value);
        });
        enabled.IsEnabled = WindowBorderController.IsSupported;
        controls[id] = enabled;

        var includeSpecial = GeneralSwitch(Draft.InvisibleWindowBordersSpecialWindows,
            value => Draft.InvisibleWindowBordersSpecialWindows = value);
        UI.LocalizedName(includeSpecial, "Apply to dialogs and tool windows");
        AutomationProperties.SetAutomationId(includeSpecial, "system-borders-special-windows");
        includeSpecial.IsEnabled = WindowBorderController.IsSupported;

        var preview = GeneralAction("Preview the Windows border", "Open live preview",
            () => app.WindowBorders?.OpenPreview(this, Draft.InvisibleWindowBordersEnabled));
        preview.IsEnabled = app.WindowBorders != null;
        AutomationProperties.SetAutomationId(preview, "system-borders-preview");

        var line = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(includeSpecial, Dock.Right);
        line.Children.Add(includeSpecial);
        line.Children.Add(UI.Caption("Apply to dialogs and tool windows", 12, SettingsTheme.Bone));
        supplements[id] = new StackPanel { Children = { line, preview } };
    }
}

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void WindowsShellSettings()
    {
        page.Children.Add(Section(WindowsTaskbarSection,WindowsIntegrationLink("windowsTaskbars")));
    }
}

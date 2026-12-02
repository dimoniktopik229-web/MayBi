namespace MayBi;

public sealed partial class App
{
    private DesktopContextMenuHost? desktopContextMenu;

    private void ConfigureDesktopContextMenu()
    {
        if (!diagnosticMode && Settings.DesktopContextMenuEnabled)
        {
            desktopContextMenu ??= new DesktopContextMenuHost(this);
            return;
        }

        desktopContextMenu?.Dispose();
        desktopContextMenu = null;
    }
}

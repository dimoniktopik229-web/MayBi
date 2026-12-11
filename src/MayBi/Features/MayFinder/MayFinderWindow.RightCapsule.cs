using System.Windows;

namespace MayBi;

internal sealed partial class MayFinderWindow
{
    private bool IsRightCapsuleSource(FrameworkElement? invoker)=>invoker!=null&&(ReferenceEquals(invoker,tools)||Window.GetWindow(invoker)==tools);

    private void CloseRightCapsulePanel()
    {
        // Reuse normal cancellation and native preview rollback for the owned popup family.
        MayFinderDevicePicker.DismissForHost(flyout);
        HidePanel();
        // An applied visibility choice takes effect immediately, including during an exit animation.
        flyout.Hide();notices?.Hide();
    }

    private void UpdateRightCapsuleVisibility()
    {
        bool visible=app.Settings.MayFinderRightCapsuleEnabled&&!disposed&&island.IsVisible&&!island.GameSuppressed&&
            !app.DesktopLibraryVisible&&activitySurface?.ReelOpen!=true;
        if(visible){if(!tools.IsVisible)tools.Show();}
        else if(tools.IsVisible)tools.Hide();
    }
}

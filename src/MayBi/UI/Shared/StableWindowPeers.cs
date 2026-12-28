using System.Windows;
using System.Windows.Automation.Peers;

namespace MayBi;

// WM_GETOBJECT already supplies this managed fragment root. Do not recursively
// ask UIAutomationCore for a second host provider for the same layered HWND.
// Keep the normal Window peer's children, names and interaction patterns.
internal sealed class StableWindowPeer:WindowAutomationPeer
{
    internal StableWindowPeer(Window owner):base(owner){}
    protected override HostedWindowWrapper GetHostRawElementProviderCore()=>null!;
}
public class StableWindow:Window
{
    protected override AutomationPeer OnCreateAutomationPeer()=>new StableWindowPeer(this);

    protected override void OnSourceInitialized(System.EventArgs args)
    {
        base.OnSourceInitialized(args);
        if (Application.Current is App app)
            app.WindowBorders?.WindowOpened(this);
    }
}

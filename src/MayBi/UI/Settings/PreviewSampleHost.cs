using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace MayBi;

internal sealed class PreviewSampleHost : Border
{
    internal PreviewSampleHost(FrameworkElement visual,string id,string name)
    {
        Child=visual;
        AutomationProperties.SetAutomationId(this,id);
        AutomationProperties.SetName(this,Localization.Text(name));
    }

    protected override AutomationPeer OnCreateAutomationPeer()=>new SamplePeer(this);

    private sealed class SamplePeer(PreviewSampleHost owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore()=>AutomationControlType.Pane;
        protected override bool IsControlElementCore()=>true;
        protected override bool IsContentElementCore()=>true;
    }
}

using System.Windows;

namespace MayBi;

internal sealed partial class MayFinderWindow
{
    private MayFinderEdgeMonitoring? edgeMonitoring;
    internal MayFinderEdgeMonitoring? EdgeMonitoring=>edgeMonitoring;
    internal bool MonitoringInteractionActive=>page.Length>0||panels.PairingInProgress;
    internal System.IntPtr MonitoringForegroundWindow=>Native.ForegroundIsTransientShellOrOwn()?lastExternal:Native.GetForegroundWindow();
    private void InitializeEdgeMonitoring()=>edgeMonitoring=new(app,Widgets,ShowPanel,diagnostics);
    private void DisposeEdgeMonitoring()=>edgeMonitoring?.Dispose();
    private bool EdgeContainsScreenPoint(Point point)=>edgeMonitoring?.ContainsScreenPoint(point)==true;
}

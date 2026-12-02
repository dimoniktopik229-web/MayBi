namespace MayBi;

internal sealed partial class MayFinderWidgets
{
    private MayFinderEdgeDemand customWidgetDemand;
    internal void RegisterCustomWidgetDemand(MayFinderEdgeDemand demand)
    {
        if (disposed || customWidgetDemand == demand) return;
        customWidgetDemand = demand;
        Refresh();
    }
}

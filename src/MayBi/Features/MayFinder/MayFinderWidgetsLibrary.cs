namespace MayBi;

internal sealed partial class MayFinderWidgets
{
    private MayFinderEdgeDemand libraryWidgetDemand;
    internal MayFinderEdgeDemand DiagnosticLibraryWidgetDemand=>libraryWidgetDemand;
    internal void RegisterLibraryWidgetDemand(MayFinderEdgeDemand demand)
    {
        if(disposed||libraryWidgetDemand==demand)return;
        libraryWidgetDemand=demand;Refresh();
    }
}

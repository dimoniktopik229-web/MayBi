namespace MayBi;

public sealed partial class Settings
{
    public bool MayFinderEdgeCpuEnabled {get;set;}
    public bool MayFinderEdgeRamEnabled {get;set;}
    public bool MayFinderEdgeGpuEnabled {get;set;}
    public bool MayFinderEdgeNetworkEnabled {get;set;}
    public bool MayFinderEdgeDiskEnabled {get;set;}
    // C: retains its original switch. Additional IDs survive unavailable volumes.
    public System.Collections.Generic.List<string> MayFinderEdgeDriveIds {get;set;}=[];
    public bool MayFinderDiskActivityEnabled {get;set;}
}

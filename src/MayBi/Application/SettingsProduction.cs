namespace MayBi;

public sealed partial class Settings
{
    public bool AutoDownloadUpdates {get;set;}
    public bool AutoInstallMayBiUpdates {get;set;}
    // "Stable" or "Beta": whether MayBi also offers releases marked as trial ones.
    public string MayBiUpdateChannel {get;set;}="Stable";
}

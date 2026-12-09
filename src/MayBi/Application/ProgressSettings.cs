namespace MayBi;

public sealed partial class Settings
{
    // Running transfers shown as a progress strip on the closed island and a list on hover.
    public bool ProgressSteam {get;set;}=true;
    public bool ProgressBrowser {get;set;}=true;
    public bool ProgressCopy {get;set;}=true;
}

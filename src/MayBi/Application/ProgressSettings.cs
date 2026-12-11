namespace MayBi;

public sealed partial class Settings
{
    // Running transfers shown as a progress strip on the closed island and a list on hover.
    public bool ProgressSteam {get;set;}=true;
    public bool ProgressBrowser {get;set;}=true;
    public bool ProgressCopy {get;set;}=true;
    // Several transfers on hover: square tiles in a row instead of a list.
    public bool ProgressTiles {get;set;}
}

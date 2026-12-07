namespace MayBi;

public sealed partial class Settings
{
    public bool LocalMediaRegistrationEnabled { get; set; }
    public bool LocalMediaStartExpanded { get; set; }
    public bool LocalMediaKeepOnTop { get; set; }
    public bool LocalMediaAutoPlay { get; set; } = true;
    public int LocalMediaRewindSeconds { get; set; } = 5;
    public int LocalMediaForwardSeconds { get; set; } = 5;
    public string LocalMediaMenuColor { get; set; } = "#242527";
    public string LocalMediaMenuSelection { get; set; } = "#40464B";

    internal static readonly int[] MediaSeekSteps = [1,3,5,10,15,20,30,60];
    internal static int NormalizeMediaSeek(int seconds) => System.Array.IndexOf(MediaSeekSteps,seconds)>=0 ? seconds : 5;

    private void NormalizeLocalMedia()
    {
        LocalMediaRewindSeconds=NormalizeMediaSeek(LocalMediaRewindSeconds);
        LocalMediaForwardSeconds=NormalizeMediaSeek(LocalMediaForwardSeconds);
        if (!ValidColor(LocalMediaMenuColor)) LocalMediaMenuColor="#242527";
        if (!ValidColor(LocalMediaMenuSelection)) LocalMediaMenuSelection="#40464B";
    }
}

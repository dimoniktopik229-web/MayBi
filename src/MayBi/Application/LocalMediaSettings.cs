namespace MayBi;

public sealed partial class Settings
{
    public bool LocalMediaRegistrationEnabled { get; set; }
    public bool LocalMediaStartExpanded { get; set; }
    public bool LocalMediaKeepOnTop { get; set; }
    public bool LocalMediaAutoPlay { get; set; } = true;
}

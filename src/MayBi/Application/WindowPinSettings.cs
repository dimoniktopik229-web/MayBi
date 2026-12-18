namespace MayBi;

public sealed partial class Settings
{
    public bool HighlightPinnedWindows {get;set;}=true;
    public string PinnedWindowColor {get;set;}="Accent";

    internal void NormalizeWindowPin()
    {
        if(FrameGlowPresets.ParseColor(PinnedWindowColor) is {} color)
            PinnedWindowColor=$"#{color.R:X2}{color.G:X2}{color.B:X2}";
        else PinnedWindowColor="Accent";
    }
}

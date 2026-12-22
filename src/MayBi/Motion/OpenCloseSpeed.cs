namespace MayBi;

public sealed partial class Settings
{
    // Island opening and closing speeds in milliseconds; 0 follows the general speed.
    public int OpenAnimationMs {get;set;}
    public int CloseAnimationMs {get;set;}
}
internal static class OpenCloseSpeed
{
    internal static double Open(Settings s)=>s.AnimationMs>0&&s.OpenAnimationMs>0?s.OpenAnimationMs:s.AnimationMs;
    internal static double Close(Settings s)=>s.AnimationMs>0&&s.CloseAnimationMs>0?s.CloseAnimationMs:System.Math.Max(160,s.AnimationMs*.78);
}

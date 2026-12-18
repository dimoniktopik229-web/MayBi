namespace MayBi;

public sealed partial class Settings
{
    public bool DockNotificationBadges {get;set;}=true;
    public bool DockAttentionBounce {get;set;}=true;

    internal void NormalizeDockAttention()
    {
        // Independent booleans have no invalid values or dependencies to coerce.
    }
}

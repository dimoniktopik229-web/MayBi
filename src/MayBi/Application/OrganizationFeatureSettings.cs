using System;

namespace MayBi;

public sealed partial class Settings
{
    public bool LocalActivityHistory {get;set;}
    public bool LocalAppUsageHistory {get;set;}
    // Days, 1 to 30; 0 keeps the history for good. How many entries fit stays limited either way.
    public int LocalActivityRetentionDays {get;set;}=7;
    public bool PersistNotificationHistory {get;set;}
    public int NotificationHistoryRetentionDays {get;set;}=7;
    internal static int Retention(int days)=>days<=0?0:Math.Min(days,30);
    internal void NormalizeOrganizationFeatures()
    {
        LocalActivityRetentionDays=Retention(LocalActivityRetentionDays);
        NotificationHistoryRetentionDays=Retention(NotificationHistoryRetentionDays);
        ExternalNotificationMergeMinutes=ExternalRepeatPolicy.Minutes(ExternalNotificationMergeMinutes);
    }
}

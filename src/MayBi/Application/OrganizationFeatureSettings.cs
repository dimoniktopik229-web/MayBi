using System;

namespace MayBi;

public sealed partial class Settings
{
    public bool LocalActivityHistory {get;set;}
    public bool LocalAppUsageHistory {get;set;}
    public int LocalActivityRetentionDays {get;set;}=7;
    public bool PersistNotificationHistory {get;set;}
    public int NotificationHistoryRetentionDays {get;set;}=7;
    internal void NormalizeOrganizationFeatures()
    {
        LocalActivityRetentionDays=Math.Clamp(LocalActivityRetentionDays,1,30);
        NotificationHistoryRetentionDays=Math.Clamp(NotificationHistoryRetentionDays,1,30);
        ExternalNotificationMergeMinutes=ExternalRepeatPolicy.Minutes(ExternalNotificationMergeMinutes);
    }
}

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal static class NotificationCenterText
{
    internal static string Ago(DateTimeOffset now,DateTimeOffset at)
    {
        var age=now-at;
        if(age<TimeSpan.FromMinutes(1))return Localization.Text("Just now");
        if(age<TimeSpan.FromHours(1))return Localization.Format("{0} min ago",(int)age.TotalMinutes);
        if(age<TimeSpan.FromDays(1))return Localization.Format("{0} h ago",(int)age.TotalHours);
        return at.ToLocalTime().ToString("dd MMM HH:mm",Localization.DisplayCulture);
    }
    internal static string Kind(InternalNotice notice)=>notice.Kind=="external"?notice.Source??"App":!string.IsNullOrWhiteSpace(notice.Source)&&notice.Kind=="downloads"?notice.Source:Localization.Text(notice.Kind switch{"timer"=>"Timer","focus"=>"Focus","downloads"=>"Downloads","updates"=>"Update","game"=>"Game mode",_=>"MayBi"});
    internal static string Icon(string kind)=>kind switch{"timer"=>"timer","focus"=>"focus","downloads"=>"folder","updates"=>"refresh","game"=>"gamepad",_=>"bell"};
}

// Arrival banners stay on the island; notification history lives in MayFinder.
public sealed partial class OverlayWindow
{
    private readonly List<WeakReference<Border>> bellBadges=new();
    internal bool NotificationCenterOpen=>false;

    internal void OpenNotificationCenter()
    {
        if(noticeShowing||expanded)Collapse();
        app.OpenStartNotifications();
    }
    // A bell with an unread dot, used in panel headers.
    private FrameworkElement NotificationBell(double size)
    {
        var(host,dot)=IslandPanelPresentation.Bell(size,ThemePalette.LiveAccentBrush(ThemeSurface.Island, app.Settings),OpenNotificationCenter);
        bellBadges.Add(new(dot));UpdateBellBadges();
        return host;
    }
    private void UpdateBellBadges()
    {
        bool unread=app.Notifications.Unread>0;
        bellBadges.RemoveAll(reference=>!reference.TryGetTarget(out _));
        foreach(var reference in bellBadges)if(reference.TryGetTarget(out var dot))dot.Visibility=unread?Visibility.Visible:Visibility.Collapsed;
    }

    private void RefreshNotificationAccent()
    {
        var accent=ThemePalette.LiveAccentBrush(ThemeSurface.Island,app.Settings);
        foreach(var reference in bellBadges)if(reference.TryGetTarget(out var dot))dot.Background=accent;
        if(noticeEdge!=null)noticeEdge.Background=accent;
    }
}

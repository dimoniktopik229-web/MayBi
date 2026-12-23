using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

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
    internal static string Kind(InternalNotice notice)=>notice.Kind=="external"?notice.Source??Localization.Text("App"):!string.IsNullOrWhiteSpace(notice.Source)&&notice.Kind=="downloads"?notice.Source:Localization.Text(notice.Kind switch{"timer"=>"Timer","focus"=>"Focus","downloads"=>"Downloads","updates"=>"Update","game"=>"Game mode","weather"=>"Weather","event" or "event-complete"=>"Event",_=>"MayBi"});
    internal static string Icon(string kind)=>kind switch{"timer"=>"timer","focus"=>"focus","downloads"=>"folder","updates"=>"refresh","game"=>"gamepad","weather"=>"weather",_=>"bell"};
}

// Keep the existing history window, disclosure automation and filter state. Scope
// these styles to the dedicated notification page, including newly filtered rows.
internal sealed partial class StartCompanionPanel
{
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if(!NotificationsOnly)return;
        FontFamily=IslandMockupStyle.Font;
        IslandControlStyles.Apply(pageHost);
        var cards=new Style(typeof(Expander),TryFindResource(typeof(Expander)) as Style);
        cards.Setters.Add(new EventSetter(LoadedEvent,new RoutedEventHandler(StyleNoticeEntry)));
        // Marking a notification read changes the original heading's weight.
        cards.Setters.Add(new EventSetter(Expander.ExpandedEvent,new RoutedEventHandler(StyleNoticeTitle)));
        pageHost.Resources[typeof(Expander)]=cards;
        var buttons=new Style(typeof(Button),(Style)pageHost.Resources[typeof(Button)]);
        buttons.Setters.Add(new Setter(FontWeightProperty,FontWeights.Medium));
        buttons.Setters.Add(new EventSetter(LoadedEvent,new RoutedEventHandler(StyleHistoryButton)));
        pageHost.Resources[typeof(Button)]=buttons;
    }

    private static void StyleHistoryButton(object sender,RoutedEventArgs e)
    {
        if(sender is not Button button || button.Tag is not CornerRadius)return;
        // UI.Button supplies a local radius that takes precedence over the island style.
        button.Tag=new CornerRadius((double.IsNaN(button.Height)?button.MinHeight:button.Height)/2);
        if(button.Content is string && button.MinHeight>=32)
        {
            button.Padding=new(11,5,11,5);
            button.SetResourceReference(BackgroundProperty,"ControlBorder");
            button.SetResourceReference(ForegroundProperty,"ControlText");
        }
    }

    private static void StyleNoticeTitle(object sender,RoutedEventArgs e)
    {
        if(sender is Expander { Header: StackPanel header } && header.Children.OfType<TextBlock>().FirstOrDefault() is {} heading)
        {
            heading.FontWeight=FontWeights.SemiBold;
            Accessibility.SetFontSize(heading,14);
        }
    }

    private static void StyleNoticeEntry(object sender,RoutedEventArgs e)
    {
        if(sender is not Expander { Header: StackPanel header } entry)return;
        foreach(string part in new[]{"Card","Hover","Outline"})
            if(entry.Template.FindName(part,entry) is Border face)face.CornerRadius=new(20);
        header.Margin=new(4,3,0,3);
        if(entry.Content is StackPanel details)details.Margin=new(4,0,4,4);
        StyleNoticeTitle(sender,e);
        foreach(var source in header.Children.OfType<DockPanel>())
        {
            foreach(var label in source.Children.OfType<TextBlock>())label.FontWeight=FontWeights.Medium;
            foreach(var image in source.Children.OfType<Image>())
                image.Clip=new EllipseGeometry(new Rect(0,0,image.Width,image.Height));
            foreach(var avatar in source.Children.OfType<Grid>())IslandNoticeStyle.TintAvatar(avatar,true);
        }
    }
}

internal static class IslandNoticeStyle
{
    internal static Border Card(UIElement? child,Thickness padding)
    {
        var card=new Border{Child=child,CornerRadius=new(20),Padding=padding,BorderThickness=new(Accessibility.HighContrast?1:0)};
        card.SetResourceReference(Border.BackgroundProperty,"ControlFill");
        card.SetResourceReference(Border.BorderBrushProperty,"ControlBorder");
        return card;
    }

    internal static TextBlock Text(string value,double size,bool muted=false)
    {
        var text=UI.Text(value,size);
        text.SetResourceReference(TextBlock.ForegroundProperty,"ControlText");
        text.FontWeight=muted?FontWeights.Medium:FontWeights.SemiBold;
        text.Opacity=muted && !Accessibility.HighContrast ? .74 : 1;
        text.TextTrimming=TextTrimming.CharacterEllipsis;
        return text;
    }

    // Keep the sender's image/initial and the selected MayBi pet.
    internal static void TintAvatar(Grid avatar,bool history=false)
    {
        foreach(var plate in avatar.Children.OfType<Ellipse>())plate.SetResourceReference(Shape.FillProperty,history?"ControlBorder":"SelectionFill");
        foreach(var initial in avatar.Children.OfType<TextBlock>())initial.SetResourceReference(TextBlock.ForegroundProperty,history?"ControlText":"SelectionText");
    }

    internal static void Pill(Button button,bool primary=false)
    {
        button.Tag=new CornerRadius(16);
        button.MinHeight=button.Height=32;
        button.FontWeight=FontWeights.SemiBold;
        button.FontSize=12;
        button.Padding=new(13,0,13,0);
        button.Margin=new(0,0,6,0);
        button.SetResourceReference(Control.BackgroundProperty,primary?"Accent":"SelectionFill");
        button.SetResourceReference(Control.ForegroundProperty,primary?"AccentText":"SelectionText");
    }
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
        if(host.Children.OfType<Button>().FirstOrDefault() is {} bell)
        {
            bell.Content=Icons.Create("bell",17,MayFinderAppearance.Ink);
            bell.Padding=new(0);
        }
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

using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Controls;

namespace MayBi;

// Notification rows on the person's own desktop: the alert opens out of their island, a Windows
// toast lands in the corner when the route sends it there, and a muted alert says why in a chip.
public sealed partial class SettingsWindow
{
    // The card shows the alert enlarged; the pill in its corner switches to the true size on this screen.
    private bool notificationTrueScale;

    private FrameworkElement? NotificationCardScene(string id)
    {
        if(NotificationNotice(id,out string? reason) is not {} notice)return null;
        double height=CardDesktopHeight;
        double screen=notificationTrueScale?Math.Max(960,SystemParameters.PrimaryScreenWidth):840;
        var desk=CardDesktopScene(height,screen);desk.Height=height;
        desk.Notice=notice;
        if(reason!=null)desk.Decorate=(layer,_)=>Chip(layer,Localization.Text(reason));
        desk.Paint(Draft);
        var frame=Framed(desk);
        var scale=UI.CaptionButton(notificationTrueScale?"Enlarge":"Actual size",()=>{notificationTrueScale=!notificationTrueScale;if(NotificationCardScene(id) is {} next)appearancePreviewBody.Child=next;});
        scale.Content=new TextBlock{Text=Localization.Text(notificationTrueScale?"Enlarge":"Actual size"),FontSize=11.5,Foreground=Brushes.White};
        scale.Padding=new(11,4,11,5);scale.MinHeight=26;scale.Tag=new CornerRadius(12);
        scale.Background=UI.Brush("#99121418");scale.BorderBrush=UI.Brush("#33FFFFFF");scale.BorderThickness=new(.8);
        scale.HorizontalAlignment=HorizontalAlignment.Right;scale.VerticalAlignment=VerticalAlignment.Bottom;scale.Margin=new(0,0,14,14);
        AutomationProperties.SetAutomationId(scale,"notification-preview-scale");
        MayFinderAppearance.Preserve(scale);
        return new Grid{Tag=PanelSettingPreviewScene.CardBleed,Children={frame,scale}};
    }

    // The alert a notification row shows, and why it would not appear when it is switched off.
    private StudioNotice? NotificationNotice(string id,out string? reason)
    {
        reason=null;
        (string Kind,PreviewNotice Notice,string Label,string? File)? sample=id switch
        {
            "delivery" or "timer" or "soundTest" => ("timer",TimerNotice,"TIMER",null),
            "focus" => ("focus",FocusNotice,"FOCUS",null),
            "downloaded" or "watch" or "folder" or "defaultFolder" => ("downloads",DownloadNotice,"DOWNLOADS","Trip plan.pdf"),
            "updates" => ("updates",UpdateNotice,"UPDATE",null),
            "failures" => ("failure",FailureNotice,"MAYBI",null),
            "test" => ("test",TestNotice,"MAYBI",null),
            "externalPopup" or "externalText" or "externalQuiet" => ("external",MailNotice,"",null),
            _ => null
        };
        if(sample is not {} chosen)return null;
        var (kind,preview,label,file)=chosen;
        bool external=kind=="external";
        bool enabled=InternalNotifications.Enabled(Draft,kind)&&(kind!="downloads"||Draft.DownloadsEnabled);
        var route=InternalNotifications.Route(Draft.NotificationDelivery,false);
        // The example always shows where this alert lands on the chosen route; a chip says when it is switched off.
        bool island=route.Notch&&(!external||Draft.ExternalNotificationPopup),windows=route.Windows&&!external;
        reason=!enabled?(kind=="downloads"&&Draft.NotifyDownloads?"Folder watching is off":external?"Windows import is off":"This type of notification is off")
            :Draft.NotificationDelivery=="Off"?"Notifications are off"
            :external&&!island?"Island pop-ups are off":null;
        string source=Localization.Text(preview.Source);
        string detail=external&&!Draft.ExternalNotificationText?Localization.Text("Open the notification center to read it."):Localization.Text(preview.Body);
        return new StudioNotice(external?source.ToUpperInvariant():Localization.Text(label),Localization.Text(preview.Title),detail,
            island,windows,file==null?null:Localization.Text(file),external?source:null);
    }

    // A small glass label in the top corner for an alert that would not appear.
    private static void Chip(Canvas layer,string text)
    {
        var chip=new Border{CornerRadius=new(12),Padding=new(11,6,13,7),BorderThickness=new(1),BorderBrush=UI.Brush("#33FFFFFF"),
            Background=UI.Brush("#D0121418"),Child=new TextBlock{Text=text,FontSize=12,Foreground=System.Windows.Media.Brushes.White}};
        chip.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        Canvas.SetLeft(chip,layer.Width-chip.DesiredSize.Width-18);Canvas.SetTop(chip,84);
        layer.Children.Add(chip);
    }
}

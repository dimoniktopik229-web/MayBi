using System.Windows;
using System.Windows.Controls;

namespace MayBi;

// Notification rows on the person's own desktop: the alert opens out of their island, a Windows
// toast lands in the corner when the route sends it there, and a muted alert says why in a chip.
public sealed partial class SettingsWindow
{
    private FrameworkElement? NotificationCardScene(string id)
    {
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
        string? reason=!enabled?(kind=="downloads"&&Draft.NotifyDownloads?"Folder watching is off":external?"Windows import is off":"This type of notification is off")
            :Draft.NotificationDelivery=="Off"?"Notifications are off"
            :external&&!island?"Island pop-ups are off":null;
        string source=Localization.Text(preview.Source);
        string detail=external&&!Draft.ExternalNotificationText?Localization.Text("Open the notification center to read it."):Localization.Text(preview.Body);
        var notice=new StudioNotice(external?source.ToUpperInvariant():Localization.Text(label),Localization.Text(preview.Title),detail,
            island,windows,file==null?null:Localization.Text(file),external?source:null);

        double height=CardDesktopHeight;
        // A closer look than the overview: the alert is read at a glance, the desktop around it still yours.
        var desk=CardDesktopScene(height,960);desk.Height=height;
        desk.Notice=notice;
        if(reason!=null)desk.Decorate=(layer,_)=>Chip(layer,Localization.Text(reason));
        desk.Paint(Draft);
        return Framed(desk);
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

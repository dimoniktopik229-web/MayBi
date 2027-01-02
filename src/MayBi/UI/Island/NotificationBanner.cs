using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// A new alert grows out of the closed dock, or appears as its own card below it, and leaves on its own.
// Hovering keeps it and unfolds the whole message; clicking opens the sender or the full card.
public sealed partial class OverlayWindow
{
    private readonly DispatcherTimer bannerTimer=new(){Interval=TimeSpan.FromSeconds(6)};
    private bool bannerShowing,bannerTimerReady;
    private NoticeCard? banner;
    private NoticeCardWindow? noticeWindow;
    private readonly Canvas noticeStack=new();
    internal NoticeCardWindow? DiagnosticNoticeWindow=>DiagnosticRun?noticeWindow:null;
    internal bool NoticeBannerOpen=>bannerShowing && noticeShowing;
    private bool NoticeWindowOpen=>noticeWindow?.IsVisible==true;
    internal static double BannerSeconds(Settings s)=>Math.Clamp(s.NotificationSeconds,4,30);
    // Alerts that wait one after another are not announced on the one being shown.
    private int NoticesWaiting=>app.Settings.NoticeQueue=="Queue"?0:Math.Max(0,app.Notifications.Count-1);
    private bool BannerBlocked=>userHidden || expanded || peeking || fileDragActive || dockEditing || PeekInteractionActive || FeedbackVisible || assistantOpen || commandOpen;
    private void QueueNoticeBanner()
    {
        if(DiagnosticRun && !DiagnosticBanners)return;
        PromotePassingNotice();
        if(app.Notifications.Current==null || app.Notifications.CurrentDisplayed || BannerBlocked || NoticeHeld)return;
        Dispatcher.BeginInvoke(DispatcherPriority.Background,ShowNoticeBanner);
    }
    internal bool DiagnosticBanners { get; set; }
    internal void ShowNoticeBanner()
    {
        var notice=app.Notifications.Current;
        if(notice==null || app.Notifications.CurrentDisplayed || BannerBlocked || NoticeHeld)return;
        if(NoticeLook.Place(app.Settings,notice)==NoticeLook.Card && IsLoaded){ShowNoticeWindow(notice);return;}
        if(!bannerTimerReady){bannerTimerReady=true;bannerTimer.Tick+=(_,_)=>BannerTimeout();}
        HideNotice();noticeRevision=app.Notifications.CurrentRevision;
        StopHoverTimers();SetTucked(false);peeking=true;noticeShowing=true;bannerShowing=true;peekPanel.Visibility=Visibility.Collapsed;SyncAssistantVisibility();RefreshNoticeEdge();
        app.Notifications.MarkDisplayed();
        banner=CreateNoticeCard(notice,surface.Notch?IslandMockupStyle.Shoulder:0);
        banner.Root.MouseEnter+=(_,_)=>PauseBanner(true);banner.Root.MouseLeave+=(_,_)=>PauseBanner(false);
        PresentNoticeCard(banner.Root,banner.Width+(surface.Notch?2*IslandMockupStyle.Shoulder:0),0);
        RefreshNoticeStack();
        bannerTimer.Interval=TimeSpan.FromSeconds(BannerSeconds(app.Settings));StartBannerCountdown();
    }
    private NoticeCard CreateNoticeCard(InternalNotice notice,double side)
    {
        bool hideText=notice.Kind=="external" && !app.Settings.ExternalNotificationText;
        var card=new NoticeCard(notice,app.Settings.NoticeLook,hideText,NoticeButtons(notice),side,()=>CloseBanner(true));
        card.Waiting(NoticesWaiting);card.Activated+=()=>ActivateBanner(notice);
        return card;
    }
    private void ShowNoticeWindow(InternalNotice notice)
    {
        if(noticeWindow==null)
        {
            noticeWindow=new(this);noticeWindow.TimedOut+=()=>CloseBanner(true);
            noticeWindow.SizeChanged+=(_,_)=>PlaceNoticeWindow();
            surface.ContourChanged+=()=>{if(NoticeWindowOpen)PlaceNoticeWindow();};
            LocationChanged+=(_,_)=>{if(NoticeWindowOpen)PlaceNoticeWindow();};
        }
        app.Notifications.MarkDisplayed();
        noticeWindow.Present(CreateNoticeCard(notice,0),app.Notifications.CurrentRevision,BannerSeconds(app.Settings),NoticesWaiting);
        PlaceNoticeWindow();
    }
    private void PlaceNoticeWindow()
    {
        if(noticeWindow==null)return;
        var contour=surface.Contour.Bounds;bool below=app.Settings.DockEdge!="Bottom";
        if(contour.IsEmpty||!IsVisible)contour=new(0,0,ActualWidth,0);
        noticeWindow.Place(Left+contour.X+contour.Width/2,Top+(below?contour.Bottom:contour.Top),below);
    }
    // The next alerts show as edges under the island.
    private void RefreshNoticeStack()
    {
        int waiting=hintShown?Math.Max(0,app.ActionHints.Count-1):NoticesWaiting;
        banner?.Waiting(waiting);
        if(NoticeWindowOpen)noticeWindow!.Waiting(waiting);
        if(noticeStack.Parent==null){root.Children.Insert(0,noticeStack);surface.ContourChanged+=PlaceNoticeStack;}
        NoticeStack.Fill(noticeStack,(NoticeBannerOpen||hintShown)&&app.Settings.DockEdge!="Bottom"?waiting:0);PlaceNoticeStack();
    }
    private void PlaceNoticeStack()
    {
        if(noticeStack.Children.Count==0)return;
        var contour=surface.Contour.Bounds;if(contour.IsEmpty)return;
        double shoulder=surface.Notch?IslandMockupStyle.Shoulder:0;
        NoticeStack.Place(noticeStack,Math.Max(0,contour.Width-2*shoulder),contour.Height,contour.X+shoulder,contour.Y);
    }

    // At most two answers to an alert. Whatever has no action of its own can be opened or put away.
    private NoticeButton[] NoticeButtons(InternalNotice notice)
    {
        string subject=NoticeLook.Subject(notice);long revision=app.Notifications.CurrentRevision;
        NoticeButton Do(string caption,bool primary,Action? run=null)=>new(caption,()=>
        {
            if(revision!=app.Notifications.CurrentRevision)return;
            CloseBanner(true);
            if(run==null||DiagnosticRun)return;
            try{run();}catch(Exception ex){app.Store.Log(ex);app.Notify(Localization.Text("Could not do that"),ex.Message);}
        },primary);
        switch(notice.Kind)
        {
            case "external":
                // Windows gives other programs no way to answer from here, so "Reply" opens the chat itself.
                var read=Do("Mark as read",false,()=>{if(notice.ExternalIdentity is {} identity)ExternalNotificationDismiss.Try(identity,app.Settings.ExternalNotifications);});
                if(string.IsNullOrEmpty(notice.AppId))return[read];
                return[Do(NoticeLook.Messenger(notice)?"Reply":"Open",true,()=>ExternalAppLauncher.Open(notice.AppId)),read];
            case "timer":return[Do("5 more minutes",false,()=>app.TryStartNamedTimer(subject.Length==0?null:subject,300)),Do("Done",true)];
            case "focus":return[Do(subject=="break"?"Break":"Later",false),Do("Once more",true,app.StartFocusAgain)];
            case "event":return[Do("Remind me later",false,()=>app.EventReminders.Later(subject)),Do("Open",true,()=>OpenFeaturePage("calendar"))];
            case "event-complete" when app.Notifications.CanSnoozeCurrent:
                return[new("Remind me later",()=>{if(!app.Notifications.SnoozeCurrent(revision,15,DateTimeOffset.UtcNow))CloseBanner(true);},false),Do("Done",true)];
            case "downloads" when notice.Files is {Length:>0} files&&System.IO.File.Exists(files[0]):
                return[Do("Show in folder",false,()=>RevealNoticeFile(files[0])),Do("Open",true,()=>OpenNoticeFile(files[0]))];
            case "gif" when notice.Files is {Length:>0} files:return[Do("Folder",false,()=>RevealNoticeFile(files[0]))];
            case "updates":
                void Updates()=>app.ShowSettings("Updates");
                if(subject=="available")return[Do("What's new",false,Updates),Do("Install update",true,Updates)];
                return[Do("What's new",true,Updates)];
            case "smart-warning":
                switch(NoticeLook.Reason(notice))
                {
                    case "disk":return[Do("Later",false),Do("Free up space",true,()=>ShortcutService.Open(new(){Target="ms-settings:storagesense"}))];
                    case "ram":return[Do("Later",false),Do("Take a look",true,()=>app.MayFinder?.ShowPanel("widget-ram"))];
                    case "hung" when uint.TryParse(subject,out uint pid):return[Do("Close",false,()=>EndHungApp(pid,false)),Do("End this app",true,()=>EndHungApp(pid,true))];
                }
                return[Do("Hide",false)];
            case "failure":return[Do("Hide",false),new("See details",()=>ActivateBanner(notice),true)];
            default:return[];
        }
    }
    // "Close" asks the window as its own cross does; "End app" stops the process like the dock menu.
    private async void EndHungApp(uint pid,bool force)
    {
        try
        {
            await System.Threading.Tasks.Task.Run(()=>
            {
                var window=System.Linq.Enumerable.FirstOrDefault(DockWindowCatalog.Read(),w=>w.Pid==pid)??throw new InvalidOperationException(Localization.Text("This window is no longer available."));
                if(force)DockProcessTermination.End(window);else DockWindowCatalog.Close(window);
            });
        }
        catch(Exception ex){app.Store.Log(ex);app.Notify(Localization.Text("Could not end application"),ex is InvalidOperationException?Localization.Text(ex.Message):Localization.Text("Windows denied the request or the application is no longer available."));}
    }

    private static Button NoticeAction(string icon,string name,Action action,bool showLabel)
        =>NoticeAction(icon,name,action,showLabel?Localization.Text(name):null);

    private static Button NoticeAction(string icon,string name,Action action,string? caption=null)
    {
        var button=UI.CaptionButton(name,action);
        IslandNoticeStyle.Pill(button);
        button.ToolTip=Localization.Text(name);
        var glyph=NoticeActionIcon(icon);
        if(caption!=null)
        {
            var label=new TextBlock{Text=caption,Margin=new(6,0,0,0),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
            var row=new DockPanel();row.Children.Add(glyph);row.Children.Add(label);button.Content=row;
        }
        else {button.Content=glyph;button.Padding=new(0);button.Width=32;}
        return button;
    }

    private static FrameworkElement NoticeActionIcon(string icon)
    {
        var glyph=Icons.Create(icon,16);
        // Icons.Create emits either a filled path or an outlined viewbox.
        if(glyph is System.Windows.Shapes.Path filled)
            filled.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,"SelectionText");
        else if(glyph is Viewbox {Child: Canvas canvas})
            foreach(var child in canvas.Children)
                if(child is System.Windows.Shapes.Path stroke)stroke.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"SelectionText");
        return glyph;
    }
    private void OpenNoticeFile(string path)
    {
        if(DiagnosticRun||!System.IO.File.Exists(path))return;
        try{ShortcutService.Open(new Shortcut{Name=System.IO.Path.GetFileName(path),Target=path});}
        catch(Exception ex){app.Store.Log(ex);app.Notify(Localization.Text("Could not open item"),ex.Message);}
    }
    private void RevealNoticeFile(string path)
    {
        try
        {
            if(DiagnosticRun||!System.IO.File.Exists(path))return;
            if(!ExplorerLaunch.TryRevealConfiguredItem(path))throw new System.IO.IOException(Localization.Text("Could not show file"));
        }
        catch(Exception ex){app.Store.Log(ex);app.Notify(Localization.Text("Could not show file"),ex.Message);}
    }
    private void StartBannerCountdown(){bannerTimer.Stop();bannerTimer.Start();}
    private void PauseBanner(bool hovering)
    {
        if(!NoticeBannerOpen)return;
        if(hovering)bannerTimer.Stop();else StartBannerCountdown();
    }
    private void BannerTimeout()
    {
        bannerTimer.Stop();if(!NoticeBannerOpen)return;
        if(PointerInside()){StartBannerCountdown();return;}
        CloseBanner(true);
    }
    // The alert stays in the notification center; the queue moves on to the next banner.
    private void CloseBanner(bool showNext)
    {
        bannerTimer.Stop();
        if(NoticeWindowOpen){noticeWindow!.Dismiss();app.Notifications.Dismiss();}
        else if(NoticeBannerOpen){Collapse();app.Notifications.Dismiss();}
        if(showNext)Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{if(!noticeShowing)QueueNoticeBanner();}));
    }
    private void ActivateBanner(InternalNotice notice)
    {
        if(notice.Kind=="external" && ExternalAppLauncher.Open(notice.AppId)){CloseBanner(true);return;}
        bannerTimer.Stop();bannerShowing=false;noticeWindow?.Dismiss();Collapse();OpenNotice(true);
    }
}

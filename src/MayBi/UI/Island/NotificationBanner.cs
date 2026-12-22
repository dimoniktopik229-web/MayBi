using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// A new alert grows out of the closed dock as one short line (icon, source, title) and folds back
// on its own. Hovering keeps it and unfolds the text and a few icon actions; clicking opens the
// sender or the full card.
public sealed partial class OverlayWindow
{
    private readonly DispatcherTimer bannerTimer=new(){Interval=TimeSpan.FromSeconds(6)};
    private bool bannerShowing,bannerTimerReady;
    internal bool NoticeBannerOpen=>bannerShowing && noticeShowing;
    internal static double BannerSeconds(Settings s)=>Math.Clamp(s.NotificationSeconds,4,12);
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
        if(!bannerTimerReady){bannerTimerReady=true;bannerTimer.Tick+=(_,_)=>BannerTimeout();}
        HideNotice();noticeRevision=app.Notifications.CurrentRevision;
        StopHoverTimers();SetTucked(false);peeking=true;noticeShowing=true;bannerShowing=true;peekPanel.Visibility=Visibility.Collapsed;SyncAssistantVisibility();RefreshNoticeEdge();
        app.Notifications.MarkDisplayed();
        bool hideText=notice.Kind=="external" && !app.Settings.ExternalNotificationText;
        double width=Math.Max(260,PeekSurfaceWidth);
        var row=new DockPanel();
        row.Children.Add(NoticeGlyph(notice,28));
        AddNoticeRepeats(row);
        var senderName=IslandNoticeStyle.Text(NotificationCenterText.Kind(notice),11.5,true);
        senderName.TextWrapping=TextWrapping.NoWrap;senderName.MaxWidth=width*.25;senderName.Margin=new(0,0,9,0);
        row.Children.Add(senderName);
        var headline=IslandNoticeStyle.Text(notice.Title,13);
        headline.TextWrapping=TextWrapping.NoWrap;row.Children.Add(headline);
        var more=new StackPanel{Visibility=Visibility.Collapsed,Margin=new(0,4,0,4)};
        string line=hideText?Localization.Text("New notification"):notice.Detail;
        if(line.Length>0)
        {
            var body=IslandNoticeStyle.Text(line,12.5,true);body.Margin=new(38,0,4,0);
            body.LineHeight=18*Accessibility.TextScale;body.MaxHeight=body.LineHeight*3;
            more.Children.Add(body);
        }
        var actions=new DockPanel{Margin=new(0,9,0,0)};
        var left=new WrapPanel{ItemHeight=36};
        void Right(Button button){DockPanel.SetDock(button,Dock.Right);actions.Children.Add(button);}
        Right(NoticeAction("x","Dismiss",()=>CloseBanner(true)));
        Right(NoticeAction("bell","View all notifications",()=>{CloseBanner(false);OpenNotificationCenter();}));
        actions.Children.Add(left);
        if(notice.Kind=="external"&&!string.IsNullOrEmpty(notice.AppId))left.Children.Add(NoticeAction("link","Open app",()=>ActivateBanner(notice),true));
        else if(notice.Files?.Length>0&&System.IO.File.Exists(notice.Files[0]))
        {
            string path=notice.Files[0];
            left.Children.Add(NoticeAction("file-text","Open downloaded file",()=>{if(!DiagnosticRun){OpenNoticeFile(path);CloseBanner(true);}},true));
            left.Children.Add(NoticeAction("folder","Show in folder",()=>{if(!DiagnosticRun){RevealNoticeFile(path);CloseBanner(true);}}));
        }
        else left.Children.Add(NoticeAction("chevron-right","Open details",()=>ActivateBanner(notice),true));
        more.Children.Add(actions);
        var content=new StackPanel();content.Children.Add(row);content.Children.Add(more);
        var hit=IslandNoticeStyle.Card(content,new(7,6,10,6));hit.Cursor=Cursors.Hand;
        System.Windows.Automation.AutomationProperties.SetName(hit,NotificationCenterText.Kind(notice)+": "+notice.Title);
        hit.MouseLeftButtonUp+=(_,e)=>{if(e.OriginalSource is DependencyObject source && IsInside(source,actions))return;e.Handled=true;ActivateBanner(notice);};
        hit.MouseEnter+=(_,_)=>{PauseBanner(true);ExpandBanner(more,hit,true);};hit.MouseLeave+=(_,_)=>{PauseBanner(false);ExpandBanner(more,hit,false);};
        PresentNoticeCard(hit,width);
        bannerTimer.Interval=TimeSpan.FromSeconds(BannerSeconds(app.Settings));StartBannerCountdown();
    }
    private void ExpandBanner(FrameworkElement more,FrameworkElement hit,bool open)
    {
        if(!NoticeBannerOpen||noticeCard!=hit)return;
        more.Visibility=open?Visibility.Visible:Visibility.Collapsed;
        if(open&&Motion.Enabled)Motion.Fade(more,1,160);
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
    private static bool IsInside(DependencyObject source,DependencyObject ancestor)
    {for(var node=source;node!=null;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node))if(node==ancestor)return true;return false;}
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
        if(NoticeBannerOpen){Collapse();app.Notifications.Dismiss();}
        if(showNext)Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{if(!noticeShowing)QueueNoticeBanner();}));
    }
    private void ActivateBanner(InternalNotice notice)
    {
        if(notice.Kind=="external" && ExternalAppLauncher.Open(notice.AppId)){CloseBanner(true);return;}
        bannerTimer.Stop();bannerShowing=false;Collapse();OpenNotice(true);
    }
}

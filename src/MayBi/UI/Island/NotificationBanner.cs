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
        if(app.Notifications.Current==null || app.Notifications.CurrentDisplayed || BannerBlocked)return;
        Dispatcher.BeginInvoke(DispatcherPriority.Background,ShowNoticeBanner);
    }
    internal bool DiagnosticBanners { get; set; }
    internal void ShowNoticeBanner()
    {
        var notice=app.Notifications.Current;
        if(notice==null || app.Notifications.CurrentDisplayed || BannerBlocked)return;
        if(!bannerTimerReady){bannerTimerReady=true;bannerTimer.Tick+=(_,_)=>BannerTimeout();}
        HideNotice();noticeRevision=app.Notifications.CurrentRevision;
        StopHoverTimers();SetTucked(false);peeking=true;noticeShowing=true;bannerShowing=true;peekPanel.Visibility=Visibility.Collapsed;SyncAssistantVisibility();RefreshNoticeEdge();
        app.Notifications.MarkDisplayed();
        bool hideText=notice.Kind=="external" && !app.Settings.ExternalNotificationText;
        var row=new DockPanel{Height=26};
        var glyph=NoticeAvatar.Create(notice,24);glyph.Margin=new(0,0,10,0);glyph.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(glyph);
        int repeatCount=app.Notifications.CurrentRepeatCount;
        noticeRepeats=UI.Text(repeatCount>1?$"×{repeatCount}":"",10,UI.Muted);noticeRepeats.Margin=new(8,0,0,0);noticeRepeats.VerticalAlignment=VerticalAlignment.Center;noticeRepeats.Visibility=repeatCount>1?Visibility.Visible:Visibility.Collapsed;
        DockPanel.SetDock(noticeRepeats,Dock.Right);row.Children.Add(noticeRepeats);
        var headline=UI.Text("",12.5);headline.TextWrapping=TextWrapping.NoWrap;headline.TextTrimming=TextTrimming.CharacterEllipsis;headline.VerticalAlignment=VerticalAlignment.Center;
        headline.Inlines.Add(new System.Windows.Documents.Run(NotificationCenterText.Kind(notice)+Localization.Text("  ·  ")){Foreground=UI.Muted});
        headline.Inlines.Add(new System.Windows.Documents.Run(notice.Title){FontWeight=FontWeights.SemiBold});
        row.Children.Add(headline);
        var more=new StackPanel{Visibility=Visibility.Collapsed,Margin=new(34,2,0,0)};
        string line=hideText?Localization.Text("New notification"):notice.Detail;
        if(line.Length>0){var body=UI.Text(line,11.5,UI.Muted);body.TextTrimming=TextTrimming.CharacterEllipsis;body.LineHeight=16;body.MaxHeight=48;more.Children.Add(body);}
        var actions=new DockPanel{Margin=new(-6,4,0,0),LastChildFill=false};
        void Add(Button button,Dock side){DockPanel.SetDock(button,side);actions.Children.Add(button);}
        Add(NoticeAction("x","Dismiss",()=>CloseBanner(true)),Dock.Right);
        Add(NoticeAction("bell","View all notifications",()=>{CloseBanner(false);OpenNotificationCenter();}),Dock.Right);
        if(notice.Kind=="external"&&!string.IsNullOrEmpty(notice.AppId))Add(NoticeAction("link","Open app",()=>ActivateBanner(notice)),Dock.Left);
        else if(notice.Files?.Length>0&&System.IO.File.Exists(notice.Files[0]))
        {
            string path=notice.Files[0];
            Add(NoticeAction("file-text","Open downloaded file",()=>{if(!DiagnosticRun){OpenNoticeFile(path);CloseBanner(true);}}),Dock.Left);
            Add(NoticeAction("folder","Show in folder",()=>{if(!DiagnosticRun){RevealNoticeFile(path);CloseBanner(true);}}),Dock.Left);
        }
        else Add(NoticeAction("chevron-right","Open details",()=>ActivateBanner(notice)),Dock.Left);
        more.Children.Add(actions);
        var content=new StackPanel();content.Children.Add(row);content.Children.Add(more);
        var hit=new Border{Child=content,Background=Brushes.Transparent,Cursor=Cursors.Hand,Padding=new(2,0,2,0)};
        System.Windows.Automation.AutomationProperties.SetName(hit,NotificationCenterText.Kind(notice)+": "+notice.Title);
        hit.MouseLeftButtonUp+=(_,e)=>{if(e.OriginalSource is DependencyObject source && IsInside(source,actions))return;e.Handled=true;ActivateBanner(notice);};
        hit.MouseEnter+=(_,_)=>{PauseBanner(true);ExpandBanner(more,hit,true);};hit.MouseLeave+=(_,_)=>{PauseBanner(false);ExpandBanner(more,hit,false);};
        var screen=Native.ChooseScreen(app.Settings);double scale=Native.Scale(screen);
        // Banners use the hover width from Position & size.
        double width=Math.Max(260,PeekSurfaceWidth);
        double inset=surface.Notch?30:18;
        noticeCard=new(){Child=hit,Width=width-inset*2,Margin=new(0,surface.Notch?10:9,0,0),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Center};
        visuals.Children.Add(noticeCard);compact.IsHitTestVisible=false;compact.Opacity=0;Show();Dimensions();
        hit.Measure(new Size(noticeCard.Width,double.PositiveInfinity));
        motion.Go(surface,IslandSurface.SurfaceWidthProperty,width,app.Settings.AnimationMs);
        motion.Go(surface,IslandSurface.SurfaceHeightProperty,BannerHeight(hit),app.Settings.AnimationMs);
        ControlFeedback.Notice(noticeCard,app.Settings.NotificationAnimation);
        bannerTimer.Interval=TimeSpan.FromSeconds(BannerSeconds(app.Settings));StartBannerCountdown();
    }
    private double BannerHeight(FrameworkElement content)=>content.DesiredSize.Height+(surface.Notch?20:18);
    private void ExpandBanner(FrameworkElement more,FrameworkElement hit,bool open)
    {
        if(!NoticeBannerOpen||noticeCard==null)return;
        more.Visibility=open?Visibility.Visible:Visibility.Collapsed;
        hit.Measure(new Size(noticeCard.Width,double.PositiveInfinity));
        motion.Go(surface,IslandSurface.SurfaceHeightProperty,BannerHeight(hit),app.Settings.AnimationMs);
        if(open&&Motion.Enabled)Motion.Fade(more,1,160);
    }
    // One style for every island notice action: a small round icon button with a tooltip.
    private static Button NoticeAction(string icon,string name,Action action)
    {
        var button=Icons.Button(icon,name,action,false,30);System.Windows.Automation.AutomationProperties.SetAutomationId(button,name);
        button.Content=Icons.Create(icon,15);button.Padding=new(0);button.Margin=new(0,0,2,0);button.Background=Brushes.Transparent;button.BorderThickness=new(0);
        return button;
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

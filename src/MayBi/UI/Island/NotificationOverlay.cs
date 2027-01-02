using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;
public sealed partial class OverlayWindow
{
    private Border? noticeCard;
    private bool noticeShowing;
    private long noticeRevision;
    private Border? noticeEdge;
    private TextBlock? noticeQueue;
    private TextBlock? noticeRepeats;
    private Button? noticeNext;
    private void RefreshNoticeEdge()
    {
        if(noticeEdge==null){noticeEdge=new(){Width=20,Height=3,CornerRadius=new(1.5),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false};visuals.Children.Add(noticeEdge);}
        // A short accent line under the closed dock means unread alerts are waiting in the center.
        noticeEdge.Background=ThemePalette.LiveAccentBrush(ThemeSurface.Island, app.Settings);
        noticeEdge.Margin=new(0,app.Settings.Height-4,0,0);
        bool waiting=app.Notifications.Current!=null || app.Notifications.Unread>0;
        noticeEdge.Visibility=waiting && !expanded && !peeking && !ProgressStripVisible?Visibility.Visible:Visibility.Collapsed;
    }
    internal bool ManuallyHidden=>userHidden;
    internal bool NotificationBusy=>NoticeHeld || expanded || peeking || FeedbackVisible || fileDragActive || PeekInteractionActive || NoticeWindowOpen || PointerInside();
    internal void RefreshNotice()
    {
        if(!IsLoaded)return;
        RefreshNoticeEdge();
        if(noticeQueue!=null)noticeQueue.Text=app.Notifications.Count>1?app.Notifications.Count+Localization.Text(" queued"):"";
        if(noticeRepeats!=null)
        {
            int repeats=app.Notifications.CurrentRepeatCount;
            noticeRepeats.Text=repeats>1?$"×{repeats}":"";
            noticeRepeats.Visibility=repeats>1?Visibility.Visible:Visibility.Collapsed;
        }
        if(noticeNext!=null){noticeNext.IsEnabled=app.Notifications.Count>1;noticeNext.Visibility=noticeNext.IsEnabled?Visibility.Visible:Visibility.Collapsed;}
        UpdateBellBadges();
        // When the head is removed outside this card, its actions must not
        // continue operating on whatever notice follows it in the queue.
        if(noticeShowing && !hintShown && noticeRevision!=app.Notifications.CurrentRevision)Collapse();
        if(NoticeWindowOpen && noticeWindow!.Revision!=app.Notifications.CurrentRevision)noticeWindow.Dismiss();
        if(NoticeBannerOpen||NoticeWindowOpen||hintShown)RefreshNoticeStack();
        QueueNoticeBanner();
        // Never replace controls under a pointer, keyboard editor, or active drag.
        app.PublishUpdate(RuntimeChange.Clock);
    }
    private void HideNotice()
    {
        ForgetHintCard();noticeShowing=false;noticeRevision=0;bannerShowing=false;bannerTimer.Stop();surface.Reading=false;
        if(noticeCard!=null)visuals.Children.Remove(noticeCard);
        noticeCard=null;banner=null;noticeStack.Children.Clear();noticeQueue=null;noticeRepeats=null;noticeNext=null;
    }

    private void AddNoticeRepeats(DockPanel header)
    {
        int count=app.Notifications.CurrentRepeatCount;
        noticeRepeats=IslandNoticeStyle.Text(count>1?$"×{count}":"",11,true);
        noticeRepeats.Margin=new(8,0,0,0);
        noticeRepeats.Visibility=count>1?Visibility.Visible:Visibility.Collapsed;
        DockPanel.SetDock(noticeRepeats,Dock.Right);header.Children.Add(noticeRepeats);
    }

    // Without a gap the card is the whole island: its light reaches the edges and the contour cuts it.
    private void PresentNoticeCard(Border card,double width,double gap=8)
    {
        card.Width=gap>0?width-2*(gap+(surface.Notch?IslandMockupStyle.Shoulder:0)):width;
        card.Margin=new(0,gap,0,gap);
        card.VerticalAlignment=VerticalAlignment.Top;
        card.HorizontalAlignment=HorizontalAlignment.Center;
        noticeCard=card;
        // No plate inside the island: a second, darker card with a grey rim read as a black box.
        if(gap>0&&!Accessibility.HighContrast)card.Background=Brushes.Transparent;
        surface.Reading=true;
        visuals.Children.Add(card);compact.IsHitTestVisible=false;compact.Opacity=0;Show();Dimensions();
        motion.Go(surface,IslandSurface.SurfaceWidthProperty,width,app.Settings.AnimationMs);
        // Refit when hover, queue controls or scaled text change the number of lines.
        card.Measure(new Size(card.Width,double.PositiveInfinity));
        double height=card.DesiredSize.Height;
        motion.Go(surface,IslandSurface.SurfaceHeightProperty,height,app.Settings.AnimationMs);
        card.SizeChanged+=(_,e)=>
        {
            double next=e.NewSize.Height+2*gap;
            if(card!=noticeCard||!e.HeightChanged||Math.Abs(next-height)<.5)return;
            height=next;
            motion.Go(surface,IslandSurface.SurfaceHeightProperty,height,app.Settings.AnimationMs);
        };
        ControlFeedback.Notice(card,app.Settings.NotificationAnimation);
    }

    internal void OpenNotice(bool requested=false)
    {
        // An open notification center already lists new alerts; never replace it with a popup.
        if(bannerShowing && !requested)return;
        PromotePassingNotice();if(!requested&&NoticeHeld)return;
        var notice=app.Notifications.Current;
        if(requested && expanded)Collapse();
        if(notice==null || userHidden || expanded || fileDragActive || PeekInteractionActive || FeedbackVisible)return;
        if(peeking && !noticeShowing)return;
        HideNotice();noticeRevision=app.Notifications.CurrentRevision;
        StopHoverTimers();SetTucked(false);peeking=true;noticeShowing=true;RefreshNoticeEdge();peekPanel.Visibility=Visibility.Collapsed;SyncAssistantVisibility();
        app.Notifications.MarkDisplayed();
        var content=new StackPanel();
        var header=new DockPanel();
        header.Children.Add(NoticeGlyph(notice,38));
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var meta=new DockPanel();
        noticeQueue=IslandNoticeStyle.Text(app.Notifications.Count>1?app.Notifications.Count+Localization.Text(" queued"):"",11,true);
        noticeQueue.Margin=new(8,0,0,0);DockPanel.SetDock(noticeQueue,Dock.Right);meta.Children.Add(noticeQueue);
        AddNoticeRepeats(meta);
        var kind=IslandNoticeStyle.Text(NotificationCenterText.Kind(notice),11.5,true);
        kind.TextWrapping=TextWrapping.NoWrap;meta.Children.Add(kind);words.Children.Add(meta);
        var noticeTitle=IslandNoticeStyle.Text(notice.Title,15);noticeTitle.Margin=new(0,2,0,0);words.Children.Add(noticeTitle);
        header.Children.Add(words);content.Children.Add(header);
        // Message text from other apps can be private; the setting keeps it off the screen edge.
        bool hideText=notice.Kind=="external" && !app.Settings.ExternalNotificationText;
        if(hideText||notice.Detail.Length>0)
        {
            var detail=IslandNoticeStyle.Text(hideText?Localization.Text("Open the notification center to read it."):notice.Detail,13,true);
            detail.LineHeight=19*Accessibility.TextScale;detail.Margin=new(0,10,0,0);content.Children.Add(detail);
        }
        // One toolbar: what you can do with this notice on the left, queue and dismissal on the right.
        var toolbar=new DockPanel{Margin=new(0,9,-6,-3)};
        void Right(Button button){button.VerticalAlignment=VerticalAlignment.Top;button.Margin=new(0,3,6,3);DockPanel.SetDock(button,Dock.Right);toolbar.Children.Add(button);}
        var left=new WrapPanel{ItemHeight=38};
        Right(NoticeAction("x","Dismiss",()=>{Collapse();app.Notifications.Dismiss();}));
        Right(NoticeAction("bell","View all",()=>{Collapse();app.Notifications.Clear();OpenNotificationCenter();}));
        if(app.Notifications.Count>1)Right(NoticeAction("trash","Clear all",()=>{Collapse();app.Notifications.Clear();}));
        noticeNext=NoticeAction("next","Next",()=>{Collapse();app.Notifications.Dismiss();OpenNotice(true);});noticeNext.IsEnabled=app.Notifications.Count>1;noticeNext.Visibility=noticeNext.IsEnabled?Visibility.Visible:Visibility.Collapsed;Right(noticeNext);
        toolbar.Children.Add(left);
        if(notice.Kind=="updates")
        {
            var open=UI.CaptionButton("Open Updates",()=>{Collapse();app.Notifications.Dismiss();app.ShowSettings("Updates");});
            IslandNoticeStyle.Pill(open,true);left.Children.Add(open);
        }
        string[] paths=(notice.Files??Array.Empty<string>()).Where(File.Exists).Take(40).ToArray();
        if(paths.Length>0)
        {
            var row=new DockPanel{Margin=new(0,8,0,0)};var image=new Image{Width=32,Height=32,Margin=new(0,0,10,0)};row.Children.Add(image);_=LoadShelfThumbnail(paths[0],image);
            string filename=Path.GetFileName(paths[0])+(paths.Length>1?$" +{paths.Length-1}":"");
            var drag=UI.Button(filename,()=>{});IslandNoticeStyle.Pill(drag);
            drag.Content=new TextBlock{Text=filename,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis};
            drag.ToolTip=Localization.Text("Drag original files · use Show in folder or Add to shelf with keyboard");row.Children.Add(drag);content.Children.Add(row);
            Point? down=null;drag.PreviewMouseLeftButtonDown+=(_,e)=>down=e.GetPosition(drag);
            drag.PreviewMouseMove+=(_,e)=>
            {
                if(down==null || e.LeftButton!=MouseButtonState.Pressed)return;var delta=e.GetPosition(drag)-down.Value;
                if(Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance && Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
                down=null;e.Handled=true;fileDragActive=true;peekSuppressClick=true;
                try{DragDrop.DoDragDrop(drag,new DataObject(DataFormats.FileDrop,paths.Where(File.Exists).ToArray()),DragDropEffects.Copy|DragDropEffects.Link);}
                finally{fileDragActive=false;down=null;}
            };
            drag.PreviewMouseLeftButtonUp+=(_,e)=>{down=null;e.Handled=true;};
            left.Children.Add(NoticeAction("file-text",paths.Length==1?"Open downloaded file":"Open first downloaded file",()=>OpenNoticeFile(paths[0])));
            left.Children.Add(NoticeAction("folder","Show in folder",()=>RevealNoticeFile(paths[0])));
            left.Children.Add(NoticeAction("paperclip","Add to shelf",()=>{try{app.Productivity.AddFiles(paths.Where(File.Exists));}catch(Exception ex){app.Store.Log(ex);app.Notify(Localization.Text("Could not stage files"),ex.Message);}}));
            if(notice.Kind=="downloads"&&paths.Length==1&&Path.GetExtension(paths[0]).Equals(".zip",StringComparison.OrdinalIgnoreCase))
                left.Children.Add(NoticeAction("save-file","Extract ZIP…",()=>ExtractDownloadZip(paths[0])));
        }
        else if(notice.Kind=="downloads"&&notice.Files!=null)content.Children.Add(IslandNoticeStyle.Text(Localization.Text("These files are no longer available."),11,true));
        if(notice.Kind=="external" && !string.IsNullOrEmpty(notice.AppId))left.Children.Add(NoticeAction("link","Open app",()=>{Collapse();app.Notifications.Dismiss();ExternalAppLauncher.Open(notice.AppId);},true));
        if(app.Notifications.CanSnoozeCurrent)
        {
            long revision=noticeRevision;
            foreach(int minutes in new[]{15,30})
            {
                var remind=NoticeAction("timer",Localization.Format("Remind in {0} min",minutes),()=>{if(app.Notifications.SnoozeCurrent(revision,minutes,DateTimeOffset.UtcNow))Collapse();},minutes.ToString());
                remind.Padding=new(10,0,10,0);left.Children.Add(remind);
            }
        }
        content.Children.Add(toolbar);
        var screen=Native.ChooseScreen(app.Settings);double scale=Native.Scale(screen);
        double width=Math.Max(260,PeekSurfaceWidth);
        var viewport=new ScrollViewer{Content=content,MaxHeight=Math.Max(100,Math.Min(HostHeight,screen.WorkingArea.Height/scale-16)-48),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        PresentNoticeCard(IslandNoticeStyle.Card(viewport,new(16,14,16,14)),width);
    }

    private async void ExtractDownloadZip(string path)
    {
        if(DiagnosticRun||!File.Exists(path))return;
        Collapse();
        try
        {
            var archive=await System.Threading.Tasks.Task.Run(()=>DownloadArchive.Preview(path));
            var picker=new Microsoft.Win32.OpenFolderDialog{Title=Localization.Text("Choose the parent folder for extracted files"),InitialDirectory=Path.GetDirectoryName(path)??""};
            if(picker.ShowDialog()!=true)return;
            string parent=picker.FolderName;
            string destination=DownloadArchive.Destination(path,parent);
            string summary=Localization.Format("Extract {0}\nFiles: {1} · {2:0.0} MiB\nTo a new folder: {3}",Path.GetFileName(path),archive.Entries,archive.UnpackedBytes/1048576d,destination);
            if(MessageBox.Show(summary,Localization.Text("Extract ZIP…"),MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
            string output=await System.Threading.Tasks.Task.Run(()=>DownloadArchive.ExtractCopy(path,parent,archive));
            app.Inform(Localization.Text("ZIP extracted"),output);
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.ComponentModel.Win32Exception)
        {app.Store.Log(ex);app.Notify(Localization.Text("Could not extract ZIP"),ex.Message);}
    }
    internal static FrameworkElement NoticeGlyph(InternalNotice notice,double size)
    {
        var avatar=NoticeAvatar.Create(notice,size);
        if(avatar is Grid grid)IslandNoticeStyle.TintAvatar(grid);
        avatar.VerticalAlignment=VerticalAlignment.Center;
        avatar.Margin=new(0,0,10,0);
        return avatar;
    }
}

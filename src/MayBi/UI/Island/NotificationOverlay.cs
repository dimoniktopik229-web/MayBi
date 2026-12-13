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
        if(noticeEdge==null){noticeEdge=new(){Width=18,Height=2,CornerRadius=new(1),Background=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false};visuals.Children.Add(noticeEdge);}
        // A short accent line under the closed dock means unread alerts are waiting in the center.
        noticeEdge.Width=20;noticeEdge.Height=3;noticeEdge.CornerRadius=new(1.5);noticeEdge.Background=ThemePalette.LiveAccentBrush(ThemeSurface.Island, app.Settings);
        noticeEdge.Margin=new(0,app.Settings.Height-4,0,0);
        bool waiting=app.Notifications.Current!=null || app.Notifications.Unread>0;
        noticeEdge.Visibility=waiting && !expanded && !peeking && !ProgressStripVisible?Visibility.Visible:Visibility.Collapsed;
    }
    internal bool ManuallyHidden=>userHidden;
    internal bool NotificationBusy=>expanded || peeking || FeedbackVisible || fileDragActive || PeekInteractionActive || PointerInside();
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
        if(noticeShowing && noticeRevision!=app.Notifications.CurrentRevision)Collapse();
        QueueNoticeBanner();
        // Never replace controls under a pointer, keyboard editor, or active drag.
        app.PublishUpdate(RuntimeChange.Clock);
    }
    private void HideNotice()
    {
        noticeShowing=false;noticeRevision=0;bannerShowing=false;bannerTimer.Stop();
        if(noticeCard!=null)visuals.Children.Remove(noticeCard);
        noticeCard=null;noticeQueue=null;noticeRepeats=null;noticeNext=null;
    }
    internal void OpenNotice(bool requested=false)
    {
        // An open notification center already lists new alerts; never replace it with a popup.
        if(bannerShowing && !requested)return;
        var notice=app.Notifications.Current;
        if(requested && expanded)Collapse();
        if(notice==null || userHidden || expanded || fileDragActive || PeekInteractionActive || FeedbackVisible)return;
        if(peeking && !noticeShowing)return;
        HideNotice();noticeRevision=app.Notifications.CurrentRevision;
        StopHoverTimers();SetTucked(false);peeking=true;noticeShowing=true;RefreshNoticeEdge();peekPanel.Visibility=Visibility.Collapsed;SyncAssistantVisibility();
        app.Notifications.MarkDisplayed();
        var content=new StackPanel();
        var header=new DockPanel{Margin=new(0,0,0,8)};
        noticeQueue=UI.Text(app.Notifications.Count>1?app.Notifications.Count+Localization.Text(" queued"):"",10,UI.Muted);noticeQueue.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(noticeQueue,Dock.Right);header.Children.Add(noticeQueue);
        int repeatCount=app.Notifications.CurrentRepeatCount;
        noticeRepeats=UI.Text(repeatCount>1?$"×{repeatCount}":"",10,UI.Muted);noticeRepeats.Margin=new(8,0,0,0);noticeRepeats.VerticalAlignment=VerticalAlignment.Center;noticeRepeats.Visibility=repeatCount>1?Visibility.Visible:Visibility.Collapsed;DockPanel.SetDock(noticeRepeats,Dock.Right);header.Children.Add(noticeRepeats);
        var icon=NoticeAvatar.Create(notice,24);icon.Margin=new(0,0,10,0);icon.VerticalAlignment=VerticalAlignment.Center;header.Children.Add(icon);
        var kind=UI.Text(NotificationCenterText.Kind(notice),11,UI.Muted);kind.FontWeight=FontWeights.Medium;kind.VerticalAlignment=VerticalAlignment.Center;kind.TextWrapping=TextWrapping.NoWrap;kind.TextTrimming=TextTrimming.CharacterEllipsis;header.Children.Add(kind);content.Children.Add(header);
        var noticeTitle=UI.Heading(notice.Title,14);noticeTitle.FontWeight=FontWeights.SemiBold;noticeTitle.Margin=new(0,0,0,3);content.Children.Add(noticeTitle);
        // Message text from other apps can be private; the setting keeps it off the screen edge.
        bool hideText=notice.Kind=="external" && !app.Settings.ExternalNotificationText;
        var detail=UI.Text(hideText?Localization.Text("Open the notification center to read it."):notice.Detail,12,UI.Muted);detail.LineHeight=17;content.Children.Add(detail);
        // One toolbar: what you can do with this notice on the left, queue and dismissal on the right.
        var toolbar=new DockPanel{Margin=new(-6,8,-4,0),LastChildFill=false};
        void Right(Button button){DockPanel.SetDock(button,Dock.Right);toolbar.Children.Add(button);}
        var left=new WrapPanel();DockPanel.SetDock(left,Dock.Left);
        Right(NoticeAction("x","Dismiss",()=>{Collapse();app.Notifications.Dismiss();}));
        Right(NoticeAction("bell","View all",()=>{Collapse();app.Notifications.Clear();OpenNotificationCenter();}));
        if(app.Notifications.Count>1)Right(NoticeAction("trash","Clear all",()=>{Collapse();app.Notifications.Clear();}));
        noticeNext=NoticeAction("next","Next",()=>{Collapse();app.Notifications.Dismiss();OpenNotice(true);});noticeNext.IsEnabled=app.Notifications.Count>1;noticeNext.Visibility=noticeNext.IsEnabled?Visibility.Visible:Visibility.Collapsed;Right(noticeNext);
        toolbar.Children.Add(left);
        if(notice.Kind=="updates"){var open=UI.Button(Localization.Text("Open Updates"),()=>{Collapse();app.Notifications.Dismiss();app.ShowSettings("Updates");},true);open.Margin=new(6,0,6,0);open.Padding=new(12,4,12,4);System.Windows.Automation.AutomationProperties.SetAutomationId(open,"Open Updates");left.Children.Add(open);}
        string[] paths=(notice.Files??Array.Empty<string>()).Where(File.Exists).Take(40).ToArray();
        if(paths.Length>0)
        {
            var row=new DockPanel{Margin=new(0,8,0,0)};var image=new Image{Width=32,Height=32,Margin=new(0,0,10,0)};row.Children.Add(image);_=LoadShelfThumbnail(paths[0],image);
            var drag=UI.Button(Path.GetFileName(paths[0])+(paths.Length>1?$" +{paths.Length-1}":""),()=>{});drag.Content=new TextBlock{Text=Path.GetFileName(paths[0])+(paths.Length>1?$" +{paths.Length-1}":""),TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis};drag.ToolTip=Localization.Text("Drag original files · use Show in folder or Add to shelf with keyboard");row.Children.Add(drag);content.Children.Add(row);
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
        else if(notice.Kind=="downloads"&&notice.Files!=null)content.Children.Add(UI.Text(Localization.Text("These files are no longer available."),11,UI.Muted));
        if(notice.Kind=="external" && !string.IsNullOrEmpty(notice.AppId))left.Children.Add(NoticeAction("link","Open app",()=>{Collapse();app.Notifications.Dismiss();ExternalAppLauncher.Open(notice.AppId);}));
        if(app.Notifications.CanSnoozeCurrent)
        {
            long revision=noticeRevision;
            foreach(int minutes in new[]{15,30})
            {
                var remind=NoticeAction("timer",Localization.Format("Remind in {0} min",minutes),()=>{if(app.Notifications.SnoozeCurrent(revision,minutes,DateTimeOffset.UtcNow))Collapse();});
                var label=new StackPanel{Orientation=Orientation.Horizontal};label.Children.Add(Icons.Create("timer",14));var text=UI.Text(minutes.ToString(),11);text.Margin=new(4,0,0,0);label.Children.Add(text);
                remind.Content=label;remind.Width=46;left.Children.Add(remind);
            }
        }
        content.Children.Add(toolbar);
        var screen=Native.ChooseScreen(app.Settings);double scale=Native.Scale(screen);
        double width=Math.Max(260,PeekSurfaceWidth);
        var viewport=new ScrollViewer{Content=content,MaxHeight=Math.Max(100,Math.Min(HostHeight-40,screen.WorkingArea.Height/scale-48)),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        noticeCard=new(){Child=viewport,Width=width-(surface.Notch?64:32),Margin=new(0,12,0,0),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Center};
        visuals.Children.Add(noticeCard);compact.IsHitTestVisible=false;compact.Opacity=0;Show();Dimensions();
        viewport.Measure(new Size(noticeCard.Width,double.PositiveInfinity));
        motion.Go(surface,IslandSurface.SurfaceWidthProperty,width,app.Settings.AnimationMs);
        motion.Go(surface,IslandSurface.SurfaceHeightProperty,viewport.DesiredSize.Height+22,app.Settings.AnimationMs);
        ControlFeedback.Notice(noticeCard,app.Settings.NotificationAnimation);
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
            app.Notify(Localization.Text("ZIP extracted"),output);
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.ComponentModel.Win32Exception)
        {app.Store.Log(ex);app.Notify(Localization.Text("Could not extract ZIP"),ex.Message);}
    }
    internal static FrameworkElement NoticeGlyph(InternalNotice notice,double size)=>NoticeAvatar.Create(notice,size);
}

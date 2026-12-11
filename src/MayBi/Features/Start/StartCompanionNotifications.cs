using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal sealed partial class StartCompanionPanel
{
    private readonly HashSet<(DateTimeOffset At,string? AppId,string Title)> expandedNotices=new();

    private Expander NotificationDisclosure(NoticeEntry entry)
    {
        var notice=entry.Notice;var identity=(entry.At,notice.AppId,notice.Title);
        string caption=notice.Kind=="external"?notice.Title:Localization.Text(notice.Title);
        string message=notice.Kind=="external"?notice.Detail:Localization.Text(notice.Detail);
        var header=new StackPanel();
        var source=new DockPanel();
        var time=UI.Text((entry.RepeatCount>1?$"×{entry.RepeatCount}  ·  ":"")+entry.At.LocalDateTime.ToString("HH:mm"),10,MayFinderAppearance.Muted);DockPanel.SetDock(time,Dock.Right);source.Children.Add(time);
        var icon=NoticeAvatar.CreateAppIcon(notice,24);icon.Margin=new(0,0,8,0);source.Children.Add(icon);
        // An accent dot marks entries that were never opened; expanding the card reads it.
        var unread=new System.Windows.Shapes.Ellipse{Width=6,Height=6,Fill=UI.Brush(app.Settings.Accent),Margin=new(0,0,6,0),VerticalAlignment=VerticalAlignment.Center,Visibility=entry.Read?Visibility.Collapsed:Visibility.Visible,ToolTip=Localization.Text("Unread")};
        MayFinderAppearance.Preserve(unread);DockPanel.SetDock(unread,Dock.Right);source.Children.Add(unread);
        var sourceName=UI.Text(InternalNotifications.SourceName(notice),10,MayFinderAppearance.Muted);sourceName.TextTrimming=TextTrimming.CharacterEllipsis;sourceName.TextWrapping=TextWrapping.NoWrap;source.Children.Add(sourceName);header.Children.Add(source);
        var heading=UI.Text(caption,12.5);heading.FontWeight=entry.Read?FontWeights.Medium:FontWeights.SemiBold;heading.Margin=new(0,6,0,3);heading.TextTrimming=TextTrimming.CharacterEllipsis;header.Children.Add(heading);
        if(entry.SnoozedUntil is {} due)header.Children.Add(UI.Text(Localization.Format("Remind at {0}",due.LocalDateTime.ToString("g",Localization.DisplayCulture)),10,MayFinderAppearance.Muted));
        var summary=UI.Text(message,11,MayFinderAppearance.Muted);summary.LineHeight=16*Accessibility.TextScale;summary.MaxHeight=summary.LineHeight*2;summary.TextWrapping=TextWrapping.Wrap;summary.TextTrimming=TextTrimming.CharacterEllipsis;header.Children.Add(summary);
        var details=new StackPanel();
        var full=UI.Text(message,11,MayFinderAppearance.Muted);full.LineHeight=16*Accessibility.TextScale;full.TextWrapping=TextWrapping.Wrap;details.Children.Add(full);
        var actions=new DockPanel{Margin=new(0,8,0,0)};
        var resultText=UI.Text("",10,MayFinderAppearance.Muted);resultText.TextWrapping=TextWrapping.Wrap;resultText.Margin=new(0,5,0,0);resultText.Visibility=Visibility.Collapsed;
        bool native=notice.Kind=="external"&&notice.ExternalIdentity is {Usable:true}&&entry.RepeatCount==1;
        var localRemove=UI.CaptionButton("Remove from MayBi history",()=>RemoveNotificationEntry(entry));localRemove.FontSize=10;localRemove.Margin=new(0,5,0,0);localRemove.HorizontalAlignment=HorizontalAlignment.Left;localRemove.Background=System.Windows.Media.Brushes.Transparent;localRemove.Visibility=Visibility.Collapsed;
        Button? dismiss=null;
        dismiss=Icons.Button("x",native?"Dismiss in Windows":"Remove from MayBi history",()=>
        {
            if(!native){RemoveNotificationEntry(entry);return;}
            // Synthetic windows never touch the Windows notification listener.
            var result=synthetic?ExternalNotificationDismissResult.NotCurrent:ExternalNotificationDismiss.Try(notice.ExternalIdentity!,app.Settings.ExternalNotifications);
            if(result==ExternalNotificationDismissResult.Removed)
            {
                RemoveNotificationEntry(entry,true);return;
            }
            resultText.Text=Localization.Text(result switch
            {
                ExternalNotificationDismissResult.NotCurrent=>"This notification is no longer in Windows. You can remove its MayBi history entry.",
                ExternalNotificationDismissResult.AccessDenied=>"Windows notification access is unavailable. You can remove this entry from MayBi history.",
                _=>"Windows could not confirm dismissal. The notification has been kept."
            });
            resultText.Visibility=Visibility.Visible;localRemove.Visibility=Visibility.Visible;
            if(result==ExternalNotificationDismissResult.NotCurrent)dismiss!.Visibility=Visibility.Collapsed;
            Dispatcher.BeginInvoke(new Action(MeasureNotificationHeight));
        },false,26);dismiss.Margin=new(8,0,0,0);DockPanel.SetDock(dismiss,Dock.Right);actions.Children.Add(dismiss);
        var files=(notice.Files??Array.Empty<string>()).Where(System.IO.File.Exists).ToArray();
        if(files.Length>0)
        {
            var fileActions=new StackPanel{Orientation=Orientation.Horizontal};
            var openFile=UI.CaptionButton(files.Length==1?"Open":"Open first",()=>{if(!synthetic)OpenNoticeFile(files[0],false);});
            var reveal=UI.CaptionButton("Show in folder",()=>{if(!synthetic)OpenNoticeFile(files[0],true);});
            foreach(var button in new[]{openFile,reveal}){button.FontSize=10;button.Background=System.Windows.Media.Brushes.Transparent;button.Margin=new(0,0,4,0);fileActions.Children.Add(button);}
            actions.Children.Add(fileActions);
        }
        if(notice.Kind=="external"&&!string.IsNullOrWhiteSpace(notice.AppId))
        {
            var open=UI.CaptionButton("Open app",()=>{if(!synthetic)ExternalAppLauncher.Open(notice.AppId);});open.FontSize=10;open.HorizontalAlignment=HorizontalAlignment.Left;open.Background=System.Windows.Media.Brushes.Transparent;actions.Children.Add(open);
        }
        details.Children.Add(actions);
        var reminderActions=new WrapPanel{Margin=new(0,5,0,0)};
        if(entry.SnoozedUntil!=null)
            reminderActions.Children.Add(UI.CaptionButton("Return notification now",()=>{app.Notifications.ResumeNotification(entry,app.Settings,DateTimeOffset.UtcNow);RenderNotificationsPreservingView();}));
        else foreach(int minutes in new[]{15,30})
            reminderActions.Children.Add(UI.CaptionButton(Localization.Format("Remind in {0} min",minutes),()=>{if(app.Notifications.Snooze(entry,minutes,DateTimeOffset.UtcNow))RenderNotificationsPreservingView();}));
        details.Children.Add(reminderActions);details.Children.Add(resultText);details.Children.Add(localRemove);
        var disclosure=MayFinderDisclosure.Create(header,details,caption);disclosure.Margin=new(0,0,0,6);disclosure.IsExpanded=expandedNotices.Contains(identity);
        void ApplyState()
        {
            bool expanded=disclosure.IsExpanded;summary.Visibility=expanded||message.Length==0?Visibility.Collapsed:Visibility.Visible;
            heading.TextWrapping=expanded?TextWrapping.Wrap:TextWrapping.NoWrap;
            heading.MaxHeight=expanded?double.PositiveInfinity:24*Accessibility.TextScale;
        }
        ApplyState();
        void Changed()
        {
            if(disclosure.IsExpanded){expandedNotices.Add(identity);app.Notifications.MarkRead(entry);unread.Visibility=Visibility.Collapsed;heading.FontWeight=FontWeights.Medium;}else expandedNotices.Remove(identity);
            ApplyState();
            // The notification stays in this window; its existing outer scrollbar
            // keeps arbitrarily long messages within the available screen height.
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>
            {
                if(!disclosure.IsExpanded)
                    foreach(var child in page.Children)if(child is ScrollViewer scroll)scroll.ScrollToTop();
                MeasureNotificationHeight();
            }));
        }
        disclosure.Expanded+=(_,_)=>Changed();disclosure.Collapsed+=(_,_)=>Changed();
        return disclosure;
    }

    private void OpenNoticeFile(string path,bool reveal)
    {
        try
        {
            if(!System.IO.File.Exists(path))return;
            if(reveal)ExplorerLaunch.TryRevealConfiguredItem(path);
            else ShortcutService.Open(new Shortcut{Name=System.IO.Path.GetFileName(path),Target=path});
        }
        catch(Exception ex){app.Store.Log(ex);notificationActionStatus=Localization.Text("Could not open item");Render();}
    }

    // "All · Downloads · Apps" segmented filter with counts, and a clear button at the end of the row.
    private FrameworkElement NotificationKindChips(NoticeEntry[] history,Action changed)
    {
        var row=new Grid{Margin=new(0,0,0,10)};row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var segments=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};
        var track=new Border{CornerRadius=new(11),Padding=new(2),Background=MayFinderAppearance.Tile,Child=segments};
        var buttons=new List<(Button Button,string Kind)>();
        void Paint()
        {
            foreach(var (button,kind) in buttons)
            {
                bool selected=kind==notificationKind;
                button.Background=selected?MayFinderAppearance.Line:System.Windows.Media.Brushes.Transparent;
                button.Foreground=selected?MayFinderAppearance.Ink:MayFinderAppearance.Muted;button.FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
                System.Windows.Automation.AutomationProperties.SetItemStatus(button,selected?Localization.Text("Selected"):"");
            }
        }
        foreach(string kind in NotificationKindFilter.Kinds)
        {
            int count=NotificationKindFilter.Count(history,kind);
            string label=Localization.Text(NotificationKindFilter.Caption(kind))+(kind!=NotificationKindFilter.All&&count>0?$" {count}":"");
            var button=UI.Button(label,()=>{notificationKind=kind;Paint();changed();});
            UI.LocalizedName(button,NotificationKindFilter.Caption(kind));
            button.Tag=new CornerRadius(9);button.BorderThickness=new(0);button.FontSize=11;button.MinHeight=26;button.Height=26;button.Padding=new(6,0,6,0);button.Margin=new(0);
            MayFinderAppearance.Preserve(button);
            buttons.Add((button,kind));segments.Children.Add(button);
        }
        Paint();row.Children.Add(track);
        var clear=Icons.Button("trash","Clear all",ClearNotificationHistory,false,28);clear.Background=System.Windows.Media.Brushes.Transparent;clear.Margin=new(6,0,0,0);clear.ToolTip=Localization.Text("Clear all");clear.IsEnabled=history.Length>0;clear.Opacity=history.Length>0?1:.35;
        Grid.SetColumn(clear,1);row.Children.Add(clear);
        return row;
    }

    private void RemoveNotificationEntry(NoticeEntry entry,bool dismissedInWindows=false)
    {
        notificationActionStatus=Localization.Text(dismissedInWindows?"Notification dismissed in Windows.":"Entry removed from MayBi history.");
        bool SameItem(NoticeEntry candidate)=>ReferenceEquals(candidate,entry)||(candidate.Notice.ExternalIdentity is {} native&&entry.IncludesIdentity(native));
        if(windowsNotices!=null)windowsNotices=windowsNotices.Where(candidate=>!SameItem(candidate)).ToArray();
        foreach(var candidate in app.Notifications.History.Where(SameItem).ToArray())app.Notifications.Remove(candidate);
        expandedNotices.Remove((entry.At,entry.Notice.AppId,entry.Notice.Title));noticeSignature="";lastWindowsRead=DateTimeOffset.UtcNow;Render();
    }
}

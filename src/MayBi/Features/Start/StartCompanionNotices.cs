using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

// The approved notification panel: one card per app with the unread count on its icon,
// quiet rows inside it, and the three actions of a row under the pointer.
internal sealed partial class StartCompanionPanel
{
    internal const double NoticesWidth=460;
    private const int OpenGroups=2;
    // Cards the person folded or unfolded by hand; the others follow the order: the newest two are open.
    private readonly Dictionary<string,bool> groupChoice=new(StringComparer.CurrentCultureIgnoreCase);
    private readonly HashSet<(DateTimeOffset At,string? AppId,string Title)> expandedNotices=new();
    private Button? readAll;
    private bool searchShown;

    protected override void OnSourceInitialized(EventArgs e){base.OnSourceInitialized(e);if(NotificationsOnly)FontFamily=IslandMockupStyle.Font;}

    private static string GroupName(NoticeEntry entry)=>entry.SnoozedUntil!=null?Localization.Text("Deferred notifications")
        :entry.Notice.Kind=="downloads"?Localization.Text("Downloads"):InternalNotifications.SourceName(entry.Notice);

    // Typing anywhere in the panel starts a search; the field leaves again when it is emptied.
    protected override void OnPreviewTextInput(TextCompositionEventArgs e)
    {
        base.OnPreviewTextInput(e);
        if(!notificationsOnly||e.Handled||Keyboard.FocusedElement is TextBox||string.IsNullOrWhiteSpace(e.Text)||e.Text.Any(char.IsControl))return;
        e.Handled=true;notificationSearchText=e.Text;ShowNoticeSearch();
    }
    private void ShowNoticeSearch()
    {
        searchShown=true;Render();
        if(notificationSearchField is not {} field)return;
        field.Focus();field.CaretIndex=field.Text.Length;
    }

    // What was read from Windows is shown only while reading Windows notifications is on.
    internal static NoticeEntry[]? ShownWindowsNotices(Settings settings,NoticeEntry[]? read)=>settings.ExternalNotifications?read:null;

    private void RenderNotifications()
    {
        app.Notifications.RefreshHistoryRetention();
        var palette=MayFinderAppearance.Live;
        int mergeMinutes=ExternalRepeatPolicy.Minutes(app.Settings.ExternalNotificationMergeMinutes);
        renderedReading=app.Settings.ExternalNotifications;
        windowsNotices=ShownWindowsNotices(app.Settings,windowsNotices);if(windowsNotices==null)noticeSignature="";
        var history=ExternalRepeatPolicy.DisplayHistory(app.Notifications.History,windowsNotices,mergeMinutes)
            .OrderBy(e=>e.SnoozedUntil??DateTimeOffset.MaxValue).ThenByDescending(e=>e.At).Take(InternalNotifications.HistoryLimit).ToArray();
        var container=new Grid();container.RowDefinitions.Add(new(){Height=GridLength.Auto});container.RowDefinitions.Add(new());container.RowDefinitions.Add(new(){Height=GridLength.Auto});
        StartCards.TextElementFont(container);MayFinderAppearance.Preserve(container);page.Children.Add(container);
        page.Background=Brushes.Transparent;page.ContextMenu=NoticeMenu(history.Length>0);

        var list=new StackPanel();var scroll=UI.Scroll(list);scroll.Margin=new(0,0,-StartCards.ScrollGutter,0);notificationListScroll=scroll;UI.LocalizedName(scroll,"Notification list");Grid.SetRow(scroll,1);container.Children.Add(scroll);
        if(searchShown||notificationSearchText.Length>0)
        {
            var input=UI.Input("Search notifications",notificationSearchText);notificationSearchField=input;input.MaxLength=200;
            var (pill,hint)=CornerStartVisual.Search(input,palette);pill.Height=40;pill.CornerRadius=new(20);pill.Margin=new(0,0,0,2);input.FontSize=hint.FontSize=14;hint.Text=Localization.Text("Search notifications");
            hint.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;container.Children.Add(pill);
            input.TextChanged+=(_,_)=>{notificationSearchText=input.Text;searchShown=true;hint.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;Fill();};
            input.PreviewKeyDown+=(_,e)=>{if(e.Key!=Key.Escape)return;notificationSearchText="";searchShown=false;e.Handled=true;Render();};
        }
        if(readAll!=null)readAll.Visibility=notificationsOnly&&history.Any(e=>!e.Read)?Visibility.Visible:Visibility.Collapsed;
        Fill();
        if(notificationActionStatus.Length>0)
        {
            var status=StartCards.Text(notificationActionStatus,13,StartCards.Muted(palette),FontWeights.Normal);status.TextWrapping=TextWrapping.Wrap;status.Margin=new(6,12,6,0);Accessibility.Live(status);
            Grid.SetRow(status,2);container.Children.Add(status);
        }
        if(IsVisible){_=ReadWindowsNotifications();_=LoadHistoryIcons(history);}
        if(notificationsOnly)renderedLocalHistory=app.Notifications.History.Select(entry=>(entry,entry.Notice,entry.At,entry.SnoozedUntil,entry.RepeatCount)).ToArray();

        void Fill()
        {
            list.Children.Clear();
            var shown=NotificationKindFilter.Apply(InternalNotifications.Filter(history,notificationSearchText,""),notificationKind).ToArray();
            if(shown.Length==0)
            {
                var empty=StartCards.Text(Localization.Text(history.Length==0?"All quiet for now.":"No matching notifications"),14,StartCards.Muted(palette),FontWeights.Normal);empty.Margin=new(6,16,6,14);list.Children.Add(empty);
                if(history.Length==0&&!app.Settings.ExternalNotifications)
                {
                    var connect=UI.CaptionButton("Connect Windows notifications",()=>{app.Settings.ExternalNotifications=true;app.ChangeSettings();});connect.HorizontalAlignment=HorizontalAlignment.Left;connect.Margin=new(6,0,0,6);connect.Background=StartCards.Chip(palette);connect.Foreground=palette.Ink;list.Children.Add(connect);
                }
            }
            var groups=shown.GroupBy(GroupName,StringComparer.CurrentCultureIgnoreCase).ToArray();
            for(int i=0;i<groups.Length;i++)
                list.Children.Add(NoticeGroup(groups[i].Key,groups[i].ToArray(),groupChoice.TryGetValue(groups[i].Key,out bool chosen)?chosen:notificationSearchText.Length>0||i<OpenGroups,palette));
            scroll.ScrollToTop();Dispatcher.BeginInvoke(new Action(MeasureNotificationHeight));
        }
    }

    private ContextMenu NoticeMenu(bool any)
    {
        var menu=new ContextMenu();
        void Add(string caption,string icon,Action press,bool enabled=true)
        {
            var item=new MenuItem{Header=Localization.Text(caption),Icon=StartLineIcons.Create(icon,17),IsEnabled=enabled};UI.LocalizedName(item,caption);item.Click+=(_,_)=>press();menu.Items.Add(item);
        }
        Add("Search notifications","search",ShowNoticeSearch,any);
        menu.Items.Add(new Separator());
        foreach(string kind in NotificationKindFilter.Kinds)
        {
            var item=new MenuItem{Header=Localization.Text(NotificationKindFilter.Caption(kind)),IsChecked=kind==notificationKind,IsEnabled=any};item.Click+=(_,_)=>{notificationKind=kind;Render();};menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        Add("Clear all","trash",ClearNotificationHistory,any);
        Add("Notification settings","settings",()=>app.ShowSettings("OrganizationTools"));
        return menu;
    }

    private Border NoticeGroup(string name,NoticeEntry[] entries,bool open,MayFinderAppearance.Palette palette)
    {
        var newest=entries[0];
        FrameworkElement icon=newest.SnoozedUntil!=null?StartCards.Tile("remind",StartCards.Gradient("#F7B35A","#E08A26"),32)
            :newest.Notice.Kind=="downloads"?StartCards.Tile("download",StartCards.Gradient("#5FD08A","#2F9D5C"),32):NoticeAvatar.CreateAppIcon(newest.Notice,32);
        var badge=new TextBlock{FontSize=11.5,FontWeight=FontWeights.Bold,Foreground=StartCards.OnAccent(),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        // The count sits on the icon itself; the ring parts it from the picture.
        var ring=new Border{Child=new Border{Child=badge,MinWidth=18,Height=18,CornerRadius=new(9),Padding=new(5,0,5,0),Background=StartCards.Accent()},CornerRadius=new(11),Padding=new(2),
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(palette.Light?"#F4F6F9":"#37302C"),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new(0,-8,-9,0)};
        void Count(){int unread=entries.Count(e=>!e.Read);badge.Text=unread>99?"99+":unread.ToString();ring.Visibility=unread>0?Visibility.Visible:Visibility.Collapsed;}
        Count();
        var picture=new Grid{Width=32,Height=32,Margin=new(0,0,13,0),VerticalAlignment=VerticalAlignment.Center,Children={icon,ring}};

        var arrow=new System.Windows.Shapes.Path{Data=Geometry.Parse("M0,0 L4.5,4.5 9,0"),Stroke=StartCards.Muted(palette),StrokeThickness=1.8,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,
            VerticalAlignment=VerticalAlignment.Center,RenderTransformOrigin=new(.5,.5),RenderTransform=new RotateTransform(open?180:0)};
        var line=new DockPanel{Children={picture}};DockPanel.SetDock(arrow,Dock.Right);line.Children.Add(arrow);line.Children.Add(StartCards.Text(name,15.5,palette.Ink,FontWeights.Bold));
        var rows=new StackPanel{Visibility=open?Visibility.Visible:Visibility.Collapsed};
        var head=StartCards.Plain(name,()=>{},line,12);head.Height=56;head.Padding=new(14,0,16,0);
        bool built=false;
        void Build(){if(built)return;built=true;foreach(var entry in entries)rows.Children.Add(NoticeRow(entry,Count,palette));}
        void Describe(){AutomationProperties.SetItemStatus(head,Localization.Text(open?"Expanded":"Collapsed"));}
        if(open)Build();Describe();
        head.Click+=(_,_)=>
        {
            open=!open;groupChoice[name]=open;if(open)Build();rows.Visibility=open?Visibility.Visible:Visibility.Collapsed;Describe();
            Motion.To((RotateTransform)arrow.RenderTransform,RotateTransform.AngleProperty,open?180:0,180);if(open)Motion.Enter(rows,-6);
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(MeasureNotificationHeight));
        };
        var card=StartCards.Card(new StackPanel{Children={head,rows}},palette);card.Padding=new(0);card.Margin=new(0,10,0,0);return card;
    }

    private static string NoticeTime(DateTimeOffset at)
    {
        var local=at.LocalDateTime;
        return local.Date==DateTime.Today?local.ToString("t",Localization.DisplayCulture):local.Date==DateTime.Today.AddDays(-1)?Localization.Text("Yesterday"):local.ToString("d MMM",Localization.DisplayCulture);
    }

    private FrameworkElement NoticeRow(NoticeEntry entry,Action countChanged,MayFinderAppearance.Palette palette)
    {
        var notice=entry.Notice;var identity=(entry.At,notice.AppId,notice.Title);bool external=notice.Kind=="external",expanded=expandedNotices.Contains(identity);
        string caption=external?notice.Title:Localization.Text(notice.Title),message=external?notice.Detail:Localization.Text(notice.Detail);
        var title=StartCards.Text(caption,14.5,palette.Ink,FontWeights.Bold);
        var text=StartCards.Text(message,14,StartCards.Muted(palette),FontWeights.Normal);text.Visibility=message.Length>0?Visibility.Visible:Visibility.Collapsed;
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={title,text}};
        if(entry.SnoozedUntil is {} due)words.Children.Add(StartCards.Text(Localization.Format("Remind at {0}",due.LocalDateTime.ToString("g",Localization.DisplayCulture)),13,StartCards.AccentInk(MayFinderAppearance.Live),FontWeights.Normal));

        var files=(notice.Files??Array.Empty<string>()).Where(System.IO.File.Exists).ToArray();
        var extra=new WrapPanel{Margin=new(0,8,0,0),Visibility=Visibility.Collapsed};
        Button Extra(string english,Action press){var button=UI.CaptionButton(english,press);button.Background=StartCards.Chip(palette);button.Foreground=palette.Ink;button.BorderThickness=new(0);button.MinHeight=30;button.Padding=new(11,4,11,4);button.Margin=new(0,0,6,6);extra.Children.Add(button);return button;}
        if(files.Length>0)
        {
            Extra(files.Length==1?"Open":"Open first",()=>{if(!synthetic)OpenNoticeFile(files[0],false);});
            Extra("Show in folder",()=>{if(!synthetic)OpenNoticeFile(files[0],true);});
        }
        var result=StartCards.Text("",13,StartCards.Muted(palette),FontWeights.Normal);result.TextWrapping=TextWrapping.Wrap;result.Margin=new(0,6,0,0);result.Visibility=Visibility.Collapsed;Accessibility.Live(result);words.Children.Add(result);
        bool native=external&&notice.ExternalIdentity is {Usable:true}&&entry.RepeatCount==1;
        var forget=Extra("Remove from MayBi history",()=>RemoveNotificationEntry(entry));forget.Visibility=Visibility.Collapsed;
        words.Children.Add(extra);

        // The three actions replace the time under the pointer or the keyboard.
        var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right};
        Button Action(string english,string icon,Action press)
        {
            var button=StartCards.Plain(Localization.Text(english),press,StartLineIcons.Fixed(icon,17,palette.Ink),11);UI.LocalizedName(button,english);button.ToolTip=Localization.Text(english);
            button.Width=button.Height=34;button.HorizontalContentAlignment=HorizontalAlignment.Center;button.Background=StartCards.Raised(palette);button.Margin=new(7,0,0,0);actions.Children.Add(button);return button;
        }
        if(files.Length>0)Action("Open","open",()=>{if(!synthetic)OpenNoticeFile(files[0],false);});
        else if(external&&!string.IsNullOrWhiteSpace(notice.AppId))Action("Open app","open",()=>{if(!synthetic)ExternalAppLauncher.Open(notice.AppId);});
        if(entry.SnoozedUntil!=null)Action("Return notification now","remind",()=>{app.Notifications.ResumeNotification(entry,app.Settings,DateTimeOffset.UtcNow);RenderNotificationsPreservingView();});
        else
        {
            Button? later=null;
            later=Action("Remind me later","remind",()=>
            {
                var menu=new ContextMenu{PlacementTarget=later,Placement=PlacementMode.Bottom};
                foreach(int minutes in new[]{15,30})
                {
                    var item=new MenuItem{Header=Localization.Format("Remind in {0} min",minutes)};item.Click+=(_,_)=>{if(app.Notifications.Snooze(entry,minutes,DateTimeOffset.UtcNow))RenderNotificationsPreservingView();};menu.Items.Add(item);
                }
                menu.IsOpen=true;
            });
        }
        Button? dismiss=null;
        dismiss=Action(native?"Dismiss in Windows":"Remove from MayBi history","close",()=>
        {
            if(!native){RemoveNotificationEntry(entry);return;}
            // Synthetic windows never touch the Windows notification listener.
            var outcome=synthetic?ExternalNotificationDismissResult.NotCurrent:ExternalNotificationDismiss.Try(notice.ExternalIdentity!,app.Settings.ExternalNotifications);
            if(outcome==ExternalNotificationDismissResult.Removed){RemoveNotificationEntry(entry,true);return;}
            result.Text=Localization.Text(outcome switch
            {
                ExternalNotificationDismissResult.NotCurrent=>"This notification is no longer in Windows. You can remove its MayBi history entry.",
                ExternalNotificationDismissResult.AccessDenied=>"Windows notification access is unavailable. You can remove this entry from MayBi history.",
                _=>"Windows could not confirm dismissal. The notification has been kept."
            });
            result.Visibility=forget.Visibility=extra.Visibility=Visibility.Visible;
            if(outcome==ExternalNotificationDismissResult.NotCurrent)dismiss!.Visibility=Visibility.Collapsed;
            Dispatcher.BeginInvoke(new Action(MeasureNotificationHeight));
        });

        var time=StartCards.Text((entry.RepeatCount>1?$"×{entry.RepeatCount}  ·  ":"")+NoticeTime(entry.At),13,StartCards.Muted(palette),FontWeights.Normal);time.Margin=new(12,0,0,0);
        var press=StartCards.Plain(caption,()=>{},new Grid{Children={words}},10);press.Padding=new(0,10,0,10);press.HorizontalContentAlignment=HorizontalAlignment.Stretch;AutomationProperties.SetHelpText(press,message);
        var row=new Grid{Background=Brushes.Transparent,Margin=new(14,0,14,0)};row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var rule=new Border{Height=1,Background=StartCards.Line(palette),VerticalAlignment=VerticalAlignment.Top};Grid.SetColumnSpan(rule,2);row.Children.Add(rule);
        row.Children.Add(press);Grid.SetColumn(time,1);Grid.SetColumn(actions,1);row.Children.Add(time);row.Children.Add(actions);
        void Reveal(){bool on=row.IsMouseOver||row.IsKeyboardFocusWithin;actions.Visibility=on?Visibility.Visible:Visibility.Collapsed;time.Visibility=on?Visibility.Collapsed:Visibility.Visible;}
        row.MouseEnter+=(_,_)=>Reveal();row.MouseLeave+=(_,_)=>Reveal();row.IsKeyboardFocusWithinChanged+=(_,_)=>Reveal();Reveal();
        void Shape()
        {
            title.TextWrapping=text.TextWrapping=expanded?TextWrapping.Wrap:TextWrapping.NoWrap;title.TextTrimming=text.TextTrimming=expanded?TextTrimming.None:TextTrimming.CharacterEllipsis;
            title.FontWeight=entry.Read?FontWeights.SemiBold:FontWeights.Bold;extra.Visibility=expanded&&files.Length>0||result.Visibility==Visibility.Visible?Visibility.Visible:Visibility.Collapsed;
            AutomationProperties.SetItemStatus(press,Localization.Text(entry.Read?expanded?"Expanded":"Collapsed":"Unread"));
        }
        Shape();
        press.Click+=(_,_)=>
        {
            expanded=!expanded;
            if(expanded){expandedNotices.Add(identity);app.Notifications.MarkRead(entry);countChanged();if(readAll!=null&&app.Notifications.History.All(e=>e.Read))readAll.Visibility=Visibility.Collapsed;}
            else expandedNotices.Remove(identity);
            Shape();
            // The notification stays in this window; its outer scrollbar keeps arbitrarily long messages within the screen height.
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(MeasureNotificationHeight));
        };
        return row;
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

    private void RemoveNotificationEntry(NoticeEntry entry,bool dismissedInWindows=false)
    {
        notificationActionStatus=Localization.Text(dismissedInWindows?"Notification dismissed in Windows.":"Entry removed from MayBi history.");
        bool SameItem(NoticeEntry candidate)=>ReferenceEquals(candidate,entry)||(candidate.Notice.ExternalIdentity is {} native&&entry.IncludesIdentity(native));
        if(windowsNotices!=null)windowsNotices=windowsNotices.Where(candidate=>!SameItem(candidate)).ToArray();
        foreach(var candidate in app.Notifications.History.Where(SameItem).ToArray())app.Notifications.Remove(candidate);
        expandedNotices.Remove((entry.At,entry.Notice.AppId,entry.Notice.Title));noticeSignature="";lastWindowsRead=DateTimeOffset.UtcNow;Render();
    }
}

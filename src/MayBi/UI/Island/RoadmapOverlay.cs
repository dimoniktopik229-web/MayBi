using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

public sealed partial class OverlayWindow
{
    private readonly TextBlock awakeMark=UI.Text(Localization.Text("●"),9,UI.Brush("#B4F272"));
    private TextBlock? awakeStatus;
    private bool commandOpen,calendarEditing,calendarMonthExpanded;
    private TextBox? commandInput;
    private readonly StackPanel commandResults=new();
    private readonly List<Button> commandButtons=new();
    private DateTime calendarMonth=new(DateTime.Today.Year,DateTime.Today.Month,1),calendarDay=DateTime.Today;
    internal bool CommandsOpen=>commandOpen;
    private void CalendarChanged(){if(toolsMode=="calendar" && !calendarEditing)RefreshTools();}
    private void AwakeChanged(){UpdateRoadmapStatus(DateTimeOffset.UtcNow);if(toolsMode=="awake" && !utilityMutating && !commandOpen)RefreshTools();}
    private void UpdateRoadmapStatus(DateTimeOffset now)
    {
        if(app.Awake==null)return;
        RefreshCompactOptionalVisibility();
        if(awakeStatus!=null)
        {
            string detail=app.Awake.Until.HasValue?Localization.Format("{0:0} min remaining",Math.Max(0,Math.Ceiling((app.Awake.Until.Value-now).TotalMinutes))):Localization.Text("Until MayBi quits");
            awakeStatus.Text=app.Awake.Active?Localization.Format("Awake · {0}\n{1}",detail,Localization.Text(app.Awake.KeepDisplayOn?"Display stays on":"Display can turn off")):Localization.Text("Off · Windows power settings apply");
        }
    }
    private void ResizeToolPanel()
    {Dimensions(true);AnimatePanelSize();}
    internal void ShowCommands(bool activate=true)
    {
        LeaveAssistantPanel();FlushNotes();commandOpen=true;BuildBody();scroll.ScrollToTop();Reveal(activate);ResizeToolPanel();
        if(activate)Dispatcher.BeginInvoke(()=>commandInput?.Focus());
    }
    private void CloseCommands()
    {if(!commandOpen)return;commandOpen=false;BuildBody();ResizeToolPanel();if(expanded)scroll.Focus();}
    private FrameworkElement BuildCommandPage()
    {
        var panel=new StackPanel{HorizontalAlignment=HorizontalAlignment.Stretch,Margin=new(3,0,3,0)};var heading=new DockPanel();var back=UI.CaptionButton("Back",CloseCommands);back.FontSize=11;back.MinHeight=28;back.Margin=new(8,0,0,0);DockPanel.SetDock(back,Dock.Right);heading.Children.Add(back);heading.Children.Add(UI.Heading(Localization.Text("Command bar"),18));panel.Children.Add(heading);
        commandInput=UI.Input("Search commands","","Search MayBi actions and saved shortcuts. Enter runs the first match.");commandInput.Margin=new(0,14,0,12);commandInput.MaxLength=120;panel.Children.Add(commandInput);
        if(commandResults.Parent is Panel parent)parent.Children.Remove(commandResults);panel.Children.Add(commandResults);
        commandInput.TextChanged+=(_,_)=>RefreshCommands();
        commandInput.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter && commandButtons.Count>0){commandButtons[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;}else if(e.Key==Key.Down && commandButtons.Count>0){commandButtons[0].Focus();e.Handled=true;}};
        RefreshCommands();return panel;
    }
    private IEnumerable<(string title,string detail,Action run)> Commands()
    {
        yield return ("AI companion","Chat, voice and reviewed actions · configure your own provider",app.ShowAssistant);
        yield return ("Notifications","See every recent alert, including Downloads · Enter",()=>{CloseCommands();OpenNotificationCenter();});
        yield return ("Tuck / Return to automatic","Toggle the manual tuck latch; hover the edge to preview",()=>{CloseCommands();ToggleTuck();});
        yield return ("Open Settings","Appearance, widgets, and interaction",app.ShowSettings);
        foreach(var pair in new[]{("media","Media controls"),("focus","Timers & focus"),("status","System status"),("access","Quick launch")})
        {
            var page=pair.Item1;if(!PanelWidgets.Any(w=>PageFor(w.Id)==page))continue;
            yield return (pair.Item2,"Open this island page",()=>{CloseCommands();if(app.Settings.CompactLayout)SelectPage(page);});
        }
        if(Settings.ToolNames.Keys.Any(ToolOn))
        {
            foreach(var pair in new[]{("calendar","Calendar"),("awake","Keep awake"),("links","Clean links"),("files","File shelf"),("notes","Notes"),("tasks","Tasks"),("clips","Clipboard")})
            {string mode=pair.Item1;if(!ToolOn(mode))continue;yield return(pair.Item2,"Open everyday tool",()=>ShowTools(mode));}
        }
        if(app.Awake.Active)yield return("Stop keep awake","Restore normal Windows idle behavior",()=>{app.Awake.Stop();RefreshCommands();});
        foreach(var shortcut in app.Settings.Shortcuts.Where(_=>WidgetOn("shortcuts")))
        {var item=shortcut;yield return(item.Name,item.Target,()=>{ShortcutService.Open(item);Collapse();});}
    }
    private void RefreshCommands()
    {
        commandResults.Children.Clear();commandButtons.Clear();var tokens=(commandInput?.Text??"").Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var matches=Commands().Where(c=>tokens.All(t=>(c.title+" "+c.detail+" "+Localization.Text(c.title)+" "+Localization.Text(c.detail)).Contains(t,StringComparison.OrdinalIgnoreCase))).ToArray();
        foreach(var command in matches)
        {
            var item=command;var button=UI.Button(item.title,()=>{try{item.run();}catch(Exception ex){app.Store.Log(ex);app.Notify(Localization.Text("Could not run command"),ex.Message);}});button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Padding=new(12,9,12,9);button.Margin=new(0,0,0,7);button.BorderThickness=new(1);button.BorderBrush=Brushes.Transparent;
            var content=new StackPanel();content.Children.Add(UI.Text(Localization.Text(item.title),12));var detail=UI.Text(Localization.Text(item.detail),11,UI.Muted);detail.TextWrapping=TextWrapping.NoWrap;detail.TextTrimming=TextTrimming.CharacterEllipsis;detail.Margin=new(0,4,0,0);content.Children.Add(detail);button.Content=content;
            button.PreviewKeyDown+=(_,e)=>{if(e.Key is not (Key.Up or Key.Down))return;int index=commandButtons.IndexOf(button)+(e.Key==Key.Down?1:-1);if(index<0)commandInput?.Focus();else if(index<commandButtons.Count)commandButtons[index].Focus();e.Handled=true;};commandButtons.Add(button);commandResults.Children.Add(button);
        }
        if(matches.Length==0)commandResults.Children.Add(UI.Text(Localization.Text("No matching commands or shortcuts."),12,UI.Muted));
        if(commandOpen)ResizeToolPanel();
    }
    private void BuildAwake(StackPanel panel)
    {
        var header=IslandPages.Header(Localization.Text("Keep awake"),Localization.Text("Prevent automatic sleep."));
        header.ToolTip=Localization.Text("Explicit sleep, locking, and closing the lid remain under Windows control.");panel.Children.Add(header);
        awakeStatus=UI.Text("",12);var statusTile=IslandPages.Tile(awakeStatus);statusTile.Margin=new(0,0,0,8);panel.Children.Add(statusTile);
        UpdateRoadmapStatus(DateTimeOffset.UtcNow);
        Button ActionButton(string label,Action action)
        {
            var button=UI.CaptionButton(label,action,true);button.HorizontalAlignment=HorizontalAlignment.Left;
            button.Margin=new(0);button.Padding=new(12,5,12,5);button.SetResourceReference(Control.ForegroundProperty,"AccentText");return button;
        }
        if(app.Awake.Active){panel.Children.Add(ActionButton("Stop keep awake",()=>MutateUtility(app.Awake.Stop)));return;}
        var durations=new ComboBox{Margin=new(0,0,0,8),ItemTemplate=Localization.OptionTemplate};
        foreach(string item in new[]{"30 minutes","1 hour","2 hours","Until MayBi quits"})durations.Items.Add(item);
        durations.SelectedIndex=0;UI.LocalizedName(durations,"Keep awake duration");panel.Children.Add(durations);
        var display=new CheckBox{Content=Localization.Text("Keep the display on too"),IsChecked=false,Margin=new(0,0,0,8),MinHeight=26};
        display.SetResourceReference(Control.ForegroundProperty,"ControlText");panel.Children.Add(display);
        panel.Children.Add(ActionButton("Start keep awake",()=>MutateUtility(()=>app.Awake.Start(durations.SelectedIndex==3?null:TimeSpan.FromMinutes(new[]{30,60,120}[Math.Clamp(durations.SelectedIndex,0,2)]),display.IsChecked==true,DateTimeOffset.UtcNow))));
    }
    private void BuildCleanLinks(StackPanel panel)
    {
        panel.Children.Add(IslandPages.Header(Localization.Text("Clean links"),Localization.Text("Remove tracking from links.")));
        var input=UI.Input("Link to clean","","Paste an http or https URL");input.MaxLength=8192;panel.Children.Add(IslandPages.Field(input,"link",Localization.Text("Paste a link")));
        var status=UI.Text("",11,UI.Muted);status.Margin=new(0,8,0,0);status.Visibility=Visibility.Collapsed;panel.Children.Add(status);
        var result=UI.Input("Cleaned link","");result.IsReadOnly=true;result.TextWrapping=TextWrapping.Wrap;result.Height=42;result.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        var resultField=IslandPages.Field(result,"link",Localization.Text("Cleaned link"));resultField.Margin=new(0,8,0,8);panel.Children.Add(resultField);
        var copy=UI.CaptionButton("Copy cleaned link",()=>{try{Clipboard.SetText(result.Text);status.Text=Localization.Text("Copied cleaned link.");}catch(Exception ex){app.Store.Log(ex);status.Text=Localization.Text("Could not copy. Try again.");}finally{ResizeToolPanel();}},true);
        var copyLabel=UI.Caption("Copy cleaned link",12);copyLabel.FontWeight=FontWeights.SemiBold;copyLabel.SetResourceReference(TextBlock.ForegroundProperty,"AccentText");copy.Content=copyLabel;
        copy.IsEnabled=false;copy.HorizontalAlignment=HorizontalAlignment.Left;copy.Margin=new(0);copy.Padding=new(12,5,12,5);panel.Children.Add(copy);
        input.TextChanged+=(_,_)=>{try{if(string.IsNullOrWhiteSpace(input.Text)){result.Text="";status.Text="";copy.IsEnabled=false;return;}result.Text=CleanLink.Clean(input.Text);copy.IsEnabled=true;status.Text=result.Text==input.Text.Trim()?Localization.Text("Unchanged · already clean or signature protected"):Localization.Text("Tracking parameters removed · check the result below");}catch(ArgumentException){result.Text="";copy.IsEnabled=false;status.Text=Localization.Format("Enter a complete HTTP or HTTPS URL without credentials (up to {0} characters).", input.MaxLength);}finally{status.Visibility=status.Text.Length==0?Visibility.Collapsed:Visibility.Visible;ResizeToolPanel();}};
    }
    private void BuildCalendar(StackPanel panel)
    {
        if(calendarEditing){BuildEventEditor(panel);return;}
        var header=IslandPages.Header(Localization.Text("Calendar"),calendarDay.ToString("D",Localization.DisplayCulture));
        panel.Children.Add(header);panel.Children.Add(CalendarToolbar());
        var grid=new Grid{Margin=new(0,0,0,8),Visibility=calendarMonthExpanded?Visibility.Visible:Visibility.Collapsed};for(int i=0;i<7;i++)grid.ColumnDefinitions.Add(new());for(int i=0;i<7;i++)grid.RowDefinitions.Add(new(){Height=new GridLength(i==0?20:24)});
        for(int i=0;i<7;i++){var label=UI.Text(Localization.DisplayCulture.DateTimeFormat.GetAbbreviatedDayName((DayOfWeek)((i+1)%7)),11,UI.Muted);label.HorizontalAlignment=HorizontalAlignment.Center;Grid.SetColumn(label,i);grid.Children.Add(label);}
        int offset=((int)calendarMonth.DayOfWeek+6)%7;
        for(int i=0;calendarMonthExpanded && i<42;i++)
        {
            long ticks=calendarMonth.Ticks+(long)(i-offset)*TimeSpan.TicksPerDay;if(ticks<DateTime.MinValue.Ticks || ticks>DateTime.MaxValue.Ticks)continue;
            DateTime day=new(ticks);var button=UI.Button(day.Day.ToString(),()=>{calendarDay=day;calendarMonth=new(day.Year,day.Month,1);calendarMonthExpanded=false;RefreshTools();});button.FontSize=11;button.MinHeight=0;button.Padding=new(0);button.Margin=new(1);button.Tag=new CornerRadius(7);
            if(day==calendarDay){button.SetResourceReference(Control.BackgroundProperty,"Accent");button.SetResourceReference(Control.ForegroundProperty,"AccentText");}
            else
            {
                if(day.Month!=calendarMonth.Month)button.Foreground=UI.Muted;
                if(DayEvents(day).Any())button.SetResourceReference(Control.BackgroundProperty,"SelectionFill");else button.Background=Brushes.Transparent;
            }
            UI.Named(button,day.ToString("dddd, MMMM d, yyyy",Localization.DisplayCulture));Grid.SetColumn(button,i%7);Grid.SetRow(button,1+i/7);grid.Children.Add(button);
        }
        panel.Children.Add(grid);if(!calendarMonthExpanded)panel.Children.Add(CalendarWeek());
        var events=DayEvents(calendarDay).ToArray();
        if(events.Length==0){var empty=IslandPages.Empty("calendar",Localization.Text("No events for this day."));empty.Margin=new(0);panel.Children.Add(empty);}
        foreach(var item in events)panel.Children.Add(CalendarAgendaEvent(item));
    }
    private IEnumerable<CalendarEvent> DayEvents(DateTime day)
    {
        DateTime localStart=DateTime.SpecifyKind(day.Date,DateTimeKind.Unspecified);
        return app.Calendar.Events.Where(e=>e.Start.LocalDateTime.Date<=localStart && e.End.LocalDateTime>localStart).OrderBy(e=>e.Start);
    }
    internal static DateTimeOffset EventTime(string date,string time,TimeZoneInfo zone)
    {
        if(!DateOnly.TryParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day) || !TimeOnly.TryParseExact(time,"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out var clock))throw new ArgumentException("Use YYYY-MM-DD dates and HH:mm times.");
        var value=day.ToDateTime(clock,DateTimeKind.Unspecified);if(zone.IsInvalidTime(value) || zone.IsAmbiguousTime(value))throw new ArgumentException("This time is skipped or repeated by daylight saving. Choose a different time.");return new(value,zone.GetUtcOffset(value));
    }
    private void BuildEventEditor(StackPanel panel)
    {
        var header=IslandPages.Header(Localization.Text("New local event"),Localization.Text("Uses your Windows time zone."));
        header.ToolTip=Localization.Text("Saved on this device. Times use your Windows time zone.");panel.Children.Add(header);
        var title=UI.Input("Event title","");title.MaxLength=120;panel.Children.Add(UI.Text(Localization.Text("Title"),11,UI.Muted));panel.Children.Add(title);
        TextBox startDate=UI.Input("Event start date",calendarDay.ToString("yyyy-MM-dd")),startTime=UI.Input("Event start time","09:00"),endDate=UI.Input("Event end date",calendarDay.ToString("yyyy-MM-dd")),endTime=UI.Input("Event end time","10:00");
        void DateRow(string label,TextBox date,TextBox time){panel.Children.Add(UI.Text(Localization.Text(label)+Localization.Text(" · YYYY-MM-DD / HH:mm"),11,UI.Muted));var row=new Grid();row.ColumnDefinitions.Add(new(){Width=new GridLength(2,GridUnitType.Star)});row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});date.Margin=new(0,4,8,8);time.Margin=new(0,4,0,8);Grid.SetColumn(time,1);row.Children.Add(date);row.Children.Add(time);panel.Children.Add(row);}
        DateRow("Start",startDate,startTime);DateRow("End",endDate,endTime);panel.Children.Add(UI.Text(Localization.Text("Meeting URL · optional http(s)"),11,UI.Muted));var url=UI.Input("Meeting URL","");url.MaxLength=2048;panel.Children.Add(url);var status=UI.Text(Localization.Text(""),11,UI.Muted);panel.Children.Add(status);
        var save=UI.CaptionButton("Save event",()=>{try{var start=EventTime(startDate.Text,startTime.Text,TimeZoneInfo.Local);var end=EventTime(endDate.Text,endTime.Text,TimeZoneInfo.Local);app.Calendar.Add(title.Text,start,end,url.Text);calendarEditing=false;calendarDay=start.LocalDateTime.Date;calendarMonth=new(calendarDay.Year,calendarDay.Month,1);RefreshTools();}catch(Exception ex){app.Store.Log(ex);status.Text=ex.Message;}},true);
        save.SetResourceReference(Control.ForegroundProperty,"AccentText");
        var actions=new WrapPanel();actions.Children.Add(save);actions.Children.Add(UI.CaptionButton("Cancel",()=>{calendarEditing=false;RefreshTools();}));panel.Children.Add(actions);
    }
}

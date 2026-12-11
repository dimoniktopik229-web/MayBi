using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MayBi;
public sealed partial class OverlayWindow
{
    private FrameworkElement CalendarToolbar()
    {
        var month=UI.CaptionButton("Toggle calendar month",()=>{calendarMonthExpanded=!calendarMonthExpanded;RefreshTools();});
        var chevron=Icons.Create("chevron",8,UI.Muted);chevron.Margin=new(8,0,0,0);
        month.Content=UI.Row(UI.Text(calendarMonth.ToString("MMMM yyyy",Localization.DisplayCulture),11),chevron);
        month.ToolTip=Localization.Text("Toggle calendar month");
        Button Arrow(bool forward)
        {
            var button=IslandPages.IconAction("chevron-right",forward?"Next calendar month":"Previous calendar month",()=>{if(forward && calendarMonth.Year==9999 && calendarMonth.Month==12 || !forward && calendarMonth==DateTime.MinValue)return;calendarMonth=calendarMonth.AddMonths(forward?1:-1);calendarMonthExpanded=true;RefreshTools();},28);
            if(!forward && button.Content is FrameworkElement icon){icon.RenderTransformOrigin=new(.5,.5);icon.RenderTransform=new RotateTransform(180);}
            button.IsEnabled=forward?calendarMonth.Year<9999 || calendarMonth.Month<12:calendarMonth>DateTime.MinValue;return button;
        }
        var today=UI.CaptionButton("Today",()=>{calendarDay=DateTime.Today;calendarMonth=new(calendarDay.Year,calendarDay.Month,1);calendarMonthExpanded=false;RefreshTools();});
        var add=IslandPages.IconAction("plus","Add local event",()=>{calendarEditing=true;RefreshTools();},28);
        add.ToolTip=Localization.Text("Add event");
        var toolbar=new WrapPanel{Margin=new(0,0,0,4)};
        foreach(var button in new[]{month,Arrow(false),Arrow(true),today,add})
        {
            button.Margin=new(0,0,4,4);toolbar.Children.Add(button);
        }
        foreach(var button in new[]{month,today}){button.MinHeight=28;button.FontSize=11;button.Padding=new(8,4,8,4);button.BorderThickness=new(1);}
        add.SetResourceReference(Control.BackgroundProperty,"Accent");
        add.Content=Icons.Create("plus",15,UI.ContrastText(app.Settings.Accent));
        return toolbar;
    }
    private FrameworkElement CalendarWeek()
    {
        var week=new System.Windows.Controls.Primitives.UniformGrid{Columns=7,Margin=new(0,0,0,8)};UI.LocalizedName(week,"Calendar week");
        foreach(var day in MinimalWidgets.Week(calendarDay))
        {
            var content=new StackPanel();var name=UI.Text(day.ToString("ddd",Localization.DisplayCulture),9,UI.Muted);name.HorizontalAlignment=HorizontalAlignment.Center;content.Children.Add(name);
            var number=UI.Text(day.Day.ToString(),15);number.TextAlignment=TextAlignment.Center;
            var selected=new Border{Child=number,MaxWidth=30,Height=30,CornerRadius=new(15),Margin=new(0,5,0,4)};content.Children.Add(selected);
            if(day==calendarDay){selected.SetResourceReference(Border.BackgroundProperty,"Accent");number.SetResourceReference(TextBlock.ForegroundProperty,"AccentText");}
            var dot=new Border{Width=3,Height=3,CornerRadius=new(2),Opacity=DayEvents(day).Any()?1:0,HorizontalAlignment=HorizontalAlignment.Center};dot.SetResourceReference(Border.BackgroundProperty,"Accent");content.Children.Add(dot);
            var button=UI.Button(day.ToString("dddd, MMMM d, yyyy",Localization.DisplayCulture),()=>{calendarDay=day;calendarMonth=new(day.Year,day.Month,1);calendarMonthExpanded=false;RefreshTools();});button.Content=content;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Background=Brushes.Transparent;button.BorderThickness=new(0);button.Padding=new(0);button.Margin=new(0);button.ToolTip=day.ToString("D",Localization.DisplayCulture);week.Children.Add(button);
        }
        return week;
    }
    private FrameworkElement CalendarAgendaEvent(CalendarEvent item)
    {
        var row=new Grid{Margin=new(0,0,0,14)};row.ColumnDefinitions.Add(new(){Width=new GridLength(54)});row.ColumnDefinitions.Add(new(){Width=new GridLength(14)});row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=new GridLength(30)});
        var time=UI.Text(item.Start.ToLocalTime().ToString("HH:mm"),10,UI.Muted);time.VerticalAlignment=VerticalAlignment.Top;time.Margin=new(0,4,0,0);row.Children.Add(time);
        var rail=new Border{Width=2,MinHeight=35,CornerRadius=new(1),Background=UI.Brush("#99A6C3"),Margin=new(0,3,10,3)};Grid.SetColumn(rail,1);row.Children.Add(rail);
        var labels=new StackPanel();var title=UI.Text(item.Title,12);title.TextWrapping=TextWrapping.Wrap;labels.Children.Add(title);
        string range=item.Start.LocalDateTime.Date==item.End.LocalDateTime.Date?item.Start.ToLocalTime().ToString("HH:mm")+" – "+item.End.ToLocalTime().ToString("HH:mm"):item.Start.ToLocalTime().ToString("MMM d, HH:mm",Localization.DisplayCulture)+" – "+item.End.ToLocalTime().ToString("MMM d, HH:mm",Localization.DisplayCulture);
        var duration=UI.Text(range,10,UI.Muted);duration.Margin=new(0,5,0,0);labels.Children.Add(duration);
        if(item.MeetingUrl.Length>0){var join=UI.CaptionButton("Open meeting",()=>{try{ShortcutService.Open(new(){Target=item.MeetingUrl});}catch(Exception ex){app.Notify(Localization.Text("Could not open meeting"),ex.Message);}});join.FontSize=10;join.MinHeight=26;join.Padding=new(0,5,8,5);join.Background=Brushes.Transparent;join.HorizontalAlignment=HorizontalAlignment.Left;labels.Children.Add(join);}
        Grid.SetColumn(labels,2);row.Children.Add(labels);
        var remove=MinimalWidgets.More("Event actions · "+item.Title,("Delete event "+item.Title,()=>MutateUtility(()=>app.Calendar.Remove(item.Id))));remove.Margin=new(0);Grid.SetColumn(remove,3);row.Children.Add(remove);MinimalWidgets.Reveal(remove,row);return row;
    }
}

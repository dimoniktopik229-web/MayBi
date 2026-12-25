using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

// The island's default glass washes are scoped to the body. Dynamic resources bypass
// ThemeInk's normal brush mapping, so map those washes locally on light pages.
internal static class IslandPageLayout
{
    internal static double Inset(Settings settings)=>
        Math.Max(0,IslandMockupStyle.PanelSide-settings.PanelPadding)/settings.PanelScale;

    internal static void ApplyLightGlass(FrameworkElement page)
    {
        if(!ThemeInk.LightAt(page) || page.Parent is not FrameworkElement parent)return;
        // The chosen day and hour stay a plain accent tile with dark text, as they were designed.
        ThemeInk.ScopeAccent(page,false,keep:true);
        foreach(string key in new[]{"ControlFill","ControlBorder","SelectionFill"})
        {
            if(parent.TryFindResource(key) is not SolidColorBrush surface || surface.Color.A==255)continue;
            // The island already gives light washes to a light body.
            if(ThemeInk.Luminance(surface.Color)<.5)continue;
            page.Resources[key]=ThemeInk.Remap(surface,ThemeInk.Role.Surface);
            if(key=="ControlFill" && parent.TryFindResource("ControlText") is Brush text)
                page.Resources["ControlText"]=ThemeInk.Remap(text,ThemeInk.Role.Ink);
            if(key=="SelectionFill" && parent.TryFindResource("SelectionText") is Brush selected)
                page.Resources["SelectionText"]=ThemeInk.Remap(selected,ThemeInk.Role.Ink);
        }
    }
}

public sealed partial class OverlayWindow
{
    private FrameworkElement CalendarToolbar()
    {
        // Only the dedicated tab owns this margin. toolsContent is reused by other pages.
        if(compactPages.TryGetValue("calendar",out var page) && toolsContent.Parent==page)
        {
            double side=IslandPageLayout.Inset(app.Settings);
            page.Margin=new(side,0,side,0);
            IslandPageLayout.ApplyLightGlass(page);
        }

        var month=UI.CaptionButton("Toggle calendar month",()=>{calendarMonthExpanded=!calendarMonthExpanded;RefreshTools();});
        var chevron=Icons.Create("chevron",9,UI.Muted);
        chevron.Margin=new(8,0,0,0);
        if(calendarMonthExpanded){chevron.RenderTransformOrigin=new(.5,.5);chevron.RenderTransform=new RotateTransform(180);}
        var label=UI.Text(calendarMonth.ToString("MMMM yyyy",Localization.DisplayCulture),12);
        label.FontWeight=FontWeights.SemiBold;
        label.SetResourceReference(TextBlock.ForegroundProperty,"ControlText");
        month.Content=UI.Row(label,chevron);
        month.ToolTip=Localization.Text("Toggle calendar month");

        Button Arrow(bool forward)
        {
            var button=Icons.Button("chevron-right",forward?"Next calendar month":"Previous calendar month",()=>
            {
                if(forward && calendarMonth.Year==9999 && calendarMonth.Month==12 || !forward && calendarMonth==DateTime.MinValue)return;
                calendarMonth=calendarMonth.AddMonths(forward?1:-1);
                calendarMonthExpanded=true;
                RefreshTools();
            },false,32);
            var icon=Icons.Create("chevron-right",14,MayFinderAppearance.Ink);
            if(!forward){icon.RenderTransformOrigin=new(.5,.5);icon.RenderTransform=new RotateTransform(180);}
            button.Content=icon;
            button.IsEnabled=forward?calendarMonth.Year<9999 || calendarMonth.Month<12:calendarMonth>DateTime.MinValue;
            return button;
        }

        var today=UI.CaptionButton("Today",()=>
        {
            calendarDay=DateTime.Today;
            calendarMonth=new(calendarDay.Year,calendarDay.Month,1);
            calendarMonthExpanded=false;
            RefreshTools();
        });
        var add=Icons.Button("plus","Add local event",()=>{calendarEditing=true;RefreshTools();},true,32);
        add.ToolTip=Localization.Text("Add event");
        add.SetResourceReference(Control.ForegroundProperty,"AccentText");
        add.Content=Icons.Create("plus",16,(Brush)FindResource("AccentText"));
        ThemeInk.SetTone((FrameworkElement)add.Content,Tone.Fixed);
        foreach(var button in new[]{month,today})
        {
            button.Tag=new CornerRadius(16);button.MinHeight=32;button.FontSize=12;
            button.FontWeight=FontWeights.SemiBold;button.Padding=new(13,5,13,5);
        }
        var arrows=UI.Row(Arrow(false),Arrow(true));
        var actions=UI.Row(today,add);
        foreach(var button in new[]{month,today,add}.Concat(arrows.Children.OfType<Button>()))
            button.Margin=new(0,0,6,6);
        return new WrapPanel{Margin=new(0,2,-6,6),Children={month,arrows,actions}};
    }

    private FrameworkElement CalendarWeek()
    {
        var week=new UniformGrid{Columns=7};
        UI.LocalizedName(week,"Calendar week");
        foreach(var day in MinimalWidgets.Week(calendarDay))
        {
            bool active=day==calendarDay;
            var name=UI.Text(day.ToString("ddd",Localization.DisplayCulture),11);
            name.FontWeight=FontWeights.Medium;
            if(!active && !Accessibility.HighContrast)name.Opacity=.72;
            var number=UI.Text(day.Day.ToString(Localization.DisplayCulture),17);
            number.FontWeight=FontWeights.SemiBold;
            number.Margin=new(0,3,0,5);
            foreach(var text in new[]{name,number})
            {
                text.TextAlignment=TextAlignment.Center;
                text.TextWrapping=TextWrapping.NoWrap;
                text.SetResourceReference(TextBlock.ForegroundProperty,active?"AccentText":"ControlText");
            }
            var dot=new Border{Width=4,Height=4,CornerRadius=new(2),Opacity=DayEvents(day).Any()?1:0,HorizontalAlignment=HorizontalAlignment.Center};
            dot.SetResourceReference(Border.BackgroundProperty,active?"AccentText":"ControlText");
            var button=UI.Button(day.ToString("dddd, MMMM d, yyyy",Localization.DisplayCulture),()=>
            {
                calendarDay=day;calendarMonth=new(day.Year,day.Month,1);calendarMonthExpanded=false;RefreshTools();
            });
            button.Content=new StackPanel{Children={name,number,dot}};
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            button.Padding=new(0,9,0,7);button.Margin=new(1,0,1,0);button.Tag=new CornerRadius(17);
            if(active)button.SetResourceReference(Control.BackgroundProperty,"Accent");
            else button.Background=Brushes.Transparent;
            button.ToolTip=day.ToString("D",Localization.DisplayCulture);
            AutomationProperties.SetItemStatus(button,Localization.Text(active?"Selected":"Not selected"));
            week.Children.Add(button);
        }
        var card=UI.Card(null,week);
        card.Padding=new(6);card.BorderThickness=new(0);
        return card;
    }

    private FrameworkElement CalendarAgendaEvent(CalendarEvent item)
    {
        var row=new Grid();
        row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        row.ColumnDefinitions.Add(new());
        row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var start=item.Start.LocalDateTime;
        var end=item.End.LocalDateTime;
        var time=UI.Text(start.ToString("HH:mm"),14);
        time.FontWeight=FontWeights.SemiBold;
        time.SetResourceReference(TextBlock.ForegroundProperty,"ControlText");
        var rail=new Border{Child=time,BorderThickness=new(0,0,1,0),Padding=new(0,0,12,0),Margin=new(0,0,12,0)};
        rail.SetResourceReference(Border.BorderBrushProperty,"ControlBorder");
        row.Children.Add(rail);
        // The full time range stays visible below the title at every width.
        row.SizeChanged+=(_,e)=>
        {
            if(e.WidthChanged)rail.Visibility=e.NewSize.Width<270?Visibility.Collapsed:Visibility.Visible;
        };
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var title=UI.Text(item.Title,14);
        title.FontWeight=FontWeights.SemiBold;
        title.SetResourceReference(TextBlock.ForegroundProperty,"ControlText");
        labels.Children.Add(title);
        string format=start.Date==end.Date?"HH:mm":"d MMM, HH:mm";
        var duration=UI.Text(start.ToString(format,Localization.DisplayCulture)+" – "+end.ToString(format,Localization.DisplayCulture),11.5,UI.Muted);
        duration.FontWeight=FontWeights.Medium;duration.Margin=new(0,4,0,0);
        labels.Children.Add(duration);
        if(item.MeetingUrl.Length>0)
        {
            var join=UI.CaptionButton("Open meeting",()=>
            {
                try{ShortcutService.Open(new(){Target=item.MeetingUrl});}
                catch(Exception ex){app.Notify(Localization.Text("Could not open meeting"),ex.Message);}
            });
            join.FontSize=11.5;join.FontWeight=FontWeights.SemiBold;join.MinHeight=30;
            join.Tag=new CornerRadius(15);join.Margin=new(0,9,0,0);join.Padding=new(12,5,12,5);
            join.HorizontalAlignment=HorizontalAlignment.Left;
            join.SetResourceReference(Control.BackgroundProperty,"SelectionFill");
            join.SetResourceReference(Control.ForegroundProperty,"SelectionText");
            join.Content=new TextBlock{Text=Localization.Text("Open meeting"),TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center};
            labels.Children.Add(join);
        }
        Grid.SetColumn(labels,1);row.Children.Add(labels);
        var remove=MinimalWidgets.More(Localization.Text("Event actions · ")+item.Title,
            (Localization.Text("Delete event ")+item.Title,()=>MutateUtility(()=>app.Calendar.Remove(item.Id))));
        remove.Tag=new CornerRadius(15);remove.Margin=new(4,0,0,0);remove.VerticalAlignment=VerticalAlignment.Center;
        Grid.SetColumn(remove,2);row.Children.Add(remove);
        var card=UI.Card(null,row);
        card.BorderThickness=new(0);card.Padding=new(15,13,10,13);card.Margin=new(0,0,0,8);
        return card;
    }
}

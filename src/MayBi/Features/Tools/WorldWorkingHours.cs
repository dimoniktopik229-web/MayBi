using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

public sealed record WorkingCity(string ZoneId,TimeOnly Start,TimeOnly End);

public sealed class WorldHoursDocument
{
    public bool Clock24Hour {get;set;}=true;
    public List<WorkingCity> Cities {get;set;}=[];
}

internal static class WorldWorkingHours
{
    internal static bool TryLocalInstant(DateTime local,TimeZoneInfo zone,out DateTimeOffset instant,out bool ambiguous)
    {
        local=DateTime.SpecifyKind(local,DateTimeKind.Unspecified);
        instant=default;ambiguous=false;
        if(zone.IsInvalidTime(local))return false;
        ambiguous=zone.IsAmbiguousTime(local);
        var offset=ambiguous?zone.GetAmbiguousTimeOffsets(local).Max():zone.GetUtcOffset(local);
        instant=new DateTimeOffset(local,offset);
        return true;
    }

    internal static bool IsWorking(TimeOnly local,TimeOnly start,TimeOnly end)
        =>start<end?local>=start&&local<end:start>end&&(local>=start||local<end);
}

internal sealed partial class MayBiTools
{
    private FrameworkElement WorldHoursPage()
    {
        var doc=App.Store.Load<WorldHoursDocument>("world-hours");
        var zones=TimeZoneInfo.GetSystemTimeZones();
        var byId=zones.ToDictionary(z=>z.Id,StringComparer.OrdinalIgnoreCase);
        doc.Cities=(doc.Cities??[]).Where(city=>city!=null&&city.ZoneId!=null&&byId.ContainsKey(city.ZoneId))
            .DistinctBy(city=>city.ZoneId,StringComparer.OrdinalIgnoreCase).Take(8).ToList();
        var content=new StackPanel();
        var date=new DatePicker{SelectedDate=DateTime.Today,DisplayDateStart=DateTime.Today.AddYears(-2),DisplayDateEnd=DateTime.Today.AddYears(2)};
        UI.LocalizedName(date,"Meeting date");content.Children.Add(date);
        var reference=UI.Text("",13);reference.Margin=new(0,7,0,3);content.Children.Add(reference);
        var time=new Slider{Minimum=0,Maximum=1435,TickFrequency=5,SmallChange=5,LargeChange=30,IsSnapToTickEnabled=true,
            Value=Math.Floor(DateTime.Now.TimeOfDay.TotalMinutes/5)*5};UI.LocalizedName(time,"Meeting time in your time zone");content.Children.Add(time);
        var status=UI.Text("",11,UI.Muted);Accessibility.Live(status);
        var rows=new StackPanel{Margin=new(0,7,0,8)};content.Children.Add(rows);
        var hint=UI.Text("",11,UI.Muted);content.Children.Add(hint);
        var editor=new StackPanel();
        var cityPicker=new ComboBox{ItemsSource=zones,DisplayMemberPath=nameof(TimeZoneInfo.DisplayName),SelectedValuePath=nameof(TimeZoneInfo.Id),IsTextSearchEnabled=true};
        var start=UI.Input("Working hours start","09:00");var end=UI.Input("Working hours end","18:00");
        WorkingCity? editing=null;
        var cityLabels=new Dictionary<string,(TextBlock Time,TextBlock Hours)>(StringComparer.OrdinalIgnoreCase);
        string Format(TimeOnly t)=>t.ToString(doc.Clock24Hour?"HH:mm":"h:mm tt",Localization.DisplayCulture);
        void Save()
        {
            try{App.Store.Save("world-hours",doc);status.Text="";}
            catch(Exception ex){App.Store.Log(ex);status.Text=Localization.Text("Could not save working hours.");}
        }
        void Draw()
        {
            rows.Visibility=Visibility.Collapsed;hint.Text="";
            if(date.SelectedDate is not DateTime day){reference.Text=Localization.Text("Choose a date for the meeting.");return;}
            DateTime local=day.Date.AddMinutes(time.Value);
            reference.Text=Localization.Format("{0} · your time",Format(TimeOnly.FromDateTime(local)));
            if(!WorldWorkingHours.TryLocalInstant(local,TimeZoneInfo.Local,out var instant,out bool repeated))
            {hint.Text=Localization.Text("This local time is skipped when the clock changes.");return;}
            if(repeated)hint.Text=Localization.Text("This local time occurs twice. The earlier occurrence is shown.");
            else if(doc.Cities.Count==0)hint.Text=Localization.Text("Add a city to compare its working hours.");
            foreach(var city in doc.Cities)
            {
                var zone=byId[city.ZoneId];var inCity=TimeZoneInfo.ConvertTime(instant,zone);
                var localTime=TimeOnly.FromDateTime(inCity.DateTime);
                bool working=WorldWorkingHours.IsWorking(localTime,city.Start,city.End);
                cityLabels[city.ZoneId].Time.Text=inCity.ToString("ddd, d MMM",Localization.DisplayCulture)+" · "+Format(localTime);
                cityLabels[city.ZoneId].Hours.Text=Format(city.Start)+" – "+Format(city.End)+" · "+Localization.Text(working?"At work":"Outside working hours");
            }
            rows.Visibility=Visibility.Visible;
        }
        void Rebuild()
        {
            rows.Children.Clear();cityLabels.Clear();
            foreach(var city in doc.Cities)
            {
                var cityRow=new DockPanel();var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
                DockPanel.SetDock(actions,Dock.Right);cityRow.Children.Add(actions);
                var edit=UI.CaptionButton("Edit",()=>Edit(city));actions.Children.Add(edit);
                var remove=UI.CaptionButton("Remove",()=>{if(editing==city)editing=null;doc.Cities.Remove(city);Save();Rebuild();});actions.Children.Add(remove);
                var labels=new StackPanel();labels.Children.Add(UI.Text(byId[city.ZoneId].DisplayName,12));
                var local=UI.Text("",16);var hours=UI.Text("",11,UI.Muted);
                labels.Children.Add(local);labels.Children.Add(hours);cityLabels.Add(city.ZoneId,(local,hours));
                cityRow.Children.Add(labels);rows.Children.Add(new Border{Child=cityRow,Padding=new(10),Margin=new(0,0,0,6),CornerRadius=new(9),Background=MayFinderAppearance.Tile});
            }
            Draw();
        }
        var format=new CheckBox{Content=Localization.Text("24-hour clock"),IsChecked=doc.Clock24Hour,Margin=new(0,3,0,4)};
        format.Click+=(_,_)=>{doc.Clock24Hour=format.IsChecked==true;Save();Draw();};content.Children.Add(format);
        content.Children.Add(editor);
        UI.LocalizedName(cityPicker,"City time zone");editor.Children.Add(cityPicker);
        editor.Children.Add(UI.Caption("Working interval (HH:mm)",11,UI.Muted));
        start.MaxLength=end.MaxLength=5;editor.Children.Add(start);editor.Children.Add(end);
        void Edit(WorkingCity city)
        {
            editing=city;cityPicker.SelectedValue=city.ZoneId;start.Text=city.Start.ToString("HH:mm",CultureInfo.InvariantCulture);
            end.Text=city.End.ToString("HH:mm",CultureInfo.InvariantCulture);editor.BringIntoView();cityPicker.Focus();
        }
        editor.Children.Add(UI.CaptionButton("Save city hours",()=>
        {
            if(cityPicker.SelectedValue is not string id||!TimeOnly.TryParseExact(start.Text.Trim(),["H:mm","HH:mm"],CultureInfo.InvariantCulture,DateTimeStyles.None,out var from)
                ||!TimeOnly.TryParseExact(end.Text.Trim(),["H:mm","HH:mm"],CultureInfo.InvariantCulture,DateTimeStyles.None,out var to)||from==to)
            {status.Text=Localization.Text("Choose a city and two different times in HH:mm.");return;}
            int index=doc.Cities.FindIndex(city=>city.ZoneId==id);
            if(editing is not null&&editing.ZoneId!=id&&index>=0){status.Text=Localization.Text("This city is already listed.");return;}
            if(editing is object)index=doc.Cities.IndexOf(editing);
            if(index<0&&doc.Cities.Count==8){status.Text=Localization.Text("Remove a city before adding another.");return;}
            var entry=new WorkingCity(id,from,to);
            if(index>=0)doc.Cities[index]=entry;else doc.Cities.Add(entry);
            editing=null;Save();Rebuild();
        }));
        content.Children.Add(status);
        date.SelectedDateChanged+=(_,_)=>Draw();time.ValueChanged+=(_,_)=>Draw();Rebuild();
        return content;
    }
}

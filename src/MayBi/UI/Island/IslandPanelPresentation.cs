using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace MayBi;

// The panel is shared by its native host and the Settings host. The caller
// supplies the widget data and the commands appropriate to that host.
internal static class IslandPanelPresentation
{
    internal static IEnumerable<WidgetSetting> Widgets(Settings s,string? extra=null)=>
        s.Widgets.Where(widget=>widget.Id!="system"&&(widget.Enabled||widget.Id==extra)&&
            (!s.CompactLayout||s.StatusTabEnabled||PageFor(widget.Id)!="status"));

    internal static string PageFor(string widget)=>Settings.ToolNames.ContainsKey(widget)?widget:widget switch
    {
        "media" or "volume"=>"media",
        "timer" or "focus"=>"focus",
        "stopwatch"=>"stopwatch","voice"=>"voice","shortcuts"=>"access","tools"=>"tools",
        "quick-access"=>QuickAccessCatalog.PageId,_=>"status"
    };

    internal static string PageName(string page)=>Localization.Text(Settings.ToolNames.TryGetValue(page,out var tool)?tool:page switch
    {
        "media"=>"Media","focus"=>"Focus","stopwatch"=>"Stopwatch","voice"=>"May Ai voice",
        "status"=>"Status","tools"=>"Tools","quick-access"=>"Quick access",_=>"Launch"
    });

    internal static string[] Pages(IEnumerable<WidgetSetting> widgets)=>widgets.Select(widget=>PageFor(widget.Id)).Distinct().ToArray();
    internal static double Frame(bool compact)=>compact?44:26;
    internal static double Top(bool compact)=>compact?20:10;
    // Leave a DIP above and below the character even at the smallest island size.
    internal static double CharacterSize(double height)=>Math.Clamp(height-2,26,35);

    internal static Button ClosedCharacter(AssistantOrb orb,Action open)
    {
        var button=AssistantOrb.Launcher("AI character on island",open,orb);
        button.MinHeight=24;
        button.Margin=new(0,0,9,0);
        button.HorizontalAlignment=HorizontalAlignment.Right;
        button.VerticalAlignment=VerticalAlignment.Center;
        button.ToolTip=Localization.Text("AI companion · hover to meet · click to chat");
        return button;
    }
    internal static string HoverName(string id)=>id=="media"?"Music":Settings.Names.GetValueOrDefault(id)??id;

    internal static (StackPanel Page,TextBlock Detail) HoverHeading(string id)
    {
        var detail=UI.Text("",id=="clock"?30:12,UI.Muted);
        detail.Margin=new(0,9,0,8);
        return(new StackPanel{Children={UI.Heading(Localization.Text(HoverName(id)),13),detail}},detail);
    }

    internal static (Grid Page,TextBlock Time,TextBlock Detail,ProgressBar Progress) HoverCountdown(string id,bool detailed)
    {
        var page=new Grid();
        foreach(double height in new[]{detailed?24d:18d,detailed?48d:46d,12,32})page.RowDefinitions.Add(new(){Height=new(height)});
        var detail=UI.Caption(id=="timer"?"Timer":"Focus",11,UI.Muted);
        page.Children.Add(detail);
        var time=UI.Text("",32);
        time.FontWeight=FontWeights.Medium;
        Typography.SetNumeralAlignment(time,FontNumeralAlignment.Tabular);
        Grid.SetRow(time,1);
        page.Children.Add(time);
        var bar=new ProgressBar{Minimum=0,Maximum=1,Height=2,Background=UI.Brush("#35FFFFFF"),Foreground=UI.Brush("#DCDAD5"),BorderThickness=new(0)};
        Grid.SetRow(bar,2);
        page.Children.Add(bar);
        return(page,time,detail,bar);
    }

    internal static Button HoverButton(string name,Action action)
    {
        var button=UI.Button(name,action);
        button.SetResourceReference(Control.TemplateProperty,"ToolRowTemplate");
        button.Background=Brushes.Transparent;
        button.BorderThickness=new(0);
        button.Padding=new(3);
        button.Margin=new(0);
        button.MinHeight=22;
        button.HorizontalContentAlignment=HorizontalAlignment.Center;
        return button;
    }

    internal static Button HoverArrow(bool right,Action action)
    {
        var button=HoverButton(right?"Next preview":"Previous preview",action);
        button.Width=24;
        button.Height=22;
        button.Content=new System.Windows.Shapes.Path
        {
            Data=Geometry.Parse(right?"M1,1 L5,5 1,9":"M5,1 L1,5 5,9"),
            Stroke=UI.Brush("#BFC2CA"),StrokeThickness=1.3,Width=5,Height=9
        };
        button.ToolTip=Localization.Text(right?"Next · drag left":"Previous · drag right");
        return button;
    }

    internal static (Grid Host,Border Dot) Bell(double size,Brush accent,Action open)
    {
        var host=new Grid{Width=size,Height=size};
        var bell=Icons.Button("bell","Notifications",open,false,size);
        bell.Margin=new(0);
        bell.Background=Brushes.Transparent;
        host.Children.Add(bell);
        var dot=new Border
        {
            Width=7,Height=7,CornerRadius=new(3.5),Background=accent,HorizontalAlignment=HorizontalAlignment.Right,
            VerticalAlignment=VerticalAlignment.Top,Margin=new(0,3,3,0),IsHitTestVisible=false
        };
        host.Children.Add(dot);
        return(host,dot);
    }

    internal static Button SettingsButton(Action open,bool compact)
    {
        var button=Icons.Button("settings","Settings",open,false,28);
        button.Content=Icons.Create("settings",15);
        button.Padding=new(6.5);
        button.Tag=new CornerRadius(8);
        button.Margin=compact?new(4,0,0,0):new(0);
        button.Background=Brushes.Transparent;
        return button;
    }

    internal static (Grid Layout,StackPanel Tabs,ScrollViewer Strip) Navigation(double sectionGap,FrameworkElement launcher,FrameworkElement bell,Button settings)
    {
        var navigation=new Grid{Tag="panel-navigation",Margin=new(0,0,0,sectionGap)};
        navigation.ColumnDefinitions.Add(new(){Width=new GridLength(60)});
        navigation.ColumnDefinitions.Add(new());
        navigation.ColumnDefinitions.Add(new(){Width=new GridLength(60)});
        launcher.HorizontalAlignment=HorizontalAlignment.Left;
        navigation.Children.Add(launcher);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Children={bell,settings}};
        Grid.SetColumn(actions,2);
        navigation.Children.Add(actions);
        var tabs=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
        var strip=new ScrollViewer
        {
            Tag="panel-navigation-scroll",Content=tabs,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalContentAlignment=HorizontalAlignment.Center
        };
        // The tabs sit in one soft rounded track, whichever tab style is chosen (dots, bars, icons or icons with labels).
        tabs.Margin=new(3);
        var track=new Border{Tag="panel-navigation-track",CornerRadius=new(16),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false,
            Background=Accessibility.HighContrast?Brushes.Transparent:UI.Brush("#12FFFFFF")};
        void FitTrack(){track.Width=System.Math.Max(0,System.Math.Min(tabs.ActualWidth+6,strip.ActualWidth));track.Height=tabs.ActualHeight>0?tabs.ActualHeight+6:0;}
        tabs.SizeChanged+=(_,_)=>FitTrack();strip.SizeChanged+=(_,_)=>FitTrack();
        Grid.SetColumn(track,1);
        navigation.Children.Add(track);
        Grid.SetColumn(strip,1);
        navigation.Children.Add(strip);
        return(navigation,tabs,strip);
    }

    internal static DockPanel ClassicHeading(FrameworkElement bell,Button settings)
    {
        var heading=new DockPanel{Margin=new(2,0,4,12)};
        DockPanel.SetDock(settings,Dock.Right);
        heading.Children.Add(settings);
        bell.Margin=new(0,0,6,0);
        DockPanel.SetDock(bell,Dock.Right);
        heading.Children.Add(bell);
        var label=UI.Heading(Localization.Text("Activity"),18);
        label.FontWeight=FontWeights.SemiBold;
        heading.Children.Add(label);
        return heading;
    }

    internal static bool SmallCard(string id)=>id is "timer" or "focus" or "clock" or "system" or "battery";

    internal static void SizeClassicCard(Border card,string id,double width)
    {
        bool small=SmallCard(id);
        card.Width=small?(width-10)/2:width;
        card.Margin=new(0,0,small?10:0,10);
        if(small)card.MinHeight=id is "timer" or "focus"?184:120;
    }

    internal static void LayoutCountdowns(Grid row,bool stacked)
    {
        row.RowDefinitions.Clear();
        row.ColumnDefinitions.Clear();
        int index=0;
        foreach(Border module in row.Children)
        {
            if(stacked)row.RowDefinitions.Add(new(){Height=GridLength.Auto});
            else row.ColumnDefinitions.Add(new());
            Grid.SetRow(module,stacked?index:0);
            Grid.SetColumn(module,stacked?0:index);
            module.Padding=stacked?new(0,4,0,4):new(index==0?0:14,4,index==0?14:0,4);
            module.Margin=stacked?new(0,index==0?0:16,0,0):new(index==0?0:8,0,0,0);
            index++;
        }
    }

    internal static void PlaceClosedClock(Grid header,FrameworkElement clock,ClosedClockSlot slot)
    {
        Grid.SetColumn(clock,ClosedClockLayout.Column(slot));
        Grid.SetColumnSpan(clock,slot==ClosedClockSlot.Center?header.ColumnDefinitions.Count:1);
        clock.Margin=new(ClosedClockLayout.Gap(slot),0,0,0);
        clock.HorizontalAlignment=slot switch
        {
            ClosedClockSlot.Leading=>HorizontalAlignment.Left,
            ClosedClockSlot.Center=>HorizontalAlignment.Center,
            _=>HorizontalAlignment.Stretch
        };
    }

    // The weather in place of the date; the island and its settings preview draw it here.
    internal static string ClosedDegrees(double temperature)=>Math.Round(temperature).ToString("0",System.Globalization.CultureInfo.InvariantCulture)+"°";
    internal static void PaintClosedWeather(TextBlock caption,int code,bool day,string degrees,Brush ink)
    {
        caption.Inlines.Clear();caption.ToolTip=null;
        caption.Inlines.Add(new InlineUIContainer(new WeatherArtwork{Width=18,Height=15,Code=code,Day=day,DecorativeMotion=false}){BaselineAlignment=BaselineAlignment.Center});
        caption.Inlines.Add(new Run("  "+degrees){FontSize=12*Accessibility.TextScale,FontWeight=FontWeights.SemiBold,Foreground=ink});
    }
    internal static void PlaceClosedWeather(TextBlock caption,(bool Visible,bool Leading,double MaxWidth) room,double character)
    {
        caption.MaxWidth=room.MaxWidth;
        caption.HorizontalAlignment=room.Leading?HorizontalAlignment.Left:HorizontalAlignment.Right;
        caption.TextAlignment=room.Leading?TextAlignment.Left:TextAlignment.Right;
        caption.Margin=new(0,0,room.Leading?0:character,0);
    }

    // Quiet hours on the closed island: a moon and the time when they end, in place of the clock.
    internal static void PaintQuiet(StackPanel mark,DateTime until,Brush ink,bool clock24)
    {
        mark.Children.Clear();
        // The filled Fluent moon of the mockup; the shared "sleep" icon is an outline.
        var shape=new System.Windows.Shapes.Path{Fill=ink,Data=Geometry.Parse("M16.36 14a7.98 7.98 0 0 1-13.48.54.6.6 0 0 1 .29-.9c3-1.08 4.61-2.33 5.55-4.11.98-1.88 1.24-3.94.55-6.76a.6.6 0 0 1 .61-.73A7.98 7.98 0 0 1 16.36 14")};
        var moon=new Viewbox{Width=15,Height=15,IsHitTestVisible=false,Child=new Canvas{Width=20,Height=20,Children={shape}}};moon.VerticalAlignment=VerticalAlignment.Center;moon.Margin=new(0,0,8,0);mark.Children.Add(moon);
        var words=UI.Text(Localization.Format("Quiet until {0}",until.ToString(clock24?"H:mm":"h:mm tt",System.Globalization.CultureInfo.InvariantCulture)),12.5,ink);
        words.FontFamily=IslandMockupStyle.Font;words.FontWeight=FontWeights.Bold;words.TextWrapping=TextWrapping.NoWrap;words.VerticalAlignment=VerticalAlignment.Center;
        TextOptions.SetTextFormattingMode(words,TextFormattingMode.Ideal);mark.Children.Add(words);
    }

    internal static void PaintClosedDate(TextBlock caption,DateTime day,Func<string,Brush> ink)
    {
        var culture=Localization.DisplayCulture;
        caption.Inlines.Clear();
        caption.Inlines.Add(new Run(day.ToString("ddd",culture).ToUpperInvariant()){FontSize=9*Accessibility.TextScale,Foreground=ink("#9DA3AD")});
        caption.Inlines.Add(new Run("  ·  "){FontSize=9*Accessibility.TextScale,Foreground=ink("#626873")});
        caption.Inlines.Add(new Run(day.ToString("dd",System.Globalization.CultureInfo.InvariantCulture)){FontSize=12*Accessibility.TextScale,FontWeight=FontWeights.SemiBold,Foreground=ink("#E5E8ED")});
        caption.Inlines.Add(new Run(" "+day.ToString("MMM",culture).ToUpperInvariant()){FontSize=10*Accessibility.TextScale,Foreground=ink("#B7BDC7")});
        caption.ToolTip=day.ToString("dddd, dd MMMM yyyy",culture);
    }
}

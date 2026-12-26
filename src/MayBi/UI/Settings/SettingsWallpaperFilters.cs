using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

public sealed partial class SettingsWindow
{
    // One group of ticks beside the wallpaper cards: within a group any choice fits, between groups all of them must.
    private sealed class WallpaperFilterGroup(string id,string title,int columns,params (string Id,string Label)[] choices)
    {
        internal string Id=>id;
        internal string Title=>title;
        internal int Columns=>columns;
        internal IReadOnlyList<(string Id,string Label)> Choices=>choices;
        internal HashSet<string> Chosen {get;}=new(StringComparer.Ordinal);
        // What stays ticked after "Clear".
        internal string[] Usual {get;init;}=[];
        internal bool Open {get;set;}=true;
        internal bool Any(params string?[] facts)=>Chosen.Count==0||facts.Any(fact=>fact!=null&&Chosen.Contains(fact));
    }

    // Mockup mk28-14: "Filters", "Clear", then groups that fold; the badge counts what is ticked.
    private sealed class WallpaperFilterCard
    {
        private readonly WallpaperFilterGroup[] groups;
        private readonly List<Action> paint=new();
        private readonly List<(WallpaperFilterGroup Group,string Id,CheckBox Box)> ticks=new();
        private readonly Button clear;
        private bool quiet;
        internal Border View {get;}
        internal event Action? Changed;

        internal WallpaperFilterCard(string id,string name,params WallpaperFilterGroup[] groups)
        {
            this.groups=groups;
            var body=new StackPanel();
            var head=new DockPanel{Margin=new(0,0,0,9)};
            clear=UI.CaptionButton("Clear¦wallpaper filters",Clear);
            clear.Background=Brushes.Transparent;clear.BorderThickness=new(0);clear.Padding=new(4,2,0,2);clear.MinHeight=0;clear.MinWidth=0;
            clear.Foreground=SettingsTheme.NeutralAccent;clear.FontSize=12*Accessibility.TextScale;clear.FontWeight=FontWeights.SemiBold;clear.Cursor=Cursors.Hand;
            clear.VerticalAlignment=VerticalAlignment.Center;
            MayFinderAppearance.Preserve(clear);WallpaperArea(clear,id+":clear","Clear¦wallpaper filters");
            DockPanel.SetDock(clear,Dock.Right);head.Children.Add(clear);
            var title=UI.Caption("Filters¦wallpaper",14,SettingsTheme.Bone);title.FontWeight=FontWeights.SemiBold;title.VerticalAlignment=VerticalAlignment.Center;
            head.Children.Add(title);body.Children.Add(head);
            foreach(var group in groups)body.Children.Add(Group(id,group));
            View=new Border{Child=body,CornerRadius=new(18),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=SettingsTheme.Card,
                Padding=new(15,13,15,6),VerticalAlignment=VerticalAlignment.Top};
            MayFinderAppearance.Preserve(View);
            WallpaperArea(View,id,name);
            Paint();
        }

        internal bool Active=>groups.Any(group=>!group.Chosen.SetEquals(group.Usual));

        internal IEnumerable<(string Group,string Id,string Label)> Chosen=>groups.SelectMany(group=>group.Choices.Where(choice=>group.Chosen.Contains(choice.Id)).Select(choice=>(group.Id,choice.Id,choice.Label)));

        internal void Set(string group,string id,bool on)
        {
            foreach(var tick in ticks)if(tick.Group.Id==group&&tick.Id==id)tick.Box.IsChecked=on;
        }

        internal void Clear()
        {
            if(!Active)return;
            quiet=true;
            foreach(var tick in ticks)tick.Box.IsChecked=tick.Group.Usual.Contains(tick.Id);
            quiet=false;
            Paint();Changed?.Invoke();
        }

        internal void Fold(bool folded)
        {
            foreach(var group in groups)group.Open=!folded||group.Chosen.Count>0;
            Paint();
        }

        private void Paint(){foreach(var action in paint)action();clear.Visibility=Active?Visibility.Visible:Visibility.Hidden;}

        private FrameworkElement Group(string id,WallpaperFilterGroup group)
        {
            var label=UI.Caption(group.Title,13,SettingsTheme.Bone);label.FontWeight=FontWeights.SemiBold;label.VerticalAlignment=VerticalAlignment.Center;
            var number=UI.Text("",11,SettingsTheme.NeutralAccentInk);number.FontWeight=FontWeights.SemiBold;
            number.HorizontalAlignment=HorizontalAlignment.Center;number.VerticalAlignment=VerticalAlignment.Center;MayFinderAppearance.Preserve(number);
            var badge=new Border{Child=number,MinWidth=16,Height=16,CornerRadius=new(8),Margin=new(7,1,0,0),Background=SettingsTheme.NeutralAccent,VerticalAlignment=VerticalAlignment.Center};
            MayFinderAppearance.Preserve(badge);
            var arrow=new Path{Data=Geometry.Parse("M0,0 L4,4 L8,0"),Stroke=SettingsTheme.Bone,StrokeThickness=1.4,Width=9,Height=5,Stretch=Stretch.Uniform,
                VerticalAlignment=VerticalAlignment.Center,Margin=new(6,1,2,0),RenderTransformOrigin=new(.5,.5)};
            var line=new DockPanel{Background=Brushes.Transparent};
            DockPanel.SetDock(arrow,Dock.Right);line.Children.Add(arrow);
            line.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Children={label,badge}});
            // Two even columns; a long name on the left takes a little from the right one instead of being cut.
            var body=new Grid{Margin=new(0,1,0,8)};
            for(int i=0;i<group.Columns;i++)body.ColumnDefinitions.Add(i<group.Columns-1?new(){Width=GridLength.Auto,MinWidth=88*Accessibility.TextScale}:new());
            var head=UI.CaptionButton(group.Title,()=>{group.Open=!group.Open;Paint();});
            head.Content=line;head.HorizontalContentAlignment=HorizontalAlignment.Stretch;head.Background=Brushes.Transparent;head.BorderThickness=new(0);
            head.Padding=new(0,8,0,7);head.MinHeight=0;head.Tag=new CornerRadius(6);MayFinderAppearance.Preserve(head);
            WallpaperArea(head,id+":group:"+group.Id,group.Title);
            foreach(var (choice,caption) in group.Choices)
            {
                var tick=WallpaperTick(caption);
                WallpaperArea(tick,id+":"+group.Id+":"+choice,caption);
                void Change(object sender,RoutedEventArgs args)
                {
                    if(tick.IsChecked==true)group.Chosen.Add(choice);else group.Chosen.Remove(choice);
                    if(quiet)return;
                    Paint();Changed?.Invoke();
                }
                if(group.Usual.Contains(choice)){tick.IsChecked=true;group.Chosen.Add(choice);}
                tick.Checked+=Change;tick.Unchecked+=Change;
                Grid.SetColumn(tick,body.Children.Count%group.Columns);Grid.SetRow(tick,body.Children.Count/group.Columns);
                if(Grid.GetColumn(tick)==0)body.RowDefinitions.Add(new(){Height=GridLength.Auto});
                if(Grid.GetColumn(tick)==group.Columns-1)tick.Margin=new(0,3.5,0,3.5);else tick.Margin=new(0,3.5,8,3.5);
                ticks.Add((group,choice,tick));body.Children.Add(tick);
            }
            paint.Add(()=>
            {
                body.Visibility=group.Open?Visibility.Visible:Visibility.Collapsed;
                arrow.RenderTransform=new RotateTransform(group.Open?0:-90);
                number.Text=group.Chosen.Count.ToString(CultureInfo.CurrentCulture);
                badge.Visibility=group.Chosen.Count>0?Visibility.Visible:Visibility.Collapsed;
                AutomationProperties.SetItemStatus(head,Localization.Text(group.Open?"Expanded":"Collapsed"));
            });
            return new StackPanel{Children={new Border{Height=1,Background=SettingsTheme.LineSoft},head,body}};
        }
    }

    // A small square tick with its name; the page's usual check boxes are drawn as switches.
    private static CheckBox WallpaperTick(string caption)
    {
        var tick=new CheckBox{Content=UI.Caption(caption,12,SettingsTheme.Bone),Margin=new(0,3.5,4,3.5),Cursor=Cursors.Hand,MinHeight=0,ToolTip=Localization.Text(caption)};
        ((TextBlock)tick.Content).TextWrapping=TextWrapping.NoWrap;((TextBlock)tick.Content).TextTrimming=TextTrimming.CharacterEllipsis;
        MayFinderAppearance.Preserve(tick);
        var row=new FrameworkElementFactory(typeof(DockPanel));row.SetValue(Panel.BackgroundProperty,Brushes.Transparent);
        var box=new FrameworkElementFactory(typeof(Border),"Box");
        box.SetValue(DockPanel.DockProperty,Dock.Left);
        box.SetValue(FrameworkElement.WidthProperty,15d);box.SetValue(FrameworkElement.HeightProperty,15d);
        box.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,8,0));box.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        box.SetValue(Border.CornerRadiusProperty,new CornerRadius(4.5));box.SetValue(Border.BorderThicknessProperty,new Thickness(1.2));
        box.SetValue(Border.BorderBrushProperty,SettingsTheme.Quiet);
        var mark=new FrameworkElementFactory(typeof(Path),"Mark");
        mark.SetValue(Path.DataProperty,Geometry.Parse("M0,3 L3,6 L8,0"));mark.SetValue(Shape.StrokeProperty,SettingsTheme.NeutralAccentInk);mark.SetValue(Shape.StrokeThicknessProperty,1.8);
        mark.SetValue(Shape.StretchProperty,Stretch.Uniform);mark.SetValue(FrameworkElement.WidthProperty,8.5);mark.SetValue(FrameworkElement.HeightProperty,7d);
        mark.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);mark.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        mark.SetValue(UIElement.VisibilityProperty,Visibility.Collapsed);
        box.AppendChild(mark);row.AppendChild(box);
        var content=new FrameworkElementFactory(typeof(ContentPresenter));content.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        row.AppendChild(content);
        var template=new ControlTemplate(typeof(CheckBox)){VisualTree=row};
        foreach(var property in new[]{UIElement.IsMouseOverProperty,UIElement.IsKeyboardFocusedProperty})
        {
            var over=new Trigger{Property=property,Value=true};
            over.Setters.Add(new Setter(Border.BorderBrushProperty,SettingsTheme.NeutralAccent,"Box"));template.Triggers.Add(over);
        }
        var on=new Trigger{Property=ToggleButton.IsCheckedProperty,Value=true};
        on.Setters.Add(new Setter(Border.BackgroundProperty,SettingsTheme.NeutralAccent,"Box"));
        on.Setters.Add(new Setter(Border.BorderBrushProperty,SettingsTheme.NeutralAccent,"Box"));
        on.Setters.Add(new Setter(UIElement.VisibilityProperty,Visibility.Visible,"Mark"));
        template.Triggers.Add(on);
        tick.Template=template;
        return tick;
    }

    // The search line shared by the library and the Workshop: a rounded field with a magnifier and a hint inside.
    private static Border WallpaperSearchField(TextBox input,string hint)
    {
        input.MinHeight=0;input.Margin=new(0);input.Padding=new(0,0,8,0);input.BorderThickness=new(0);input.Background=Brushes.Transparent;
        input.VerticalContentAlignment=VerticalAlignment.Center;input.FontSize=13*Accessibility.TextScale;
        MayFinderAppearance.Preserve(input);input.Foreground=SettingsTheme.Bone;input.CaretBrush=SettingsTheme.Bone;
        var glass=new Path{Data=Geometry.Parse("M5,0 A5,5 0 1 1 4.99,0 M8.6,8.6 L12.4,12.4"),Stroke=SettingsTheme.Quiet,StrokeThickness=1.3,Width=12.5,Height=12.5,Stretch=Stretch.Uniform,
            Margin=new(15,0,10,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
        var placeholder=UI.Caption(hint,13,SettingsTheme.Quiet);placeholder.IsHitTestVisible=false;placeholder.VerticalAlignment=VerticalAlignment.Center;
        placeholder.TextWrapping=TextWrapping.NoWrap;placeholder.TextTrimming=TextTrimming.CharacterEllipsis;placeholder.Margin=new(2,0,0,0);
        var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});grid.ColumnDefinitions.Add(new());
        Grid.SetColumn(input,1);Grid.SetColumn(placeholder,1);
        grid.Children.Add(glass);grid.Children.Add(input);grid.Children.Add(placeholder);
        var frame=new Border{Child=grid,Height=38*Math.Max(1,Accessibility.TextScale),CornerRadius=new(12),BorderThickness=new(1),BorderBrush=SettingsTheme.Line,Background=SettingsTheme.Card,Cursor=Cursors.IBeam};
        MayFinderAppearance.Preserve(frame);
        input.TextChanged+=(_,_)=>placeholder.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        input.GotKeyboardFocus+=(_,_)=>frame.BorderBrush=SettingsTheme.NeutralAccent;
        input.LostKeyboardFocus+=(_,_)=>frame.BorderBrush=SettingsTheme.Line;
        frame.MouseLeftButtonDown+=(_,_)=>input.Focus();
        return frame;
    }

    // The one filled button of a view: accent fill with dark ink, 12 px corners.
    private static Button WallpaperAccentButton(Button button,string? caption=null)
    {
        if(caption!=null)button.Content=Localization.Text(caption);
        button.Background=SettingsTheme.NeutralAccent;button.Foreground=SettingsTheme.NeutralAccentInk;button.BorderThickness=new(0);button.BorderBrush=Brushes.Transparent;
        button.Tag=new CornerRadius(12);button.FontWeight=FontWeights.SemiBold;button.Cursor=Cursors.Hand;button.MinHeight=0;
        MayFinderAppearance.Preserve(button);
        return button;
    }

    // Search, order and one action on a line; the extras move under the search when the page is narrow.
    private static Grid WallpaperToolbar(FrameworkElement search,params FrameworkElement[] extras)
    {
        var bar=new Grid{Margin=new(0,14,0,12)};
        bar.ColumnDefinitions.Add(new());bar.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        bar.RowDefinitions.Add(new(){Height=GridLength.Auto});bar.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var side=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        foreach(var extra in extras){extra.Margin=new(10,0,0,0);side.Children.Add(extra);}
        bar.Children.Add(search);bar.Children.Add(side);
        bar.SizeChanged+=(_,args)=>
        {
            if(!args.WidthChanged)return;
            bool line=bar.ActualWidth>=560*Accessibility.TextScale;
            Grid.SetColumnSpan(search,line?1:2);Grid.SetColumn(side,line?1:0);Grid.SetRow(side,line?0:1);
            side.Margin=line?new(0):new(-10,10,0,0);
        };
        return bar;
    }

    // Filters on the left, cards in the middle and, when given, the panel of the chosen wallpaper on the right.
    private static Grid WallpaperColumns(WallpaperFilterCard filters,FrameworkElement cards,FrameworkElement? side)
    {
        var grid=new Grid();
        for(int i=0;i<3;i++)grid.ColumnDefinitions.Add(new());
        for(int i=0;i<3;i++)grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
        grid.Children.Add(filters.View);grid.Children.Add(cards);if(side!=null)grid.Children.Add(side);
        int shape=-1;
        void Arrange()
        {
            double width=grid.ActualWidth/Accessibility.TextScale;
            int next=width>=720?2:width>=560?1:0;
            bool roomy=width>=860;
            grid.ColumnDefinitions[0].Width=next==2?new GridLength((roomy?226:188)*Accessibility.TextScale):new GridLength(0);
            grid.ColumnDefinitions[1].Width=new GridLength(1,GridUnitType.Star);
            grid.ColumnDefinitions[2].Width=side!=null&&next>0?new GridLength((roomy?262:234)*Accessibility.TextScale):new GridLength(0);
            if(shape==next)return;
            shape=next;
            Grid.SetColumnSpan(filters.View,next==2?1:3);
            Grid.SetColumn(cards,1);Grid.SetRow(cards,next==2?0:1);
            Grid.SetColumn(filters.View,0);
            cards.Margin=new(next==2?12:0,0,side!=null&&next>0?12:0,0);
            filters.View.Margin=new(0,0,0,next==2?0:12);
            if(side!=null){Grid.SetColumn(side,next>0?2:1);Grid.SetRow(side,next==2?0:next==1?1:2);side.Margin=new(0,next==0?12:0,0,0);}
            // Above the cards the groups stay folded, so the pictures are still in sight.
            filters.Fold(next<2);
        }
        grid.SizeChanged+=(_,args)=>{if(args.WidthChanged)Arrange();};
        return grid;
    }
}

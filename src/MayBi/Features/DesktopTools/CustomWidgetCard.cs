using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MayBi;

// The window and editor have the same card and meter layout. The window owns
// the data sources and actions. The editor supplies sample values and no actions.
internal sealed partial class CustomWidgetCard
{
    private readonly CustomWidgetDefinition definition;
    private readonly MayFinderAppearance.Palette palette;
    private readonly Dictionary<string, TextBlock> values = new();
    private readonly Dictionary<string, ProgressBar> fills = new();
    private readonly Dictionary<string, WidgetVectorMeter> rings = new();
    private readonly Dictionary<string, WidgetCompactFill> compactFills = new();
    private readonly WrapPanel? tiles;
    private readonly List<Action<Func<string,string>>> heroes = new();
    private readonly Func<(ImageSource? Art,bool Playing)>? media;
    private readonly Action<string>? command;
    internal StackPanel Body { get; } = new();
    internal StackPanel Details { get; } = new();

    internal CustomWidgetCard(CustomWidgetDefinition definition, MayFinderAppearance.Palette palette,
        Action? close = null, Action? open = null, Action? quick = null, MouseButtonEventHandler? drag = null,
        Func<(ImageSource? Art,bool Playing)>? media = null, Action<string>? command = null)
    {
        this.media = media; this.command = command;
        this.definition = definition;
        // A card with its own background does not follow the panel theme.
        bool look = definition.Background.Length > 0;
        if (look) palette = WidgetLook.Palette;
        this.palette = palette;
        if (look && WidgetPresentation.CustomStyle(definition.Style) == "Standard")
        {
            BuildLook(close, open, quick, drag);
            return;
        }
        if (look) MayFinderAppearance.Preserve(Body);
        Body.Margin = definition.Compact ? new(8) : new(12);
        var header = new DockPanel { Margin = new(0, 0, 0, 7), LastChildFill = true };
        var hide = Button("Hide custom widget", close);
        hide.Content = Icons.Create("x", 11, palette.Ink);
        hide.Width = 25;
        hide.MinHeight = 24;
        hide.Margin = new(3, 0, 0, 0);
        hide.Padding = new(0);
        DockPanel.SetDock(hide, Dock.Right);
        header.Children.Add(hide);
        if (definition.ClickAction.Length > 0)
        {
            var action = Button("Open widget action", open);
            action.Content = Icons.Create("external-link", 12, palette.Ink);
            action.Width = 24;
            action.Padding = new(3);
            DockPanel.SetDock(action, Dock.Right);
            header.Children.Add(action);
        }
        if (definition.HeaderIcon.Length > 0)
        {
            var icon = Icons.Create(definition.HeaderIcon, 15, palette.Ink);
            icon.Margin = new(0, 0, 6, 0);
            DockPanel.SetDock(icon, Dock.Left);
            header.Children.Add(icon);
        }
        var title = UI.Text(string.IsNullOrWhiteSpace(definition.Name) ? Localization.Text("Custom widget") : definition.Name, 12, palette.Ink);
        title.FontWeight = FontWeights.SemiBold;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.TextWrapping = TextWrapping.NoWrap;
        if (WidgetPresentation.CustomStyle(definition.Style) != "Standard")
        {
            title.ToolTip = title.Text;
            if (palette.Style == "Glass" && !Accessibility.HighContrast && !Motion.SimplifyEffects)
                title.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = System.Windows.Media.Colors.Black, Opacity = 0.9, BlurRadius = 4, ShadowDepth = 0 };
        }
        if (drag != null)
        {
            header.Cursor = Cursors.SizeAll;
            title.MouseLeftButtonDown += drag;
        }
        header.Children.Add(title);
        Body.Children.Add(header);
        Body.Children.Add(Details);
        // A clock or player card is its own picture: the title bar appears only under the pointer.
        if(definition.Blocks.All(CustomWidgetCatalog.IsHero))
        {
            header.Opacity=0;header.Margin=new(0);
            Body.MouseEnter+=(_,_)=>header.Opacity=1;Body.MouseLeave+=(_,_)=>header.Opacity=0;
            header.IsKeyboardFocusWithinChanged+=(_,_)=>header.Opacity=header.IsKeyboardFocusWithin||Body.IsMouseOver?1:0;
            if(drag!=null){Body.Background=Brushes.Transparent;Details.Background=Brushes.Transparent;Details.Cursor=Cursors.SizeAll;Details.MouseLeftButtonDown+=drag;}
        }
        if(WidgetPresentation.CustomStyle(definition.Style)!="Standard")
        {
            tiles=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Left};
            Details.Children.Add(tiles);
        }
        foreach (var id in definition.Blocks) AddBlock(id, quick);
    }

    private Button Button(string caption, Action? invoke)
    {
        var button = UI.CaptionButton(caption, invoke ?? (() => { }));
        if (invoke == null)
        {
            button.IsHitTestVisible = false;
            button.Focusable = false;
            button.IsTabStop = false;
            button.Background = palette.Tile;
            button.BorderBrush = palette.Line;
            button.Foreground = palette.Ink;
        }
        return button;
    }

    private void AddBlock(string id, Action? quick)
    {
        if(CustomWidgetCatalog.IsHero(id)){if(id=="music")AddPlayer();else if(id=="tasks")AddTasks();else if(id=="brightness")AddBrightness();else AddBigDate();return;}
        if(tiles!=null){AddCompactBlock(id,quick);return;}
        if (id == "quick")
        {
            var link = Button("Quick access", quick);
            link.Margin = new(0, 2, 0, 2);
            Details.Children.Add(link);
            return;
        }
        var block = CustomWidgetCatalog.Blocks.First(item => item.Id == id);
        bool meter = definition.MetricFill && WidgetPresentation.IsMeter(id);
        FrameworkElement icon = Icons.Create(block.Icon, 15, palette.Ink);
        if (meter && definition.Presentation == "Ring")
        {
            var ring = new WidgetVectorMeter(true);
            rings[id] = ring;
            icon = ring;
        }
        icon.Margin = new(0, 0, 7, 0);
        icon.VerticalAlignment = VerticalAlignment.Center;
        var row = new Grid { Margin = definition.Compact ? new(0, 1, 0, 1) : new(0, 3, 0, 3) };
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new());
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.Children.Add(icon);
        var label = UI.Caption(block.Caption, 11, palette.Muted);
        label.VerticalAlignment = VerticalAlignment.Center;
        label.Margin = new(0, 0, 6, 0);
        label.Visibility = definition.ShowLabels ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumn(label, 1);
        row.Children.Add(label);
        var value = UI.Text("—", 12, WidgetPresentation.Tint(definition.Tint, palette.Light));
        value.FontWeight = FontWeights.SemiBold;
        value.HorizontalAlignment = HorizontalAlignment.Right;
        value.VerticalAlignment = VerticalAlignment.Center;
        MayFinderAppearance.Preserve(value);
        if (id == "event")
        {
            // Calendar titles can be much longer than a metric. Let the
            // caption and readout use the same column on separate lines.
            row.RowDefinitions.Add(new() { Height = GridLength.Auto });
            row.RowDefinitions.Add(new() { Height = GridLength.Auto });
            Grid.SetRowSpan(icon, 2);
            Grid.SetRow(value, 1);
            Grid.SetColumn(value, 1);
            Grid.SetColumnSpan(label, 2);
            Grid.SetColumnSpan(value, 2);
            value.HorizontalAlignment = HorizontalAlignment.Left;
        }
        else
        {
            Grid.SetColumn(value, 2);
        }
        row.Children.Add(value);
        values[id] = value;
        Details.Children.Add(row);
        if (meter && definition.Presentation == "Fill")
        {
            var fill = new ProgressBar { Minimum = 0, Maximum = 100, Height = 3, Margin = new(0, 0, 0, 3), IsHitTestVisible = false };
            fills[id] = fill;
            Details.Children.Add(fill);
        }
    }

    private TextBlock Line(double size,Brush ink,TextAlignment align=TextAlignment.Left)
    {
        var line=UI.Text("",size,ink);
        line.TextAlignment=align;line.TextTrimming=TextTrimming.CharacterEllipsis;line.TextWrapping=TextWrapping.NoWrap;
        MayFinderAppearance.Preserve(line);
        return line;
    }

    // Day name in wide spaced capitals, the date and the time under it. text("bigdate") is "day\ndate\ntime".
    private void AddBigDate()
    {
        var day=Line(34,palette.Ink);day.FontFamily=SettingsTheme.Display;day.FontWeight=FontWeights.Light;
        var date=Line(12,palette.Muted,TextAlignment.Center);date.Margin=new(0,2,0,0);
        var time=Line(22,WidgetPresentation.Tint(definition.Tint,palette.Light),TextAlignment.Center);time.FontWeight=FontWeights.Light;time.Margin=new(0,8,0,0);
        // A long day name shrinks to the card instead of being cut off.
        var fit=new Viewbox{Child=day,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Center};
        Details.Children.Add(new StackPanel{Margin=new(4,2,4,8),Children={fit,date,time}});
        heroes.Add(text=>
        {
            var parts=text("bigdate").Split('\n');
            if(parts.Length<3)return;
            day.Text=SettingsWindow.SpacedTitle(parts[0]);date.Text=SettingsWindow.SpacedTitle(parts[1]);time.Text=parts[2];
        });
    }

    private void AddPlayer()
    {
        var note=Icons.Create("play",20,palette.Muted);note.HorizontalAlignment=HorizontalAlignment.Center;note.VerticalAlignment=VerticalAlignment.Center;
        var picture=new Image{Stretch=Stretch.UniformToFill};
        var cover=new Border{Width=60,Height=60,CornerRadius=new(12),Background=palette.Tile,Child=new Grid{Children={note,picture}},VerticalAlignment=VerticalAlignment.Center};
        cover.SizeChanged+=(_,_)=>cover.Clip=new RectangleGeometry(new Rect(cover.RenderSize),12,12);
        var title=Line(13,palette.Ink);title.FontWeight=FontWeights.SemiBold;
        var artist=Line(11,palette.Muted);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(-5,4,0,0)};
        Button Transport(string glyph,string name,string verb)
        {
            var button=Button(name,command==null?null:()=>command(verb));
            button.Content=Icons.Create(glyph,13,palette.Ink);
            button.Width=28;button.Height=26;button.MinHeight=0;button.Padding=new(0);button.Margin=new(0,0,4,0);
            button.Background=Brushes.Transparent;button.BorderBrush=Brushes.Transparent;
            MayFinderAppearance.Preserve(button);
            UI.LocalizedName(button,name);
            buttons.Children.Add(button);
            return button;
        }
        Transport("previous","Previous","previous");
        var toggle=Transport("play","Play","toggle");
        Transport("next","Next","next");
        var words=new StackPanel{Margin=new(12,0,0,0),VerticalAlignment=VerticalAlignment.Center,Children={title,artist,buttons}};
        var row=new DockPanel{Margin=new(0,0,0,0)};
        DockPanel.SetDock(cover,Dock.Left);row.Children.Add(cover);row.Children.Add(words);
        Details.Children.Add(row);
        bool? playing=null;
        heroes.Add(text=>
        {
            var parts=text("music").Split('\n');
            title.Text=parts[0];artist.Text=parts.Length>1?parts[1]:"";
            var now=media?.Invoke()??(null,false);
            if(!ReferenceEquals(picture.Source,now.Art))picture.Source=now.Art;
            note.Visibility=now.Art==null?Visibility.Visible:Visibility.Collapsed;
            if(playing==now.Playing)return;
            playing=now.Playing;
            toggle.Content=Icons.Create(now.Playing?"pause":"play",13,palette.Ink);
        });
    }

    private void AddCompactBlock(string id,Action? quick)
    {
        var block=CustomWidgetCatalog.Blocks.First(item=>item.Id==id);
        double size=WidgetPresentation.CompactTileSize(definition.Width,definition.Compact);
        var content=new Grid{ClipToBounds=true};
        var tile=new Border
        {
            Width=size,Height=size,Margin=new(3),CornerRadius=new(11),Background=palette.Tile,
            BorderBrush=palette.Line,BorderThickness=new(.7),Child=content,
            ToolTip=Localization.Text(block.Caption)
        };
        AutomationProperties.SetAutomationId(tile,"custom-widget-tile:"+id);
        AutomationProperties.SetName(tile,Localization.Text(block.Caption));
        // Own every color in this subtree; the runtime rebuilds on theme changes.
        MayFinderAppearance.Preserve(tile);
        tiles!.Children.Add(tile);
        bool meter=definition.MetricFill&&WidgetPresentation.IsMeter(id);
        if(meter&&definition.Presentation=="Fill")
        {
            var fill=new WidgetCompactFill(definition.Style=="Segmented"){IsHitTestVisible=false};
            AutomationProperties.SetAutomationId(fill,"custom-widget-fill:"+id);
            compactFills[id]=fill;content.Children.Add(fill);
        }
        var layout=new Grid{Margin=new(5,5,5,definition.Style=="Segmented"&&meter&&definition.Presentation=="Fill"?11:5)};
        layout.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        if(definition.ShowLabels)layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var iconHost=new Grid{Width=28,Height=28,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        if(meter&&definition.Presentation=="Ring")
        {
            var ring=new WidgetVectorMeter(true);rings[id]=ring;iconHost.Children.Add(ring);
        }
        var icon=Icons.Create(block.Icon,meter&&definition.Presentation=="Ring"?14:21,WidgetPresentation.Tint(definition.Tint,palette.Light));
        icon.HorizontalAlignment=HorizontalAlignment.Center;icon.VerticalAlignment=VerticalAlignment.Center;
        AutomationProperties.SetAutomationId(icon,"custom-widget-icon:"+id);
        iconHost.Children.Add(icon);layout.Children.Add(iconHost);
        if(id=="quick")
        {
            var link=Button("Quick access",quick);link.Content=Icons.Create(block.Icon,21,palette.Ink);
            link.HorizontalAlignment=HorizontalAlignment.Center;link.VerticalAlignment=VerticalAlignment.Center;
            link.Padding=new(2);link.MinHeight=0;iconHost.Children.Clear();
            AutomationProperties.SetAutomationId(link,"custom-widget-icon:"+id);iconHost.Children.Add(link);
        }
        else
        {
            var value=UI.Text("—",size<72?11:13,WidgetPresentation.Tint(definition.Tint,palette.Light));
            value.FontWeight=FontWeights.SemiBold;value.TextTrimming=TextTrimming.CharacterEllipsis;value.TextWrapping=TextWrapping.NoWrap;
            value.HorizontalAlignment=HorizontalAlignment.Stretch;value.TextAlignment=TextAlignment.Center;
            Grid.SetRow(value,1);layout.Children.Add(value);values[id]=value;
        }
        if(definition.ShowLabels)
        {
            var label=UI.Caption(block.Caption,9,palette.Muted);label.TextAlignment=TextAlignment.Center;
            label.TextTrimming=TextTrimming.CharacterEllipsis;label.TextWrapping=TextWrapping.NoWrap;
            Grid.SetRow(label,2);layout.Children.Add(label);
        }
        content.Children.Add(layout);
        // A rounded clip follows the measured tile, including its level fill.
        content.SizeChanged+=(_,_)=>content.Clip=new System.Windows.Media.RectangleGeometry(new Rect(content.RenderSize),10,10);
    }

    internal void ShowDetails(bool show)
    {
        Details.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (closedTitle != null) closedTitle.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
    }

    // include, when given, limits the work to the values whose source changed.
    internal void UpdateValues(Func<string, string> text, Func<string, double?> amount, bool animate, Func<string, bool>? include = null)
    {
        foreach (var hero in heroes) hero(text);
        foreach (var update in lookUpdates) update(text, amount, animate, include);
        var tint = WidgetPresentation.Tint(definition.Tint, palette.Light);
        foreach (var (id, label) in values)
        {
            if (include != null && !include(id)) continue;
            string nextText = text(id);
            if (label.Text != nextText) label.Text = nextText;
            if (!ReferenceEquals(label.Foreground, tint)) label.Foreground = tint;
            if (rings.TryGetValue(id, out var ring)) ring.Update(amount(id), tint);
            if (compactFills.TryGetValue(id,out var compactFill)) compactFill.Update(amount(id),tint);
            if (!fills.TryGetValue(id, out var bar)) continue;
            bar.Foreground = tint;
            var sample = WidgetPresentation.MeterValue(amount(id));
            bar.Visibility = sample.HasValue ? Visibility.Visible : Visibility.Collapsed;
            if (sample is not double next) continue;
            next = Math.Clamp(next, 0, 100);
            double previous = bar.Value;
            if (Math.Abs(previous - next) <= .01) continue;
            bar.BeginAnimation(ProgressBar.ValueProperty, null);
            bar.Value = next;
            if (animate)
                bar.BeginAnimation(ProgressBar.ValueProperty, new DoubleAnimation(previous, next, TimeSpan.FromMilliseconds(180)) { FillBehavior = FillBehavior.Stop });
        }
    }
}

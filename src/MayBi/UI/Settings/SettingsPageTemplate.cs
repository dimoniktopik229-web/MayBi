using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

// The quiet tabs of the v3 mockups: one line of names, an accent line under the open one and a hairline
// under all of them. Tabs that do not fit move into the menu at the end, so the line never wraps.
internal sealed class SettingsTabStrip:Border
{
    private sealed record Tab(Button Button,string Label,Action Select){internal bool Hidden;}
    private readonly StackPanel line=new(){Orientation=Orientation.Horizontal};
    private readonly TextBlock keys=UI.Text("",11,SettingsTheme.Quiet);
    private readonly List<Tab> tabs=new();
    private readonly Button more;
    private int selected=-1;
    private bool fitting;

    internal SettingsTabStrip()
    {
        BorderThickness=new(0,0,0,1);BorderBrush=SettingsTheme.LineSoft;Margin=new(0,10,0,0);
        more=Create("More¦tabs","section-tabs-more",OpenMenu);
        more.Visibility=Visibility.Collapsed;
        line.Children.Add(more);
        keys.HorizontalAlignment=HorizontalAlignment.Right;keys.TextWrapping=TextWrapping.NoWrap;keys.Margin=new(12,0,2,4);keys.IsHitTestVisible=false;
        Child=new Grid{Children={line,keys}};
        SizeChanged+=(_,args)=>{if(args.WidthChanged)Fit();};
        Loaded+=(_,_)=>Fit();
    }

    internal int Count=>tabs.Count;

    private static Button Create(string label,string id,Action select)
    {
        var button=UI.CaptionButton(label,select);
        // Mockup v3-1: quiet 13 px tab names and a 2 px line under the open tab.
        button.Content=new TextBlock{Text=Localization.Text(label),FontSize=13*Accessibility.TextScale,FontFamily=SettingsTheme.Body};
        button.Padding=new(0,6,0,9);button.Margin=new(0,0,24,-1);button.MinHeight=0;button.MinWidth=0;button.Tag=new CornerRadius(0);
        button.BorderThickness=new(0,0,0,2);button.BorderBrush=Brushes.Transparent;button.Background=Brushes.Transparent;
        AutomationProperties.SetAutomationId(button,id);
        MayFinderAppearance.Preserve(button);
        return button;
    }

    internal void Add(string label,string id,Action select)
    {
        var button=Create(label,id,select);
        tabs.Add(new(button,Localization.Text(label),select));
        line.Children.Insert(line.Children.Count-1,button);
        Paint(tabs.Count-1);
    }

    internal void Select(int index)
    {
        selected=index;
        for(int i=0;i<tabs.Count;i++)Paint(i);
        Fit();
    }

    internal void Hide(int index,bool hidden)
    {
        if(tabs[index].Hidden==hidden)return;
        tabs[index].Hidden=hidden;
        Fit();
    }

    private void Paint(int i)
    {
        bool active=i==selected;
        var button=tabs[i].Button;
        button.BorderBrush=active?SettingsTheme.NeutralAccent:Brushes.Transparent;
        button.Foreground=active?SettingsTheme.Bone:SettingsTheme.Quiet;
        button.FontWeight=active?FontWeights.Medium:FontWeights.Normal;
        AutomationProperties.SetItemStatus(button,active?Localization.Text("Selected"):"");
    }

    private void Fit()
    {
        if(fitting||ActualWidth<=0)return;
        fitting=true;
        double Width(UIElement element)
        {
            element.Visibility=Visibility.Visible;
            element.Measure(new(double.PositiveInfinity,double.PositiveInfinity));
            return element.DesiredSize.Width;
        }
        var shown=tabs.Where(tab=>!tab.Hidden).ToArray();
        var widths=shown.ToDictionary(tab=>tab,tab=>Width(tab.Button));
        more.Foreground=SettingsTheme.Quiet;
        double room=ActualWidth+26;
        bool overflow=widths.Values.Sum()>room;
        var kept=new HashSet<Tab>(shown);
        if(overflow)
        {
            room-=Width(more);
            kept.Clear();
            // The open tab always stays on the line.
            if(selected>=0&&widths.TryGetValue(tabs[selected],out double own)){kept.Add(tabs[selected]);room-=own;}
            foreach(var tab in shown)
            {
                if(kept.Contains(tab))continue;
                if(widths[tab]>room)break;
                kept.Add(tab);room-=widths[tab];
            }
        }
        foreach(var tab in tabs)tab.Button.Visibility=kept.Contains(tab)?Visibility.Visible:Visibility.Collapsed;
        more.Visibility=overflow?Visibility.Visible:Visibility.Collapsed;
        // The keys that open a tab stand at the end of the line when there is room for them.
        keys.Text=Localization.Format("Ctrl + 1…{0}",Math.Min(9,shown.Length));
        keys.Visibility=shown.Length>1&&!overflow&&widths.Values.Sum()+Width(keys)+16<=ActualWidth?Visibility.Visible:Visibility.Collapsed;
        fitting=false;
    }

    // Ctrl+1 opens the first tab, Ctrl+2 the second, and so on.
    internal bool Open(int number)
    {
        var shown=tabs.Where(tab=>!tab.Hidden).ToArray();
        if(number<1||number>shown.Length)return false;
        shown[number-1].Select();
        return true;
    }

    private void OpenMenu()
    {
        var menu=new ContextMenu{PlacementTarget=more,Placement=PlacementMode.Bottom};
        foreach(var tab in tabs.Where(tab=>!tab.Hidden&&tab.Button.Visibility!=Visibility.Visible))
        {
            var item=new MenuItem{Header=tab.Label};
            item.Click+=(_,_)=>tab.Select();
            menu.Items.Add(item);
        }
        menu.IsOpen=true;
    }
}

// The shared page parts of the v3 mockups: section bodies, rows and dial cards. Every page builds from these.
public sealed partial class SettingsWindow
{
    internal const double RowTextInset=44;

    // A section is a tab's body. The closed disclosure keeps its name for search, automation and checks.
    private static Border SectionFrame(string section,string title,string? help,FrameworkElement body,out Expander disclosure)
    {
        var frame=new Border{Tag=section,Child=SectionDisclosure(section,title,help,body,out disclosure),Background=Brushes.Transparent};
        MayFinderAppearance.Preserve(frame);
        return frame;
    }

    private static Expander SectionDisclosure(string section,string title,string? help,FrameworkElement body,out Expander disclosure)
    {
        disclosure=new Expander{Content=body,Foreground=SettingsTheme.Bone,Background=Brushes.Transparent};
        UI.LocalizedName(disclosure,title);
        AutomationProperties.SetAutomationId(disclosure,"section:"+section);
        if(help!=null)AutomationProperties.SetHelpText(disclosure,Localization.Text(help));
        return disclosure;
    }

    private static TextBlock RowTitle(string title)
    {
        var text=UI.Caption(title,14,SettingsTheme.Bone);
        text.FontWeight=FontWeights.SemiBold;text.TextWrapping=TextWrapping.Wrap;text.VerticalAlignment=VerticalAlignment.Center;
        return text;
    }

    // Rows that still show a stand-in picture; the settings shots list them.
    internal static readonly HashSet<string> RowsWithoutArt=new(StringComparer.Ordinal);

    private static FrameworkElement RowBadge(string identity,Func<FrameworkElement>? glyph=null)
    {
        if(SettingsRowIcons.Badge(identity) is null)RowsWithoutArt.Add(identity);
        var badge=SettingsRowIcons.Badge(identity)??SettingsRowIcons.SectionBadge(identity,
            glyph?.Invoke()??AppearanceGlyph(SettingsIllustrations.SectionIcon(identity),16,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White));
        badge.VerticalAlignment=VerticalAlignment.Center;badge.HorizontalAlignment=HorizontalAlignment.Left;
        return badge;
    }

    // Badge, name and a short explanation: the left half of every row.
    private static Grid RowHeading(FrameworkElement badge,FrameworkElement title,string help)
    {
        var heading=new Grid{VerticalAlignment=VerticalAlignment.Center};
        heading.ColumnDefinitions.Add(new(){Width=new GridLength(RowTextInset)});heading.ColumnDefinitions.Add(new());
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        labels.Children.Add(title);
        if(help.Length>0){var hint=UI.Caption(help,12,SettingsTheme.Quiet);hint.Margin=new(0,3,0,0);hint.TextWrapping=TextWrapping.Wrap;labels.Children.Add(hint);}
        Grid.SetColumn(labels,1);
        heading.Children.Add(badge);heading.Children.Add(labels);
        return heading;
    }

    // Name on the left, control on the right; the control moves under the name when there is no room.
    private static Grid RowLayout(FrameworkElement heading,FrameworkElement? control,bool below=false,double inset=RowTextInset)
    {
        var layout=new Grid();
        layout.ColumnDefinitions.Add(new());layout.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        layout.Children.Add(heading);
        if(control==null)return layout;
        layout.Children.Add(control);
        double preferred=control.Width;
        if(control is ComboBox choice)
        {
            if(SegmentWidth(choice) is {} segments){ShowSegments(choice);preferred=segments;}
            else choice.Width=preferred=double.IsNaN(preferred)?230:preferred;
        }
        else if(double.IsNaN(preferred))
        {
            control.Measure(new(double.PositiveInfinity,double.PositiveInfinity));
            preferred=control.DesiredSize.Width;
        }
        // A gallery or any control taller than a row goes under the name, so the name never floats beside it.
        if(control is not ComboBox)
        {
            if(control.DesiredSize.Height<=0)control.Measure(new(double.PositiveInfinity,double.PositiveInfinity));
            if(control.DesiredSize.Height>96||control.DesiredSize.Width>640)below=true;
        }
        bool? beside=null;
        void Place()
        {
            double scale=Accessibility.TextScale;
            bool fits=!below&&(layout.ActualWidth<=0||layout.ActualWidth>=(inset+170)*scale+Math.Min(preferred*scale,340*scale));
            if(beside==fits)return;
            beside=fits;
            Grid.SetColumnSpan(heading,fits?1:2);
            Grid.SetRow(control,fits?0:1);Grid.SetColumn(control,fits?1:0);Grid.SetColumnSpan(control,fits?1:2);
            control.Margin=fits?new(16,0,0,0):new(inset,8,0,0);
            control.VerticalAlignment=VerticalAlignment.Center;
            control.HorizontalAlignment=fits?HorizontalAlignment.Right:below?HorizontalAlignment.Stretch:HorizontalAlignment.Left;
        }
        Place();layout.SizeChanged+=(_,args)=>{if(args.WidthChanged)Place();};
        return layout;
    }

    // Two to four short words become pills. Pictures stay in the longer dropdowns; the option ids stay for automation.
    private static void ShowSegments(ComboBox choice)
    {
        var own=choice.ItemContainerStyle;
        choice.ClearValue(ItemsControl.ItemContainerStyleProperty);
        choice.Style=SettingsChoiceMenu.SegmentsStyle;
        choice.Width=double.NaN;choice.ItemTemplate=Localization.OptionTemplate;
        foreach(var item in choice.Items.OfType<ComboBoxItem>())item.ClearValue(ContentControl.ContentTemplateProperty);
        if(own==null)return;
        var style=new Style(typeof(ComboBoxItem),choice.ItemContainerStyle);
        foreach(var setter in own.Setters.OfType<Setter>().Where(setter=>setter.Property==AutomationProperties.AutomationIdProperty||setter.Property==AutomationProperties.NameProperty))
            style.Setters.Add(new Setter(setter.Property,setter.Value));
        choice.ItemContainerStyle=style;
    }

    private Border RowFrame(UIElement content)
    {
        var divider=new Border{Height=1,Margin=new(RowTextInset,0,0,0),VerticalAlignment=VerticalAlignment.Bottom,Background=NeutralRowDivider(),IsHitTestVisible=false};
        MayFinderAppearance.Preserve(divider);
        var body=new Grid{MinHeight=64+RowDensity};
        var inner=new Border{Child=content,Padding=new(0,9+RowDensity/2,0,9+RowDensity/2),VerticalAlignment=VerticalAlignment.Center};
        body.Children.Add(divider);body.Children.Add(inner);
        var frame=new Border{Child=body,Padding=new(2,0,0,0),Background=Brushes.Transparent};
        MayFinderAppearance.Preserve(frame);
        OutlineOnHover(frame);
        return frame;
    }

    // The first two numbers of a section become dials side by side, as on the MayDock page.
    private void PairDials(FrameworkElement body)
    {
        foreach(var panel in SettingTree(body).OfType<StackPanel>().Prepend(body as StackPanel).OfType<StackPanel>()
            .Where(panel=>panel.Orientation==Orientation.Vertical&&!InsideDisclosure(panel,body)).ToArray())
        {
            var rows=panel.Children.OfType<FrameworkElement>().ToArray();
            for(int i=0;i+1<rows.Length;i++)
            {
                if(LoneNumber(rows[i]) is not {} first||LoneNumber(rows[i+1]) is not {} second)continue;
                int at=panel.Children.IndexOf(rows[i]);
                panel.Children.RemoveAt(at);panel.Children.RemoveAt(at);
                panel.Children.Insert(at,DialPair(DialCard(rows[i],first),DialCard(rows[i+1],second)));
                return;
            }
        }
    }

    private static bool InsideDisclosure(DependencyObject element,DependencyObject root)
    {
        // The section body itself sits in its tab's disclosure; only folds inside the body count.
        if(ReferenceEquals(element,root))return false;
        for(var node=LogicalTreeHelper.GetParent(element);node!=null&&!ReferenceEquals(node,root);node=LogicalTreeHelper.GetParent(node))
            if(node is Expander)return true;
        return false;
    }

    private static ArcDial? LoneNumber(FrameworkElement row)
    {
        if(row is not (Border or Grid))return null;
        var parts=SettingTree(row).ToArray();
        var numbers=parts.OfType<Slider>().ToArray();
        if(numbers is not [ArcDial {Pill:true,TickFrequency:>=1} dial]||dial.Label.Length==0)return null;
        return parts.Any(part=>part is ComboBox or CheckBox or ListBox or ColorPicker or PasswordBox)?null:dial;
    }

    private static Grid DialPair(params Border[] cards)
    {
        var grid=new Grid{Margin=new(0,4,0,10)};
        (bool Wide,int Shown)? placed=null;
        void Arrange()
        {
            var shown=cards.Where(card=>card.Visibility!=Visibility.Collapsed).ToArray();
            var next=(grid.ActualWidth<=0||grid.ActualWidth>=560*Accessibility.TextScale,shown.Length);
            if(placed==next)return;
            placed=next;
            grid.ColumnDefinitions.Clear();grid.RowDefinitions.Clear();
            for(int i=0;i<shown.Length;i++)
            {
                if(next.Item1)grid.ColumnDefinitions.Add(new());else grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
                Grid.SetColumn(shown[i],next.Item1?i:0);Grid.SetRow(shown[i],next.Item1?0:i);
                shown[i].Margin=next.Item1?new(i==0?0:6,0,i==shown.Length-1?0:6,0):new(0,i==0?0:6,0,i==shown.Length-1?0:6);
            }
        }
        foreach(var card in cards){grid.Children.Add(card);card.IsVisibleChanged+=(_,_)=>Arrange();}
        Arrange();grid.SizeChanged+=(_,_)=>Arrange();
        return grid;
    }

    // Moves a row's own number field onto a dial card, so its value, handlers and automation id stay the same.
    private Border DialCard(FrameworkElement row,ArcDial dial)
    {
        if(dial.Parent is Panel old)old.Children.Remove(dial);
        var badge=RowBadge(dial.Label,dial.Glyph);
        FrameworkElement text=DialText(badge,dial.Label,dial.Help);
        // A row whose name is a button (it selects the preview) keeps that button.
        if(SettingTree(row).OfType<Button>().FirstOrDefault(button=>button.Content is Grid) is {} selector)
        {
            if(selector.Parent is Panel owner)owner.Children.Remove(selector);
            selector.Content=text;text=selector;
        }
        dial.ShowDial();
        var layout=DialLayout(dial,text);
        var card=row as Border??new Border();
        if(!ReferenceEquals(card,row))card.SetBinding(VisibilityProperty,new Binding(nameof(Visibility)){Source=row});
        card.Tag=null;card.MinHeight=0;
        card.Child=layout;
        StyleDialCard(card,dial);
        return card;
    }

    private static StackPanel DialText(FrameworkElement badge,string label,string help)
    {
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var named=new DockPanel();
        badge.Margin=new(0,0,10,0);DockPanel.SetDock(badge,Dock.Left);named.Children.Add(badge);named.Children.Add(RowTitle(label));
        text.Children.Add(named);
        if(help.Length>0){var hint=UI.Caption(help,12,SettingsTheme.Quiet);hint.Margin=new(0,8,0,0);hint.TextWrapping=TextWrapping.Wrap;text.Children.Add(hint);}
        return text;
    }

    // The dial between its − and + buttons, with the name beside it or above it in a narrow card.
    private Grid DialLayout(ArcDial dial,FrameworkElement text)
    {
        double step=dial.TickFrequency;
        Button Step(string glyph,int direction)
        {
            var button=UI.CaptionButton(direction<0?"Decrease":"Increase",()=>dial.Value=Math.Clamp(dial.Value+direction*step,dial.Minimum,dial.Maximum));
            button.Content=new TextBlock{Text=glyph,FontSize=16,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,-2,0,0)};
            button.Width=30;button.Height=30;button.MinHeight=30;button.Padding=new(0);button.Tag=new CornerRadius(15);
            button.BorderThickness=new(.7);button.BorderBrush=SettingsTheme.Line;button.Background=UI.Brush(MayFinderAppearance.Light?"#0A000000":"#12FFFFFF");
            button.VerticalAlignment=VerticalAlignment.Center;button.Focusable=false;button.Cursor=Cursors.Hand;
            button.SetValue(PrecisePreviewAttachedProperty,true);
            UI.Named(button,Localization.Format(direction<0?"Decrease {0}":"Increase {0}",Localization.Text(dial.Label)));
            return button;
        }
        var controls=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Background=Brushes.Transparent};
        // The wheel turns the dial only after the pointer rested on it or clicked it, so scrolling the
        // page across a dial never changes a value. Shift turns five steps at a time.
        long rested=long.MaxValue;
        controls.MouseEnter+=(_,_)=>rested=Environment.TickCount64+300;
        controls.MouseLeave+=(_,_)=>rested=long.MaxValue;
        controls.PreviewMouseLeftButtonDown+=(_,_)=>rested=0;
        controls.PreviewMouseWheel+=(_,e)=>
        {
            if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)||e.Delta==0)return;
            if(Environment.TickCount64<rested){rested=long.MaxValue;return;}
            e.Handled=true;
            int turn=Math.Sign(e.Delta)*(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?5:1);
            dial.Value=Math.Clamp(dial.Value+turn*step,dial.Minimum,dial.Maximum);
        };
        dial.Margin=new(4,0,4,0);dial.VerticalAlignment=VerticalAlignment.Center;dial.HorizontalAlignment=HorizontalAlignment.Center;
        controls.Children.Add(Step("−",-1));controls.Children.Add(dial);controls.Children.Add(Step("+",1));
        var layout=new Grid();
        layout.ColumnDefinitions.Add(new());layout.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        layout.Children.Add(text);layout.Children.Add(controls);
        bool? beside=null;
        void Place()
        {
            bool fits=layout.ActualWidth>=360*Accessibility.TextScale;
            if(beside==fits)return;
            beside=fits;
            Grid.SetColumnSpan(text,fits?1:2);
            Grid.SetRow(controls,fits?0:1);Grid.SetColumn(controls,fits?1:0);Grid.SetColumnSpan(controls,fits?1:2);
            text.VerticalAlignment=VerticalAlignment.Top;text.Margin=new(0,fits?6:0,fits?12:0,0);
            controls.HorizontalAlignment=HorizontalAlignment.Center;controls.Margin=new(0,fits?0:6,0,0);
        }
        Place();layout.SizeChanged+=(_,_)=>Place();
        return layout;
    }

    private void StyleDialCard(Border card,ArcDial dial)
    {
        card.Padding=new(14,10,12,10);card.CornerRadius=new(14);card.BorderThickness=new(1);
        card.BorderBrush=SettingsTheme.Line;card.Background=UI.Brush(MayFinderAppearance.Light?"#08000000":"#0AFFFFFF");
        MayFinderAppearance.Preserve(card);
        void Outline()=>card.BorderBrush=dial.Dragging||dial.IsKeyboardFocused||card.IsMouseOver?(TryFindResource("Accent") as Brush??SettingsTheme.Bone):SettingsTheme.Line;
        // The row's own hover frame must not restore its old look over the card.
        card.SetValue(DialCardProperty,true);
        card.MouseEnter+=(_,_)=>Outline();card.MouseLeave+=(_,_)=>Outline();
        dial.GotKeyboardFocus+=(_,_)=>Outline();dial.LostKeyboardFocus+=(_,_)=>Outline();dial.DraggingChanged+=_=>Outline();
    }
    private static readonly DependencyProperty DialCardProperty=DependencyProperty.RegisterAttached("DialCard",typeof(bool),typeof(SettingsWindow),new PropertyMetadata(false));

    // A filled pill with the exact value inside on the right; the name comes from the row or sits inside on the left.
    private static (Grid View,ArcDial Slider,TextBox Number) PillNumber(string label,double value,double min,double max,string unit,double step)
    {
        var view=new Grid{Height=34*Math.Max(1,Accessibility.TextScale)};
        view.ColumnDefinitions.Add(new());view.ColumnDefinitions.Add(new(){Width=GridLength.Auto});view.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var slider=new ArcDial{Minimum=min,Maximum=max,Value=value,TickFrequency=step,IsSnapToTickEnabled=true,SmallChange=step,LargeChange=step*5,
            Unit=Localization.Text(unit.Trim()),Label=label,Foreground=MayFinderAppearance.Ink};
        slider.ShowPill();
        Grid.SetColumnSpan(slider,3);view.Children.Add(slider);
        var number=UI.Input(label.Length>0?label+Localization.Text(" value"):"Enter exact value",NumberText(value));
        number.Background=Brushes.Transparent;number.BorderThickness=new(0);number.Padding=new(6,4,2,4);number.Margin=new(0);
        number.MinWidth=46;number.HorizontalContentAlignment=HorizontalAlignment.Right;number.VerticalAlignment=VerticalAlignment.Center;
        number.ToolTip=Localization.Format("{0:0.##} to {1:0.##} {2}",min,max,unit.Trim());
        Grid.SetColumn(number,1);Panel.SetZIndex(number,1);view.Children.Add(number);
        var suffix=UI.Caption(unit.Trim(),11,SettingsTheme.Quiet);
        suffix.Margin=new(2,0,14,0);suffix.VerticalAlignment=VerticalAlignment.Center;suffix.IsHitTestVisible=false;
        Grid.SetColumn(suffix,2);Panel.SetZIndex(suffix,1);view.Children.Add(suffix);
        return (view,slider,number);
    }
    private static string NumberText(double value)=>value.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);
}

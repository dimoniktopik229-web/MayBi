using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace MayBi;

// The right-click menu of a MayBi element (island, dock, capsule): a few main
// settings changed in place and committed with Apply. Closing the menu drops
// the changes. It wears the dock menu's surface and theme colors.
internal sealed class QuickSettingsMenu
{
    internal const double Width=304;
    private readonly App app;
    private readonly List<Action> refresh=new();
    private readonly List<(Func<bool> Dirty,Action Commit)> local=new();
    private SettingsDraft draft;
    private MenuItem? footer;
    internal ContextMenu Menu {get;}

    internal QuickSettingsMenu(App app,string glyph,string title):this(app,MayDockMenuLook.Menu(Width))
        =>Menu.Items.Add(Header(glyph,title));
    // Adds quick rows to a menu another feature builds (the dock's own menu).
    internal QuickSettingsMenu(App app,ContextMenu menu)
    {
        this.app=app;Menu=menu;draft=new SettingsDraft(app.Settings);
        menu.Width=Width+MayDockMenuShadow.Space.Left+MayDockMenuShadow.Space.Right;
    }

    internal Settings Draft=>draft.Working;
    internal bool Dirty=>draft.IsDirty||local.Any(entry=>entry.Dirty());

    internal void Stepper(string label,Func<Settings,int> get,Action<Settings,int> set,int step,int min,int max)
    {
        var strip=new StackPanel{Orientation=Orientation.Horizontal};
        void Move(int direction){set(Draft,Math.Clamp(get(Draft)+direction*step,min,max));Changed();}
        var lower=Pill("",()=>Move(-1));var value=Pill("",()=>{});var higher=Pill("",()=>Move(1));
        value.FontWeight=FontWeights.SemiBold;value.FontSize=14;
        foreach(var cell in new[]{lower,value,higher}){cell.Padding=new(5,0,5,0);strip.Children.Add(cell);}
        var plate=Plate(strip);
        plate.MouseWheel+=(_,e)=>{Move(e.Delta>0?1:-1);e.Handled=true;};
        value.PreviewKeyDown+=(_,e)=>
        {
            if(e.Key is not (Key.Left or Key.Right))return;
            Move(e.Key==Key.Right?1:-1);e.Handled=true;
        };
        refresh.Add(()=>
        {
            int current=get(Draft);
            string Text(int number)=>number.ToString(CultureInfo.CurrentCulture);
            lower.Content=current>min?Text(Math.Max(min,current-step)):" ";lower.IsEnabled=current>min;
            higher.Content=current<max?Text(Math.Min(max,current+step)):" ";higher.IsEnabled=current<max;
            value.Content=Text(current);
            AutomationProperties.SetName(value,label+" "+Text(current));
            lower.SetResourceReference(Control.ForegroundProperty,"DockMenuMuted");
            higher.SetResourceReference(Control.ForegroundProperty,"DockMenuMuted");
        });
        Row(label,plate);
    }

    // Up to three short choices sit beside the label; four take their own rows.
    internal void Choice(string label,IReadOnlyList<(string Id,string Caption)> choices,Func<Settings,string> get,Action<Settings,string> set)
    {
        bool stacked=choices.Count>3;
        Panel strip=stacked?new UniformGrid{Rows=1}:new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var (id,caption) in choices)
        {
            string chosen=id;
            var pill=Pill(Localization.Text(caption),()=>{set(Draft,chosen);Changed();});
            if(stacked)pill.Padding=new(2,0,2,0);
            AutomationProperties.SetName(pill,label+" "+Localization.Text(caption));
            strip.Children.Add(pill);
            refresh.Add(()=>
            {
                bool selected=get(Draft).Equals(chosen,StringComparison.OrdinalIgnoreCase);
                if(selected)pill.SetResourceReference(Control.BackgroundProperty,"DockMenuCardLine");else pill.Background=Brushes.Transparent;
                pill.SetResourceReference(Control.ForegroundProperty,selected?"DockMenuInk":"DockMenuMuted");
                AutomationProperties.SetItemStatus(pill,selected?"selected":"");
            });
        }
        Row(label,Plate(strip),stacked);
    }

    internal void Toggle(string label,Func<Settings,bool> get,Action<Settings,bool> set)
        =>Switch(label,()=>get(Draft),value=>set(Draft,value));

    // A choice kept outside Settings (the island pet lives with the assistant).
    internal void LocalToggle(string label,bool initial,Action<bool> apply)
    {
        bool saved=initial,value=initial;
        local.Add((()=>value!=saved,()=>{apply(value);saved=value;}));
        Switch(label,()=>value,next=>value=next);
    }

    // Apply and Cancel appear only while something differs.
    internal void Footer()
    {
        var bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new(16,8,14,6)};
        var cancel=Pill(Localization.Text("Cancel"),()=>{draft=new SettingsDraft(app.Settings);Menu.IsOpen=false;});
        cancel.SetResourceReference(Control.ForegroundProperty,"DockMenuMuted");cancel.Margin=new(0,0,8,0);
        var apply=Pill(Localization.Text("Apply"),()=>{if(Commit())Menu.IsOpen=false;});
        apply.FontWeight=FontWeights.SemiBold;apply.Padding=new(16,0,16,0);apply.Height=30;apply.Tag=new CornerRadius(15);
        apply.SetResourceReference(Control.BackgroundProperty,"MenuAccent");
        refresh.Add(()=>apply.Foreground=OnAccent());
        bar.Children.Add(cancel);bar.Children.Add(apply);
        footer=Block(bar);Menu.Items.Add(footer);
        Menu.Opened+=(_,_)=>Refresh();
        Refresh();
    }

    internal bool Commit()
    {
        if(draft.IsDirty&&!app.ApplySettingsDraft(draft))
        {
            app.Notify(Localization.Text("Not saved yet"),Localization.Text(app.SettingsApplyError));
            return false;
        }
        foreach(var entry in local)if(entry.Dirty())entry.Commit();
        return true;
    }

    internal void Refresh()
    {
        foreach(var update in refresh)update();
        if(footer!=null)footer.Visibility=Dirty?Visibility.Visible:Visibility.Collapsed;
    }
    private void Changed()=>Refresh();

    private void Switch(string label,Func<bool> get,Action<bool> set)
    {
        var knob=new Border{Width=16,Height=16,CornerRadius=new(8),Margin=new(3),VerticalAlignment=VerticalAlignment.Center};
        var track=new Border{Width=40,Height=22,CornerRadius=new(11),Child=knob};
        var button=Pill(track,()=>{set(!get());Changed();});
        button.Padding=new(0);button.MinWidth=40;button.Height=22;button.Tag=new CornerRadius(11);
        AutomationProperties.SetName(button,label);
        refresh.Add(()=>
        {
            bool on=get();
            knob.HorizontalAlignment=on?HorizontalAlignment.Right:HorizontalAlignment.Left;
            track.SetResourceReference(Border.BackgroundProperty,on?"MenuAccent":"DockMenuCardLine");
            knob.Background=on?OnAccent():Brushes.White;
            AutomationProperties.SetItemStatus(button,on?"on":"off");
        });
        Row(label,button);
    }

    // White on a colored accent, dark on a pale one (neutral themes).
    private Brush OnAccent()
    {
        if(Accessibility.HighContrast)return SystemColors.HighlightTextBrush;
        if(Menu.TryFindResource("MenuAccent") is not SolidColorBrush accent)return Brushes.White;
        var color=accent.Color;
        return color.R*.2126+color.G*.7152+color.B*.0722>190?UI.Brush("#1A1A19"):Brushes.White;
    }

    private void Row(string label,FrameworkElement control,bool stacked=false)
    {
        var text=new TextBlock{Text=label,FontSize=13.5,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        text.SetResourceReference(TextBlock.ForegroundProperty,"DockMenuInk");
        var row=new DockPanel{Margin=new(16,3,14,3),MinHeight=32};
        if(stacked)
        {
            DockPanel.SetDock(text,Dock.Top);text.Margin=new(0,0,0,6);row.Children.Add(text);row.Children.Add(control);
        }
        else
        {
            DockPanel.SetDock(control,Dock.Right);control.Margin=new(10,0,0,0);control.VerticalAlignment=VerticalAlignment.Center;
            row.Children.Add(control);row.Children.Add(text);
        }
        Menu.Items.Add(Block(row));
    }

    // A MenuItem that only hosts controls: it never highlights or closes.
    private static MenuItem Block(FrameworkElement content)
    {
        var item=new MenuItem{Style=MayDockMenuLook.BlockStyle,Header=content};
        ContextMenuMaterial.SetDock(item,true);return item;
    }

    private static Border Plate(UIElement child)
    {
        var plate=new Border{CornerRadius=new(12),Padding=new(2),Child=child};
        plate.SetResourceReference(Border.BackgroundProperty,"DockMenuCard");
        return plate;
    }

    private static ControlTemplate? pillTemplate;
    private static ControlTemplate PillTemplate=>pillTemplate??=(ControlTemplate)XamlReader.Parse(
        "<ControlTemplate TargetType='Button' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>"+
        "<Border x:Name='Face' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}' BorderThickness='1' BorderBrush='Transparent' CornerRadius='{Binding Tag,RelativeSource={RelativeSource TemplatedParent}}'>"+
        "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>"+
        "<ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Face' Property='BorderBrush' Value='{DynamicResource MenuAccent}'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");

    private static Button Pill(object content,Action press)
    {
        var button=new Button{OverridesDefaultStyle=true,Template=PillTemplate,Content=content,Background=Brushes.Transparent,
            Padding=new(9,0,9,0),Height=26,MinWidth=30,FontSize=12.5,Tag=new CornerRadius(10),Cursor=Cursors.Hand,FocusVisualStyle=null};
        button.SetResourceReference(Control.ForegroundProperty,"DockMenuInk");
        button.Click+=(_,e)=>{e.Handled=true;press();};
        return button;
    }

    private static MenuItem Header(string glyph,string title)
    {
        var icon=MayDockMenuLook.Glyph(glyph,16,"QuickMenuTileInk");
        var tile=new Border{Width=26,Height=26,CornerRadius=new(7),Child=icon,Background=Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush("#4C86F0")};
        tile.Resources["QuickMenuTileInk"]=Accessibility.HighContrast?SystemColors.HighlightTextBrush:Brushes.White;
        var name=new TextBlock{Text=title,FontSize=14.5,FontWeight=FontWeights.SemiBold,Margin=new(12,0,0,0),VerticalAlignment=VerticalAlignment.Center};
        name.SetResourceReference(TextBlock.ForegroundProperty,"DockMenuInk");
        var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(14,6,14,8)};
        row.Children.Add(tile);row.Children.Add(name);
        return Block(row);
    }

    // Opens next to the pointer; the offsets undo the menu's shadow margin.
    internal static void Show(ContextMenu menu,FrameworkElement owner)
    {
        menu.PlacementTarget=owner;menu.Placement=PlacementMode.MousePoint;
        menu.HorizontalOffset=-MayDockMenuShadow.Space.Left+2;menu.VerticalOffset=-MayDockMenuShadow.Space.Top+2;
        menu.IsOpen=true;
    }

    // Right button presses inside controls with their own menus are theirs.
    internal static bool OwnedByControl(object source,DependencyObject root)
    {
        for(var node=source as DependencyObject;node!=null&&node!=root;node=IslandInputPolicy.Parent(node))
            if(node is TextBoxBase or PasswordBox||node is FrameworkElement {ContextMenu:not null})return true;
        return false;
    }

    // Alt alone, read from the keyboard itself: these windows rarely have focus.
    internal static bool AltDown=>(GetAsyncKeyState(0x12)&0x8000)!=0&&(GetAsyncKeyState(0x11)&0x8000)==0;
    [DllImport("user32.dll")]private static extern short GetAsyncKeyState(int key);

    // Alt + click on an element: the press is taken from whatever lies under the
    // pointer, the release opens the element's settings.
    internal static void AltClick(FrameworkElement element,Func<bool> enabled,Action open,Func<bool>? altDown=null)
    {
        bool armed=false;
        element.PreviewMouseLeftButtonDown+=(_,e)=>
        {
            armed=enabled()&&(altDown?.Invoke()??AltDown)&&!InsideThumb(e.OriginalSource,element);
            if(armed)e.Handled=true;
        };
        element.PreviewMouseLeftButtonUp+=(_,e)=>
        {
            if(!armed)return;
            armed=false;e.Handled=true;open();
        };
    }
    private static bool InsideThumb(object source,DependencyObject root)
    {
        for(var node=source as DependencyObject;node!=null&&node!=root;node=IslandInputPolicy.Parent(node))
            if(node is Thumb)return true;
        return false;
    }
}

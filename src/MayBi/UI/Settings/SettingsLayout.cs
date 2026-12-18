using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MayBi;

// Compact, beginner-friendly presentation: icon navigation, one-line section hints and
// "label left, control right" rows that stack again when the window is narrow.
public sealed partial class SettingsWindow
{
    private static string CategoryIcon(string id)=>id switch
    {
        "Home"=>"nav-launch","Updates"=>"refresh","Application"=>"nav-settings",WindowsIntegrationCategory=>"windows-settings",
        SettingsWindowAppearanceCategory=>"screen",
        "Notifications"=>"bell","Performance"=>"chip",
        "Appearance"=>"image",IslandPetCategory or StartPetCategory=>"pet","Ambience"=>"sun","Motion"=>"nav-focus","Layout"=>"screen","Visibility"=>"eye",
        "Controls"=>"mouse","Content"=>"nav-tools","WidgetBuilder"=>"widget-builder","ModeFeatures"=>"sort-category",
        "Audio"=>"nav-media","Clipboard"=>"clipboard","Weather"=>"weather","System"=>"clock",
        "StartMenu"=>"windows-settings",StartMenuAppearanceCategory=>"image","Launch"=>"link","MayDock"=>"dock-rail","MayStage"=>"stage-stack","MayFinder"=>"nav-status",
        "ActivityCapsules"=>"activity","CaptureTools"=>"stop","DesktopTools"=>"folder","OrganizationTools"=>"downloads",
        "SmartWarnings"=>"warning-triangle","Wallpapers"=>"wallpaper","Effects"=>"sparkles","Cursors"=>"mouse","Sounds"=>"volume","FrameGlow"=>"sun","Colors"=>"image","Sandbox"=>"layers","AI"=>"chat",_=>"nav-settings"
    };
    // Plain-language purpose of each section, shown under its title.
    private static readonly Dictionary<string,string> SectionHints=new()
    {
        ["Shape"]="Pick how the dock looks at the top of your screen.",
        ["Color & material"]="Choose the dock and highlight colors.",
        ["Ambient light"]="A soft glow around the dock that can follow your music.",
        ["Motion"]="How lively animations feel.",
        ["Display"]="Which screen shows the dock.",
        ["Dock placement"]="Which screen edge the dock sits on.",
        ["Move & resize"]="Drag the preview or type an exact position.",
        ["Closed island"]="Size of the dock when it is closed.",
        ["Automatic tucking"]="Slide the dock away so it doesn't cover your apps.",
        ["Hide or show the island"]="A shortcut to hide the dock completely.",
        ["Enabled widgets & order"]="Turn widgets on or off and drag to reorder them.",
        ["Focus sessions"]="Default lengths for focus and break timers.",
        ["Clipboard history"]="Remember things you copy so you can paste them again.",
        ["Closed media display"]="What the closed dock shows while music plays.",
        ["Lyrics"]="Synced song lyrics from online sources.",
        ["Notifications"]="Which alerts you get and where they appear.",
        ["Other apps"]="Show alerts from Claude, Telegram and your other apps too.",
        ["Language & accessibility"]="Language, text size and contrast.",
        ["Behavior"]="Starting MayBi with Windows.",
        ["Updates"]="Check for MayBi updates and read release notes.",
        ["Local storage"]="Where your data lives, quitting and uninstalling.",
        ["About MayBi"]="Version information.",
        ["Notch gestures"]="What the mouse wheel and middle click do on the dock.",
        ["Global hotkey"]="A keyboard shortcut that opens the dock.",
        ["Clock"]="Time and date format.",
        ["Shortcuts"]="Apps, folders and websites you open often."
    };
    private static void AddSectionHint(StackPanel content,string title)
    {
        if(!SectionHints.TryGetValue(title,out var hint))return;
        var text=UI.Caption(hint,12,UI.Muted);text.Margin=new(0,-9,0,12);text.Tag="section-hint";
        content.Children.Insert(1,text);
    }
    // Responsive "label | control" row: side by side when there is room, stacked otherwise.
    internal static Grid SettingRow(FrameworkElement label,FrameworkElement control,double controlWidth)
    {
        var row=new Grid{Margin=new(0,5,0,5)};
        row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        row.RowDefinitions.Add(new(){Height=GridLength.Auto});row.RowDefinitions.Add(new(){Height=GridLength.Auto});
        label.VerticalAlignment=VerticalAlignment.Center;label.Margin=new(0,0,12,0);row.Children.Add(label);
        control.Margin=new(0);control.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(control);
        bool? wide=null;
        void Layout()
        {
            double scaledControlWidth=controlWidth*Accessibility.TextScale;
            bool fits=row.ActualWidth<=0 || row.ActualWidth>=scaledControlWidth+150*Accessibility.TextScale;
            if(wide==fits)return;wide=fits;
            Grid.SetRow(control,fits?0:1);Grid.SetColumn(control,fits?1:0);Grid.SetColumnSpan(control,fits?1:2);
            bool segmented=control is ComboBox choice&&ReferenceEquals(choice.Style,SettingsChoiceMenu.SegmentsStyle);
            control.Width=fits&&!segmented?scaledControlWidth:double.NaN;control.Margin=fits?new Thickness(0):new Thickness(0,7,0,0);
            if(segmented)control.HorizontalAlignment=fits?HorizontalAlignment.Right:HorizontalAlignment.Left;
            label.Margin=fits?new Thickness(0,0,12,0):new Thickness(0);
        }
        Layout();row.SizeChanged+=(_,_)=>Layout();
        return row;
    }
    private void CompactSettingRows(DependencyObject section)
    {
        foreach(var box in SettingTree(section).OfType<ComboBox>().ToArray())
        {
            if(box.Parent is not StackPanel {Orientation:Orientation.Vertical} parent || !double.IsNaN(box.Width))continue;
            int at=parent.Children.IndexOf(box);if(at<0)continue;
            FrameworkElement? label=null;
            if(at>0 && parent.Children[at-1] is TextBlock caption && caption.Text.Length is >0 and <=40
                && (ReferenceEquals(caption.Foreground,UI.Muted) || caption.Text==Localization.Text(UI.Identity(box)))
                && (caption.Tag is null || UI.IsHeading(caption)))
            {label=caption;parent.Children.RemoveAt(at-1);at--;}
            label??=UI.Text(Localization.Text(UI.Identity(box)),12);
            if(label is TextBlock text){text.FontSize=12;text.Foreground=SettingsTheme.Bone;}
            parent.Children.RemoveAt(at);
            double width=UI.Identity(box) switch
            {
                "MayBi Start display"=>320,
                "Middle-click action"=>208,
                _=>UsesIslandCards(current)?156:220
            };
            if(SegmentWidth(box) is {} segments){box.Style=SettingsChoiceMenu.SegmentsStyle;width=segments;}
            parent.Children.Insert(at,SettingRow(label,box,width));
        }
    }

    // Two to four short words fit side by side; longer lists stay dropdowns.
    private static double? SegmentWidth(ComboBox box)
    {
        if(box.ItemsSource is not IEnumerable<string>&&box.Items.OfType<string>().Count()!=box.Items.Count)return null;
        var words=box.Items.OfType<object>().Select(item=>item as string).ToArray();
        if(words.Length is <2 or >4||words.Any(word=>word==null))return null;
        double width=words.Sum(word=>Localization.Text(word!).Length*7.2+30)+10;
        return width<=430?width:null;
    }

    private static readonly DependencyProperty CompatibleEditorRowProperty = DependencyProperty.RegisterAttached(
        "CompatibleEditorRow", typeof(int), typeof(SettingsWindow), new PropertyMetadata(0));

    private static void PairCompatibleEditorRows(DependencyObject section)
    {
        // Preserve the original StackPanels: feature forms retain references to
        // them and may replace controls. Only adjacent simple rows can pair;
        // headings, advanced sections, sliders, groups and cards break a pair.
        foreach(var parent in SettingTree(section).OfType<StackPanel>()
            .Where(panel=>panel.Orientation==Orientation.Vertical).ToArray())
        {
            for(int index=0;index+1<parent.Children.Count;index++)
            {
                if(parent.Children[index] is not FrameworkElement first ||
                    parent.Children[index+1] is not FrameworkElement second)continue;
                int kind=(int)first.GetValue(CompatibleEditorRowProperty);
                if(kind==0 || kind!=(int)second.GetValue(CompatibleEditorRowProperty))continue;
                parent.Children.RemoveAt(index+1);
                parent.Children.RemoveAt(index);
                parent.Children.Insert(index,new SettingsEditorRowPair(first,second));
            }
        }
    }
}

// Logical order remains first, then second for tab traversal and screen readers
// in both layouts. No duplicated controls, draft values or preview handlers.
internal sealed class SettingsEditorRowPair : Grid
{
    private readonly FrameworkElement first,second;
    private bool? paired;

    internal SettingsEditorRowPair(FrameworkElement first,FrameworkElement second)
    {
        this.first=first;this.second=second;
        ColumnDefinitions.Add(new());ColumnDefinitions.Add(new());
        RowDefinitions.Add(new(){Height=GridLength.Auto});RowDefinitions.Add(new(){Height=GridLength.Auto});
        Children.Add(first);Children.Add(second);
        SizeChanged+=(_,_)=>ArrangeRows();
        first.IsVisibleChanged+=(_,_)=>ArrangeRows();
        second.IsVisibleChanged+=(_,_)=>ArrangeRows();
        ArrangeRows();
    }

    private void ArrangeRows()
    {
        bool fits=ActualWidth>=640*Accessibility.TextScale &&
            first.Visibility==Visibility.Visible && second.Visibility==Visibility.Visible;
        if(paired==fits)return;
        paired=fits;
        SetColumnSpan(first,fits?1:2);
        SetRow(second,fits?0:1);SetColumn(second,fits?1:0);SetColumnSpan(second,fits?1:2);
        first.Margin=fits?new(0,0,6,0):new(0);
        second.Margin=fits?new(6,0,0,0):new(0);
    }
}

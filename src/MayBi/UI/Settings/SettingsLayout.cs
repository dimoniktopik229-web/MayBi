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
            // Mockups v3-1 and v3-2: a row's name reads as a title beside its icon.
            if(label is TextBlock text){text.FontSize=14;text.FontWeight=FontWeights.SemiBold;text.Foreground=SettingsTheme.Bone;}
            parent.Children.RemoveAt(at);
            // Mockup v3-2 explains this choice under its name.
            if(UI.Identity(box)=="Forced hiding")
            {
                var help=UI.Caption(SettingDescription(UI.Identity(box)),12,SettingsTheme.Quiet);help.Margin=new(0,3,0,0);
                label=new StackPanel{Children={label,help}};
            }
            double width=UI.Identity(box) switch
            {
                "MayBi Start display"=>320,
                "Middle-click action"=>208,
                _=>230
            };
            if(SegmentWidth(box) is {} segments){ShowSegments(box);width=segments;PreviewChoiceOnHover(box);}
            parent.Children.Insert(at,SettingRow(label,box,width));
        }
    }

    private const string DropdownChoice="dropdown";

    // Two to four short words, or five numbers, fit side by side; longer lists stay dropdowns.
    private static double? SegmentWidth(ComboBox box,bool five=false)
    {
        var words=box.Items.OfType<object>().Select(item=>(item is ComboBoxItem own?own.Content:item) as string).ToArray();
        // The language list will grow, so it stays a dropdown (mockup mk53-lang).
        if(Equals(box.Tag,DropdownChoice)||words.Length is <2 or >5||words.Any(word=>word==null)||words.Length==5&&!five&&words.Any(word=>Localization.Text(word!).Length>4))return null;
        double width=words.Sum(word=>Localization.Text(word!).Length*7.2+30)+10;
        return width<=430?width:null;
    }
}

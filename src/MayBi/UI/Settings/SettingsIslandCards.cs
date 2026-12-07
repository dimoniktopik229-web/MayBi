using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static bool UsesIslandCards(string category)=>category is "Visibility" or "Controls" or "Content";

    private static readonly Dictionary<string,string> IslandCardArt=new()
    {
        ["Automatic tucking"]="tuck", ["Cinema mode"]="cinema",
        ["Island hide shortcuts"]="manual", ["Automatic activity"]="activity",
        ["Floating widget visibility"]="floating", ["Notch gestures"]="mouse",
        ["Hover & swipe"]="hover", ["Global hotkey"]="keys",
        ["Panel navigation"]="panels", ["Drag to Island"]="drag",
        ["Detachable previews"]="detach", ["Closed cover gestures"]="cover",
        ["Enabled widgets & order"]="myWidgets", ["Quick access tiles"]="quick",
        ["Function icons"]="icons", ["Hover pages"]="hoverWidgets",
        ["Focus sessions"]="focus", ["Stopwatch"]="stopwatch", ["Feature usage"]="resources"
    };

    private void StyleIslandSection(Border card,Expander disclosure)
    {
        disclosure.Template=(ControlTemplate)FindResource("IslandSettingsCardTemplate");
        SizeSettingsSection(disclosure);
        card.Padding=new(0);
        card.Margin=new(0,0,0,10);
        card.CornerRadius=new(14);
        if(card.Child is Expander {Content:FrameworkElement body})body.Margin=new(0);
    }

    private Border[] GroupIslandHideShortcuts(Border[] sections)
    {
        var members=sections.Where(section=>section.Tag is "Manual tuck shortcut" or "Hide or show the island").ToArray();
        if(members.Length!=2)return sections;
        int position=page.Children.IndexOf(members[0]);
        foreach(var member in members)
        {
            page.Children.Remove(member);
            member.Padding=new(0,6,0,0);
            member.Margin=new(0,0,0,6);
            member.BorderThickness=new(0);
            member.Background=System.Windows.Media.Brushes.Transparent;
        }
        var group=Section("Island hide shortcuts",members);
        page.Children.Insert(position,group);
        if(members.All(member=>member.Visibility!=Visibility.Visible))group.Visibility=Visibility.Collapsed;
        else foreach(var member in members)member.Visibility=Visibility.Visible;
        if(sectionDefaultPreview.TryGetValue("Manual tuck shortcut",out var show))
            sectionDefaultPreview["Island hide shortcuts"]=show;
        return page.Children.OfType<Border>().Where(section=>section.Tag is string).ToArray();
    }

    private static FrameworkElement IslandCardPicture(string section,string art)
    {
        var frame=new Border
        {
            Width=56,Height=56,CornerRadius=new(10),
            VerticalAlignment=VerticalAlignment.Center,
            UseLayoutRounding=true,SnapsToDevicePixels=true,IsHitTestVisible=false
        };
        if(!Accessibility.HighContrast&&SectionArtworkSource(section) is {} source)
        {
            var image=new ImageBrush(source){Stretch=Stretch.Uniform};
            image.Freeze();
            frame.Background=image;
        }
        else
            frame.Child=new Viewbox{Stretch=Stretch.Uniform,Child=SettingsIllustrations.Section(section)};
        RenderOptions.SetBitmapScalingMode(frame,BitmapScalingMode.HighQuality);
        MayFinderAppearance.Preserve(frame);
        System.Windows.Automation.AutomationProperties.SetAutomationId(frame,"island-card-art:"+art);
        return frame;
    }

    private static string? IslandRowGlyph(string id)
    {
        const string pin="Monitoring auto-hide ";
        if(id.StartsWith(pin,System.StringComparison.Ordinal))
            return id[pin.Length..] switch
            {
                "cpu"=>"settings-cpu","ram"=>"settings-ram","gpu"=>"settings-gpu","network"=>"settings-network",
                "disk-activity"=>"settings-diskPulse",_=>"settings-diskSpace"
            };
        return id switch
        {
            "Wheel action"=>"mouse","Middle-click action"=>"settings-middleClick","Volume step"=>"volume",
            "Preview on hover"=>"eye","Two-stage reveal"=>"copy","Hover delay"=>"timer","Detail delay"=>"clock",
            "Swipe distance"=>"arrow","Swipe between open panels"=>"nav-launch",
            "Reveal shelf when dragging files"=>"folder","Allow detachable previews"=>"copy",
            "Control playback from album cover"=>"settings-mediaToggle",
            "Always tucked"=>"minus","Tucked edge height"=>"arrow","Tuck above maximized apps"=>"screen",
            "Tuck above fullscreen apps"=>"dock-rail","Enable visibility shortcut"=>"eye",
            "Enable tuck shortcut" or "Enable open / close hotkey"=>"link",
            "Visibility hotkey modifiers" or "Tuck hotkey modifiers" or "Hotkey modifiers"=>"link",
            "Visibility hotkey key" or "Tuck hotkey key" or "Hotkey key"=>"file-text",
            "Preview new tracks & sessions ending soon"=>"activity","Automatic browser media previews"=>"nav-media",
            "Cinema mode"=>"nav-media","Hide MayBi surfaces during cinema mode"=>"screen",
            "Quiet notifications during cinema mode"=>"bell","Automatically hide MayBi Start"=>"windows-settings",
            "Automatically hide MayFinder controls"=>"mixer","Automatically hide the left capsule"=>"minus",
            "Automatically hide monitoring pins"=>"nav-status","Show all active widgets in hover"=>"eye",
            "Focus duration"=>"focus","Break duration"=>"timer","Preview stopwatch"=>"timer",
            "Show Status tab"=>"nav-status",
            "Connect to music apps"=>"music-outline","Watch for completed downloads"=>"downloads",
            _=>null
        };
    }
}

using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static bool UsesIslandCards(string category)=>category is "Visibility" or "Controls" or "Content";

    private Border[] GroupIslandHideShortcuts(Border[] sections)
    {
        var members=sections.Where(section=>section.Tag is "Manual tuck shortcut" or "Hide or show the island").ToArray();
        if(members.Length!=2)return sections;
        int position=page.Children.IndexOf(members[0]);
        foreach(var member in members)
        {
            page.Children.Remove(member);
            // The card inside carries the name; the heading of the section would repeat it.
            if(member.Child is StackPanel {Children.Count:>1} body)body.Children[0].Visibility=Visibility.Collapsed;
            member.Padding=new(0);
            member.Margin=new(0);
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
            "Enable open / close hotkey"=>"link",
            "Visibility hotkey modifiers" or "Tuck hotkey modifiers" or "Hotkey modifiers"=>"link",
            "Visibility hotkey key" or "Tuck hotkey key" or "Hotkey key"=>"file-text",
            "Automatically hide MayBi Start"=>"windows-settings",
            "Automatically hide MayFinder controls"=>"mixer","Automatically hide the left capsule"=>"minus",
            "Automatically hide monitoring pins"=>"nav-status","Show all active widgets in hover"=>"eye",
            "Focus duration"=>"focus","Break duration"=>"timer","Preview stopwatch"=>"timer",
            "Show Status tab"=>"nav-status",
            "Connect to music apps"=>"music-outline",
            _=>null
        };
    }
}

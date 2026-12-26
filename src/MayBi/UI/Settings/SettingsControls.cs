using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private readonly TextBlock brightnessState=UI.Text(Localization.Text(""),11,UI.Muted);
    private FrameworkElement StyleChoice(string label,string selected,Action<string> change)
    {
        var row=new Grid{Margin=new(0,4,0,10)};row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=new GridLength(152)});row.Children.Add(UI.Caption(label,12));
        var box=new ComboBox{ItemTemplate=Localization.OptionTemplate};bool navigation=!label.StartsWith("Launch");foreach(string title in navigation?new[]{"Icons + labels","Icons only","Text only","Dots"}:new[]{"Icons + labels","Icons only","Text only"})box.Items.Add(title);var values=navigation?new[]{"IconsLabels","Icons","Text","Dots"}:new[]{"IconsLabels","Icons","Text"};box.SelectedIndex=Math.Max(0,Array.IndexOf(values,selected));UI.Named(box,label);Grid.SetColumn(box,1);row.Children.Add(box);box.SelectionChanged+=(_,_)=>{if(box.SelectedIndex>=0){change(values[box.SelectedIndex]);previewMode="Panel";previewContent=label.StartsWith("Launch")?"Launch":"Navigation";Save();}};var group=new StackPanel();group.Children.Add(row);group.Children.Add(UI.Text(label.StartsWith("Launch")?Localization.Text("Choose how saved apps and shortcuts appear in Launch."):Localization.Text("Dots keep navigation minimal. Hover or focus a dot for its panel name; use Ctrl+Tab to switch. More panels scroll sideways."),11,UI.Muted));group.Margin=new(0,0,0,14);return group;
    }
    private void VisibilityControls()
    {
        var s=Draft;
        capsuleStage=null;capsuleDesk=null;
        // The first tab of "Show and hide" (mockup mk31-caps): the same cards as "What to show" of the capsules.
        // A tab is a tagged border whose first child is its heading (see AddSectionDisclosure).
        var places=new Border{Tag="Content places",Child=new StackPanel{Children={UI.Text(Localization.Text("Content places"),1),ContentPlaceCards(kind=>{capsuleMoved=kind;ShowCapsuleStage();})}},Background=Brushes.Transparent};
        MayFinderAppearance.Preserve(places);
        page.Children.Add(places);
        page.Children.Add(Section("Manual tuck shortcut",HideShortcutCard("Tuck to the edge¦card","Tuck","Enable tuck shortcut",s.TuckHotkeyEnabled,v=>s.TuckHotkeyEnabled=v,
            "Tuck hotkey key","Tuck keys","Click the keys, then press the new ones.",()=>s.TuckHotkeyModifiers+"+"+s.TuckHotkeyKey,
            (modifiers,key)=>{s.TuckHotkeyModifiers=modifiers;s.TuckHotkeyKey=key;Save();})));
        page.Children.Add(Section("Hide or show the island",HideShortcutCard("Show or hide¦card","Visibility","Enable visibility shortcut",s.VisibilityHotkeyEnabled,v=>s.VisibilityHotkeyEnabled=v,
            "Visibility hotkey key","Hide keys","Works over a full screen too.",()=>s.VisibilityHotkeyModifiers+"+"+s.VisibilityHotkeyKey,
            (modifiers,key)=>{s.VisibilityHotkeyModifiers=modifiers;s.VisibilityHotkeyKey=key;Save();})));
    }
}

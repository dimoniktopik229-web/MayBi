using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
namespace MayBi;

// Settings opens with the essentials of each page. "Show all settings" reveals every section
// and the detailed help text; search can still open any setting directly.
public sealed partial class SettingsWindow
{
    private static readonly Dictionary<string,string[]> EssentialSections=new()
    {
        ["Appearance"]=new[]{"Theme","Glass lens","Appearance packs","Shape","Island style","Color & material","Context menus"},
        ["Motion"]=new[]{"Motion"},
        ["Layout"]=new[]{"Display","Dock placement","Move & resize","Closed island"},
        ["Visibility"]=new[]{"Floating widget visibility","Automatic tucking","Hide or show the island"},
        ["Controls"]=new[]{"Notch gestures","Global hotkey"},
        ["Content"]=new[]{"Enabled widgets & order","Quick access tiles","Function icons","Focus sessions","Clipboard history"},
        ["Audio"]=new[]{"Media sources","Closed media display","Lyrics","Audio behavior"},
        ["Notifications"]=new[]{"Notifications","Other apps"},
        ["Application"]=new[]{"Language & accessibility","Behavior","Updates","Local storage","About MayBi","Settings detail level"},
        ["System"]=new[]{"Clock"},
        ["StartMenu"]=new[]{"MayBi Start","Start sections","Start position","Start search","Start monitoring","Search phrases"},
        ["MayDock"]=new[]{"Independent displays","MayDock","Utility icons","Pinned items","Application library","Original Windows taskbars"},
        ["MayStage"]=new[]{"Independent displays","Stage placement and visibility","Stage thumbnails","Always on top","Stage look","Window arranging","Stage groups","MayStage app rules"},
        ["Launch"]=new[]{"Shortcuts"}
    };
    // These pages already show their detailed controls when opened directly.
    private static readonly HashSet<string> DetailedCategories=new(){"Motion","Controls","Clipboard","System"};
    private CheckBox? showAllSwitch;
    private bool revealAllSettings,revealAllNext;
    private bool ShowAllSettings=>Draft.SettingsShowAll || revealAllSettings;
    internal static bool EssentialSetting(string category,string section)=>!DetailedCategories.Contains(category) && (section.Length==0 || !EssentialSections.TryGetValue(category,out var keep) || keep.Contains(section));
    private static string EssentialParent(string id)=>id switch{"Motion"=>"Appearance","Controls"=>"Visibility","Clipboard"=>"Content","System"=>"Content",_=>id};

    private void InitializeSettingsDetailSwitch()
    {
        showAllSwitch=new CheckBox{IsChecked=Draft.SettingsShowAll};
        MayFinderAppearance.Preserve(showAllSwitch);
        UI.LocalizedName(showAllSwitch,"Show all settings");
        showAllSwitch.Click+=(_,_)=>SetShowAllSettings(showAllSwitch.IsChecked==true);
    }
    private void RefreshSettingsDetailSwitch()
    {
        if(showAllSwitch!=null && showAllSwitch.IsChecked!=Draft.SettingsShowAll)
            showAllSwitch.IsChecked=Draft.SettingsShowAll;
        if(detailSwitch!=null)detailSwitch.SelectedIndex=Draft.SettingsShowAll?1:0;
        RefreshModeMenu();
    }
    // "Simple / All" stands in the header of every page (owner's decision of 22 December).
    private ComboBox? detailSwitch;
    private ComboBox DetailSwitch()
    {
        detailSwitch=new ComboBox{ItemsSource=new[]{"Simple¦detail","All¦detail"},SelectedIndex=Draft.SettingsShowAll?1:0,ItemTemplate=Localization.OptionTemplate,
            Style=SettingsChoiceMenu.SegmentsStyle,VerticalAlignment=VerticalAlignment.Center,ToolTip=Localization.Text("Simple hides rare settings. Search finds them all.")};
        UI.LocalizedName(detailSwitch,"Settings detail");
        AutomationProperties.SetAutomationId(detailSwitch,"top-detail-switch");
        detailSwitch.SelectionChanged+=(_,_)=>
        {
            if(detailSwitch.SelectedIndex<0||detailSwitch.SelectedIndex==1==Draft.SettingsShowAll)return;
            SetShowAllSettings(detailSwitch.SelectedIndex==1);
        };
        return detailSwitch;
    }

    // The pin keeps this window over the others while the look of a game or a browser is being tuned.
    private Button PinWindowButton()
    {
        var pin=Icons.Button("settings-pin","Keep this window on top",()=>{},false,34);
        pin.Tag=new CornerRadius(17);pin.BorderThickness=new(.7);pin.Margin=new(12,0,8,0);
        AutomationProperties.SetAutomationId(pin,"top-pin-window");
        MayFinderAppearance.Preserve(pin);
        void Paint()
        {
            pin.Background=Accessibility.HighContrast?(Topmost?SystemColors.HighlightBrush:SystemColors.WindowBrush):Topmost?SettingsTheme.SelectionSurface:UI.Brush("#14FFFFFF");
            pin.BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:Topmost?SettingsTheme.NeutralAccent:SettingsTheme.Line;
            AutomationProperties.SetItemStatus(pin,Localization.Text(Topmost?"Selected":"Not selected"));
        }
        pin.Click+=(_,_)=>{Topmost=!Topmost;Paint();};
        Paint();
        return pin;
    }

    private void SetShowAllSettings(bool value)
    {
        revealAllSettings=false;
        if(Draft.SettingsShowAll!=value){Draft.SettingsShowAll=value;Save();}
        Navigate(current);
    }
    private void ApplyEssentialsFilter()
    {
        if(!EssentialSections.TryGetValue(current,out var keep) || DetailedCategories.Contains(current) && !ShowAllSettings)return;
        var sections=page.Children.OfType<Border>().Where(b=>b.Tag is string).ToArray();
        int detailed=sections.Count(s=>!keep.Contains((string)s.Tag));
        if(!ShowAllSettings)
        {
            foreach(var section in sections.Where(s=>!keep.Contains((string)s.Tag)))page.Children.Remove(section);
            // Free-standing notes between sections explain detailed options only.
            foreach(var note in page.Children.OfType<TextBlock>().ToArray())page.Children.Remove(note);
            var retained=page.Children.OfType<Border>().Select(b=>b.Tag as string).ToHashSet();settingExamples.RemoveAll(scene=>!retained.Contains(scene.Section));
            foreach(var section in page.Children.OfType<Border>().Where(b=>b.Tag is string))PruneDetailedHelp(section);
        }
        if(detailed==0 || revealAllSettings || ShowAllSettings)return;
        var card=DisclosureCard(ShowAllSettings,detailed);
        int at=page.Children.Count;if(at>0 && page.Children[at-1] is Button)at--;
        page.Children.Insert(at,card);
    }
    // A quiet line at the end of the page instead of a card.
    private Border DisclosureCard(bool showingAll,int detailed)
    {
        var action=UI.CaptionButton(showingAll?"Show essentials only":"Show all settings",()=>SetShowAllSettings(!showingAll),false);
        action.Background=Brushes.Transparent;action.BorderThickness=new(0);action.Padding=new(2,8,12,8);action.HorizontalAlignment=HorizontalAlignment.Left;
        action.ToolTip=showingAll?Localization.Text("Detailed options and help text are visible on every page."):Localization.Format(detailed==1?"{0} more section with detailed options.":"{0} more sections with detailed options.",detailed);
        var card=new Border{Background=Brushes.Transparent,Margin=new(0,4,0,10),Child=action};
        UI.LocalizedName(card,"Settings detail level");return card;
    }
    // Essentials keep labels and controls; long explanations stay in tooltips and in "Show all settings".
    private static void PruneDetailedHelp(Border section)
    {
        foreach(var text in SettingTree(section).OfType<TextBlock>().ToArray())
        {
            if(!ReferenceEquals(text.Foreground,UI.Muted) || text.Text.Length==0)continue;
            bool inSwitch=false,inControl=false;
            for(var node=LogicalTreeHelper.GetParent(text);node!=null && node!=section;node=LogicalTreeHelper.GetParent(node))
            {
                if(node is CheckBox){inSwitch=true;break;}
                if(node is Control or ColorField){inControl=true;break;}
            }
            if(inControl || !inSwitch && text.Text.Length<48)continue;
            text.Visibility=Visibility.Collapsed;
        }
        foreach(var expander in SettingTree(section).OfType<Expander>().ToArray())
            if(expander.Header is string header && header.StartsWith(Localization.Text("More details"),StringComparison.Ordinal))expander.Visibility=Visibility.Collapsed;
    }
}

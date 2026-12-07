using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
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
        ["Appearance"]=new[]{"Theme","Appearance packs","Shape","Color & material","Context menus"},
        ["Motion"]=new[]{"Motion"},
        ["Layout"]=new[]{"Display","Dock placement","Move & resize","Closed island"},
        ["Visibility"]=new[]{"Floating widget visibility","Automatic tucking","Hide or show the island"},
        ["Controls"]=new[]{"Notch gestures","Global hotkey"},
        ["Content"]=new[]{"Enabled widgets & order","Quick access tiles","Function icons","Focus sessions","Clipboard history"},
        ["Audio"]=new[]{"Media sources","Closed media display","Lyrics","Audio behavior"},
        ["Notifications"]=new[]{"Notifications","Other apps"},
        ["Application"]=new[]{"Language & accessibility","Behavior","Updates","Local storage","About MayBi","Settings detail level"},
        ["System"]=new[]{"Clock"},
        ["StartMenu"]=new[]{"MayBi Start","Start monitoring","Search phrases"},
        ["MayDock"]=new[]{"Independent displays","MayDock","Utility icons","Pinned items","Application library","Original Windows taskbars"},
        ["MayStage"]=new[]{"Independent displays","Stage placement and visibility","Stage thumbnails","Stage groups","MayStage app rules"},
        ["Launch"]=new[]{"Shortcuts"}
    };
    // These pages already show their detailed controls when opened directly.
    private static readonly HashSet<string> DetailedCategories=new(){"Motion","Controls","Clipboard","System"};
    private readonly Dictionary<string,FrameworkElement> navigationGroups=new();
    private readonly HashSet<string> collapsedGroups=new();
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
        RefreshModeMenu();
    }
    // Collapsible group title in the wide-tracked uppercase style; the page you are on never hides.
    private FrameworkElement NavigationGroupHeading(string group,string label)
    {
        var chevron=UI.Caption("\u2304",11,SettingsTheme.Quiet);
        var title=UI.Caption(SpacedTitle(Localization.Text(label)),10,SettingsTheme.Quiet);
        title.FontFamily=SettingsTheme.Display;title.FontWeight=FontWeights.Bold;title.VerticalAlignment=VerticalAlignment.Center;
        var row=new DockPanel{LastChildFill=true};DockPanel.SetDock(chevron,Dock.Right);chevron.Margin=new(0,0,10,0);chevron.RenderTransformOrigin=new(.5,.5);
        row.Children.Add(chevron);row.Children.Add(title);
        var button=UI.CaptionButton(label,()=>{});
        button.Content=row;button.Padding=new(10,5,4,5);button.Margin=new(0,14,0,3);button.Background=Brushes.Transparent;button.BorderThickness=new(0);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Tag=new CornerRadius(8);
        System.Windows.Automation.AutomationProperties.SetName(button,Localization.Text(label));
        System.Windows.Automation.AutomationProperties.SetHeadingLevel(button,System.Windows.Automation.AutomationHeadingLevel.Level2);
        // Groups start folded so the sidebar stays short; the group of the open page unfolds on its own.
        if(knownGroups.Add(group))collapsedGroups.Add(group);
        button.Click+=(_,_)=>{if(!collapsedGroups.Remove(group))collapsedGroups.Add(group);PaintNavigationGroups();RefreshNavigationGroups();};
        navigationGroups[group]=button;navigationChevrons[group]=chevron;PaintNavigationGroups();return button;
    }
    private readonly HashSet<string> knownGroups=new();
    private readonly Dictionary<string,TextBlock> navigationChevrons=new();
    private string? unfoldedFor;
    private void PaintNavigationGroups()
    {
        foreach(var (group,chevron) in navigationChevrons)
        {
            bool folded=collapsedGroups.Contains(group);
            chevron.RenderTransform=new RotateTransform(folded?-90:0);
            if(navigationGroups.TryGetValue(group,out var heading))
                System.Windows.Automation.AutomationProperties.SetItemStatus(heading,Localization.Text(folded?"Collapsed":"Expanded"));
        }
    }
    private void RefreshNavigationGroups()
    {
        // Opening a page from a folded group unfolds that group and folds the others, once per page change.
        if(unfoldedFor!=current&&SettingsCategories.FirstOrDefault(c=>c.Id==current) is {} open&&navigationGroups.ContainsKey(open.Group))
        {
            unfoldedFor=current;
            if(collapsedGroups.Contains(open.Group))
            {
                collapsedGroups.UnionWith(navigationGroups.Keys);collapsedGroups.Remove(open.Group);PaintNavigationGroups();
            }
        }
        foreach(var category in SettingsCategories)
            if(category.Id!="Home" && navigationGroups.ContainsKey(category.Group) && navigationButtons.TryGetValue(category.Id,out var button))
                button.Visibility=collapsedGroups.Contains(category.Group)&&category.Id!=current?Visibility.Collapsed:Visibility.Visible;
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
        if(detailed==0 || revealAllSettings)return;
        var card=DisclosureCard(ShowAllSettings,detailed);
        int at=page.Children.Count;if(at>0 && page.Children[at-1] is Button)at--;
        page.Children.Insert(at,card);
    }
    private Border DisclosureCard(bool showingAll,int detailed)
    {
        var row=new DockPanel();
        var action=UI.CaptionButton(showingAll?"Show essentials only":"Show all settings",()=>SetShowAllSettings(!showingAll),!showingAll);action.VerticalAlignment=VerticalAlignment.Center;action.Margin=new(12,0,0,0);DockPanel.SetDock(action,Dock.Right);row.Children.Add(action);
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        text.Children.Add(UI.Caption(showingAll?"Showing all settings":"Showing the essentials",13));
        var detail=UI.Text(showingAll?Localization.Text("Detailed options and help text are visible on every page."):Localization.Format(detailed==1?"{0} more section with detailed options.":"{0} more sections with detailed options.",detailed),11,UI.Muted);detail.Margin=new(0,3,0,0);text.Children.Add(detail);
        row.Children.Add(text);
        var card=new Border{Background=Brushes.Transparent,BorderBrush=SettingsTheme.Line,BorderThickness=new(.7),CornerRadius=new(12),Padding=new(16,12,12,12),Margin=new(0,0,0,15),Child=row};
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

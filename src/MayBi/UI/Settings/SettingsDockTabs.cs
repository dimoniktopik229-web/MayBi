using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private StackPanel[] dockTabs=[];
    private int dockTab;
    private Action<int>? selectDockTab;

    private static int DockSectionTab(string section)=>section switch
    {
        "Utility icons" or "Pinned items" or "Application library"=>1,
        "Independent displays" or WindowsTaskbarSection=>2,
        _=>-1
    };

    // The island pages show their sections as the same quiet tabs instead of a grid of folded tiles.
    private static bool UsesSectionTabs(string category)=>category is "Layout" or "Visibility" or "Controls";
    private readonly System.Collections.Generic.Dictionary<string,int> sectionTabs=new();
    private string[] sectionTabNames=[];

    private void ArrangeSectionTabs(Border[] sections)
    {
        if(sections.Length<2){foreach(var section in sections)AddSectionDisclosure(section,false);return;}
        string category=current;
        sectionTabNames=sections.Select(section=>(string)section.Tag).ToArray();
        var strip=new WrapPanel{Margin=new(0,0,0,10)};
        var buttons=sectionTabNames.Select((name,i)=>
        {
            var button=UI.CaptionButton(name,()=>selectDockTab?.Invoke(i));
            button.Padding=new(8,6,8,6);button.Margin=new(0,0,10,4);button.BorderThickness=new(0,0,0,2);button.Background=Brushes.Transparent;
            AutomationProperties.SetAutomationId(button,"section-tab:"+name);
            strip.Children.Add(button);
            return button;
        }).ToArray();
        strip.Margin=new(0,12,0,-8);pageTabsHost.Content=strip;
        foreach(var section in sections)
        {
            section.Background=Brushes.Transparent;section.BorderThickness=new(0);section.Padding=new(0);
        }
        dockTabs=sections.Select(section=>section.Child).OfType<StackPanel>().ToArray();
        selectDockTab=selected=>
        {
            sectionTabs[category]=selected;
            for(int i=0;i<sections.Length;i++)
            {
                bool active=selected==i;
                sections[i].Visibility=active?Visibility.Visible:Visibility.Collapsed;
                buttons[i].BorderBrush=active?SettingsTheme.NeutralAccent:Brushes.Transparent;
                buttons[i].Foreground=active?SettingsTheme.Bone:SettingsTheme.Quiet;
                AutomationProperties.SetItemStatus(buttons[i],active?Localization.Text("Selected"):"");
            }
            if(sectionDefaultPreview.TryGetValue(sectionTabNames[selected],out var show))show();
        };
        selectDockTab(Math.Min(sectionTabs.GetValueOrDefault(category),sections.Length-1));
    }

    private void RevealDockTab(string section,Control? target)
    {
        int index=UsesSectionTabs(current)?Array.IndexOf(sectionTabNames,section):DockSectionTab(section);
        if(target!=null && index<0)
            index=Array.FindIndex(dockTabs,p=>SettingTree(p).Contains(target));
        if(index>=0)selectDockTab?.Invoke(index);
    }

    private void ArrangeDockTabs(Border[] sections)
    {
        var strip=new WrapPanel{Margin=new(0,0,0,10)};
        string[] labels=["Panel appearance","Panel contents","Panel placement","Panel behavior"];
        var buttons=labels.Select((label,i)=>
        {
            var button=UI.CaptionButton(label,()=>selectDockTab?.Invoke(i));
            button.Padding=new(8,6,8,6);
            button.Margin=new(0,0,10,4);
            button.BorderThickness=new(0,0,0,2);
            button.Background=Brushes.Transparent;
            AutomationProperties.SetAutomationId(button,"maydock-tab-"+i);
            strip.Children.Add(button);
            return button;
        }).ToArray();
        strip.Margin=new(0,12,0,-8);pageTabsHost.Content=strip;
        foreach(var section in sections)
        {
            if(section.Tag is "Application library" or WindowsTaskbarSection)
                AddSectionDisclosure(section,false);
            else
            {
                section.Background=Brushes.Transparent;
                section.BorderThickness=new(0);
                section.Padding=new(0);
                if(section.Tag is "MayDock" && section.Child is StackPanel content)
                    content.Children[0].Visibility=Visibility.Collapsed;
            }
        }
        selectDockTab=selected=>
        {
            dockTab=selected;
            for(int i=0;i<dockTabs.Length;i++)
            {
                bool active=selected==i;
                dockTabs[i].Visibility=active?Visibility.Visible:Visibility.Collapsed;
                buttons[i].BorderBrush=active?SettingsTheme.NeutralAccent:Brushes.Transparent;
                buttons[i].Foreground=active?SettingsTheme.Bone:SettingsTheme.Quiet;
                AutomationProperties.SetItemStatus(buttons[i],active?Localization.Text("Selected"):"");
            }
            foreach(var section in sections)
            {
                int index=DockSectionTab((string)section.Tag);
                section.Visibility=index<0||index==selected?Visibility.Visible:Visibility.Collapsed;
            }
        };
        selectDockTab(dockTab);
    }
}

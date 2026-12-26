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
        "Utility icons" or "Pinned items" or "Application library" or "Hot corners"=>1,
        "Independent displays" or WindowsTaskbarSection=>2,
        _=>-1
    };

    // The other tabs keep their groups in cards with a small accent heading, as the other v3 pages do.
    private static void DockCard(Border section)
    {
        section.Background=Accessibility.HighContrast?SystemColors.WindowBrush:SettingsTheme.Card;
        section.BorderBrush=SettingsTheme.LineSoft;section.BorderThickness=new(1);
        section.CornerRadius=new(18);section.Padding=new(16,12,16,12);section.Margin=new(0,8,0,8);
        if(section.Child is StackPanel {Children.Count:>0} body&&body.Children[0] is TextBlock heading)
        {
            heading.Text=heading.Text.ToUpper(System.Globalization.CultureInfo.CurrentCulture);
            heading.FontSize=11;heading.ClearValue(TextBlock.FontFamilyProperty);heading.FontWeight=FontWeights.SemiBold;
            heading.Foreground=SettingsTheme.NeutralAccent;heading.Margin=new(2,2,0,6);
        }
    }

    private static string DockTabChip(int tab)=>tab switch{1=>"Running apps",2=>"MayDock screen",3=>"Notification counts on icons",_=>"Icon size"};

    private void RevealDockTab(string section,Control? target)
    {
        int index=DockSectionTab(section);
        if(target!=null && index<0)
            index=Array.FindIndex(dockTabs,p=>SettingTree(p).Contains(target));
        if(index>=0)selectDockTab?.Invoke(index);
    }

    private void ArrangeDockTabs(Border[] sections)
    {
        string[] labels=["Panel appearance","Panel contents","Panel placement","Panel behavior"];
        var strip=new SettingsTabStrip();
        for(int i=0;i<labels.Length;i++){int tab=i;strip.Add(labels[i],"maydock-tab-"+i,()=>selectDockTab?.Invoke(tab));}
        pageTabsHost.Content=strip;
        foreach(var section in sections)
        {
            if(section.Tag is "Application library" or WindowsTaskbarSection)
                AddSectionDisclosure(section,false);
            else if(section.Tag is "MayDock")
            {
                section.Background=Brushes.Transparent;
                section.BorderThickness=new(0);
                section.Padding=new(0);
                if(section.Child is StackPanel content)
                    content.Children[0].Visibility=Visibility.Collapsed;
            }
            if(section.Tag is not "MayDock")DockCard(section);
        }
        selectDockTab=selected=>
        {
            dockTab=selected;
            for(int i=0;i<dockTabs.Length;i++)
            {
                dockTabs[i].Visibility=selected==i?Visibility.Visible:Visibility.Collapsed;
            }
            strip.Select(selected);
            if(desktopOverviewScene is StudioDesktop desk&&desk.ShowDockSize!=(selected==0)){desk.ShowDockSize=selected==0;desk.Paint(Draft);}
            // The chip names the main setting of the open tab.
            if(current=="MayDock"&&inspectedSetting==null)
                appearancePreviewName.Text=desktopOverviewTitle=Localization.Text(DockTabChip(selected));
            foreach(var section in sections)
            {
                int index=DockSectionTab((string)section.Tag);
                section.Visibility=index<0||index==selected?Visibility.Visible:Visibility.Collapsed;
            }
        };
        selectDockTab(dockTab);
    }
}

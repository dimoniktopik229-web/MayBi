using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
namespace MayBi;
public sealed partial class SettingsWindow
{
    private void WireSettingPreview(FrameworkElement control,string name)
    {
        void Show(){ConfigurePreviewForSetting(name);RefreshPreview();}
        control.GotKeyboardFocus+=(_,_)=>Show();control.MouseEnter+=(_,_)=>Show();
    }
    internal static IEnumerable<DependencyObject> SettingTree(DependencyObject node)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
        {
            yield return child;
            foreach (var item in SettingTree(child)) yield return item;
        }
    }
    private void OrganizeSettings()
    {
        var sections=page.Children.OfType<Border>().Where(b=>b.Tag is string).ToArray();
        sectionIndexHost.Child=null;sectionIndexHost.Visibility=Visibility.Collapsed;
        foreach(var box in SettingTree(page).OfType<ComboBox>())
        {
            string name=UI.Identity(box);if(name.Length==0)continue;
            WireSettingPreview(box,name);string help=SettingDescription(name);if(help.Length>0)box.ToolTip=help;
        }
        foreach(var section in sections)
            CompactSettingRows(section);
        AttachPrecisePreviews(sections);
        if(current=="MayDock"){ArrangeDockTabs(sections);return;}
        if(current=="Audio")AddAudioSectionGroups(sections);
        else
        {
            if(current=="Visibility")sections=GroupIslandHideShortcuts(sections);
            foreach(var section in sections)AddSectionDisclosure(section,false);
        }
    }

    private static string SettingDisclosureKey(Expander expander)
        =>UI.Identity(expander) is {Length:>0} id?id:expander.Header?.ToString()??"";

    private static readonly (string Title,string[] Sections)[] AudioGroups=
    [
        ("Music on the island",["Media sources","Closed media display","Lyrics"]),
        ("Playback visualization",["Visualizer","Waveform source","Live signal"]),
        ("Windows sound",["Volume mixer","Audio behavior","Live feedback","Header wheel"])
    ];

    private void AddAudioSectionGroups(Border[] sections)
    {
        foreach(var group in AudioGroups)
        {
            var members=sections.Where(section=>group.Sections.Contains((string)section.Tag)).ToArray();
            if(members.Length==0)continue;
            int position=page.Children.IndexOf(members[0]);
            foreach(var member in members)
            {
                page.Children.Remove(member);
                StyleAudioSubsection(member,ReferenceEquals(member,members[0]));
            }
            var card=Section(group.Title,members);
            page.Children.Insert(position,card);
            var preview=members.Select(member=>sectionDefaultPreview.GetValueOrDefault((string)member.Tag)).FirstOrDefault(show=>show!=null);
            if(preview!=null)sectionDefaultPreview[group.Title]=preview;
            AddSectionDisclosure(card,false);
        }
        foreach(var ungrouped in sections.Where(page.Children.Contains))AddSectionDisclosure(ungrouped,false);
    }

    private static void StyleAudioSubsection(Border subsection,bool first)
    {
        subsection.Padding=new(0);subsection.Margin=new(0);subsection.CornerRadius=new(0);
        subsection.Background=Brushes.Transparent;subsection.BorderThickness=new(0);
        if(subsection.Child is StackPanel {Children:[TextBlock title,..]} body)
        {
            body.Children.RemoveAt(0);
            var heading=SectionTitle(title.Text);
            if(first)heading.Margin=new(6,6,0,6);
            body.Children.Insert(0,heading);
        }
    }

    private void AddSectionDisclosure(Border section,bool initiallyOpen)
    {
        if(section.Tag is not string id||section.Child is not StackPanel body||body.Children.Count==0)return;
        body.Children.RemoveAt(0);
        string? description=SettingsIllustrations.SectionDescription(id)??SectionHints.GetValueOrDefault(id);
        section.Child=null;
        // Mockup v3-02: the tabs of "Show and hide" carry one or two words.
        string title=current=="StartMenu"?id switch
        {
            "MayBi Start"=>"Menu¦tab","Start sections"=>"Sections¦tab","Start position"=>"Position¦tab",
            "Start search"=>"Search¦tab","Start monitoring"=>"Monitoring","Search phrases"=>"Phrases¦tab",_=>FriendlySection(id)
        }:current!="Visibility"?FriendlySection(id):id switch
        {
            "Automatic tucking"=>"Edge¦tab","Cinema mode"=>"Forced hiding¦tab","Island hide shortcuts"=>"Shortcuts¦tab",
            "Automatic activity"=>"Preview¦tab","Floating widget visibility"=>"Widgets¦tab",_=>FriendlySection(id)
        };
        section.Child=SectionDisclosure(id,title,description,body,out var disclosure);
        disclosure.IsExpanded=initiallyOpen;
        disclosure.Expanded+=(_,args)=>
        {
            if(!ReferenceEquals(args.Source,disclosure))return;
            ConfigurePreviewForSection(id);
            RefreshPreview();
        };
    }
    private void ExpandSettingSection(string id)
    {
        var section=SettingTree(page).OfType<Border>().FirstOrDefault(section=>Equals(section.Tag,id));
        if(section==null)return;
        foreach(var owner in SettingTree(page).OfType<Expander>().Where(expander=>SettingTree(expander).Contains(section)))
            owner.IsExpanded=true;
        if(section.Child is Expander disclosure)disclosure.IsExpanded=true;
    }

    private void ConfigurePreviewForSection(string title)
    {
        previewFocus.Text=Localization.Text(title);
        (previewMode,previewContent)=title switch
        {
            "Quick access tiles" or "Function icons" or "Enabled widgets & order" or "Text and navigation" =>("Panel","Navigation"),
            "Hover pages" or "Hover & swipe" or "Hover preview" =>("Hover","Music"),
            "AI companion" =>("Panel","AI"),
            "Individual tools" =>("Panel","Tools"),
            "Clipboard history" =>("Panel","Smart clipboard"),
            "Focus sessions" =>("Panel","Focus"),
            "Stopwatch" =>("Panel","Stopwatch"),
            "Automatic tucking" or "Hide or show the island" =>("Panel","Visibility"),
            "Drag to Island" =>("Hover","Drop zone"),
            "Detachable previews" =>("Hover","Detached preview"),
            "Closed cover gestures" =>("Hover","Cover gestures"),
            "Launch display" or "Shortcuts" =>("Panel","Launch"),
            "Clock" or "Monitor details" =>("Panel","System"),
            "Controls & outlines" =>("Panel","Control colors"),
            "Typography" =>("Panel","Typography"),
            "Panel navigation" =>("Panel","Panel navigation"),
            "Live signal" or "Waveform source" =>("Panel","Music"),
            "Live feedback" =>("Closed","Volume feedback"),
            "Open panel" =>("Panel","Music"),
            _ =>("Closed","Music")
        };
    }
    private FrameworkElement VisibilityExample()
    {
        var panel=new StackPanel();var scene=new Grid{Height=108,ClipToBounds=true,Background=UI.Brush("#24272D"),Margin=new(0,0,0,12)};
        var window=new Border{Margin=new(9,17,9,8),CornerRadius=new(5),Background=UI.Brush("#17191D"),Child=UI.Caption("Your maximized app",11,UI.Muted)};((TextBlock)window.Child).HorizontalAlignment=HorizontalAlignment.Center;scene.Children.Add(window);
        bool tuck=Draft.AlwaysTucked || Draft.HideFullscreen || Draft.HideMaximized;double offset=23-Draft.TuckEdge;
        var slide=new TranslateTransform(0,tuck?-offset:0);var island=new Border{Width=110,Height=23,CornerRadius=new(0,0,9,9),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Center,Background=Brushes.Black,RenderTransform=slide};
        var time=UI.Text(DateTime.Now.ToString("HH:mm"),10);time.FontWeight=FontWeights.Bold;time.HorizontalAlignment=HorizontalAlignment.Center;island.Child=time;scene.Children.Add(island);
        scene.MouseEnter+=(_,_)=>{slide.BeginAnimation(TranslateTransform.YProperty,null);slide.Y=0;};scene.MouseLeave+=(_,_)=>slide.Y=tuck?-offset:0;
        panel.Children.Add(scene);panel.Children.Add(UI.Text(tuck?Localization.Text("Hover to reveal · ")+Draft.TuckEdge.ToString("0")+Localization.Text(" DIP tucked edge. Manual hide removes it entirely."):Localization.Text("Auto-tuck is off. The island stays visible."),12));
        panel.Children.Add(UI.Text(Localization.Text("Fullscreen: ")+(Draft.HideFullscreen?"tuck":"visible")+Localization.Text(" · Maximized: ")+(Draft.HideMaximized?"tuck":"visible"),11,UI.Muted));return panel;
    }
}

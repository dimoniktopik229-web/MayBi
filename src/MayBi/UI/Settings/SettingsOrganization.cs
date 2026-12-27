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
            if(!Equals(section.Tag,"Content places"))CompactSettingRows(section);
        AttachPrecisePreviews(sections);
        if(current=="MayDock"){ArrangeDockTabs(sections);return;}
        if(current=="Visibility")
        {
            sections=GroupIslandHideShortcuts(sections);
            // The island with its capsule and the note of where the last choice went.
            sectionDefaultPreview["Content places"]=ShowCapsuleStage;
        }
        foreach(var section in sections)AddSectionDisclosure(section,false);
    }

    private static string SettingDisclosureKey(Expander expander)
        =>UI.Identity(expander) is {Length:>0} id?id:expander.Header?.ToString()??"";

    private void AddSectionDisclosure(Border section,bool initiallyOpen)
    {
        if(section.Tag is not string id||section.Child is not StackPanel body||body.Children.Count==0)return;
        body.Children.RemoveAt(0);
        string? description=SettingsIllustrations.SectionDescription(id)??SectionHints.GetValueOrDefault(id);
        section.Child=null;
        // Mockup v3-02: the tabs of "Show and hide" carry one or two words.
        string title=current!="Visibility"?FriendlySection(id):id switch
        {
            "Automatic tucking"=>"Edge¦tab","Cinema mode"=>"Forced hiding¦tab","Island hide shortcuts"=>"Shortcuts¦tab",
            "Content places"=>"Content places","Automatic activity"=>"Preview¦tab","Floating widget visibility"=>"Widgets¦tab",_=>FriendlySection(id)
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

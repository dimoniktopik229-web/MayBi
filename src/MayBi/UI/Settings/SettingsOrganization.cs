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
    public static readonly DependencyProperty SectionHeaderHeightProperty=DependencyProperty.RegisterAttached(
        "SectionHeaderHeight",typeof(double),typeof(SettingsWindow),
        new PropertyMetadata(0d));

    public static double GetSectionHeaderHeight(DependencyObject element)=>(double)element.GetValue(SectionHeaderHeightProperty);
    public static void SetSectionHeaderHeight(DependencyObject element,double value)=>element.SetValue(SectionHeaderHeightProperty,value);

    private static void SizeSettingsSection(Expander disclosure)
    {
        void SizeHeader()=>SetSectionHeaderHeight(disclosure,disclosure.IsExpanded?82:118);
        void Update(object sender,RoutedEventArgs args)
        {
            if(ReferenceEquals(args.Source,disclosure))SizeHeader();
        }
        disclosure.Expanded+=Update;
        disclosure.Collapsed+=Update;
        SizeHeader();
    }

    private void WireSettingPreview(FrameworkElement control,string name)
    {
        void Show(){ConfigurePreviewForSetting(name);RefreshPreview();}
        control.GotKeyboardFocus+=(_,_)=>Show();control.MouseEnter+=(_,_)=>Show();
    }
    private static System.Collections.Generic.IEnumerable<DependencyObject> SettingTree(DependencyObject node)
    {foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>()){yield return child;foreach(var item in SettingTree(child))yield return item;}}
    private void OrganizeSettings(bool openPrimarySection)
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
        string? primary=openPrimarySection?(current switch
        {
            "Appearance"=>"Theme", "Layout"=>"Closed island", "Content"=>"Enabled widgets & order",
            "StartMenu"=>"MayBi Start", "MayDock"=>"MayDock", "MayStage"=>null,
            _=>sections.FirstOrDefault()?.Tag as string
        }):null;
        if(current=="Audio")AddAudioSectionGroups(sections);
        else
        {
            if(current=="Visibility")sections=GroupIslandHideShortcuts(sections);
            foreach(var section in sections)AddSectionDisclosure(section,Equals(section.Tag,primary));
            if(UsesIslandCards(current))
            {
                var cards=sections.Select(section=>section.Child).OfType<Expander>().ToArray();
                foreach(var card in cards)
                    card.Expanded+=(_,args)=>
                    {
                        if(restoringAppearanceDisclosures||!ReferenceEquals(args.Source,card))return;
                        foreach(var other in cards)
                            if(!ReferenceEquals(card,other)&&other.IsExpanded)other.IsExpanded=false;
                    };
            }
        }
        if(current=="Motion" && primary=="Motion" && sectionDefaultPreview.TryGetValue(primary,out var show))
        {
            int revision=navigationRevision;
            _ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded,() =>
            {
                if(revision==navigationRevision && inspectedSetting==null && sections.FirstOrDefault()?.Child is Expander {IsExpanded:true})show();
            });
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
            AddSectionDisclosure(card,false);
        }
        foreach(var ungrouped in sections.Where(page.Children.Contains))AddSectionDisclosure(ungrouped,false);
    }

    private static void StyleAudioSubsection(Border subsection,bool first)
    {
        string id=(string)subsection.Tag;
        subsection.Padding=new(0,first?3:12,0,0);subsection.Margin=new(0,0,0,4);
        subsection.Background=Brushes.Transparent;
        subsection.BorderBrush=SettingsTheme.LineSoft;subsection.BorderThickness=new(0,first?0:1,0,0);
        subsection.CornerRadius=new(0);
        if(subsection.Child is not StackPanel body || body.Children.Count==0 || body.Children[0] is not TextBlock title)return;
        body.Children.RemoveAt(0);title.Margin=new(0);
        var header=new DockPanel{Margin=new(0,0,0,7)};
        var picture=SettingsIllustrations.Rounded(SettingsIllustrations.Section(id),6);
        picture.Width=48;picture.Height=31;picture.Margin=new(0,0,8,0);
        picture.VerticalAlignment=VerticalAlignment.Center;picture.IsHitTestVisible=false;
        DockPanel.SetDock(picture,Dock.Left);header.Children.Add(picture);
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var titleLine=new DockPanel();
        var glyph=Icons.Create(SettingsIllustrations.SectionIcon(id),14,SettingsTheme.Bone);
        glyph.Margin=new(0,0,7,0);glyph.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(glyph,Dock.Left);
        titleLine.Children.Add(glyph);titleLine.Children.Add(title);labels.Children.Add(titleLine);
        if(SettingsIllustrations.SectionDescription(id) is string hint)
        {
            var description=UI.Caption(hint,11,SettingsTheme.Quiet);
            description.Margin=new(0,2,0,0);labels.Children.Add(description);
        }
        header.Children.Add(labels);body.Children.Insert(0,header);
    }

    private void AddSectionDisclosure(Border section,bool initiallyOpen)
    {
        if(section.Tag is not string id||section.Child is not StackPanel body||body.Children.Count==0)return;
        var title=(FrameworkElement)body.Children[0];
        body.Children.RemoveAt(0);
        title.Margin=new(0);
        section.CornerRadius=new(13);
        section.Padding=new(11,0,11,0);
        section.Margin=new(0,0,0,8);
        string? artKey=UsesIslandCards(current)?IslandCardArt.GetValueOrDefault(id):null;
        var artwork=artKey!=null?IslandCardPicture(artKey):SettingsIllustrations.Section(id);
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var titleRow=new DockPanel();
        var glyph=Icons.Create(SettingsIllustrations.SectionIcon(id),17,HomeAccentInk());
        glyph.VerticalAlignment=VerticalAlignment.Center;glyph.Margin=new(0,0,9,0);
        DockPanel.SetDock(glyph,Dock.Left);titleRow.Children.Add(glyph);
        titleRow.Children.Add(title);labels.Children.Add(titleRow);
        string? description=SettingsIllustrations.SectionDescription(id)??SectionHints.GetValueOrDefault(id);
        if(description!=null && !Equals(Localization.Text(description),categoryDescription.Text))
        {
            var takeaway=UI.Caption(description,11,SettingsTheme.Quiet);
            takeaway.Margin=new(0,2,0,0);labels.Children.Add(takeaway);
        }
        var disclosure=new Expander
        {
            Header=SettingsSectionHeader(labels,artwork),Content=body,IsExpanded=initiallyOpen,
            Foreground=SettingsTheme.Bone,Background=System.Windows.Media.Brushes.Transparent
        };
        UI.LocalizedName(disclosure,FriendlySection(id));
        AutomationProperties.SetAutomationId(disclosure,"section:"+id);
        section.Child=disclosure;
        if(artKey!=null)StyleIslandSection(section,disclosure);
        else
        {
            SizeSettingsSection(disclosure);
            body.Margin=new(0,5,0,8);
        }
        void RefreshHeader()
        {
            bool expanded=disclosure.IsExpanded;
            if(!Accessibility.HighContrast&&artKey==null)
            {
                section.Background=expanded?Brushes.Transparent:SettingsTheme.Card;
                section.BorderBrush=expanded?Brushes.Transparent:SettingsTheme.LineSoft;
            }
        }
        RefreshHeader();
        disclosure.Expanded+=(_,args)=>
        {
            if(!ReferenceEquals(args.Source,disclosure))return;
            RefreshHeader();
            ConfigurePreviewForSection(id);
            RefreshPreview();
            if(UsesDesktopPreviewRail(current)&&!restoringAppearanceDisclosures&&sectionDefaultPreview.TryGetValue(id,out var show))show();
        };
        disclosure.Collapsed+=(_,args)=>
        {
            if(!ReferenceEquals(args.Source,disclosure))return;
            RefreshHeader();
            if(inspectedSetting!=null&&SettingTree(body).Contains(inspectedSetting))CloseSettingInspector();
        };
    }
    private void PreviewOpenDesktopSection()
    {
        var group=page.Children.OfType<Border>().FirstOrDefault(section=>section.Child is Expander {IsExpanded:true});
        if(group?.Tag is string id&&sectionDefaultPreview.TryGetValue(id,out var show))show();
        else
        {
            appearancePreviewName.Text=Localization.Text("Select a setting to see its effect.");
            appearancePreviewValue.Text="";
        }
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

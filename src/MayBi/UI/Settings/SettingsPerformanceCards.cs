using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static readonly GeneralGroup[] PerformanceGroups =
    [
        new("Interface effects","Interface visual effects","Island glass, blur and motion.","effects","effects",
            [new("eco","Economy mode","Simplifies MayBi glass, blur and complex motion.","eco")]),
        new("Advanced rendering","Interface rendering","Automatic or WPF compatibility rendering on the CPU.","chip","rendering",
            [new("render","Interface rendering","The WPF rendering mode changes after restarting MayBi.","render")]),
        ..GameBoostGroups
    ];

    private static readonly string[] PerformanceTabs=["Beauty and speed","Game mode","Windows during a game"];
    private int performanceTab;
    private Action<int>? selectPerformanceTab;

    internal void ShowPerformanceTab(int tab)=>selectPerformanceTab?.Invoke(tab);

    private void RevealPerformanceTab(string section)
        =>ShowPerformanceTab(section switch{"Game mode"=>1,"Lighter Windows" or "Background work"=>2,_=>0});

    // Mockup 34: three tabs of rows. Search and checks keep finding each control by its old identity.
    private void PerformanceCards()
    {
        var editors=new Dictionary<string,FrameworkElement>
        {
            ["eco"]=GeneralSwitch(Draft.EcoMode,value=>Draft.EcoMode=value),
            ["render"]=IllustratedChoice(
                new[]{("Automatic","Automatic"),("SoftwareOnly","Processor¦render")},
                Draft.InterfaceRenderMode,value=>Draft.InterfaceRenderMode=value)
        };
        AddGameBoostEditors(editors);
        var options=PerformanceGroups.SelectMany(group=>group.Options).ToDictionary(option=>option.Id);
        foreach(var (id,editor) in editors)
        {
            AutomationProperties.SetAutomationId(editor,IllustratedControlId(id));
            AutomationProperties.SetName(editor,Localization.Text(options[id].Title));
        }
        // Mockup 34 keeps some rows to their name only; search still knows the full description.
        string Help(string id)=>id is "boostScope" or "boostPriority" or "boostTransparency" or "boostIndexing" or "boostUpdates" or "boostStandby"?"":options[id].Description;
        Border Option(string id)=>CardRow(options[id].Title,Help(id),editors[id],true);
        Border Shielded(string id)
        {
            var shield=FilledMark("F1 M9.72 2.08a.5.5 0 0 1 .56 0q2.9 1.94 6.3 2.43A.5.5 0 0 1 17 5v4.5c0 3.9-2.3 6.73-6.82 8.47a.5.5 0 0 1-.36 0C5.31 16.23 3 13.39 3 9.5V5a.5.5 0 0 1 .43-.5 15 15 0 0 0 6.3-2.42",14,UI.Brush("#F2C14E"));shield.Margin=new(8,0,0,0);shield.VerticalAlignment=VerticalAlignment.Center;
            shield.ToolTip=Localization.Text("Needs administrator");
            var title=new StackPanel{Orientation=Orientation.Horizontal,Children={RowTitle(options[id].Title),shield}};
            return CardRow(RowLayout(RowHeading(RowBadge(options[id].Title),title,Help(id)),editors[id]));
        }
        Border Listed(string id)=>CardBlock(options[id].Title,Help(id),editors[id]);
        // The switch stands at the right of its row like any other; the list of apps goes under it.
        Border CloseApps()
        {
            var panel=(StackPanel)editors["boostApps"];
            var on=(FrameworkElement)panel.Children[0];panel.Children.RemoveAt(0);on.Margin=new(0);
            AutomationProperties.SetName(on,Localization.Text(options["boostApps"].Title));
            panel.Margin=new(RowTextInset,8,0,0);
            var title=options["boostApps"].Title;
            return CardRow(new StackPanel{Children={RowLayout(RowHeading(RowBadge(title),RowTitle(title),Help("boostApps")),on),panel}});
        }

        var admin=new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent())
            .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        var rights=UI.Text("● "+Localization.Text(admin?"Confirmed¦admin":"Not confirmed¦admin"),12,UI.Brush(admin?"#4ADE80":"#F2C14E"));
        rights.FontWeight=FontWeights.SemiBold;

        var game=new List<UIElement>{Option("boost"),Option("boostScope"),Listed("boostGames"),Listed("boostNever"),Option("boostNotice")};
        // The running or last session stays visible next to the switch that causes it.
        if(app.GameBoost is {} runtime)game.Add(GameBoostStatus(()=>runtime.Session,runtime));
        else if(gameBoostFixture is {} fixture)game.Add(GameBoostStatus(()=>fixture,null));

        var views=new[]
        {
            new StackPanel{Children=
            {
                TabPart("Interface effects",PageCard("What matters more",BeautySlider((CheckBox)editors["eco"])),
                    PageCard("Separately¦performance",Option("eco"),TabPart("Advanced rendering",Option("render"))))
            }},
            new StackPanel{Children=
            {
                TabPart("Game mode",PageCard("When to turn on",game.ToArray()),
                    PageCard("What to do while you play",Option("boostGameMode"),Option("boostRecording"),Option("boostPower"),Option("boostQuiet"),Option("boostPriority"),Option("boostMotion")))
            }},
            new StackPanel{Children=
            {
                TabPart("Lighter Windows",PageCard("Lighten Windows¦card",Option("boostTransparency"),Option("boostPointer"),Option("boostOneDrive"))),
                TabPart("Background work",
                    PageCard("Stop what is not needed",Shielded("boostIndexing"),Shielded("boostUpdates"),Shielded("boostStandby"),CloseApps()),
                    PageCard("Administrator rights",CardRow("Rows with a shield","They work when MayBi runs as administrator.",rights)))
            }}
        };
        var strip=new SettingsTabStrip();
        for(int i=0;i<views.Length;i++)
        {
            int tab=i;
            strip.Add(PerformanceTabs[i],"performance-tab:"+i,()=>selectPerformanceTab?.Invoke(tab));
            page.Children.Add(views[i]);
        }
        page.Children.Add(CompactReset(()=>ResetPreferences(current),"category-reset"));
        pageTabsHost.Content=strip;
        selectPerformanceTab=selected=>
        {
            performanceTab=selected;
            for(int i=0;i<views.Length;i++)views[i].Visibility=i==selected?Visibility.Visible:Visibility.Collapsed;
            strip.Select(selected);
        };
        selectPerformanceTab(performanceTab);
    }

    // Three ready mixes of settings that already exist; the four tiles always show what is set now.
    private FrameworkElement BeautySlider(CheckBox eco)
    {
        static (bool Eco,double Speed,string Glow,int Frames) Mix(int step)=>step switch{0=>(false,420,"Drift",60),1=>(false,220,"Still",30),_=>(true,0,"Still",15)};
        int Current()=>Draft.EcoMode?2:Draft.AnimationMs>=300&&Draft.AmbientMotion!="Still"?0:1;
        var slider=new Slider{Minimum=0,Maximum=2,TickFrequency=1,IsSnapToTickEnabled=true,Value=Current()};UI.LocalizedName(slider,"Beauty or speed");
        slider.Template=BeautyTrack();slider.Height=28;
        var positions=new TextBlock[3];
        var names=new Grid();
        string[] captions=["Beautiful","Balanced¦performance","Fast¦performance"];
        for(int i=0;i<3;i++)
        {
            names.ColumnDefinitions.Add(new());
            var caption=UI.Caption(captions[i],12.5,SettingsTheme.Quiet);caption.HorizontalAlignment=i==0?HorizontalAlignment.Left:i==1?HorizontalAlignment.Center:HorizontalAlignment.Right;
            Grid.SetColumn(caption,i);names.Children.Add(caption);positions[i]=caption;
        }
        var facts=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Margin=new(0,10,0,0)};
        var values=new TextBlock[4];
        string[] titles=["Glass and blur","Animations¦performance","Glow¦performance","Live wallpapers¦performance"];
        for(int i=0;i<4;i++)
        {
            values[i]=UI.Text("",14,SettingsTheme.Bone);values[i].FontWeight=FontWeights.SemiBold;values[i].Margin=new(0,3,0,0);values[i].TextWrapping=TextWrapping.Wrap;
            facts.Children.Add(new Border{CornerRadius=new(12),Padding=new(12,10,12,10),Margin=new(i==0?0:8,0,0,0),Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1),
                Child=new StackPanel{Children={UI.Caption(titles[i],12,SettingsTheme.Quiet),values[i]}}});
        }
        void Show()
        {
            for(int i=0;i<3;i++){bool chosen=i==Current();positions[i].Foreground=chosen?SettingsTheme.Bone:SettingsTheme.Quiet;positions[i].FontWeight=chosen?FontWeights.SemiBold:FontWeights.Normal;}
            values[0].Text=Localization.Text(Draft.EcoMode?"Off¦glass":"On¦glass");
            values[1].Text=Localization.Text(Draft.ReduceMotion||Draft.AnimationMs<=0||Draft.EcoMode?"Off¦animations":Draft.AnimationMs<300?"Shorter":"Usual¦animations");
            values[2].Text=Localization.Text(Draft.AmbientMotion=="Still"||Draft.EcoMode?"Not moving":"Moving¦glow");
            values[3].Text=Localization.Format("{0} frames",Draft.WallpaperFps);
        }
        bool following=false;
        slider.ValueChanged+=(_,_)=>
        {
            if(following)return;
            var mix=Mix((int)Math.Round(slider.Value));
            following=true;
            Draft.AnimationMs=mix.Speed;Draft.OpenAnimationMs=Draft.CloseAnimationMs=0;Draft.AmbientMotion=mix.Glow;Draft.WallpaperFps=mix.Frames;
            eco.IsChecked=mix.Eco;Draft.EcoMode=mix.Eco;
            following=false;
            Save();Show();
        };
        eco.Click+=(_,_)=>{following=true;slider.Value=Current();following=false;Show();};
        Show();
        var body=new StackPanel{Children={names,slider,facts}};
        return CardBlock("Beauty or speed","The tiles below show what changes.",body);
    }

    private static ControlTemplate BeautyTrack()=>(ControlTemplate)System.Windows.Markup.XamlReader.Parse(
        "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'>"+
        "<Grid Height='28' Background='Transparent'><Border Height='4' CornerRadius='2' Margin='8,0' Background='{DynamicResource TrackFill}'/>"+
        "<Ellipse Width='8' Height='8' HorizontalAlignment='Left' Margin='6,0,0,0' Fill='{DynamicResource Accent}'/><Ellipse Width='8' Height='8' HorizontalAlignment='Right' Margin='0,0,6,0' Fill='#8A8986'/>"+
        "<Track x:Name='PART_Track' Minimum='{TemplateBinding Minimum}' Maximum='{TemplateBinding Maximum}' Value='{TemplateBinding Value}'>"+
        "<Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge' Focusable='False'><RepeatButton.Template><ControlTemplate><Border Height='4' Margin='8,0,0,0' Background='{DynamicResource Accent}'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>"+
        "<Track.Thumb><Thumb Width='20' Height='20'><Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse Fill='White' Stroke='#33000000'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>"+
        "<Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Focusable='False'><RepeatButton.Template><ControlTemplate><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>"+
        "</Track></Grid></ControlTemplate>");

    // A small filled picture drawn from a 20-unit path.
    private static FrameworkElement FilledMark(string data,double size,Brush fill)
        =>new Viewbox{Width=size,Height=size,Child=new Canvas{Width=20,Height=20,Children={new System.Windows.Shapes.Path{Data=Geometry.Parse(data),Fill=fill}}}};
}

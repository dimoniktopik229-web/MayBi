using System;
using System.Collections.Generic;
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

    private void PerformanceCards()
    {
        var editors=new Dictionary<string,FrameworkElement>
        {
            ["eco"]=GeneralSwitch(Draft.EcoMode,value=>Draft.EcoMode=value),
            ["render"]=IllustratedChoice(
                new[]{("Automatic","Automatic"),("SoftwareOnly","Compatibility (CPU)")},
                Draft.InterfaceRenderMode,value=>Draft.InterfaceRenderMode=value)
        };
        AddGameBoostEditors(editors);
        BuildIllustratedSettings(PerformanceGroups,editors,id=>IsGameBoostOption(id)?BuildGameBoostSample(id):
            GeneralSettingsPreview.TryCreate("Performance",id=="eco"?"Interface effects":"Advanced rendering",editors[id],Draft)
            ??(id=="eco"?BuildEconomySample():BuildRenderingSample()));
    }

    private int economyPhase=2;

    private FrameworkElement BuildEconomySample()
    {
        bool cpu=RenderOptions.ProcessRenderMode==RenderMode.SoftwareOnly;
        bool reduced=MonitoringPolicy.EffectsReduced(Draft.EcoMode,cpu);
        var comparison=new GeneralPreviewGrid(2,255){MaxWidth=960};
        var left=new Border();
        var right=new Border();
        left.Margin=new(0,0,9,7);
        right.Margin=new(0,0,0,7);
        comparison.Children.Add(left);
        comparison.Children.Add(right);

        var phases=new WrapPanel();
        var toolbar=new DockPanel { Margin=new(0,4,0,0) };
        var replay=GeneralAction("Repeat the transition","Repeat the transition",()=>{});
        AutomationProperties.SetAutomationId(replay,"performance-replay:eco");
        DockPanel.SetDock(replay,Dock.Right);
        toolbar.Children.Add(replay);
        toolbar.Children.Add(phases);
        Border? original=null,configured=null;
        void Update()
        {
            left.Child=EconomyExample("Regular effects",false,economyPhase,false,out var standard);
            right.Child=EconomyExample("With the selected value",reduced,economyPhase,true,out var draft);
            original=standard;
            configured=draft;
        }
        void Animate(Border? target,bool simple)
        {
            if(target==null || simple || !SystemParameters.ClientAreaAnimation || Draft.ReduceMotion)return;
            target.RenderTransformOrigin=new(.5,0);
            var motion=new ScaleTransform(.88,.88);
            target.RenderTransform=motion;
            var transition=new DoubleAnimation(.88,1,TimeSpan.FromMilliseconds(380))
            {
                EasingFunction=new CubicEase { EasingMode=EasingMode.EaseOut }
            };
            motion.BeginAnimation(ScaleTransform.ScaleXProperty,transition);
            motion.BeginAnimation(ScaleTransform.ScaleYProperty,transition);
        }
        replay.Click+=(_,_) => { Animate(original,false); Animate(configured,reduced); };

        string[] captions=["Closed view","Hover view","Open view"];
        for(int i=0;i<captions.Length;i++)
        {
            int next=i;
            var tab=new RadioButton
            {
                Content=UI.Caption(captions[i],12), IsChecked=economyPhase==i,
                Style=(Style)FindResource("SettingsPreviewChoice"),
                Margin=new(0,4,9,4), VerticalAlignment=VerticalAlignment.Center
            };
            tab.Resources["Accent"]=HomeAccentInk();
            UI.LocalizedName(tab,captions[i]);
            AutomationProperties.SetAutomationId(tab,$"performance-phase:{i}");
            tab.Checked+=(_,_) => { economyPhase=next; Update(); };
            phases.Children.Add(tab);
        }
        Update();
        var body=new StackPanel { Children={comparison,toolbar} };
        return IllustratedScene("eco","eco","How the island changes",body,cpu
            ?"CPU compatibility also simplifies the active effects."
            :"This shows the visual effect. Change monitoring intervals in MayFinder.");
    }

    private static FrameworkElement EconomyExample(string title,bool simple,int phase,bool after,out Border panel)
    {
        var caption=UI.Caption(title,11,SettingsTheme.Quiet);
        caption.Margin=new(0,0,0,6);
        var desktop=new Border
        {
            Height=167,CornerRadius=new(9),BorderThickness=new(1),BorderBrush=SettingsTheme.Line,
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill},
            Padding=new(8,12,8,8)
        };
        var content=new StackPanel();
        Brush ink=Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White;
        Brush secondary=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#DCE8E4");
        if(phase==2)
        {
            var nav=new WrapPanel { Margin=new(0,0,0,6) };
            foreach(string text in new[]{"Music","System","Tools"})
            {
                var tab=UI.Caption(text,9,text=="Music"&&!Accessibility.HighContrast?SettingsTheme.NeutralAccent:ink);
                tab.Margin=new(0,0,11,0);
                nav.Children.Add(tab);
            }
            content.Children.Add(nav);
        }
        var cover=new Border
        {
            Width=phase==0?17:29,Height=phase==0?17:29,CornerRadius=new(4),Margin=new(0,0,8,0),
            Background=new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill}
        };
        var track=new DockPanel();
        DockPanel.SetDock(cover,Dock.Left);track.Children.Add(cover);
        var symbol=IllustratedGlyph(phase==0?"sound":"pause",13,ink);
        symbol.Margin=new(6,0,0,0);
        DockPanel.SetDock(symbol,Dock.Right);track.Children.Add(symbol);
        var trackText=new StackPanel { Children={UI.Caption("Quiet road",11,ink)} };
        if(phase>0)trackText.Children.Add(UI.Caption("North wind",9,secondary));
        track.Children.Add(trackText);
        content.Children.Add(track);
        if(phase==2)
        {
            var progress=new Border
            {
                Height=3,CornerRadius=new(2),Margin=new(0,9,0,0),
                Background=Accessibility.HighContrast?SystemColors.WindowTextBrush:
                    new LinearGradientBrush(new GradientStopCollection
                    {
                        new(Color.FromRgb(203,249,159),.42),new(Color.FromArgb(80,255,255,255),.42)
                    },new Point(0,0),new Point(1,0))
            };
            content.Children.Add(progress);
        }
        panel=new Border
        {
            Child=content,VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Center,
            MaxWidth=phase==0?150:phase==1?205:248,MinWidth=phase==0?115:135,
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(simple?"#FF23292A":"#C02A3F49"),
            BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush(simple?"#FF899495":"#879BACB4"),
            BorderThickness=new(1),CornerRadius=new(phase==0?18:11),Padding=new(9,phase==0?5:8,9,phase==0?5:8)
        };
        desktop.Child=panel;
        var detail=UI.Caption(simple?"Simpler material and motion":"Glass, blur and animated transitions",11,SettingsTheme.Quiet);
        if(after)AutomationProperties.SetAutomationId(detail,"illustrated-scene-after:eco");
        detail.Margin=new(0,6,0,0);
        return new StackPanel { Children={caption,desktop,detail} };
    }

    private FrameworkElement BuildRenderingSample()
    {
        var columns=new GeneralPreviewGrid(2,255) { MaxWidth=960 };
        var saved=RenderingColumn("Saved mode",app.Settings.InterfaceRenderMode,false);
        var candidate=RenderingColumn("After applying and restarting",Draft.InterfaceRenderMode,true);
        saved.Margin=new(0,0,9,0);
        columns.Children.Add(saved);
        columns.Children.Add(candidate);
        return IllustratedScene("render","render","What changes after restarting",columns,
            "CPU compatibility simplifies effects and may increase CPU load. Windows composition and video may still use the GPU.");
    }

    private static Border RenderingColumn(string label,string mode,bool after)
    {
        bool cpu=mode=="SoftwareOnly";
        var before=RenderingNode("render",UI.Caption("MayBi · WPF",13,SettingsTheme.Bone),"Interface elements");
        var route=UI.Caption(cpu?"CPU compatibility":"Automatic selection",13,SettingsTheme.Bone);
        if(after)AutomationProperties.SetAutomationId(route,"illustrated-scene-after:render");
        var outcome=RenderingNode(cpu?"chip":"route",route,cpu?"Software rendering for WPF":"WPF selects the rendering method");
        if(cpu&&!Accessibility.HighContrast)
        {
            outcome.Background=UI.Brush(MayFinderAppearance.Light?"#ECE9D6":"#423F2B");
            outcome.BorderBrush=UI.Brush(MayFinderAppearance.Light?"#8B8152":"#988E60");
        }
        var caption=UI.Caption(label,11,SettingsTheme.Quiet);
        caption.Margin=new(0,0,0,6);
        var arrow=IllustratedGlyph("caret",11,SettingsTheme.Quiet);
        arrow.RenderTransformOrigin=new(.5,.5);
        arrow.RenderTransform=new RotateTransform(90);
        arrow.Margin=new(2);
        var surface=GeneralInset(new StackPanel { Children={caption,before,arrow,outcome} });
        if(!Accessibility.HighContrast)surface.Background=UI.Brush(MayFinderAppearance.Light?"#F1F4F0":"#A3161C1B");
        return surface;
    }

    private static Border RenderingNode(string glyph,TextBlock title,string detail)
    {
        title.FontWeight=FontWeights.SemiBold;
        var icon=IllustratedGlyph(glyph,18,HomeAccentInk());
        icon.Margin=new(0,0,9,0);
        var hint=UI.Caption(detail,11,SettingsTheme.Quiet);
        hint.Margin=new(0,3,0,0);
        var shape=GeneralInset(new DockPanel { Children={icon,new StackPanel { Children={title,hint} }} });
        if(!Accessibility.HighContrast)shape.Background=UI.Brush(MayFinderAppearance.Light?"#E5ECE6":"#202826");
        return shape;
    }
}

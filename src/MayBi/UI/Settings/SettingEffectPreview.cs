using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace MayBi;

internal static partial class SettingEffectPreview
{
    private static readonly DateTime sampleTime=new(2026,10,16,14,35,8);
    private static Brush Ink=>Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Bone;
    private static Brush Muted=>Accessibility.HighContrast?Ink:SettingsTheme.Quiet;
    private static Brush Line=>Accessibility.HighContrast?Ink:SettingsTheme.Line;
    private static Brush Accent=>Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.NeutralAccent;
    private static Brush Card=>Accessibility.HighContrast?SystemColors.WindowBrush:SettingsTheme.FloatingSurface;

    internal static bool Supports(FrameworkElement control)=>control is ToggleButton or ComboBox or ListBox or PasswordBox or ColorPicker ||
        control is Slider slider && !UI.Identity(slider).EndsWith(" hue",StringComparison.Ordinal) ||
        control is UniformGrid && UI.Identity(control)=="Closed media content" ||
        control is TextBox {IsReadOnly:false} text && (text.Parent is not Grid grid || !grid.Children.OfType<Slider>().Any());

    internal static FrameworkElement Create(string section,FrameworkElement source,Settings s,bool compact=true)=>new Sample(section,source,s,compact);

    internal sealed class Sample : StackPanel
    {
        private readonly string section,key;
        private readonly FrameworkElement source;
        private readonly Settings settings;
        private readonly TextBlock value=UI.Text("",12,Ink);
        private readonly Border picture=new();
        private readonly IslandSettingDemo? island;
        private readonly string help;
        internal bool HasVisualEffect {get;private set;}

        internal Sample(string section,FrameworkElement source,Settings settings,bool compact)
        {
            this.section=section;
            this.source=source;
            this.settings=settings;
            key=UI.Identity(source);
            help=SettingsWindow.SettingDescription(key);
            if(help.Length==0)help=source.ToolTip as string??AutomationProperties.GetHelpText(source);

            var header=new DockPanel {Margin=compact?new(2,0,2,6):new(0,0,0,10)};
            value.Margin=new(8,0,0,0);
            value.FontWeight=FontWeights.SemiBold;
            DockPanel.SetDock(value,Dock.Right);
            header.Children.Add(value);
            header.Children.Add(UI.Text(AutomationProperties.GetName(source),12,Muted));
            // The editor above the embedded scene already shows its title and value.
            // Keep them accessible with the comparison panel and the relevant outcome.
            if(!compact)Children.Add(header);
            if(!compact&&help.Length>0)Children.Add(UI.Caption(help,12,Muted));
            if(HasIslandDemo(section,key))
            {
                island=new IslandSettingDemo(section,key,settings,compact,(source as Slider)?.Maximum);
                picture.Child=island;
            }
            Children.Add(picture);
            Refresh();
        }

        internal void Refresh()
        {
            value.Text=key=="Closed media content"?Localization.Text(settings.ClosedMediaContent switch
            {
                "Lyrics"=>"Live lyrics","Title"=>"Song title",_=>settings.ClosedMediaContent
            }):SelectedValue(source);
            if(island!=null)
            {
                HasVisualEffect=true;
                island.Refresh(settings,value.Text);
                return;
            }
            var result=Render(section,key,source,settings);
            HasVisualEffect=result!=null;
            if(result!=null)
            {
                if(result is Panel && source is ToggleButton)AddOutcome(result,value.Text);
                picture.Child=result;
            }
            else picture.Child=help.Length==0?null:UI.Caption(help,11,Muted);
        }
    }

    private static bool HasIslandDemo(string section,string key)=>(section,key) switch
    {
        ("Closed island" or "Open panel" or "Hover preview" or "Shape" or "Island style" or "Color & material" or "Surface" or "Closed media display",_)=>true,
        ("Dock placement" or "Move & resize" or "Interface effects",_)=>true,
        ("Motion",_)=>true,
        (_,"Reduce motion")=>true,
        ("Hover & swipe",not "Swipe distance")=>true,
        _=>false
    };

    internal static bool HasScene(string section,string key,FrameworkElement source)=>
        HasIslandDemo(section,key)||Scene(section,key,source)!=null;

    private static FrameworkElement? Render(string section,string key,FrameworkElement source,Settings s)=>Scene(section,key,source)?.Invoke(s);

    private static Func<Settings,FrameworkElement>? Scene(string section,string key,FrameworkElement source)=>section switch
        {
            "Settings material"=>_=>Material(source),
            "Ambient light"=>s=>Ambient(key,s),
            "Clock"=>s=>Clock(key,s),
            "Typography"=>s=>Typography(key,s),
            "Controls & outlines"=>s=>ControlColors(key,s),
            "Lyrics"=>s=>Lyrics(key,s),
            "Media sources"=>s=>MediaSource(key,s),
            "Live feedback" or "Notch gestures"=>s=>AudioFeedback(key,s,source),
            "Refresh frequency"=>s=>MonitoringTimeline(key,source,s),
            "Monitor details"=>_=>MonitorDetails(key,source),
            "Display"=>s=>DisplayPlacement(key,source,s),
            "Monitoring placement"=>s=>MonitoringPlacement(key,s),
            "Completion sound"=>s=>Completion(key,s),
            "Language & accessibility"=>s=>Reading(key,s,source),
            "Animation performance"=>Cadence,
            "Advanced rendering"=>Rendering,
            "Theme"=>s=>Theme(key,s),
            "Hover & swipe" when key=="Swipe distance"=>Swipe,
            _ when key.Contains("hotkey",StringComparison.OrdinalIgnoreCase)=>s=>KeySample(key,s,source),
            "Automatic tucking" or "Hide or show the island" or "Manual tuck shortcut"=>s=>Tucking(key,s),
            "Waveform source" or "Visualizer"=>s=>Signal(s),
            "Focus sessions" when source is Slider length=>_=>Countdown(key,length),
            _ when source is ColorPicker color=>_=>ColorSample(key,color),
            _=>null
        };

    private static void AddOutcome(FrameworkElement result,string value)
    {
        if(result is not Panel panel||value.Length==0)return;
        var state=UI.Text(value,11,Muted);
        state.Margin=new(0,4,0,0);
        panel.Children.Add(state);
    }

    internal static string SelectedValue(FrameworkElement source)=>source switch
    {
        ToggleButton check=>Localization.Text(check.IsChecked==true?"On":"Off"),
        ComboBox {SelectedItem:ComboBoxItem item}=>Localization.Text(item.Content as string??""),
        ComboBox {SelectedItem:string item}=>Localization.Text(item),
        Slider slider=>slider.Value.ToString("0.##",CultureInfo.CurrentCulture)+Unit(slider),
        ColorPicker picker=>picker.Value,
        TextBox field=>Localization.Text(field.Text.Length>0?"Value entered":"Empty"),
        _=>string.Empty
    };

    private static string Unit(Slider slider)=>slider.Parent is Grid row &&
        row.Children.OfType<TextBlock>().FirstOrDefault(text=>Grid.GetColumn(text)==3) is {} suffix &&
        suffix.Text.Length>0?" "+suffix.Text:string.Empty;

    private static Grid Desktop(double height)
    {
        var scene=new Grid{Height=height,ClipToBounds=true,Background=Card};
        if(!Accessibility.HighContrast)
        {
            scene.Background=new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill};
            scene.Children.Add(new Border {Background=UI.Brush("#34101823"),IsHitTestVisible=false});
        }
        return scene;
    }

    private static Border Capsule(Settings s,bool closed,double width,double height,bool? notch=null)
    {
        bool shaped=notch??s.Preset=="Mac";
        var fill=Accessibility.HighContrast?Card:IslandPalette.CustomColors(s)?IslandPalette.Fill(s,closed):MayFinderAppearance.Island;
        var layers=new Grid();
        if(s.GlassStyle&&!Accessibility.HighContrast)
            layers.Children.Add(new Border{Background=IslandSurface.GlassMaterial,Opacity=s.GlassStrength*(closed?.45:1)});
        var capsule=new Border {Width=width,Height=height,Child=layers,Background=fill,
            Opacity=Accessibility.HighContrast?1:s.Opacity,Clip=IslandGeometry.Create(width,height,Math.Min(s.Radius,height/2),shaped)};
        return capsule;
    }

    internal static Brush CapsuleInk(Settings s,bool closed)
    {
        if(Accessibility.HighContrast)return Ink;
        if(!IslandPalette.CustomColors(s))return MayFinderAppearance.Ink;
        return IslandPalette.ToneFor(closed?IslandPalette.Collapsed(s):IslandPalette.Background(s))==Tone.Light?UI.Brush("#17202A"):Brushes.White;
    }

    private static FrameworkElement Scale(FrameworkElement element,double max=520)=>new Viewbox
    {
        Child=element,MaxWidth=max,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Stretch
    };

    internal static FrameworkElement Shape(Settings settings,bool notch)
    {
        var desktop=Desktop(58);
        desktop.Margin=new(0,0,0,8);
        var dock=Capsule(settings,true,110,26,notch);
        dock.VerticalAlignment=VerticalAlignment.Top;
        dock.Margin=new(0,notch?0:10,0,0);
        var time=UI.Text("14:35",11,CapsuleInk(settings,true));
        time.HorizontalAlignment=HorizontalAlignment.Center;
        time.VerticalAlignment=VerticalAlignment.Center;
        ((Grid)dock.Child).Children.Add(time);
        desktop.Children.Add(dock);
        return desktop;
    }

    private static FrameworkElement Material(FrameworkElement source)
    {
        var scene=Desktop(120);
        scene.Width=480;
        string selected=source is ComboBox {SelectedItem:string value}?value:"";
        var window=new Border{Margin=new(49,14,49,14),CornerRadius=new(11),Padding=new(13),BorderBrush=Line,BorderThickness=new(1),Background=Card,ClipToBounds=true};
        var layers=new Grid();
        if(!Accessibility.HighContrast&&selected.Contains("Mica",StringComparison.OrdinalIgnoreCase))
            layers.Children.Add(new Border{Background=new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill,Opacity=.22}});
        if(!Accessibility.HighContrast&&selected.Contains("Acrylic",StringComparison.OrdinalIgnoreCase))
            layers.Children.Add(new Border{Background=new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill,Opacity=.5},Effect=new BlurEffect{Radius=14}});
        var title=UI.Caption("Settings",15,Ink);
        title.Margin=new(12);
        layers.Children.Add(title);
        window.Child=layers;
        scene.Children.Add(window);
        return Scale(scene);
    }

    private static FrameworkElement ColorSample(string key,ColorPicker picker)
    {
        var fill=Accessibility.HighContrast?Card:UI.Brush(picker.Value);
        bool outline=key.Contains("outline",StringComparison.OrdinalIgnoreCase)||key.Contains("border",StringComparison.OrdinalIgnoreCase);
        var label=UI.Caption("Sample only",13,outline?Ink:IslandPalette.ToneFor(picker.Value)==Tone.Light?UI.Brush("#17202A"):Brushes.White);
        label.HorizontalAlignment=HorizontalAlignment.Center;
        return new Border{Padding=new(16,10,16,10),CornerRadius=new(8),HorizontalAlignment=HorizontalAlignment.Left,
            Background=outline?Card:fill,BorderBrush=outline?fill:Line,BorderThickness=new(outline?2:1),Child=label};
    }

    private static FrameworkElement Clock(string key,Settings s)
    {
        string format=s.Clock24Hour?(s.ClockSeconds?"HH:mm:ss":"HH:mm"):(s.ClockSeconds?"h:mm:ss tt":"h:mm tt");
        var card=new StackPanel();
        card.Children.Add(UI.Caption("Status",11,Muted));
        var moment=UI.Text(sampleTime.ToString(format,Localization.DisplayCulture),27,key=="Show date"?Ink:Accent);
        moment.FontWeight=FontWeights.SemiBold;
        card.Children.Add(moment);
        if(s.ShowDate)card.Children.Add(UI.Text(sampleTime.ToString("ddd, dd MMM",Localization.DisplayCulture),13,key=="Show date"?Accent:Muted));
        return card;
    }

    private static FrameworkElement Ambient(string key,Settings s)
    {
        const double width=304,height=96;
        var desktop=Desktop(111);
        var dock=Capsule(s,key=="Show ambience on closed dock",width,height);
        bool closed=key=="Show ambience on closed dock";
        string widget=closed?"closed":Settings.Names.FirstOrDefault(pair=>pair.Value+" ambient"==key).Key??(key=="AI companion ambient"?"ai":"media");
        if(!Accessibility.HighContrast&&AmbientPolicy.Includes(s,widget))
        {
            var light=new IslandSurface{Fill=Brushes.Transparent,Notch=false,IsHitTestVisible=false};
            light.BeginUpdate();
            light.SurfaceWidth=width;
            light.SurfaceHeight=height;
            light.Radius=s.Radius;
            var coverColors=new CoverPalette(Color.FromRgb(110,164,208),Color.FromRgb(89,123,156));
            light.SetAmbient(AmbientPolicy.ColorsFor(s,coverColors),s.AmbientStrength,s.AmbientSpread,s.AmbientMotion,false,AmbientLook.From(s));
            light.EndUpdate();
            ((Grid)dock.Child).Children.Add(light);
        }
        string caption=Settings.Names.TryGetValue(widget,out var widgetName)?widgetName:"Music";
        var label=UI.Text(closed?"Blue Hour":Localization.Text(caption),14,CapsuleInk(s,closed));
        label.VerticalAlignment=VerticalAlignment.Center;
        label.HorizontalAlignment=HorizontalAlignment.Center;
        ((Grid)dock.Child).Children.Add(label);
        desktop.Width=480;
        desktop.Children.Add(dock);
        return Scale(desktop);
    }

    private static FrameworkElement Swipe(Settings s)
    {
        var panel=new StackPanel();
        var stage=Desktop(74);
        var label=UI.Caption("Music",14,Brushes.White);
        label.HorizontalAlignment=HorizontalAlignment.Center;
        var card=new Border{Child=label,MinWidth=88,Height=42,CornerRadius=new(12),Background=UI.Brush("#E310151B"),
            VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
        stage.Children.Add(card);
        panel.Children.Add(stage);
        var drag=new Slider{Minimum=0,Maximum=110,IsMoveToPointEnabled=true,Margin=new(0,6,0,0)};
        UI.LocalizedName(drag,"Sample drag distance");
        var status=UI.Text("",11,Muted);
        void Update()
        {
            bool changed=drag.Value>=s.SwipeDistance;
            label.Text=Localization.Text(changed?"Status":"Music");
            card.RenderTransform=new TranslateTransform(changed?0:-Math.Min(drag.Value,36),0);
            status.Text=Localization.Format("{0:0} / {1:0} px",drag.Value,s.SwipeDistance);
        }
        drag.ValueChanged+=(_,_)=>Update();
        Update();
        panel.Children.Add(drag);
        panel.Children.Add(status);
        return panel;
    }

    private static FrameworkElement Typography(string key,Settings s)
    {
        bool media=key=="Bold media titles";
        var content=new StackPanel {Margin=new(11,8,11,9)};
        var title=UI.Text(media?"Blue Hour":Localization.Text("Quick access"),20,Ink);
        title.FontWeight=(media?s.BoldMediaTitle:s.BoldHeadings)?FontWeights.SemiBold:FontWeights.Normal;
        content.Children.Add(title);
        content.Children.Add(UI.Caption(media?"Now playing":"Tools",12,Muted));
        return new Border{Child=content,CornerRadius=new(11),BorderBrush=Line,BorderThickness=new(1)};
    }

    private static FrameworkElement Tucking(string key,Settings s)
    {
        var scene=Desktop(95);
        var foreground=new Border{CornerRadius=new(7),Margin=new(26,12,26,9),BorderBrush=Line,
            BorderThickness=new(1),Background=Card,Child=UI.Caption("Your maximized app",11,Muted)};
        scene.Children.Add(foreground);
        var dock=Capsule(s,true,116,26);
        dock.VerticalAlignment=VerticalAlignment.Top;
        var offset=new TranslateTransform();
        dock.RenderTransform=offset;
        bool tucks=key switch
        {
            "Always tucked"=>s.AlwaysTucked,
            "Hide when maximized"=>s.HideMaximized,
            "Hide in fullscreen"=>s.HideFullscreen,
            _=>s.AlwaysTucked||s.HideMaximized||s.HideFullscreen
        };
        void Reset()=>offset.Y=tucks?s.TuckEdge-26:0;
        Reset();
        scene.MouseEnter+=(_,_)=>offset.Y=0;
        scene.MouseLeave+=(_,_)=>Reset();
        scene.Children.Add(dock);
        return scene;
    }

    private static FrameworkElement Signal(Settings s,bool quiet=false)
    {
        var bars=new UniformGrid{Rows=1,Height=63,MaxWidth=370,Margin=new(0,5,0,0)};
        for(int i=0;i<25;i++)
        {
            double level=s.WaveformSource=="Spectrum"?(Math.Exp(-i/13d)*(.65+.35*Math.Cos(i*.66))):(.22+.52*Math.Pow(Math.Sin(i*.52+.2),2));
            if(!s.LiveActivity)level=0;
            else if(quiet)level=s.WaveformIdleMotion?.09*Math.Pow(Math.Sin(i*.7+.5),2):0;
            bars.Children.Add(new Border{Width=5,Height=4+52*Math.Clamp(level*s.WaveformSensitivity,0,1),CornerRadius=new(2),VerticalAlignment=VerticalAlignment.Center,Background=Accent});
        }
        return bars;
    }

    private static FrameworkElement Countdown(string key,Slider length)
    {
        var content=new StackPanel();
        content.Children.Add(UI.Caption(key.StartsWith("Break",StringComparison.Ordinal)?"Break":"Focus",11,Muted));
        int seconds=(int)Math.Round(length.Value*60);
        content.Children.Add(UI.Text($"{seconds/60:00}:{seconds%60:00}",28,Accent));
        return content;
    }

    private static FrameworkElement KeySample(string key,Settings s,FrameworkElement source)
    {
        string chord=key.Contains("Visibility",StringComparison.OrdinalIgnoreCase)?s.VisibilityHotkeyModifiers+"+"+s.VisibilityHotkeyKey:
            key.Contains("Tuck",StringComparison.OrdinalIgnoreCase)?s.TuckHotkeyModifiers+"+"+s.TuckHotkeyKey:SelectedValue(source);
        var labels=new WrapPanel();
        foreach(string part in chord.Split('+',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
            labels.Children.Add(new Border{Child=UI.Text(part,12,Ink),Padding=new(9,4,9,4),CornerRadius=new(6),BorderBrush=Line,BorderThickness=new(1),Margin=new(0,0,5,0)});
        return labels;
    }
}

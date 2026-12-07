using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MayBi;

// A self-contained, synthetic Settings scene. In particular this never creates an
// AmbientPresenter/AudioDriver or touches App.Media, AudioService or a profile.
internal sealed class AmbiencePreviewScene : Grid
{
    private readonly StackPanel body=new();
    private readonly TextBlock statusLabel=Label("",11);
    private readonly TextBlock note=Label("",11);
    private readonly DispatcherTimer timer=new(DispatcherPriority.Render){Interval=TimeSpan.FromSeconds(1d/30)};
    private readonly AmbientEnvelope envelope=new();
    private readonly Stopwatch clock=new();
    private readonly List<(IslandSurface Surface,string[] Widgets,bool Closed)> surfaces=new();
    private readonly List<(Border Bar,double Profile)> bars=new();
    private readonly List<ActivityVisual> islandWaves=new();
    private Settings? sourceDraft,draft;
    private readonly List<string> dependencyNotes=new();
    private Grid? stage;
    private TextBlock? meter;
    private string selection="enabled",phase="open",geometryPhase="closed",widget="media",closedState="active";
    private double geometryStageHeight=150;
    private bool playing=true,quiet,tucked,suspended;
    private int cover;
    private double previousTime;
    private static readonly double[] waveform=[.22,.36,.53,.75,.47,.91,.68,.96,.71,.82,.48,.59,.36,.23,.16];
    private bool assistantEnabled, islandCharacter;
    private string? panelPage, hoverPage;
    private static Brush Ink=>Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White;
    private static Brush Edge=>Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#667F909A");
    private static Brush Accent=>SettingsTheme.NeutralAccent;
    internal string Selection=>selection;
    internal string GeometryPhase=>geometryPhase;
    internal string PreviewState=>tucked?"tucked":closedState;
    internal bool IsRunning=>timer.IsEnabled;
    internal int SurfaceCount=>surfaces.Count;

    internal AmbiencePreviewScene(string initialGeometryPhase="closed")
    {
        geometryPhase=initialGeometryPhase;
        AutomationProperties.SetAutomationId(this,"AmbienceScene");
        AutomationProperties.SetName(this,L("Synthetic ambience preview"));
        HorizontalAlignment=HorizontalAlignment.Stretch;
        Id(statusLabel,"AmbienceSceneStatus");
        AutomationProperties.SetLiveSetting(statusLabel,AutomationLiveSetting.Polite);
        note.Foreground=SettingsTheme.Quiet;note.Margin=new(0,9,0,0);
        Children.Add(body);
        timer.Tick+=Tick;
        Loaded+=(_,_)=>{suspended=false;RefreshPaint();};
        Unloaded+=(_,_)=>Stop();
        IsVisibleChanged+=(_,_)=>RefreshPaint();
    }

    internal void Update(Settings draft,string selection,bool assistantEnabled,bool islandCharacter)
    {
        bool changed=this.selection!=selection;
        bool wasGeometry=GeometrySample;
        this.assistantEnabled=assistantEnabled;this.islandCharacter=islandCharacter;
        this.selection=selection??"enabled";suspended=false;
        if(GeometrySample&&!wasGeometry){tucked=false;closedState="active";}
        sourceDraft=draft;
        if(this.selection.StartsWith("widget:",StringComparison.Ordinal))widget=this.selection[7..];
        if(changed){envelope.Reset();previousTime=0;}
        Render();
    }

    internal void SetGeometryViewport(double height)
    {
        geometryStageHeight=Math.Clamp(height,Accessibility.TextScale>=1.25?68:92,240);
        if(GeometrySample&&stage!=null)stage.Height=geometryStageHeight;
        FitStage();
    }

    // In the preview card the caption already states on/off, so the status and the
    // help line under the scene move into the scene's tooltip and stay readable by
    // screen readers through its help text.
    private void CardText(FrameworkElement holder)
    {
        bool card=!GeometrySample;
        statusLabel.Visibility=note.Visibility=card?Visibility.Collapsed:Visibility.Visible;
        if(!card)return;
        string help=string.Join(" ",new[]{statusLabel.Text,note.Text}.Where(text=>!string.IsNullOrWhiteSpace(text)));
        holder.ToolTip=help.Length>0?help:null;
        AutomationProperties.SetHelpText(holder,help);
    }

    // Taller comparison scenes are scaled as a whole to the card, so the composition
    // keeps its proportions and still spans the full width.
    private void FitStage()
    {
        if(stage==null||GeometrySample||double.IsNaN(stage.Height))return;
        double limit=geometryStageHeight+40;
        double k=stage.Height>limit?limit/stage.Height:1;
        stage.LayoutTransform=k<1?new ScaleTransform(k,k):Transform.Identity;
    }

    internal void Stop()
    {
        suspended=true;timer.Stop();clock.Stop();envelope.Reset();
        if(draft is not {} settings)return;
        foreach(var item in surfaces)
        {
            item.Surface.ResetAmbientAudio();
            SetPaint(item.Surface,item.Widgets,item.Closed,settings,false);
        }
    }

    private bool Comparison=>selection is "enabled" or "scope";
    private bool WidgetComparison=>selection=="widgets"||selection.StartsWith("widget:",StringComparison.Ordinal);
    private bool Audio=>selection is "response" or "sensitivity" or "motion";
    private bool GeometrySample=>selection is "strength" or "direction" or "balance" or "reach" or "softness" or "spread";
    private bool Source=>selection is "source" or "palette" or "primary" or "secondary" or "balance";
    private bool MotionAllowed=>draft is {} s&&!s.ReduceMotion&&s.LiveActivity&&SystemParameters.ClientAreaAnimation&&Motion.Enabled;
    private bool CanRun=>!suspended&&IsLoaded&&IsVisible&&Window.GetWindow(this)?.WindowState!=WindowState.Minimized&&MotionAllowed&&playing&&!tucked&&(closedState!="idle"||surfaces.Any(item=>!item.Closed))&&(Audio||Comparison||selection=="closed");

    private void Render()
    {
        if(sourceDraft==null)return;
        string displayPhase=GeometrySample?geometryPhase:phase;
        dependencyNotes.Clear();
        var s=draft=PreviewDependencies.Ambient(sourceDraft,selection,dependencyNotes,GeometrySample&&displayPhase=="closed");
        if(statusLabel.Parent is Border oldStatus)oldStatus.Child=null;
        timer.Stop();surfaces.Clear();bars.Clear();islandWaves.Clear();meter=null;
        body.Children.Clear();
        if(!GeometrySample)AddDependencyNotes();
        stage=new Grid{Height=Comparison?272:selection=="closed"?196:WidgetComparison?170:Audio?272:GeometrySample?geometryStageHeight:240,ClipToBounds=true,
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:GeometrySample?new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Bottom}:Brushes.Transparent};
        // In the card the widgets stand on the card's own wallpaper, so no second picture or shade shows a seam.
        var shade=new Border{Background=Accessibility.HighContrast||!GeometrySample?Brushes.Transparent:UI.Brush("#3314212C"),IsHitTestVisible=false};stage.Children.Add(shade);
        // In the card the scene is the card itself: no second rim inside it.
        var viewport=new Border{BorderThickness=new(GeometrySample?1:0),BorderBrush=Edge,CornerRadius=new(GeometrySample?12:0),ClipToBounds=true,Child=stage};
        viewport.SizeChanged+=(_,_)=>viewport.Clip=new RectangleGeometry(new Rect(0,0,Math.Max(1,viewport.ActualWidth),Math.Max(1,viewport.ActualHeight)),12,12);
        var holder=new Grid{Children={viewport}};
        body.Children.Add(holder);
        FitStage();
        Panel actions=GeometrySample&&Accessibility.TextScale>=1.25?new UniformGrid{Columns=3}:new WrapPanel();
        actions.Margin=new(0,8,0,0);
        if(Comparison)
        {
            stage.RowDefinitions.Add(new(){Height=GridLength.Auto});stage.RowDefinitions.Add(new());
            Grid.SetRowSpan(shade,2);
            var compact=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};compact.Children.Add(Compact());
            var caption=Label(tucked?"Tucked at edge":"Collapsed island",10);caption.HorizontalAlignment=HorizontalAlignment.Center;caption.Margin=new(0,7,0,0);compact.Children.Add(caption);stage.Children.Add(compact);
            var widgets=new UniformGrid{Columns=2,Rows=1,Margin=new(9,12,9,9),VerticalAlignment=VerticalAlignment.Center};
            var configured=ConfiguredWidgets(s).ToArray();
            var first=configured.FirstOrDefault(id=>Allowed(id,false))??configured.FirstOrDefault();
            if(first!=null)
            {
                widgets.Children.Add(Widget(first));
                var second=configured.FirstOrDefault(id=>id!=first&&!Allowed(id,false))??configured.FirstOrDefault(id=>id!=first);
                if(second!=null)widgets.Children.Add(Widget(second));
                else widgets.Columns=1;
            }
            Grid.SetRow(widgets,1);stage.Children.Add(widgets);
            ActionButton(actions,"AmbiencePreviewPlayPause",playing?"Pause sample":"Play sample",()=>{playing=!playing;Render();},!playing);
            ActionButton(actions,"AmbiencePreviewTucked","Tucked at edge",()=>{tucked=!tucked;Render();},tucked);
            SetText(note,"Compare the collapsed island and widgets. Their lighting follows separate settings.");
        }
        else if(WidgetComparison)
        {
            var pair=new UniformGrid{Columns=2,Margin=new(8),VerticalAlignment=VerticalAlignment.Center};
            string? companion=ConfiguredWidgets(s).FirstOrDefault(id=>id!=widget&&!Allowed(id,false))
                ??ConfiguredWidgets(s).FirstOrDefault(id=>id!=widget);
            pair.Children.Add(Widget(widget));
            if(companion!=null)pair.Children.Add(Widget(companion));else pair.Columns=1;
            stage.Children.Add(pair);
            var key=new TextBlock{Text=companion==null?WidgetStatus(widget):WidgetStatus(widget)+" · "+WidgetStatus(companion),FontSize=11,Foreground=SettingsTheme.Quiet,TextWrapping=TextWrapping.Wrap,Margin=new(0,7,0,0)};
            body.Children.Add(key);
            SetText(note,"The preview follows the current scope and the selected widgets. Change a switch to compare the result.");
        }
        else if(selection=="closed")
        {
            stage.Children.Add(Compact());
            ScreenStatus();
            ActionButton(actions,"AmbiencePreviewActive","Activity",()=>{closedState="active";tucked=false;Render();},closedState=="active"&&!tucked);
            ActionButton(actions,"AmbiencePreviewIdle","Idle sample",()=>{closedState="idle";tucked=false;Render();},closedState=="idle"&&!tucked);
            ActionButton(actions,"AmbiencePreviewTucked","Tucked at edge",()=>{tucked=!tucked;Render();},tucked);
            SetText(note,"Idle and tucked states keep neutral glass without colored light. Active lighting follows the main switch.");
        }
        else
        {
            stage.Children.Add(displayPhase=="closed"?Compact():Music(displayPhase));
            if(Audio)
            {
                var signal=new StackPanel{Margin=new(12,0,12,12),VerticalAlignment=VerticalAlignment.Bottom};
                var line=new DockPanel();meter=Label("0%",11);meter.Foreground=Accent;meter.HorizontalAlignment=HorizontalAlignment.Right;
                Id(meter,"AmbiencePreviewAudioStatus");DockPanel.SetDock(meter,Dock.Right);line.Children.Add(meter);line.Children.Add(Label("Sample volume",11));signal.Children.Add(line);signal.Children.Add(Wave(28,16,false));
                stage.Children.Add(new Border{Child=signal,VerticalAlignment=VerticalAlignment.Bottom,Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#8C16232E"),Margin=new(8),CornerRadius=new(9),Padding=new(0,7,0,0),BorderBrush=Edge,BorderThickness=new(1)});
                ActionButton(actions,"AmbiencePreviewPlayPause",playing?"Pause sample":"Play sample",()=>{playing=!playing;Render();},!playing);
                ActionButton(actions,"AmbiencePreviewQuiet","Quiet passage",()=>{quiet=!quiet;Render();},quiet);
                SetText(note,playing?"Synthetic signal only. The response and sensitivity affect the same envelope used by the island.":"Sample paused. The lighting remains static.");
                if(!MotionAllowed)note.Text+=" "+L("Motion is limited by accessibility or activity settings.");
            }
            else
            {
                void ChoosePhase(string mode)
                {
                    if(GeometrySample)geometryPhase=mode;else phase=mode;
                    if(mode=="closed"&&GeometrySample)closedState="active";
                    tucked=false;Render();
                }
                ActionButton(actions,"AmbiencePreviewClose","Collapsed",()=>ChoosePhase("closed"),displayPhase=="closed");
                ActionButton(actions,"AmbiencePreviewHover","Hover",()=>ChoosePhase("hover"),displayPhase=="hover");
                ActionButton(actions,"AmbiencePreviewOpen","Expanded",()=>ChoosePhase("open"),displayPhase=="open");
                SetText(note,selection=="source"?s.AmbientColorSource switch
                {
                    "Custom blend"=>"The glow blends both of your selected colors.",
                    "Custom color"=>"The glow uses your selected color.",
                    "Accent color"=>"The glow follows the MayBi accent color.",
                    _=>Help(selection)
                }:Help(selection));
                if(Source)
                {
                    if(s.AmbientColorSource=="Album cover")
                    {
                        ActionButton(actions,"AmbiencePreviewSourceSample","Another cover",()=>{cover=cover==0?1:0;Render();});
                        ActionButton(actions,"AmbiencePreviewNoCover","No album cover",()=>{cover=cover==2?0:2;Render();},cover==2);
                    }
                    var colors=SampleColors(s);var swatches=new WrapPanel{Margin=new(0,8,0,0)};
                    Swatch(swatches,colors.Primary,"Primary color");
                    if(colors.Primary!=colors.Secondary)Swatch(swatches,colors.Secondary,"Secondary color");
                    body.Children.Add(swatches);
                    if(selection=="balance"&&colors.Primary==colors.Secondary)SetText(note,"Balance is visible when the light uses two different colors.");
                }
            }
        }
        if(actions.Children.Count>0&&!GeometrySample)
        {
            // Sample controls float on the scene as one small pill.
            actions.Margin=new(0);
            var pill=new Border{Child=actions,CornerRadius=new(14),Padding=new(4,4,0,0),Margin=new(10),
                HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,
                Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#99101215"),
                BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#2EFFFFFF"),BorderThickness=new(1)};
            holder.Children.Add(pill);
            // The pill stays out of the picture until the pointer or keyboard is on the scene.
            void Reveal()=>pill.Opacity=Accessibility.HighContrast||holder.IsMouseOver||holder.IsKeyboardFocusWithin?1:0;
            holder.MouseEnter+=(_,_)=>Reveal();holder.MouseLeave+=(_,_)=>Reveal();
            holder.IsKeyboardFocusWithinChanged+=(_,_)=>Reveal();Reveal();
        }
        else if(actions.Children.Count>0)body.Children.Add(actions);
        if(GeometrySample&&!Accessibility.HighContrast)AddDependencyNotes();
        if(selection!="closed")
        {
            SetText(statusLabel,GeometrySample&&Accessibility.HighContrast?"High contrast is enabled.":
                !s.CoverAmbient||s.AmbientStrength<=0?"Light is off":"Light is on");
            statusLabel.Foreground=SettingsTheme.Quiet;statusLabel.Margin=new(0,7,0,0);body.Children.Add(statusLabel);
        }
        if(!s.CoverAmbient||s.AmbientStrength<=0)note.Text=L("The light is currently off.")+" "+note.Text;
        body.Children.Add(note);
        CardText(holder);
        RefreshPaint();

        void AddDependencyNotes()
        {
            foreach(string dependency in dependencyNotes)body.Children.Add(PreviewDependencies.Notice(dependency));
        }
    }

    private IslandProfilePreview Profile(bool active=true)
    {
        Brush? artwork=cover switch
        {
            1=>new LinearGradientBrush(Color.FromRgb(236,188,133),Color.FromRgb(172,89,91),135),
            2=>Brushes.Transparent,
            _=>null
        };
        return new(draft!,active,assistantEnabled,islandCharacter,artwork);
    }

    private static IEnumerable<string> ConfiguredWidgets(Settings settings)=>
        IslandPanelPresentation.Widgets(settings).Select(item=>item.Id);

    private ActivityVisual ProfileWave(double width,double height,bool slender)
    {
        var wave=new ActivityVisual{Width=width,Height=height,WaveOnly=true,Slender=slender};
        islandWaves.Add(wave);
        return wave;
    }

    private FrameworkElement Compact()
    {
        var s=draft!;
        var profile=Profile(closedState=="active");
        bool notch=s.Preset=="Mac"&&s.DockEdge=="Top";
        double height=tucked?Math.Clamp(s.TuckEdge,1,s.Height):s.Height;
        double expanded=profile.PanelWidth(profile.PanelPages.FirstOrDefault(),960,s.PanelAutoHeight);
        var island=Surface(["closed"],s.Width,height,true);
        Id(island,"AmbiencePreviewNotch");
        AutomationProperties.SetName(island,L(StateCaption()));
        if(!tucked)
            island.Children.Add(profile.Closed(s.Width,height,expanded,notch,ProfileWave));
        return Fit(island,100);
    }

    private FrameworkElement Music(string mode)
    {
        var s=draft!;
        var profile=Profile();
        bool hover=mode=="hover";
        bool notch=s.Preset=="Mac"&&s.DockEdge=="Top";
        var pages=hover?profile.HoverPages:profile.PanelPages;
        var ids=ConfiguredWidgets(s).ToArray();
        string? preferred=hover?hoverPage:panelPage;
        string? selected=pages.Contains(preferred)?preferred:
            pages.FirstOrDefault(page=>hover?Allowed(page,false):ids.Any(id=>IslandPanelPresentation.PageFor(id)==page&&Allowed(id,false)))
                ??pages.FirstOrDefault();
        void Choose(string page)
        {
            if(hover)hoverPage=page;else panelPage=page;
            Render();
        }
        double width=hover?s.HoverWidth:profile.PanelWidth(selected,960,s.PanelAutoHeight);
        if(hover)
        {
            var shell=Surface(selected==null?[]:[selected],width,s.HoverHeight,false);
            shell.Children.Add(profile.Hover(width,s.HoverHeight,notch,true,selected,Choose,ProfileWave));
            return Fit(shell,Audio?190:230);
        }
        var panel=profile.Panel(width,selected,Choose,ProfileWave);
        panel.LayoutTransform=new ScaleTransform(s.PanelScale,s.PanelScale);
        double top=IslandPanelPresentation.Top(s.CompactLayout);
        panel.Measure(new(Math.Max(1,width-2*s.PanelPadding),double.PositiveInfinity));
        double height=s.PanelAutoHeight
            ?AdaptiveIslandLayout.Height(panel.DesiredSize.Height,IslandPanelPresentation.Frame(s.CompactLayout),1,540,s.Height)
            :s.PanelMaxHeight;
        var surface=Surface(ids.Where(id=>!s.CompactLayout||IslandPanelPresentation.PageFor(id)==selected).ToArray(),width,height,false);
        var scroll=UI.Scroll(panel);
        scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        surface.Children.Add(new Border{Padding=new(s.PanelPadding,top,s.PanelPadding,12),Child=scroll});
        return Fit(surface,Audio?190:230);
    }

    private static Viewbox Fit(FrameworkElement content,double height)=>new()
    {
        Child=content,MaxHeight=height,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
        HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top
    };

    private Grid Surface(string[] widgetIds,double width,double height,bool closed,bool widgetCard=false)
    {
        var s=draft!;
        var tile=new Grid{Width=width,Height=height,Opacity=Accessibility.HighContrast?1:s.Opacity};
        var backdrop=new Rectangle{Fill=Accessibility.HighContrast?SystemColors.WindowBrush:new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill},
            Opacity=.65,IsHitTestVisible=false};
        if(!Accessibility.HighContrast&&!MonitoringPolicy.SimplifyEffects(s))
            backdrop.Effect=new BlurEffect{Radius=14,RenderingBias=RenderingBias.Performance};
        tile.Children.Add(backdrop);
        var surface=new IslandSurface{SurfaceWidth=width,SurfaceHeight=height,SharedMaterial=true,IsHitTestVisible=false};
        IslandProfilePreview.ApplySurface(surface,s,closed,s.DockEdge);
        if(widgetCard){surface.Notch=false;surface.Radius=Math.Min(s.Radius,14);}
        tile.Children.Add(surface);
        surfaces.Add((surface,widgetIds,closed));
        tile.Clip=IslandGeometry.Create(width,height,surface.Radius,surface.Notch);
        return tile;
    }

    private string WidgetStatus(string id)=>Localization.Format("{0}: {1}",L(WidgetName(id)),L(Allowed(id,false)?"Light is on":"Light is off"));

    private FrameworkElement Widget(string id)
    {
        const double width=240;
        var profile=Profile();
        var card=profile.ClassicCard(id,width,ProfileWave);
        card.Margin=new(0);card.Background=Brushes.Transparent;card.BorderThickness=new(0);
        card.IsHitTestVisible=false;
        KeyboardNavigation.SetTabNavigation(card,KeyboardNavigationMode.None);
        profile.Scope(card,false);
        card.Measure(new(width,double.PositiveInfinity));
        var tile=Surface([id],width,Math.Max(60,card.DesiredSize.Height),false,true);
        tile.Children.Add(card);
        var fit=Fit(tile,161);
        fit.Margin=new(3);
        Id(fit,"AmbiencePreviewWidget_"+id);
        AutomationProperties.SetName(fit,WidgetStatus(id));
        return fit;
    }

    private void ScreenStatus()
    {
        if(stage==null)return;
        SetText(statusLabel,StateCaption());statusLabel.Foreground=Ink;statusLabel.Margin=new(7,4,7,4);
        stage.Children.Add(new Border{Child=statusLabel,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(12),Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#99202B35"),CornerRadius=new(7),BorderThickness=new(1),BorderBrush=Edge});
    }

    private string StateCaption()=>tucked?"Tucked at edge":closedState=="idle"?"No activity":"Preview music is playing";
    private bool Allowed(string id,bool closed)=>draft is {} s&&AmbientPolicy.Includes(s,id)&&(!closed||!tucked&&closedState=="active");
    private CoverPalette SampleColors(Settings s)
    {
        var palette=cover switch{1=>new CoverPalette(Color.FromRgb(218,150,114),Color.FromRgb(209,170,89)),2=>default,_=>new CoverPalette(Color.FromRgb(102,141,209),Color.FromRgb(184,126,186))};
        try{return AmbientPolicy.ColorsFor(s,palette);}
        catch(FormatException){return new(Color.FromRgb(102,141,209),Color.FromRgb(184,126,186));}
    }

    private void SetPaint(IslandSurface surface,string[] ids,bool closed,Settings s,bool running)
    {
        bool darkSurface=IslandPalette.CustomColors(s)
            ? IslandPalette.ToneFor(closed?IslandPalette.Collapsed(s):s.Background)!=Tone.Light
            : !MayFinderAppearance.For(s).Light;
        // The geometry specimen keeps its white labels and icons legible with any
        // selected glow. Use the existing hue-preserving cap without changing its shape or the draft.
        bool protectLightInk=GeometrySample&&darkSurface&&!Accessibility.HighContrast ||
            ModeContrastMaterial.ProtectAmbient(s,!closed,Accessibility.HighContrast,MonitoringPolicy.SimplifyEffects(s));
        surface.SetAmbient(SampleColors(s),ids.Any(id=>Allowed(id,closed))?s.AmbientStrength:0,
            s.AmbientSpread,s.AmbientMotion,running,AmbientLook.From(s),protectLightInk:protectLightInk);
    }

    private void RefreshPaint()
    {
        if(draft is not {} s)return;
        bool running=CanRun;
        foreach(var item in surfaces)
        {
            SetPaint(item.Surface,item.Widgets,item.Closed,s,running&&(!item.Closed||closedState=="active"));
            if(!running||s.AmbientAudioResponse=="Off")item.Surface.ResetAmbientAudio();
        }
        if(running)
        {
            if(!clock.IsRunning)clock.Start();
            if(!timer.IsEnabled){previousTime=clock.Elapsed.TotalSeconds;timer.Start();}
        }
        else{timer.Stop();clock.Stop();envelope.Reset();PaintFrame(0,0);}
    }

    private void Tick(object? sender,EventArgs args)
    {
        if(!CanRun){RefreshPaint();return;}
        double now=clock.Elapsed.TotalSeconds,dt=Math.Clamp(now-previousTime,.001,.25);previousTime=now;
        double beat=now%2.8;
        static double Pulse(double t,double center,double radius)=>Math.Max(0,1-Math.Abs(t-center)/radius);
        double peak=(.045+.47*Pulse(beat,.35,.22)+.32*Pulse(beat,.95,.31)+.31*Pulse(beat,1.6,.47)+.52*Pulse(beat,2.3,.16))*(quiet?.18:1);
        if(draft is {} s)
        {
            double gain=s.AmbientAudioResponse=="Off"?1:envelope.Sample(peak,dt,s.AmbientAudioResponse,s.AmbientSensitivity);
            foreach(var item in surfaces)if(item.Widgets.Any(id=>Allowed(id,item.Closed)))item.Surface.SetAmbientAudio(gain);
        }
        PaintFrame(now,peak);
    }

    private void PaintFrame(double time,double peak)
    {
        foreach(var wave in islandWaves)
            wave.Sample(CanRun?peak:.35,.1,0,false,false,true,time);
        foreach(var (bar,profile) in bars)
        {
            double level=CanRun?profile*(.56+peak*(.53+.42*Math.Sin(time*5+profile*9))):profile*.8;
            ((ScaleTransform)bar.RenderTransform).ScaleY=Math.Clamp(level,.12,1);
        }
        if(meter!=null)
        {
            string text=Math.Round(peak*100)+"%";meter.Text=text;
            // Avoid thirty UIA Name-change announcements per second. The value
            // itself remains readable by UIA while its role is described once.
            AutomationProperties.SetName(meter,L(!playing?"Sample paused":quiet?"Quiet synthetic signal":"Synthetic signal"));
        }
    }

    private FrameworkElement Wave(int count,double height,bool compact)
    {
        var line=new StackPanel{Orientation=Orientation.Horizontal,Height=height,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
        for(int i=0;i<count;i++)
        {
            double profile=compact?waveform[i%waveform.Length]:.2+.7*(.5+.5*Math.Sin(i*.9));
            var bar=new Border{Width=2,Height=height,Margin=new(1,0,1,0),CornerRadius=new(2),Background=Accent,Opacity=.85,RenderTransformOrigin=new(.5,.5),RenderTransform=new ScaleTransform(1,profile*.8)};
            bars.Add((bar,profile));line.Children.Add(bar);
        }
        return line;
    }

    private void ActionButton(Panel panel,string id,string caption,Action click,bool selected=false)
    {
        var button=UI.CaptionButton(caption,()=>
        {
            click();
            // Rebuilding the synthetic content must not strand keyboard focus
            // on a detached button after changing the example's state.
            FindAction(body,id)?.Focus();
        });button.FontSize=11;button.MinHeight=29;button.Padding=new(8,4,8,4);button.Margin=new(0,0,5,5);
        if(panel is UniformGrid)
        {
            string glyph=id switch{"AmbiencePreviewClose"=>"minus","AmbiencePreviewHover"=>"mouse",_=>"arrow"};
            button.Content=Icons.Create(glyph,16,SettingsTheme.Bone);
            button.ToolTip=L(caption);
            button.Padding=new(3,4,3,4);
        }
        if(Accessibility.HighContrast)
        {
            button.Background=selected?SystemColors.HighlightBrush:SystemColors.ControlBrush;
            button.Foreground=selected?SystemColors.HighlightTextBrush:SystemColors.ControlTextBrush;
        }
        else
        {
            button.Background=selected?SettingsTheme.SelectionSurface:SettingsTheme.Card;
            button.Foreground=SettingsTheme.Bone;
        }
        button.BorderBrush=selected?Accent:SettingsTheme.Line;button.BorderThickness=new(1);
        Id(button,id);AutomationProperties.SetItemStatus(button,L(selected?"Selected":"Not selected"));
        AutomationProperties.SetHelpText(button,L("Changes the sample only"));panel.Children.Add(button);
    }

    private static Button? FindAction(DependencyObject node,string id)
    {
        if(node is Button button&&AutomationProperties.GetAutomationId(button)==id)return button;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
            if(FindAction(VisualTreeHelper.GetChild(node,i),id) is {} found)return found;
        return null;
    }

    private static void Swatch(Panel target,Color color,string caption)
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,0,12,0)};
        row.Children.Add(new Border{Width=13,Height=13,CornerRadius=new(4),Background=new SolidColorBrush(color),BorderThickness=new(1),BorderBrush=SettingsTheme.Line,Margin=new(0,0,5,0)});
        var label=Label(caption,11);label.Foreground=SettingsTheme.Bone;row.Children.Add(label);target.Children.Add(row);
    }

    private static string Help(string id)=>id switch
    {
        "source"=>"Cover colors use the sample artwork. Without artwork, the accent color is used.",
        "palette"=>"A single color keeps one cover shade. Cover blend uses both sample colors.",
        "primary" or "secondary"=>"Custom colors affect the preview when their color source is selected.",
        "direction"=>"The light follows the selected edge inside the island contour.",
        "balance"=>"Move the balance to give one of the two colors more room.",
        "reach"=>"Reach changes how far the light travels from its edge.",
        "softness"=>"Softness changes the fade between light and neutral glass.",
        "spread"=>"Spread changes how much of the surface receives light.",
        "strength"=>"Strength changes the colored light while preserving the glass surface.",
        _=>"Switch between collapsed, hover and expanded views. These controls change the sample only."
    };
    private static string WidgetName(string id)=>id switch
    {
        "ai"=>"AI companion","media"=>"Music","focus"=>"Focus sample widget","voice"=>"Voice assistant sample widget",
        _=>Settings.Names.TryGetValue(id,out var name)?name:id
    };
    private static string L(string text)=>Localization.Text(text);
    private static TextBlock Label(string text,double size)=>UI.Caption(text,size,Ink);
    private static void SetText(TextBlock label,string text){label.Text=L(text);AutomationProperties.SetName(label,label.Text);}
    private static void Id(DependencyObject item,string id)=>AutomationProperties.SetAutomationId(item,id);
}

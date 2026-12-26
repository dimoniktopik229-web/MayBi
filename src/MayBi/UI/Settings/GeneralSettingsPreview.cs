using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MayBi;

// These examples use local fixtures for inputs that normally come from Windows.
// Commands only mutate the example. None register hooks or operate on real media.
internal static class GeneralSettingsPreview
{
    internal const string PreviewDetailTag="preview-detail";
    private static Brush Ink=>Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Bone;
    private static Brush Quiet=>Accessibility.HighContrast?Ink:SettingsTheme.Quiet;
    private static Brush Accent=>Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.NeutralAccent;
    private const string SampleBrowser="Microsoft Edge";

    private static string PreviewSection(string section)=>section switch
    {
        "tools-video" or "Cinema mode"=>"Automatic tucking",
        "tools-audio-profiles"=>"Audio behavior",
        _=>section
    };

    internal static bool Covers(string category,string section,string key)=>(category,PreviewSection(section),key) switch
    {
        ("Performance","Interface effects","illustrated-control:eco" or "eco")=>true,
        ("Controls","Hover & swipe","Preview on hover" or "Two-stage reveal" or "Hover delay" or "Detail delay" or "Swipe distance")=>true,
        ("Controls","Panel navigation","Swipe between open panels")=>true,
        ("Controls","Drag to Island","Reveal shelf when dragging files")=>true,
        ("Controls","Detachable previews","Allow detachable previews")=>true,
        ("Controls","Closed cover gestures","Control playback from album cover")=>true,
        ("Controls","Notch gestures","Wheel action" or "Middle-click action" or "Volume step")=>true,
        ("Controls","Global hotkey","Enable open / close hotkey" or "Hotkey modifiers" or "Hotkey key")=>true,
        ("Controls" or "Visibility","Automatic activity","Preview new tracks & sessions ending soon" or "Automatic browser media previews")=>true,
        ("Controls" or "Visibility","Automatic tucking","Always tucked" or "Tucked edge height" or "Tuck above maximized apps" or "Tuck above fullscreen apps" or
            "Forced hiding" or "Hide the dock, MayFinder and capsules")=>true,
        ("Controls" or "Visibility","Hide or show the island","Enable visibility shortcut" or "Visibility hotkey modifiers" or "Visibility hotkey key")=>true,
        ("Controls" or "Visibility","Manual tuck shortcut","Enable tuck shortcut" or "Tuck hotkey modifiers" or "Tuck hotkey key")=>true,
        ("Audio","Closed media display","Closed media content" or "Closed media icon")=>true,
        ("Audio","Media sources","Switch to the app that starts playing" or "Exclude browser media sessions")=>true,
        ("Audio","Visualizer","Visualizer input" or "Visualizer sensitivity")=>true,
        ("Audio","Lyrics","Show synced lyrics in the media panel" or "Lyrics animation preset" or "Lyrics writing system" or "Lyrics timing offset" or "Load local timed lyrics…")=>true,
        ("Audio","Live feedback","Live activity · audio, progress & focus breathing" or "Feedback for volume & audio device changes" or
            "Gentle waveform motion during quiet playback" or "Volume indicator above windows" or "Volume indicator style" or "Use MayBi for standard volume keys" or "Closed-island brightness indicator")=>true,
        ("Audio","Volume mixer","Open volume mixer")=>true,
        ("Audio","Audio behavior","Audio profiles" or "Audio profile name" or "Preferred global output" or "Save current app volumes" or "App volume" or
            "Muted" or "Remove app from profile" or "Apply audio profile" or "Delete audio profile" or "Windows sound settings")=>true,
        _=>false
    };

    internal static FrameworkElement? TryCreate(string category,string section,FrameworkElement source,Settings draft)
    {
        string key=UI.Identity(source);
        if(!Covers(category,section,key))return null;
        var notes=new List<string>();
        var sample=new Sample(ShowDependencies(draft,key,notes),category is "Controls" or "Visibility");
        var result=PreviewSection(section) switch
        {
            "Interface effects"=>sample.Economy(),
            "Hover & swipe"=>sample.Hover(key),
            "Panel navigation"=>sample.Swipe(true),
            "Drag to Island"=>sample.FileDrop(),
            "Detachable previews"=>sample.Detach(),
            "Closed cover gestures"=>sample.Cover(),
            "Notch gestures"=>sample.Gesture(key),
            "Global hotkey"=>sample.Hotkey("Panel"),
            "Automatic activity"=>sample.AutomaticActivity(key),
            "Automatic tucking"=>sample.Tucking(key),
            "Manual tuck shortcut"=>sample.Hotkey("Tuck"),
            "Hide or show the island"=>sample.Hotkey("Visibility"),
            "Closed media display"=>sample.ClosedMedia(),
            "Media sources"=>sample.MediaSources(key),
            "Visualizer"=>sample.Visualizer(),
            "Lyrics"=>sample.Lyrics(key),
            "Live feedback"=>sample.Feedback(key),
            "Volume mixer"=>sample.VolumeMixer(),
            "Audio behavior"=>sample.AudioBehavior(key,source),
            _=>throw new ArgumentOutOfRangeException(nameof(section))
        };
        if(notes.Count>0&&result is CardScene)result.ToolTip=string.Join(Environment.NewLine,notes.Select(Localization.Text));
        else if(notes.Count>0)
        {
            var stack=new StackPanel();
            foreach(string note in notes)stack.Children.Add(PreviewDependencies.Notice(note));
            stack.Children.Add(result);
            result=stack;
        }
        AutomationProperties.SetAutomationId(result,"general-setting-preview:"+key);
        return result;
    }

    private static Settings ShowDependencies(Settings draft,string key,List<string> notes)
    {
        var sample=draft.CopyForPreview();
        void Require(bool active,string displayName,Action enable)
        {
            if(active)return;
            enable();
            notes.Add(PreviewDependencies.EnabledOnly(displayName));
        }
        if(key is "Hover delay" or "Detail delay" or "Two-stage reveal" or "Swipe distance")
        {
            Require(draft.HoverPeek,"Preview on hover",()=>sample.HoverPeek=true);
            Require(draft.CompactLayout,"Compact panel with tabs",()=>sample.CompactLayout=true);
        }
        if(key=="Detail delay")Require(draft.TwoStageHover,"Two-stage reveal",()=>sample.TwoStageHover=true);
        if(key=="Volume step"&&draft.WheelAction!="volume")
        {
            sample.WheelAction="volume";
            notes.Add("The preview temporarily uses the wheel to change volume. Select Volume under Mouse wheel and apply to use this step.");
        }
        if(key=="Tucked edge height"&&!draft.AlwaysTucked&&!draft.HideMaximized&&!draft.HideFullscreen&&!draft.TuckHotkeyEnabled)
            notes.Add("The preview temporarily tucks the island. Enable automatic tucking or a tuck shortcut and apply to use this edge height.");
        if(key is "Hotkey modifiers" or "Hotkey key")
            Require(draft.HotkeyEnabled,"Enable open / close hotkey",()=>sample.HotkeyEnabled=true);
        if(key is "Tuck hotkey modifiers" or "Tuck hotkey key")
            Require(draft.TuckHotkeyEnabled,"Enable tuck shortcut",()=>sample.TuckHotkeyEnabled=true);
        if(key is "Visibility hotkey modifiers" or "Visibility hotkey key")
            Require(draft.VisibilityHotkeyEnabled,"Enable visibility shortcut",()=>sample.VisibilityHotkeyEnabled=true);
        if(key=="Hide the dock, MayFinder and capsules")
            Require(draft.ForcedHideMode!="Off"||draft.VideoModeEnabled,"Forced hiding",()=>sample.ForcedHideMode="Fullscreen");
        if(key=="Automatic browser media previews")
            Require(draft.SmartActivities,"Preview new tracks & sessions ending soon",()=>sample.SmartActivities=true);
        if(key=="Control playback from album cover"&&draft.CoverGestures)
        {
            Require(draft.MediaIntegrationEnabled,"Connect to music apps",()=>sample.MediaIntegrationEnabled=true);
            if(!draft.Widgets.Any(widget=>widget.Id=="media"&&widget.Enabled))
            {
                sample.Widgets=draft.Widgets.Where(widget=>widget.Id!="media")
                    .Select(widget=>new WidgetSetting{Id=widget.Id,Enabled=widget.Enabled}).ToList();
                int at=draft.Widgets.FindIndex(widget=>widget.Id=="media");
                sample.Widgets.Insert(at<0?0:at,new WidgetSetting{Id="media",Enabled=true});
                notes.Add(PreviewDependencies.EnabledOnly("Media"));
            }
            if(draft.ClosedMediaIcon!="Artwork"||draft.ClosedMediaContent=="None")
            {
                sample.ClosedMediaIcon="Artwork";
                if(draft.ClosedMediaContent=="None")sample.ClosedMediaContent="Waveform";
                notes.Add("Album artwork is shown temporarily. Choose album artwork and visible media in Music & sound, then apply to use the gesture.");
            }
        }
        if(key is "Lyrics animation preset" or "Lyrics writing system" or "Lyrics timing offset" or "Load local timed lyrics…")
            Require(draft.LyricsEnabled,"Show synced lyrics in the media panel",()=>sample.LyricsEnabled=true);
        if(key is "Volume indicator above windows" or "Volume indicator style" or "Closed-island brightness indicator")
            Require(draft.ReactiveFeedback,"Feedback for volume & audio device changes",()=>sample.ReactiveFeedback=true);
        if(key=="Volume indicator style")
            Require(draft.VolumeFeedback,"Volume indicator above windows",()=>sample.VolumeFeedback=true);
        if(key is "Visualizer input" or "Visualizer sensitivity" or "Gentle waveform motion during quiet playback")
            Require(draft.LiveActivity,"Live activity · audio, progress & focus breathing",()=>sample.LiveActivity=true);
        return sample;
    }

    private sealed class Sample(Settings draft,bool islandDesktop)
    {
        private const double DesktopWidth=960, DesktopHeight=540;
        private const int SampleVolume=40;
        private readonly IslandProfilePreview island=new(draft,draft.MediaIntegrationEnabled);
        private bool HasMedia=>draft.MediaIntegrationEnabled&&IslandPanelPresentation.Widgets(draft).Any(widget=>widget.Id=="media");
        private string Edge=>draft.DockEdge;
        private bool Notch=>draft.Preset=="Mac"&&Edge=="Top";
        private bool MotionAllowed=>!draft.ReduceMotion&&draft.AnimationMs>0&&SystemParameters.ClientAreaAnimation&&!MonitoringPolicy.SimplifyEffects(draft);
        private Brush Wallpaper=>Accessibility.HighContrast?SystemColors.WindowBrush:new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill};

        private FrameworkElement Closed(FrameworkElement? content=null,bool media=true)
        {
            var presenter=media?island:new IslandProfilePreview(draft,false);
            double expanded=presenter.PanelWidth(presenter.PanelPages.FirstOrDefault(),DesktopWidth-24,draft.PanelAutoHeight);
            return Surface(draft.Width,draft.Height,true,content??presenter.Closed(draft.Width,draft.Height,expanded,Notch,NewWave));
        }

        private FrameworkElement Peek(string? page=null,bool detailed=true,bool media=true,bool explicitPage=false)
        {
            var presenter=media?island:new IslandProfilePreview(draft,false);
            page=page!=null&&(explicitPage||presenter.HoverPages.Contains(page))?page:presenter.HoverPages.FirstOrDefault();
            double width=Math.Min(draft.HoverWidth,DesktopWidth-24),height=detailed?draft.HoverHeight:100;
            return Surface(width,height,false,presenter.Hover(width,height,Notch,detailed,page,null,NewWave));
        }

        private FrameworkElement Open(string? page,Action<string>? select=null,FrameworkElement? orderedContent=null,
            ScrollBarVisibility verticalScroll=ScrollBarVisibility.Auto)
        {
            page=page!=null&&island.PanelPages.Contains(page)?page:island.PanelPages.FirstOrDefault();
            double width=island.PanelWidth(page,DesktopWidth-24,draft.PanelAutoHeight);
            var controls=island.Panel(width,page,select,NewWave);
            if(orderedContent!=null)controls.Children.Add(orderedContent);
            controls.Measure(new(controls.Width,double.PositiveInfinity));
            double frame=IslandPanelPresentation.Frame(draft.CompactLayout);
            double height=draft.PanelAutoHeight?AdaptiveIslandLayout.Height(controls.DesiredSize.Height,frame,draft.PanelScale,DesktopHeight-16,draft.Height):
                Math.Min(DesktopHeight-16,Math.Max(draft.Height,draft.PanelMaxHeight));
            controls.LayoutTransform=new ScaleTransform(draft.PanelScale,draft.PanelScale);
            var scroll=UI.Scroll(controls);
            scroll.Margin=new(draft.PanelPadding,IslandPanelPresentation.Top(draft.CompactLayout),draft.PanelPadding,0);
            scroll.Height=Math.Max(1,height-frame);
            scroll.VerticalAlignment=VerticalAlignment.Top;
            scroll.VerticalScrollBarVisibility=verticalScroll;
            return Surface(width,height,false,scroll);
        }

        private FrameworkElement Surface(double width,double height,bool closed,FrameworkElement content)
        {
            var material=new IslandSurface{SurfaceWidth=width,SurfaceHeight=height,SharedMaterial=true,GlassLift=closed?0:1,IsHitTestVisible=false};
            IslandProfilePreview.ApplySurface(material,draft,closed,Edge);
            island.Scope(content,closed);
            // A contour is relative to the surface, while an inset presenter has its own origin.
            var clipHost=new Grid{Children={content}};
            var visual=new Grid{Width=width,Height=height,Opacity=Accessibility.HighContrast?1:draft.Opacity,Children={material,clipHost}};
            material.ContourChanged+=()=>clipHost.Clip=material.Contour;
            material.Refresh();
            clipHost.Clip=material.Contour;
            return visual;
        }

        private ActivityVisual NewWave(double width,double height,bool slender=false)
        {
            var wave=new ActivityVisual{Width=width,Height=height,Slender=slender,WaveOnly=true};
            PaintWave(wave,1.15,draft.LiveActivity,false);
            return wave;
        }

        private void PaintWave(ActivityVisual wave,double at,bool active,bool quiet)
        {
            float[]? bands=!quiet&&draft.WaveformSource=="Spectrum"?Enumerable.Range(0,25)
                .Select(index=>(float)Math.Clamp(Math.Exp(-index/19d)*(.53+.18*Math.Sin(at*3+index*.55)),0,1)).ToArray():null;
            double level=quiet?0:.45+.17*Math.Sin(at*5);
            wave.Sample(level,.07,0,false,false,active,at,true,quiet&&draft.WaveformIdleMotion,bands,draft.WaveformSensitivity);
        }

        private static TextBlock Caption(string text,double size=12,Brush? ink=null)=>UI.Caption(text,size,ink??Ink);
        private static TextBlock Detail(string text)
        {
            var label=Caption(text,11,Quiet);
            label.Margin=new(0,7,0,0);
            label.Tag=PreviewDetailTag;
            return label;
        }
        private static Button Try(string text,Action action)
        {
            var button=UI.CaptionButton(text,action);
            button.Margin=new(0,8,5,0);
            button.Padding=new(8,5,8,5);
            return button;
        }
        private static StackPanel Example(params UIElement[] elements)
        {
            var panel=new StackPanel();
            foreach(var element in elements)panel.Children.Add(element);
            return panel;
        }
        private static Viewbox Fit(FrameworkElement visual,double maxHeight=224)=>new()
        {
            Child=visual,MaxHeight=maxHeight,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
            HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Center
        };
        private Border Desktop(FrameworkElement visual,double maxHeight=224)
        {
            if(islandDesktop)
            {
                var scene=Fit(visual,maxHeight-16);
                scene.VerticalAlignment=draft.DockEdge=="Bottom"?VerticalAlignment.Bottom:VerticalAlignment.Top;
                return IslandSettingsPreviewDesktop.Create(scene);
            }
            return new Border{CornerRadius=new(10),BorderBrush=SettingsTheme.Line,BorderThickness=new(1),
                Background=Wallpaper,Padding=new(8),MinHeight=64,Child=Fit(visual,maxHeight)};
        }

        internal FrameworkElement Economy()
        {
            var host=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};
            var choices=new WrapPanel();
            var optionNames=new[]{"Closed view","Hover view","Open view"};
            int phase=2;
            FrameworkElement? visual=null;
            string? selected=island.PanelPages.FirstOrDefault();
            void Render()
            {
                void Select(string page){selected=page;Render();}
                visual=phase switch{0=>Closed(),1=>Peek(),_=>Open(selected,Select)};
                host.Content=Desktop(visual);
            }
            for(int index=0;index<optionNames.Length;index++)
            {
                int next=index;
                var option=new RadioButton{Content=Localization.Text(optionNames[index]),IsChecked=phase==index,Margin=new(0,8,10,0)};
                AutomationProperties.SetAutomationId(option,"performance-phase:"+index);
                option.Checked+=(_,_)=>{phase=next;Render();};
                choices.Children.Add(option);
            }
            var replay=Try("Repeat the transition",()=>{
                if(visual==null||!MotionAllowed)return;
                var move=new TranslateTransform();
                visual.RenderTransform=move;
                move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(-8,0,TimeSpan.FromMilliseconds(draft.AnimationMs))
                {
                    EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
                });
            });
            AutomationProperties.SetAutomationId(replay,"performance-replay:eco");
            bool cpu=RenderOptions.ProcessRenderMode==RenderMode.SoftwareOnly;
            var outcome=Detail(MonitoringPolicy.EffectsReduced(draft.EcoMode,cpu)?"Simpler material and motion":"Glass, blur and animated transitions");
            AutomationProperties.SetAutomationId(outcome,"illustrated-scene-after:eco");
            Render();
            return Example(host,choices,replay,outcome,Detail(cpu?"CPU compatibility also simplifies the active effects.":"This shows the visual effect. Change monitoring intervals in MayFinder."));
        }

        internal FrameworkElement Hover(string key)
        {
            if(key=="Swipe distance")return Swipe(false);
            bool available=draft.HoverPeek&&draft.CompactLayout&&island.HoverPages.Length>0;
            var host=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};
            var label=Detail(available?Localization.Format("Pointer enters · preview after {0} ms",draft.HoverDelayMs):
                draft.HoverPeek?"Hover previews require the compact layout and at least one hover page.":"Moving the pointer over the island keeps it closed.");
            var timer=new DispatcherTimer(DispatcherPriority.Background);
            int stage=0;
            void Show(FrameworkElement visual)=>host.Content=Desktop(visual);
            void Step()
            {
                timer.Stop();
                if(!host.IsLoaded||!host.IsVisible)return;
                Show(Peek(detailed:stage>0||!draft.TwoStageHover));
                if(stage++==0&&draft.TwoStageHover)
                {
                    label.Text=Localization.Format("Brief preview · details after another {0} ms",draft.HoverDetailDelayMs);
                    timer.Interval=TimeSpan.FromMilliseconds(Math.Max(1,draft.HoverDetailDelayMs));
                    timer.Start();
                }
                else label.Text=Localization.Text("Detailed hover preview");
            }
            timer.Tick+=(_,_)=>Step();
            host.Unloaded+=(_,_)=>timer.Stop();
            host.IsVisibleChanged+=(_,_)=>{if(!host.IsVisible)timer.Stop();};
            if(available)Show(Peek(detailed:key=="Detail delay"||!draft.TwoStageHover));else Show(Closed());
            var replay=Try("Simulate pointer entry",()=>{
                timer.Stop();stage=0;Show(Closed());
                label.Text=Localization.Format("Pointer enters · preview after {0} ms",draft.HoverDelayMs);
                if(!available)return;
                timer.Interval=TimeSpan.FromMilliseconds(Math.Max(1,draft.HoverDelayMs));
                timer.Start();
            });
            replay.IsEnabled=available;
            return Example(host,label,replay);
        }

        internal FrameworkElement Swipe(bool open)
        {
            string[] pages=open?island.PanelPages:island.HoverPages;
            bool available=(open?draft.PanelSwipe:draft.HoverPeek)&&draft.CompactLayout&&pages.Length>1;
            var distance=new Slider{Minimum=0,Maximum=Math.Max(110,draft.SwipeDistance+10),IsEnabled=available,Margin=new(0,8,0,0)};
            UI.LocalizedName(distance,"Sample drag distance");
            var host=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};
            var state=Detail("");
            bool? switched=null;
            void Update()
            {
                bool change=available&&distance.Value>=draft.SwipeDistance;
                if(switched!=change)
                {
                    string? page=pages.Skip(change?1:0).FirstOrDefault();
                    // The live compact panel scrolls without reserving a gutter beside its header.
                    host.Content=Desktop(open?Open(page,verticalScroll:ScrollBarVisibility.Hidden):Peek(page));
                    switched=change;
                }
                state.Text=available?Localization.Format("{0:0} / {1:0} px",distance.Value,draft.SwipeDistance):
                    Localization.Text(pages.Length<2?"Enable at least two pages to try switching.":"Swiping is unavailable with these settings.");
            }
            distance.ValueChanged+=(_,_)=>Update();
            Update();
            return Example(host,distance,state);
        }

        internal FrameworkElement FileDrop()
        {
            bool shelf=draft.ToolEnabled("files")||
                draft.HoverViews.Any(view=>view.Id=="files"&&view.Enabled&&HoverPagePolicy.Available(draft,"files"));
            bool available=draft.DropReveal&&shelf;
            var state=Detail(!available?"Dragging files keeps the island closed. Open the shelf to stage files.":
                "The shelf appears during a file drag. Drop to stage a reference.");
            var host=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,Content=Desktop(Closed())};
            bool visible=false;
            var example=Try("Simulate a file drag",()=>{
                visible=available&&!visible;
                if(!visible){host.Content=Desktop(Closed());return;}
                var stack=new Grid{Width=144,Height=66,HorizontalAlignment=HorizontalAlignment.Center};
                for(int index=0;index<2;index++)
                {
                    var tile=new Border{Width=54,Height=58,CornerRadius=new(7),Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#34363C"),
                        Padding=new(5),Margin=new(index*34-28,0,0,0),HorizontalAlignment=HorizontalAlignment.Center,
                        RenderTransform=new RotateTransform((index-.5)*14),Child=Icons.Create(index==0?"file-text":"image",26)};
                    stack.Children.Add(tile);
                }
                var label=Caption("Drop 2 files onto your shelf",12,Accessibility.HighContrast?Ink:Brushes.White);
                label.HorizontalAlignment=HorizontalAlignment.Center;
                label.Margin=new(0,6,0,0);
                var prompt=Example(stack,label);
                var dropPanel=new Border{CornerRadius=new(10),Height=124,Margin=new(28,16,28,0),VerticalAlignment=VerticalAlignment.Top,
                    Background=Accessibility.HighContrast?SystemColors.WindowBrush:Brushes.Black,Child=prompt};
                host.Content=Desktop(Surface(Math.Min(draft.HoverWidth,DesktopWidth-24),draft.HoverHeight,false,dropPanel));
            });
            example.IsEnabled=available;
            return Example(host,state,example);
        }

        internal FrameworkElement Detach()
        {
            string? page=island.HoverPages.FirstOrDefault(id=>id is "media" or "timer" or "focus" or "stopwatch" or "calendar" or "notes" or "files" or "system");
            var host=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,Content=Desktop(Peek(page))};
            bool detached=false;
            void Toggle()
            {
                if(page==null)return;
                detached=!detached;
                host.Content=detached?Desktop(DetachedWindow(page,Toggle)):Desktop(Peek(page));
            }
            var toggle=Try("Toggle detached example",Toggle);
            toggle.IsEnabled=draft.DetachablePreviews&&page!=null;
            return Example(host,Detail(toggle.IsEnabled?"Detach opens a separate mini window. Its underlying session keeps running.":
                draft.DetachablePreviews?"An enabled detachable hover page is required.":"The hover panel stays attached to the island."),toggle);
        }

        private FrameworkElement DetachedWindow(string page,Action close)
        {
            var header=new DockPanel{Margin=new(8,4,2,10)};
            var button=Icons.Button("x","Close example window",close,false,28);
            DockPanel.SetDock(button,Dock.Right);
            header.Children.Add(button);
            var title=UI.Heading(Localization.Text(DetachedPreviewWindow.NameFor(page)),13);
            title.FontWeight=FontWeights.SemiBold;
            header.Children.Add(title);
            FrameworkElement body=page switch
            {
                "notes"=>UI.Input("Example detached note",Localization.Text("A little space for your next idea.")),
                "timer" or "focus"=>new CountdownView(draft,page=="focus"),
                _=>island.Hover(328,152,false,false,page,null,NewWave)
            };
            var content=Example(header,body);
            island.Scope(content,false);
            return new Border
            {
                Width=350,MinHeight=146,Padding=new(10),CornerRadius=new(16),BorderThickness=new(1),
                BorderBrush=Accessibility.HighContrast?Ink:UI.Brush(draft.ControlBorder),
                Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(draft.Background),
                Opacity=Accessibility.HighContrast?1:draft.Opacity,Child=content
            };
        }

        internal FrameworkElement Cover()
        {
            bool active=draft.CoverGestures&&HasMedia&&draft.ClosedMediaIcon=="Artwork"&&draft.ClosedMediaContent!="None";
            var host=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,
                Content=Desktop(active?Peek("media",false,explicitPage:true):Closed())};
            var state=Detail(active?"Click the cover to play or pause. Hold for 500 ms to choose a source.":
                draft.CoverGestures?"The gesture needs visible album artwork and an enabled media widget.":"Clicking the cover opens the island panel.");
            bool paused=false;
            var click=Try("Simulate cover click",()=>{
                if(!active){host.Content=Desktop(Open("media"));return;}
                paused=!paused;
                state.Text=Localization.Text(paused?"Playback paused":"Music is playing");
            });
            void UpdateAction()
            {
                if(!active)return;
                var glyph=Icons.Create(paused?"play":"pause",14,Accent);
                glyph.Margin=new(0,0,7,0);
                var label=Caption(paused?"Play":"Pause",11);
                click!.Content=UI.Row(glyph,label);
            }
            UpdateAction();
            click.Click+=(_,_)=>UpdateAction();
            return Example(host,click,state);
        }

        internal FrameworkElement Gesture(string key)
        {
            if(key=="Middle-click action")
            {
                bool changed=false;
                var state=Detail(draft.MiddleAction switch{"toggle"=>"Middle-click plays or pauses the active session.",
                    "microphone"=>"Middle-click toggles the Windows microphone mute.",_=>"Middle-click has no MayBi action."});
                return Example(Desktop(Closed()),state,Try("Simulate middle-click",()=>{
                    changed=!changed;
                    state.Text=Localization.Text(draft.MiddleAction switch
                    {
                        "toggle"=>changed?"Playback paused":"Music is playing",
                        "microphone"=>changed?"Microphone muted":"Microphone unmuted",
                        _=>"Middle-click has no MayBi action."
                    });
                }));
            }
            if(draft.WheelAction=="pages")
            {
                var pages=island.PanelPages;
                var host=new ContentControl{Content=Desktop(pages.Length==0?Closed():Open(pages[0]))};
                int at=0;
                var replay=Try("Simulate a wheel step",()=>
                {
                    at=(at+1)%pages.Length;
                    host.Content=Desktop(Open(pages[at]));
                });
                replay.IsEnabled=pages.Length>0;
                return Example(host,replay,Detail("Scrolling opens the island and switches to the next available tab."));
            }
            if(draft.WheelAction!="volume")return Example(Desktop(Closed()),Detail("The wheel has no action on the closed island."));
            int volume=SampleVolume;
            var volumeHost=new ContentControl{Content=Desktop(FeedbackIsland(false,volume))};
            var value=Detail(Localization.Format("{0}% → {1}% after one wheel step",volume,Math.Min(100,volume+draft.VolumeStep)));
            return Example(volumeHost,Try("Simulate a wheel step",()=>
            {
                volume=volume>=100?SampleVolume:Math.Min(100,volume+draft.VolumeStep);
                volumeHost.Content=Desktop(FeedbackIsland(false,volume));
                value.Text=Localization.Format("{0}% → {1}% after one wheel step",volume,Math.Min(100,volume+draft.VolumeStep));
            }),value);
        }

        // The island on the edge it is docked to, enlarged for the card.
        private FrameworkElement OnEdge(FrameworkElement visual,double scale,TranslateTransform? slide=null)
        {
            if(slide!=null)visual.RenderTransform=slide;
            var spot=new Grid{Children={visual},LayoutTransform=new ScaleTransform(scale,scale),
                HorizontalAlignment=Edge=="Left"?HorizontalAlignment.Left:Edge=="Right"?HorizontalAlignment.Right:HorizontalAlignment.Center,
                VerticalAlignment=Edge=="Bottom"?VerticalAlignment.Bottom:Edge is "Left" or "Right"?VerticalAlignment.Center:VerticalAlignment.Top};
            return spot;
        }
        private double ClosedScale=>Math.Min(1.6,460/Math.Max(1,draft.Width));
        private void Slide(TranslateTransform move,double x,double y,int milliseconds=320)
        {
            if(!MotionAllowed){move.X=x;move.Y=y;return;}
            var ease=new CubicEase{EasingMode=EasingMode.EaseInOut};
            move.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(x,TimeSpan.FromMilliseconds(milliseconds)){EasingFunction=ease});
            move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(y,TimeSpan.FromMilliseconds(milliseconds)){EasingFunction=ease});
        }
        private void Fade(UIElement element,double opacity)
        {
            if(MotionAllowed)element.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(opacity,TimeSpan.FromMilliseconds(220)));else element.Opacity=opacity;
        }
        // How far the closed island goes past its edge, leaving "keep" pixels in view.
        private Vector Away(double keep)=>Edge switch
        {
            "Left"=>new(-Math.Max(0,draft.Width-keep),0),"Right"=>new(Math.Max(0,draft.Width-keep),0),
            "Bottom"=>new(0,Math.Max(0,draft.Height-keep)),_=>new(0,-Math.Max(0,draft.Height-keep))
        };

        internal FrameworkElement Hotkey(string action)
        {
            var (enabled,modifiers,key) = action switch
            {
                "Tuck"=>(draft.TuckHotkeyEnabled,draft.TuckHotkeyModifiers,draft.TuckHotkeyKey),
                "Visibility"=>(draft.VisibilityHotkeyEnabled,draft.VisibilityHotkeyModifiers,draft.VisibilityHotkeyKey),
                _=>(draft.HotkeyEnabled,draft.HotkeyModifiers,draft.HotkeyKey)
            };
            bool plain=Accessibility.HighContrast,conflict=HotkeyPolicy.ConflictTarget(draft,action)!=null,works=enabled&&!conflict;
            string outcome=!enabled?"This shortcut is turned off.":conflict?"This combination is already assigned to another MayBi action.":action switch
            {
                "Tuck"=>"First press tucks the island. The second returns to the automatic rules.",
                "Visibility"=>"Hide the island completely or bring it back until the foreground app changes.",
                _=>"Open or close the island panel."
            };
            var keys=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
            foreach(string part in modifiers.Split('+').Append(key))
            {
                if(keys.Children.Count>0){var plus=CardScene.Line("+",13);plus.VerticalAlignment=VerticalAlignment.Center;plus.Margin=new(9,0,9,3);plus.Opacity=.6;keys.Children.Add(plus);}
                var cap=UI.Text(part,17,plain?SystemColors.WindowTextBrush:Brushes.White);cap.FontWeight=FontWeights.SemiBold;cap.HorizontalAlignment=HorizontalAlignment.Center;cap.VerticalAlignment=VerticalAlignment.Center;
                keys.Children.Add(new Border{Child=cap,MinWidth=48,Height=44,Padding=new(15,0,15,2),CornerRadius=new(10),BorderThickness=new(1,1,1,3.5),
                    BorderBrush=plain?SystemColors.WindowTextBrush:UI.Brush("#17181B"),Background=plain?SystemColors.WindowBrush:new LinearGradientBrush(Color.FromRgb(0x42,0x43,0x48),Color.FromRgb(0x2B,0x2C,0x30),90)});
            }
            var press=new TranslateTransform();keys.RenderTransform=press;
            var line=CardScene.Line(outcome,13);line.Margin=new(20,16,20,0);line.TextWrapping=TextWrapping.Wrap;line.TextAlignment=TextAlignment.Center;
            var middle=new StackPanel{Children={keys,line},VerticalAlignment=VerticalAlignment.Bottom,Margin=new(0,0,0,Edge=="Bottom"?86:34)};
            if(!works)keys.Opacity=.5;
            var move=new TranslateTransform();
            bool panel=action is not ("Tuck" or "Visibility");
            var closed=OnEdge(Closed(),ClosedScale,move);
            var scene=new CardScene(middle,closed){Background=Brushes.Transparent};
            if(!works)return scene;
            if(action=="Tuck"&&draft.AlwaysTucked){var away=Away(draft.TuckEdge);move.X=away.X;move.Y=away.Y;}
            FrameworkElement? opened=null;
            // Pointing at the scene presses the keys; leaving it presses them again.
            void Press(bool on)
            {
                Slide(press,0,on?3:0,110);
                if(!panel){var away=on||action=="Tuck"&&draft.AlwaysTucked?Away(action=="Tuck"?draft.TuckEdge:0):default;Slide(move,away.X,away.Y);return;}
                if(opened==null)
                {
                    var visual=Open(island.PanelPages.FirstOrDefault(),verticalScroll:ScrollBarVisibility.Hidden);visual.IsHitTestVisible=false;
                    opened=OnEdge(visual,Math.Min(1,228/Math.Max(1,visual.Height)));opened.Opacity=0;scene.Stage.Children.Add(opened);
                }
                Fade(opened,on?1:0);Fade(middle,on?0:1);Fade(closed,on?0:1);
            }
            scene.MouseEnter+=(_,_)=>Press(true);scene.MouseLeave+=(_,_)=>Press(false);
            return scene;
        }

        internal FrameworkElement AutomaticActivity(string key)
        {
            bool browser=key=="Automatic browser media previews";
            string? eventPage=HasMedia&&island.HoverPages.Contains("media")?"media":
                browser?null:island.HoverPages.FirstOrDefault(id=>id is "timer" or "focus");
            bool available=draft.SmartActivities&&draft.CompactLayout&&eventPage!=null&&
                (!browser||(!draft.ExcludeBrowserMedia&&MediaPreviewPolicy.AllowAutomatic(draft,SampleBrowser)));
            string outcome=!draft.SmartActivities?"Automatic previews are off.":browser&&draft.ExcludeBrowserMedia?"Browser sessions are excluded in Music & sound.":
                browser&&!draft.BrowserMediaPreviews?"Browser media does not open the island automatically.":!available?"An enabled compact hover page is required.":
                browser?"A new browser track can open the hover preview.":"New tracks and sessions ending soon can show a brief preview.";
            var closed=OnEdge(Closed(),ClosedScale);
            var scene=new CardScene(closed){Background=Brushes.Transparent,ToolTip=Localization.Text(outcome)};
            if(!available)return scene;
            var visual=Peek(eventPage,detailed:false);
            var grow=new ScaleTransform(1,1);
            var peek=OnEdge(visual,Math.Min(1.25,560/Math.Max(1,draft.HoverWidth)));
            visual.RenderTransformOrigin=new(Edge=="Left"?0:Edge=="Right"?1:.5,Edge=="Bottom"?1:Edge is "Left" or "Right"?.5:0);visual.RenderTransform=grow;
            closed.Opacity=0;scene.Stage.Children.Add(peek);
            // Pointing at the scene plays the moment again: the closed island opens by itself.
            scene.MouseEnter+=(_,_)=>
            {
                if(!MotionAllowed)return;
                var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
                grow.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(.55,1,TimeSpan.FromMilliseconds(420)){EasingFunction=ease});
                grow.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(.3,1,TimeSpan.FromMilliseconds(420)){EasingFunction=ease});
                peek.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(260)));
            };
            return scene;
        }

        internal FrameworkElement Tucking(string key)
        {
            if(key is "Forced hiding" or "Hide the dock, MayFinder and capsules")return ForcedPair();
            bool fullscreen=key=="Tuck above fullscreen apps",maximized=key=="Tuck above maximized apps";
            bool tucked=draft.AlwaysTucked||key=="Tucked edge height"||fullscreen&&draft.HideFullscreen||maximized&&draft.HideMaximized;
            string outcome=key switch
            {
                _ when tucked=>Localization.Format("{0:0} px of the island remain at the edge",draft.TuckEdge),
                _=>maximized?"The island remains visible above a maximized window.":fullscreen?"The island remains visible above a fullscreen window.":"The island follows automatic tucking rules."
            };
            // The picture answers the pointer itself: the tucked island comes out whole, as it does on the desktop.
            var move=new TranslateTransform();
            var closed=OnEdge(Closed(),ClosedScale,move);
            var scene=new CardScene(fullscreen?VideoPicture():DocumentPicture(maximized),closed){Background=Brushes.Transparent,ToolTip=Localization.Text(outcome),OwnCaption=tucked};
            if(!tucked)return scene;
            var away=Away(draft.TuckEdge);move.X=away.X;move.Y=away.Y;
            var hint=CardScene.Chip("Point at it, and the island comes out");
            hint.HorizontalAlignment=HorizontalAlignment.Right;hint.VerticalAlignment=VerticalAlignment.Top;hint.Margin=new(0,14,150,0);
            var left=CardScene.Chip("");
            var words=(TextBlock)left.Child;
            words.Inlines.Add(new System.Windows.Documents.Run("\u25CF  "){Foreground=SettingsTheme.NeutralAccent});
            words.Inlines.Add(new System.Windows.Documents.Run(Localization.Format("Visible {0:0} px¦chip",draft.TuckEdge)));
            left.HorizontalAlignment=HorizontalAlignment.Left;left.VerticalAlignment=VerticalAlignment.Top;left.Margin=new(14,14,0,0);
            var pointer=new System.Windows.Shapes.Path{Data=Geometry.Parse("M0 0 L0 17 L4.5 13 L7.5 20 L10.5 18.6 L7.6 12 L13 12 Z"),Fill=Brushes.White,Stroke=Brushes.Black,StrokeThickness=1,
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,Margin=new(90,8,0,0),IsHitTestVisible=false};
            scene.Stage.Children.Add(hint);scene.Stage.Children.Add(left);scene.Stage.Children.Add(pointer);
            scene.MouseEnter+=(_,_)=>{Slide(move,0,0);Fade(hint,0);};
            scene.MouseLeave+=(_,_)=>{Slide(move,away.X,away.Y);Fade(hint,1);};
            return scene;
        }

        // A bright document over the whole card, so the island and the strip it leaves are easy to see.
        private static Grid DocumentPicture(bool maximized)
        {
            bool plain=Accessibility.HighContrast;
            Brush paper=plain?SystemColors.WindowBrush:Brushes.White,ink=plain?SystemColors.WindowTextBrush:UI.Brush("#24252A"),
                line=plain?SystemColors.GrayTextBrush:UI.Brush("#CDD1DB");
            var text=new StackPanel{Margin=new(36,20,36,0)};
            var title=UI.Caption("Quarterly report",17,ink);
            title.FontWeight=FontWeights.SemiBold;title.Margin=new(0,0,0,4);
            text.Children.Add(title);
            foreach(double width in new double[]{398,374,390,240,0,382,350,366})
                text.Children.Add(new Border{Width=width,Height=8,CornerRadius=new(4),Background=line,HorizontalAlignment=HorizontalAlignment.Left,Margin=new(0,10,0,0)});
            var content=new Grid{IsHitTestVisible=false,Background=plain?SystemColors.WindowBrush:new LinearGradientBrush(Color.FromRgb(0xD9,0xDC,0xE3),Color.FromRgb(0xEC,0xEE,0xF2),90)};
            content.Children.Add(new Border{Width=470,Margin=new(0,maximized?56:46,0,0),Background=paper,Child=text,HorizontalAlignment=HorizontalAlignment.Center});
            if(maximized)
            {
                // The title bar of a window that takes the whole screen.
                var bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(18,0,0,14)};
                foreach(string color in new[]{"#FF6A5E","#F8BE3E","#3DC95A"})bar.Children.Add(new System.Windows.Shapes.Ellipse{Width=11,Height=11,Fill=UI.Brush(color),Margin=new(0,0,7,0)});
                content.Children.Add(bar);
            }
            return content;
        }

        // A playing film: sunset sky, hills and a play button.
        private static Grid VideoPicture()=>new(){IsHitTestVisible=false,Children={new System.Windows.Shapes.Rectangle{Fill=HideSceneArt.Scene("FullscreenVideo")}}};

        // Forced hiding reads best as two screens: the ordinary desktop and what makes MayBi leave.
        private FrameworkElement ForcedPair()
        {
            string mode=draft.ForcedHideMode=="Off"&&draft.VideoModeEnabled&&draft.VideoHideSurfaces?"Fullscreen":draft.ForcedHideMode;
            var chosen=ForcedHidePolicy.ParseKinds(draft.ForcedHideKinds);
            string? kind=mode=="Media"?Array.Find(ForcedHidePolicy.Kinds,chosen.Contains):"FullscreenVideo";
            bool hidden=mode!="Off"&&kind!=null;
            FrameworkElement Screen(Brush picture,bool island,bool dock,string text)
            {
                var screen=new Grid{Width=290,Height=163};
                screen.Children.Add(new System.Windows.Shapes.Rectangle{Fill=picture,RadiusX=8,RadiusY=8});
                if(island)screen.Children.Add(new Viewbox{Width=132,Child=Closed(media:false),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top});
                if(dock)
                {
                    var icons=new StackPanel{Orientation=Orientation.Horizontal};
                    foreach(string color in new[]{"#5BA8FF","#7FD79A","#FFC665","#FF88AB","#B991FF","#E9E9EE"})
                        icons.Children.Add(new Border{Width=13,Height=13,CornerRadius=new(4),Background=UI.Brush(color),Margin=new(2.5,0,2.5,0)});
                    screen.Children.Add(new Border{Child=icons,Padding=new(4.5,5,4.5,5),CornerRadius=new(9),Background=UI.Brush("#50FFFFFF"),BorderBrush=UI.Brush("#40FFFFFF"),BorderThickness=new(1),
                        HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(0,0,0,7)});
                }
                var label=UI.Caption(text,12,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White);
                label.FontWeight=FontWeights.SemiBold;label.HorizontalAlignment=HorizontalAlignment.Center;label.Margin=new(0,8,0,0);
                return new StackPanel{Width=300,Children={
                    new Border{BorderBrush=UI.Brush("#0B0C0E"),Background=UI.Brush("#0B0C0E"),BorderThickness=new(5),CornerRadius=new(13),Child=screen},label}};
            }
            var arrow=new Grid{Width=34,Height=34,Margin=new(13,0,13,26),VerticalAlignment=VerticalAlignment.Center,Children={
                new System.Windows.Shapes.Ellipse{Fill=Accent},
                new System.Windows.Shapes.Path{Data=Geometry.Parse("M10.5,17 H23 M18,11.8 L23.2,17 L18,22.2"),Stroke=Accessibility.HighContrast?SystemColors.HighlightTextBrush:UI.Brush("#33190D"),StrokeThickness=2.5,
                    StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round}}};
            string caption=kind switch
            {
                "WindowPlayer"=>hidden?"Player in a window: MayBi is hidden":"",
                "TabVideo"=>hidden?"Video in a tab: MayBi is hidden":"",
                "Games"=>hidden?"Game: MayBi is hidden":"",
                _=>hidden?"Full-screen video: MayBi is hidden":"Full-screen video: the island stays"
            };
            var pair=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,Margin=new(0,18,0,0),Children={
                Screen(Wallpaper,true,true,"Ordinary desktop: the island is in place"),arrow,
                Screen(HideSceneArt.Scene(kind??"FullscreenVideo"),!hidden,false,caption)}};
            // The wallpaper steps back, so the two screens are what is looked at.
            return new CardScene(new Border{Background=Accessibility.HighContrast?Brushes.Transparent:UI.Brush("#8C0A0E14")},pair){OwnCaption=true};
        }

        internal FrameworkElement ClosedMedia()=>Example(Desktop(Closed()),Detail(!HasMedia?"Nothing playing":draft.ClosedMediaContent=="None"?
            "Playback is omitted from the closed island. The track keeps playing.":"The closed island shows a synthetic track using your media display settings."));

        internal FrameworkElement MediaSources(string key)
        {
            var content=Example();
            if(key=="Exclude browser media sessions")
            {
                string[] sources=draft.ExcludeBrowserMedia?["Auto","Spotify","Telegram"]:["Auto","Spotify","Telegram",SampleBrowser];
                foreach(string source in sources)content.Children.Add(IconLine(source=="Auto"?"activity":"nav-media",source,source=="Auto"));
                return Example(Desktop(Open("media",orderedContent:WithMargin(Plate(content),new(0,8,0,0)))),
                    Detail(draft.ExcludeBrowserMedia?"The source picker excludes browser and unidentified sessions.":"An identifiable browser session can appear in the source picker."));
            }
            string follow=MediaFollowPolicy.Follow(draft.MediaFollowsPlayback,true,"Spotify",true,["Telegram"],"Telegram",draft.BrowserMediaPreviews)??"Spotify";
            content.Children.Add(IconLine("nav-media",follow,true));
            return Example(Desktop(Open("media",orderedContent:WithMargin(Plate(content),new(0,8,0,0)))),
                Detail(Localization.Format("Telegram starts playing · Auto selects {0}",follow)),Detail("A manually chosen source remains pinned."));
        }

        internal FrameworkElement Visualizer()
        {
            var visual=Activity(false);
            return Example(Desktop(Peek("media")),visual,
                Detail(Localization.Format("{0} · sensitivity {1:0.00}×",Localization.Text(draft.WaveformSource=="Spectrum"?"Frequency spectrum":"Amplitude history"),draft.WaveformSensitivity)));
        }

        private FrameworkElement Activity(bool quiet)
        {
            var wave=new ActivityVisual{Width=132,Height=27,WaveOnly=true,HorizontalAlignment=HorizontalAlignment.Center};
            for(int index=0;index<25;index++)PaintWave(wave,index*.07,draft.LiveActivity,quiet);
            if(MotionAllowed&&draft.LiveActivity&&(!quiet||draft.WaveformIdleMotion))
            {
                int frame=0;
                var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(80)};
                void Sync(){if(wave.IsLoaded&&wave.IsVisible&&frame<48)timer.Start();else timer.Stop();}
                wave.Loaded+=(_,_)=>Sync();
                wave.IsVisibleChanged+=(_,_)=>Sync();
                wave.Unloaded+=(_,_)=>timer.Stop();
                timer.Tick+=(_,_)=>{PaintWave(wave,++frame*.08,true,quiet);if(frame>=48)timer.Stop();};
            }
            return Plate(wave);
        }

        internal FrameworkElement Lyrics(string key)
        {
            if(!draft.LyricsEnabled)
                return Example(Desktop(Open("media")),Detail("Synced lyrics are hidden in the media panel."));
            var lines=draft.LyricsTextMode=="Romaji"
                ?new[]{new LyricLine(0,"Yoru no michi"),new LyricLine(4,"Hikari ga mieru"),new LyricLine(8,"Ashita e")}
                :new[]{new LyricLine(0,"夜の道"),new LyricLine(4,"光が見える"),new LyricLine(8,"明日へ")};
            const double at=5.5;
            FrameworkElement words;
            if(Application.Current is App app)
            {
                // Fixture mode is selected before Loaded, so LyricsView never acquires a provider.
                var view=new LyricsView(app,draft);
                view.SetFixture(new LyricResult(lines,""),at,12);
                words=view;
            }
            else
            {
                int index=LyricTiming.Index(lines,at+draft.LyricsOffset);
                words=Example(lines.Select((line,i)=>Caption(line.Text,i==index?18:12,i==index?Ink:Quiet)).ToArray());
            }
            string note=key=="Load local timed lyrics…"?"A local LRC supplies timings for this session.":Localization.Format("Track time {0:0.0} s · lyric time {1:0.0} s",at,at+draft.LyricsOffset);
            return Example(Desktop(Open("media",orderedContent:words),296),Detail(note));
        }

        internal FrameworkElement Feedback(string key)
        {
            if(key=="Gentle waveform motion during quiet playback")return Example(Desktop(Peek("media")),Activity(true),
                Detail(!draft.LiveActivity?"Live activity is off.":draft.WaveformIdleMotion?"Quiet playback can show a gentle decorative waveform.":"Silent playback keeps the waveform still."));
            if(key=="Live activity · audio, progress & focus breathing")return Example(Desktop(Closed()),Activity(false),
                Detail(draft.LiveActivity?"Playback can show a waveform. Active timers show progress and focus sessions can breathe.":"The live waveform and animated focus feedback are off."));
            bool brightness=key=="Closed-island brightness indicator",general=key=="Feedback for volume & audio device changes";
            if(key=="Use MayBi for standard volume keys")return Example(Desktop(VolumeHud(54)),
                Detail(draft.ReplaceSystemVolumeKeys
                    ?"MayBi handles standard volume and mute keys after Apply. Device-specific keys may behave differently."
                    :"Windows handles volume keys. This optional setting is off until you enable it and Apply."));
            bool shown=draft.ReactiveFeedback&&(brightness?draft.BrightnessFeedback:draft.VolumeFeedback);
            return Example(Desktop(shown?(brightness?FeedbackIsland(true,68):VolumeHud(54)):Closed()),
                Detail(shown?(brightness?"On supported displays, brightness changes briefly replace the closed content.":"Volume changes briefly show the selected indicator above other windows."):
                    general&&draft.ReactiveFeedback?"Volume feedback is disabled separately.":"The closed island keeps its usual content."));
        }

        private FrameworkElement VolumeHud(int level)
        {
            var size=VolumeIndicatorVisual.SizeFor(draft.VolumeIndicatorStyle);
            const double stageWidth=480;
            double islandHeight=Math.Min(draft.Height,40);
            double islandWidth=Math.Min(draft.Width,stageWidth-48);
            var stage=new Grid{Width=stageWidth,Height=172};
            var window=new Border{Background=Accessibility.HighContrast?SystemColors.WindowBrush:SettingsTheme.Card,
                BorderBrush=SettingsTheme.Line,BorderThickness=new(1),CornerRadius=new(10),
                Margin=new(20,20,20,2),Padding=new(15,8,15,8),Child=Caption("Application window",13)};
            stage.Children.Add(window);
            var capsule=Surface(islandWidth,islandHeight,true,
                island.Closed(islandWidth,islandHeight,islandWidth,Notch,NewWave));
            capsule.HorizontalAlignment=HorizontalAlignment.Center;
            capsule.VerticalAlignment=VerticalAlignment.Top;
            capsule.Margin=new(0,7,0,0);
            stage.Children.Add(capsule);
            var hud=new VolumeIndicatorVisual(draft.VolumeIndicatorStyle,level/100d,false,VolumeIndicatorPalette.For(draft))
            {
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,
                Margin=new(0,5+islandHeight,0,0),IsHitTestVisible=false
            };
            stage.Children.Add(hud);
            return stage;
        }

        private FrameworkElement FeedbackIsland(bool brightness,int level)
        {
            var foreground=SettingEffectPreview.CapsuleInk(draft,true);
            var icon=Icons.Create(brightness?"sun":"volume",15,foreground);
            var percentage=UI.Text($"{level}%",11,foreground);
            percentage.Margin=new(7,0,0,0);
            var row=UI.Row(icon,percentage,Meter(level,34,foreground));
            row.HorizontalAlignment=HorizontalAlignment.Center;
            row.VerticalAlignment=VerticalAlignment.Center;
            return Closed(row);
        }

        private static ProgressBar Meter(double level,double width=double.NaN,Brush? foreground=null)=>new()
        {
            Minimum=0,Maximum=100,Value=level,Width=width,Foreground=foreground??Accent,Height=3,
            VerticalAlignment=VerticalAlignment.Center,Margin=new(7,3,0,3),IsHitTestVisible=false
        };
        private static FrameworkElement IconLine(string icon,string caption,bool active=false)
        {
            var row=new DockPanel{Margin=new(0,2,0,2)};
            var glyph=Icons.Create(icon,15,active?Accent:Quiet);
            glyph.Margin=new(0,0,8,0);
            row.Children.Add(glyph);
            row.Children.Add(Caption(caption,12,active?Accent:Ink));
            return row;
        }
        private static Border Plate(FrameworkElement content)=>new()
        {
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:SettingsTheme.FloatingSurface,
            BorderBrush=SettingsTheme.Line,BorderThickness=new(1),CornerRadius=new(9),Padding=new(9),Child=content
        };
        private static FrameworkElement WithMargin(FrameworkElement element,Thickness margin)
        {
            element.Margin=margin;
            return element;
        }

        internal FrameworkElement VolumeMixer()
        {
            string speakers=Localization.Text("Speakers"),headphones=Localization.Text("Headphones");
            var apps=Example(MixerRow(new(new(MixerScope.Apps,"speakers","music"),"Spotify",speakers,.56,false)),
                MixerRow(new(new(MixerScope.Apps,"headphones","chat"),"Telegram",headphones,.25,true)));
            var outputs=Example(MixerRow(new(new(MixerScope.Outputs,"speakers"),speakers,speakers,.54,false)),
                MixerRow(new(new(MixerScope.Outputs,"headphones"),headphones,headphones,.38,false)));
            var rows=new Border{Child=apps,Margin=new(0,8,0,0)};
            Button appsButton=Try("Apps",()=>rows.Child=apps);
            Button outputsButton=Try("Outputs",()=>rows.Child=outputs);
            var mixer=Example(Caption("Audio mixer",16),new WrapPanel{Children={appsButton,outputsButton}},rows);
            var panel=Plate(mixer);
            island.Scope(panel,false);
            return Example(panel,Detail("Sample devices and sessions. Preview controls do not change Windows audio."));
        }

        private static Grid MixerRow(MixerItem item)
        {
            bool muted=item.Muted;
            Button? button=null;
            button=Icons.Button(muted?"muted":"volume","Mute / unmute",()=>{
                muted=!muted;
                Motion.Icon(button!,muted?"muted":"volume",16);
                AutomationProperties.SetItemStatus(button!,Localization.Text(muted?"Muted":"On"));
            },false,28);
            var (view,slider,percent)=OverlayWindow.CreateMixerRowLayout(item,button);
            slider.ValueChanged+=(_,_)=>percent.Text=Localization.Format("{0:0}%",slider.Value);
            return view;
        }

        internal FrameworkElement AudioBehavior(string key,FrameworkElement source)
        {
            if(key=="Windows sound settings")return Example(Plate(Example(IconLine("volume","Windows sound settings"),IconLine("volume","Choose an output device",true),
                IconLine("mic","Microphone"))),Detail("This action opens System → Sound in Windows."));
            if(key=="Audio profile name")return Example(Plate(Example(Caption("Audio profiles",13),
                UI.Text(source is TextBox field&&field.Text.Trim().Length>0?field.Text.Trim():Localization.Text("Example audio profile"),12,Ink))),
                Detail("The name identifies the profile when you choose it later."));
            if(key=="Preferred global output")
            {
                string selected=source is ComboBox {SelectedIndex:>0,SelectedItem:string output}?output:Localization.Text("Keep current default output");
                return Example(Plate(Example(Caption("Preferred global output",13),UI.Text(selected,12,Ink))),
                    Detail("The preferred device becomes the Windows default when the profile is applied."));
            }
            if(key is "App volume" or "Muted")
            {
                double value=source is Slider slider?slider.Value*100:56;
                bool muted=source is ToggleButton {IsChecked:true};
                return Example(Plate(Example(IconLine(muted?"muted":"volume",muted?"Muted":"Example audio session",true),Meter(muted?0:value),
                    Caption(muted?"Mute is stored for this app.":Localization.Format("{0:0}%",value)))),Detail("The profile setting takes effect for active audio sessions when applied."));
            }
            return Example(Plate(Example(Caption("Audio profiles",13),IconLine("volume","Example audio profile",true),Meter(56))),Detail(key switch
            {
                "Save current app volumes"=>"Save the current volume and mute values for active app sessions.",
                "Remove app from profile"=>"The app is omitted when this profile is applied.",
                "Delete audio profile"=>"Delete the saved profile. Existing Windows volume levels stay as they are.",
                "Apply audio profile"=>"Set the saved volumes and mute values for active apps. A preferred output sets the Windows default.",
                _=>"Profiles store app volumes, mute values and an optional default output."
            }));
        }
    }
}

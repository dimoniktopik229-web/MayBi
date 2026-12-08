using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MayBi;

internal sealed class IslandSettingDemo : StackPanel
{
    private enum View { Closed, Hover, Open, Brief }
    private readonly record struct Frame(double Width,double Height,double Lift);
    private readonly record struct Step(View Target,double Wait);

    private static readonly ExponentialEase easing=new(){Exponent=5,EasingMode=EasingMode.EaseOut};
    private readonly string key;
    private readonly double? editorMaximum;
    private readonly Canvas scene=new(){ClipToBounds=true,Height=184};
    private readonly IslandSurface surface=new(){SharedMaterial=true,IsHitTestVisible=false};
    // Measure the island content at its authored size. The render transform and the
    // surface contour fit it into the scaled body after layout.
    private readonly Canvas body=new(){Background=Brushes.Transparent};
    private readonly Grid scaledContent=new(){HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
    private readonly ScaleTransform contentZoom=new();
    private readonly ScaleTransform feedback=new(1,1);
    private readonly List<ActivityVisual> waves=new();
    private readonly Rectangle dimension=new(){Fill=SettingsTheme.NeutralAccent,RadiusX=1,RadiusY=1,IsHitTestVisible=false};
    private readonly Slider timeline=new(){Minimum=0,Maximum=1,IsMoveToPointEnabled=true};
    private readonly TextBlock duration=UI.Text("",11,SettingsTheme.Quiet);
    private readonly TextBlock note=UI.Text("",11,SettingsTheme.Quiet);
    private readonly RadioButton[] states=new RadioButton[3];
    private readonly Queue<Step> sequence=new();
    private readonly Stopwatch clockwork=new();
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(16)};
    private readonly bool compact,hoverBehavior,layoutMeasure,sequenceControls,mediaSample,appearanceTheme;
    private readonly bool assistantEnabled,islandCharacter;
    private Settings draft;
    private Frame painted,from,to,openFrame;
    private string? panelPage,hoverPage;
    private View view,requested;
    private double animationMilliseconds,waitMilliseconds;
    private bool writingTimeline,initialPlaybackScheduled,pointerHover,synchronizingModes;
    private string currentValue="";

    internal IslandSettingDemo(string section,string key,Settings settings,bool compact,double? editorMaximum,bool appearanceTheme=false,
        bool assistantEnabled=true,bool islandCharacter=true)
    {
        this.key=key;
        this.compact=compact;
        this.appearanceTheme=appearanceTheme;
        this.assistantEnabled=assistantEnabled;
        this.islandCharacter=islandCharacter;
        this.editorMaximum=editorMaximum;
        draft=settings;
        mediaSample=section=="Closed media display";
        hoverBehavior=section=="Hover & swipe";
        layoutMeasure=section is "Closed island" or "Open panel" or "Hover preview";
        sequenceControls=section is "Motion" or "Hover & swipe";
        view=requested=section switch
        {
            "Closed island"=>View.Closed,
            "Closed media display"=>View.Closed,
            "Hover preview" or "Motion"=>View.Hover,
            "Hover & swipe"=>View.Closed,
            _ when key is "Island shape" or "Collapsed island color" or "Collapsed island opacity" or "Use same color for both states"=>View.Closed,
            _=>View.Open
        };

        scene.Background=Accessibility.HighContrast?SystemColors.WindowBrush:
            new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill};
        UI.LocalizedName(scene,"Island sample desktop");
        scaledContent.RenderTransform=contentZoom;
        body.Children.Add(scaledContent);
        scene.Children.Add(surface);
        scene.Children.Add(body);
        if(layoutMeasure)scene.Children.Add(dimension);
        surface.ContourChanged+=()=>body.Clip=surface.Contour;
        var frame=new Border
        {
            Child=scene,ClipToBounds=true,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),CornerRadius=new(12)
        };
        scene.SizeChanged+=(_,args)=>
        {
            if(args.WidthChanged)scene.Height=mediaSample?Math.Clamp(args.NewSize.Width*.27,84,112):
                compact?Math.Clamp(args.NewSize.Width*.32,108,190):Math.Clamp(args.NewSize.Width*.72,126,appearanceTheme?390:284);
            Paint(painted);
        };
        frame.SizeChanged+=(_,args)=>frame.Clip=new RectangleGeometry(new Rect(args.NewSize),12,12);
        Children.Add(frame);

        var displayModes=new UniformGrid{Rows=1,Margin=new(0,10,0,0)};
        string[] labels=["Closed view","Hover view","Open view"];
        for(int index=0;index<states.Length;index++)
        {
            var choice=(View)index;
            var button=new RadioButton
            {
                Content=UI.Caption(labels[index],11),HorizontalContentAlignment=HorizontalAlignment.Center,
                Tag=new CornerRadius(7),Margin=new(2,0,2,0),Padding=new(4,6,4,6),
                Template=StateTemplate()
            };
            UI.LocalizedName(button,labels[index]);
            button.Checked+=(_,_)=>{if(!synchronizingModes)Select(choice);};
            states[index]=button;
            displayModes.Children.Add(button);
        }
        if(!mediaSample)Children.Add(displayModes);
        if(sequenceControls)
        {
            var player=new DockPanel{Margin=new(0,10,0,0),LastChildFill=true};
            duration.Margin=new(8,0,0,0);
            DockPanel.SetDock(duration,Dock.Right);
            player.Children.Add(duration);
            timeline.SmallChange=.05;
            timeline.LargeChange=.15;
            UI.LocalizedName(timeline,"Sample transition timeline");
            timeline.ValueChanged+=(_,_)=>
            {
                if(writingTimeline||animationMilliseconds==0)return;
                timer.Stop();
                sequence.Clear();
                Paint(Between(from,to,easing.Ease(timeline.Value)));
            };
            player.Children.Add(timeline);
            Children.Add(player);
            var replay=UI.CaptionButton("Play sample animation",key=="Interaction feedback"?PlayInteraction:Replay);
            replay.HorizontalAlignment=HorizontalAlignment.Center;
            replay.Margin=new(0,8,0,0);
            Children.Add(replay);
        }
        note.Margin=new(0,8,0,0);
        Children.Add(note);

        scene.MouseMove+=(_,args)=>
        {
            var p=args.GetPosition(scene);
            if(draft.GlassStyle&&!Accessibility.HighContrast&&scene.ActualWidth>0&&scene.ActualHeight>0)
                surface.Light(p.X/scene.ActualWidth,p.Y/scene.ActualHeight);
            if(!hoverBehavior||view==View.Open)return;
            bool over=HitsIsland(p);
            if(over==pointerHover)return;
            pointerHover=over;
            Select(over?View.Hover:View.Closed);
        };
        scene.MouseLeave+=(_,_)=>
        {
            surface.Light(.5,.25);
            if(!pointerHover)return;
            pointerHover=false;
            if(view!=View.Open)Select(View.Closed);
        };
        scene.MouseLeftButtonUp+=(_,args)=>
        {
            if(!mediaSample&&HitsIsland(args.GetPosition(scene)))Select(view==View.Open?View.Closed:View.Open);
        };
        timer.Tick+=(_,_)=>Tick();
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)Suspend();};
        Unloaded+=(_,_)=>Suspend();
        Refresh(settings,"");
    }

    // Appearance examples keep authored control sizes and scroll when the rail is
    // short. Geometry demonstrations still fit the complete measured desktop.
    internal void SetSceneHeightLimit(double limit)=>scene.MaxHeight=ReadableScene?double.PositiveInfinity:limit;

    private bool ReadableScene=>appearanceTheme||(!layoutMeasure&&!sequenceControls&&!compact);

    private bool HitsIsland(Point p)=>surface.Contour.FillContains(new Point(p.X-Canvas.GetLeft(surface),p.Y-Canvas.GetTop(surface)));

    private static ControlTemplate StateTemplate()
    {
        var container=new FrameworkElementFactory(typeof(Border));
        container.Name="Selection";
        container.SetValue(Border.CornerRadiusProperty,new CornerRadius(8));
        container.SetValue(Border.BackgroundProperty,Brushes.Transparent);
        container.SetValue(Border.BorderBrushProperty,SettingsTheme.Line);
        container.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        var content=new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(MarginProperty,new Thickness(3,7,3,7));
        content.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
        content.SetValue(ContentPresenter.RecognizesAccessKeyProperty,true);
        container.AppendChild(content);
        var template=new ControlTemplate(typeof(RadioButton)){VisualTree=container};
        var selected=new Trigger{Property=ToggleButton.IsCheckedProperty,Value=true};
        selected.Setters.Add(new Setter(Border.BackgroundProperty,Accessibility.HighContrast?SystemColors.WindowBrush:SettingsTheme.SelectionSurface,"Selection"));
        selected.Setters.Add(new Setter(Border.BorderBrushProperty,Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.NeutralAccent,"Selection"));
        template.Triggers.Add(selected);
        var focused=new Trigger{Property=IsKeyboardFocusedProperty,Value=true};
        focused.Setters.Add(new Setter(Border.BorderBrushProperty,Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Bone,"Selection"));
        template.Triggers.Add(focused);
        return template;
    }

    internal void Refresh(Settings settings,string value)
    {
        draft=settings;
        bool changed=currentValue!=value;
        currentValue=value;
        if(view==View.Brief&&!draft.TwoStageHover)view=requested=View.Hover;
        if(hoverBehavior&&!draft.HoverPeek&&view is View.Hover or View.Brief)view=requested=View.Closed;
        ApplyContent();
        if(timer.IsEnabled&&!changed)
        {
            to=SizeFor(view);
            return;
        }
        if(!timer.IsEnabled||changed)
        {
            Suspend();
            painted=SizeFor(view);
            Paint(painted);
            SetTimeline(1);
        }
        if(changed&&sequenceControls)
        {
            if(IsLoaded&&IsVisible)PlaySetting();
            else if(!initialPlaybackScheduled)
            {
                initialPlaybackScheduled=true;
                Loaded+=StartInitialSample;
            }
        }
    }

    private void StartInitialSample(object sender,RoutedEventArgs args)
    {
        Loaded-=StartInitialSample;
        if(IsVisible)PlaySetting();
    }

    private bool AlbumExample=>key=="Color from album artwork";

    private void ApplyContent()
    {
        bool dimensions=key is "Manual panel width" or "Manual panel height";
        bool showActivity=mediaSample||AlbumExample||key=="Live activity · audio, progress & focus breathing";
        var presentation=new IslandProfilePreview(draft,showActivity,assistantEnabled,islandCharacter);
        string[] panels=presentation.PanelPages,hovers=presentation.HoverPages;
        if(panelPage==null||!panels.Contains(panelPage))panelPage=AlbumExample&&panels.Contains("media")?"media":panels.FirstOrDefault();
        if(hoverPage==null||!hovers.Contains(hoverPage))hoverPage=hovers.FirstOrDefault();
        waves.Clear();
        scaledContent.Children.Clear();
        double panelWidth=presentation.PanelWidth(panelPage,936,draft.PanelAutoHeight);
        double frame=IslandPanelPresentation.Frame(draft.CompactLayout);
        StackPanel? panel=null;
        if(view==View.Open||draft.PanelAutoHeight)
            panel=presentation.Panel(panelWidth,panelPage,ChoosePanel,NewWave);
        if(draft.PanelAutoHeight)panel!.Measure(new(panel.Width,double.PositiveInfinity));
        double panelHeight=draft.PanelAutoHeight?AdaptiveIslandLayout.Height(panel!.DesiredSize.Height,frame,draft.PanelScale,1084,draft.Height):draft.PanelMaxHeight;
        openFrame=new(panelWidth,panelHeight,1);
        var size=SizeFor(view);
        scaledContent.Width=size.Width;
        scaledContent.Height=size.Height;
        scaledContent.RenderTransformOrigin=new(.5,.5);
        scaledContent.RenderTransform=new TransformGroup{Children={feedback,contentZoom}};
        switch(view)
        {
            case View.Closed:
                scaledContent.Children.Add(presentation.Closed(size.Width,size.Height,panelWidth,draft.Preset=="Mac"&&draft.DockEdge=="Top",NewWave));
                break;
            case View.Hover:
            case View.Brief:
                scaledContent.Children.Add(presentation.Hover(size.Width,size.Height,draft.Preset=="Mac"&&draft.DockEdge=="Top",view==View.Hover,hoverPage,ChooseHover,NewWave));
                break;
            case View.Open:
                panel!.LayoutTransform=new ScaleTransform(draft.PanelScale,draft.PanelScale);
                var scroll=UI.Scroll(panel);
                scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
                scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
                scroll.Width=Math.Max(1,size.Width-2*draft.PanelPadding);
                scroll.Height=Math.Max(1,size.Height-frame);
                scroll.Margin=new(0,IslandPanelPresentation.Top(draft.CompactLayout),0,0);
                scroll.VerticalAlignment=VerticalAlignment.Top;
                scaledContent.Children.Add(scroll);
                break;
        }
        synchronizingModes=true;
        try
        {
            for(int index=0;index<states.Length;index++)
                states[index].IsChecked=(int)view==index||view==View.Brief&&index==(int)View.Hover;
        }
        finally{synchronizingModes=false;}
        note.Text=mediaSample&&key=="Closed media icon"&&draft.ClosedMediaContent=="None"?Localization.Text("Choose a playback display mode to show its media icon."):
            hoverBehavior&&key!="Swipe distance"&&!draft.HoverPeek?Localization.Text("Preview stays closed"):
            dimensions&&draft.PanelAutoHeight?Localization.Text("Automatic sizing is on. The manual size takes effect when it is off."):
            key=="Detail delay"&&!draft.TwoStageHover?Localization.Text("The detail delay applies only with two-stage reveal."):"";
        note.Visibility=note.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
        duration.Text=Localization.Format("{0:0} ms",DurationFor(key,draft));
        timeline.IsEnabled=DurationFor(key,draft)>0&&!hoverBehavior;
        PaintWaves(0);
    }

    private Frame SizeFor(View next)
    {
        if(next==View.Closed)return new(draft.Width,draft.Height,0);
        if(next==View.Brief)return new(draft.HoverWidth,100,.65);
        if(next==View.Hover)return new(draft.HoverWidth,draft.HoverHeight,.75);
        return openFrame;
    }

    private ActivityVisual NewWave(double width,double height,bool slender)
    {
        var wave=new ActivityVisual{Width=width,Height=height,Slender=slender,WaveOnly=true};
        waves.Add(wave);
        return wave;
    }

    private void ChoosePanel(string page)
    {
        if(panelPage==page)return;
        panelPage=page;
        Transition(View.Open);
    }

    private void ChooseHover(string page)
    {
        if(hoverPage==page)return;
        hoverPage=page;
        Show(View.Hover);
    }

    private void PaintWaves(double elapsed)
    {
        bool animate=draft.LiveActivity&&DurationFor("Animation duration",draft)>0;
        foreach(var wave in waves)
            wave.Sample(animate?.32+.43*Math.Pow(Math.Sin(elapsed/95),2):0,.016,.45,false,false,animate,elapsed/1000,sensitivity:draft.WaveformSensitivity);
    }

    private void Paint(Frame frame)
    {
        painted=frame;
        if(scene.ActualWidth<=0||scene.ActualHeight<=0||frame.Width<=0)return;
        double logicalHeight=(key,editorMaximum) switch
        {
            ("Manual panel height",double maximum)=>maximum+20,
            ("Top offset" or "Floating top offset",double maximum)=>maximum+76,
            _ when mediaSample=>Math.Max(86,draft.Height+38),
            _ when sequenceControls=>Math.Max(228,Math.Max(SizeFor(View.Hover).Height,SizeFor(View.Open).Height)+42),
            _=>appearanceTheme?Math.Max(390,frame.Height+Math.Max(0,draft.Top)+36):compact?448:540
        };
        double logicalWidth=mediaSample?Math.Max(372,draft.Width+34):sequenceControls?
            Math.Max(600,Math.Max(SizeFor(View.Hover).Width,SizeFor(View.Open).Width)+42):appearanceTheme?Math.Max(450,SizeFor(View.Open).Width+48):960;
        double unit=ReadableScene
            ?Math.Min(1,Math.Max(1,scene.ActualWidth-24)/Math.Max(frame.Width,1))
            :Math.Min(scene.ActualWidth/logicalWidth,scene.ActualHeight/logicalHeight);
        if(ReadableScene)
        {
            double needed=Math.Max(96,frame.Height*unit+Math.Max(0,draft.Top)*unit+24);
            if(Math.Abs(scene.Height-needed)>.5)scene.Height=needed;
        }
        double width=frame.Width*unit,height=frame.Height*unit;
        var bounds=new System.Drawing.Rectangle(0,0,(int)(scene.ActualWidth/unit),(int)(scene.ActualHeight/unit));
        var position=MonitorFollowPolicy.Place(draft,bounds,1,(int)Math.Round(frame.Width),(int)Math.Round(frame.Height),false);
        double x=position.X*unit,y=position.Y*unit;
        Canvas.SetLeft(body,x);Canvas.SetTop(body,y);
        Canvas.SetLeft(surface,x);Canvas.SetTop(surface,y);
        body.Width=surface.Width=width;
        body.Height=surface.Height=height;
        contentZoom.ScaleX=contentZoom.ScaleY=unit;
        scaledContent.RenderTransformOrigin=new(0,0);
        bool closed=view==View.Closed;
        surface.Opacity=body.Opacity=Accessibility.HighContrast?1:draft.Opacity;
        surface.BeginUpdate();
        surface.SurfaceWidth=width;
        surface.SurfaceHeight=height;
        surface.GlassLift=frame.Lift;
        IslandProfilePreview.ApplySurface(surface,draft,closed,draft.DockEdge);
        surface.Radius=draft.Radius*unit;
        surface.AlbumTint=draft.AlbumAccent&&AlbumExample&&panelPage=="media"&&!closed?Color.FromArgb(95,56,102,145):Colors.Transparent;
        surface.EndUpdate();
        surface.Refresh();
        body.Clip=surface.Contour;

        bool horizontal=key is "Closed width" or "Manual panel width" or "Preview width" or "Horizontal position";
        bool vertical=key is "Closed height" or "Manual panel height" or "Preview height" or "Top offset";
        dimension.Visibility=horizontal||vertical?Visibility.Visible:Visibility.Collapsed;
        dimension.Fill=Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.NeutralAccent;
        dimension.Width=horizontal?width:2;
        dimension.Height=vertical?height:2;
        Canvas.SetLeft(dimension,vertical?Math.Min(scene.ActualWidth-2,x+width+3):x);
        Canvas.SetTop(dimension,horizontal?Math.Min(scene.ActualHeight-2,y+height+3):y);
    }

    private static double DurationFor(string key,Settings s)=>key switch
    {
        "Hover delay"=>s.HoverDelayMs,
        "Detail delay"=>s.HoverDetailDelayMs,
        _=>s.ReduceMotion||!SystemParameters.ClientAreaAnimation||MonitoringPolicy.SimplifyEffects(s)?0:s.AnimationMs
    };

    private void Select(View selected)
    {
        Suspend();
        requested=selected;
        if(selected==View.Hover&&hoverBehavior)
        {
            Show(View.Closed);
            QueueHover();
            Next();
        }
        else Transition(selected);
    }

    private void Replay()
    {
        Suspend();
        Show(View.Closed);
        requested=View.Open;
        if(hoverBehavior)
        {
            requested=View.Hover;
            QueueHover();
        }
        else
        {
            sequence.Enqueue(new(View.Hover,120));
            sequence.Enqueue(new(View.Open,180));
        }
        Next();
    }

    private void PlaySetting()
    {
        if(key=="Interaction feedback")PlayInteraction();
        else Replay();
    }

    private void PlayInteraction()
    {
        Suspend();
        Show(View.Hover);
        if(DurationFor("Animation duration",draft)==0||draft.InteractionMotion=="Off")return;
        bool expressive=draft.InteractionMotion=="Expressive";
        var scale=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
        scale.KeyFrames.Add(new EasingDoubleKeyFrame(expressive?1.035:1.018,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(110)),easing));
        scale.KeyFrames.Add(new EasingDoubleKeyFrame(expressive?.94:.965,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(210)),easing));
        scale.KeyFrames.Add(new EasingDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(430)),easing));
        feedback.BeginAnimation(ScaleTransform.ScaleXProperty,scale);
        feedback.BeginAnimation(ScaleTransform.ScaleYProperty,scale);
    }

    private void QueueHover()
    {
        if(!draft.HoverPeek)return;
        if(draft.TwoStageHover)
        {
            sequence.Enqueue(new(View.Brief,draft.HoverDelayMs));
            sequence.Enqueue(new(View.Hover,draft.HoverDetailDelayMs));
        }
        else sequence.Enqueue(new(View.Hover,draft.HoverDelayMs));
    }

    private void Next()
    {
        if(!sequence.TryDequeue(out var step)){timer.Stop();return;}
        requested=step.Target;
        waitMilliseconds=step.Wait;
        animationMilliseconds=0;
        clockwork.Restart();
        timer.Start();
    }

    private void Show(View next)
    {
        view=next;
        ApplyContent();
        Paint(SizeFor(view));
        SetTimeline(1);
    }

    private void Transition(View next)
    {
        view=next;
        from=painted;
        waitMilliseconds=0;
        animationMilliseconds=DurationFor("Animation duration",draft);
        ApplyContent();
        to=SizeFor(next);
        if(animationMilliseconds==0||from==to)
        {
            Paint(to);
            SetTimeline(1);
            Next();
            return;
        }
        SetTimeline(0);
        clockwork.Restart();
        timer.Start();
    }

    private void Tick()
    {
        if(!ElementVisibility.InViewport(scene))
        {
            var destination=sequence.TryPeek(out var next)?next.Target:view;
            Suspend();
            Show(destination);
            return;
        }
        double elapsed=clockwork.Elapsed.TotalMilliseconds;
        if(waitMilliseconds>0)
        {
            if(elapsed>=waitMilliseconds)Transition(requested);
            return;
        }
        double progress=Math.Clamp(elapsed/animationMilliseconds,0,1);
        Paint(Between(from,to,easing.Ease(progress)));
        PaintWaves(elapsed);
        SetTimeline(progress);
        if(progress>=1)Next();
    }

    private void SetTimeline(double value)
    {
        writingTimeline=true;
        timeline.Value=value;
        writingTimeline=false;
    }

    private void Suspend()
    {
        timer.Stop();
        clockwork.Reset();
        sequence.Clear();
        feedback.BeginAnimation(ScaleTransform.ScaleXProperty,null);
        feedback.BeginAnimation(ScaleTransform.ScaleYProperty,null);
    }

    private static Frame Between(Frame a,Frame b,double t)=>new(a.Width+(b.Width-a.Width)*t,a.Height+(b.Height-a.Height)*t,a.Lift+(b.Lift-a.Lift)*t);
}

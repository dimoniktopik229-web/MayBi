using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MayBi;

// The Animations page of mockup v3-11: every speed and response is picked by a picture of what it does,
// and the island above opens and closes at the chosen speed.
public sealed partial class SettingsWindow
{
    private const string MotionStatsName="Rare motion settings";
    private static readonly (double Speed,int Frames,string Title,string Note)[] MotionPaces=
        [(480,5,"Calm¦pace","Smooth, no rush"),(420,4,"Normal¦pace","As intended¦pace"),(220,3,"Fast¦pace","Almost at once")];
    private MotionStage? motionStage;


    private void MotionSettingsPage()
    {
        var s=Draft;motionStage=null;
        Slider? opening=null,closing=null;
        bool following=false;
        var pace=StageTiles("Animation duration",MotionPaces.Select((item,index)=>(item.Title,item.Note,(FrameworkElement)PaceArt(item.Speed,item.Frames),
            (Func<bool>)(()=>s.OpenAnimationMs==0&&s.CloseAnimationMs==0&&s.AnimationMs==item.Speed),
            (Action)(()=>
            {
                s.AnimationMs=item.Speed;s.OpenAnimationMs=s.CloseAnimationMs=0;
                following=true;
                if(opening!=null)opening.Value=OpenCloseSpeed.Open(s);
                if(closing!=null)closing.Value=Math.Round(OpenCloseSpeed.Close(s));
                following=false;
                motionStage?.Play(s,false,250);
            }))).ToArray());
        FrameworkElement Speed(string label,string key,bool close)
        {
            double usual=close?Math.Max(160,Math.Round(420*.78)):420;
            var view=TrackNumber(label,key,Math.Round(close?OpenCloseSpeed.Close(s):OpenCloseSpeed.Open(s)),0,600,usual," ms",value=>
            {
                if(following)return;
                // The general speed switches all motion off at zero, so one direction alone never goes below a blink.
                if(s.AnimationMs<=0)s.AnimationMs=420;
                if(close)s.CloseAnimationMs=(int)Math.Max(1,value);else s.OpenAnimationMs=(int)Math.Max(1,value);
                foreach(var tile in pace.Children.OfType<Button>())MarkTile(tile,false);
                motionStage?.Play(s,close,350);
            },10);
            var slider=SettingTree(view).OfType<Slider>().First();
            if(close)closing=slider;else opening=slider;
            return view;
        }
        string[] presses=["Off","Subtle","Expressive"],profiles=["Auto","Hemat","Maksimal"];
        page.Children.Add(TaggedCard("Motion",new Border{Child=new StackPanel{Children=
        {
            PageCard("Pace¦card",CardBlock("How fast the island opens","The slower, the more frames there are on the way.",pace)),
            PageCard("Each speed apart¦card",CardRow("Opening¦motion","",Speed("Opening speed","motion-open",false)),CardRow("Closing¦motion","",Speed("Closing speed","motion-close",true))),
            PageCard("Response to a press¦card",CardBlock("What a button does when pressed","",StageTiles("Interaction feedback",new[]
                {("None¦press","The button stays still"),("Light¦press","Gives in a little"),("Expressive¦press","Gives in and sends out a ring")}
                .Select((item,index)=>(item.Item1,item.Item2,(FrameworkElement)PressArt(index),(Func<bool>)(()=>s.InteractionMotion==presses[index]),(Action)(()=>s.InteractionMotion=presses[index]))).ToArray()))),
            PageCard("Icons and movement¦card",
                CardBlock("Live icons on the island","The wave of the music and the run of the timer.",StageTiles("Live activity",
                    ("Moving¦live","The wave dances to the music",LiveIslandArt(false),()=>s.LiveActivity,()=>s.LiveActivity=true),
                    ("Still¦live","Only the cover and a line",LiveIslandArt(true),()=>!s.LiveActivity,()=>s.LiveActivity=false))),
                CardRow("Less motion¦row","Without springs and flights.",GestureSwitch("Reduce motion",s.ReduceMotion,on=>s.ReduceMotion=on)))
        }}}));
        page.Children.Add(TaggedCard("Animation performance",PageCard("Smoothness¦card",CardBlock("How many frames to spend","",StageTiles("Performance profile",new[]
            {("Auto¦frames","By the screen and the power",8,"decides itself¦frames"),("Save the battery¦frames","Less load",4,"fewer frames¦frames"),("Smoother¦frames","For fast monitors",13,"more frames¦frames")}
            .Select((item,index)=>(item.Item1,item.Item2,(FrameworkElement)FrameArt(item.Item3,item.Item4),(Func<bool>)(()=>s.Performance==profiles[index]),(Action)(()=>s.Performance=profiles[index]))).ToArray())))));
        if(frameStatus.Parent is Panel old)old.Children.Remove(frameStatus);
        else if(frameStatus.Parent is Decorator frame)frame.Child=null;
        frameStatus.Text=Localization.Text(FrameTelemetry.Status);
        page.Children.Add(RareSettings(MotionStatsName,"1 rare setting: how many frames are drawn now",PageCard(null,CardBlock("Render statistics¦row","",new Border{Child=frameStatus}))));
    }

    // ---- Pictures

    // Mockup mk14-11: the island alone, its cover on the left; on the right an orange wave, or a short line.
    private static Border LiveIslandArt(bool still)
    {
        var cover=new Border{Width=26,Height=26,CornerRadius=new(7),Margin=new(13,0,0,0),HorizontalAlignment=HorizontalAlignment.Left,
            Background=new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#FF6FA8"),(Color)ColorConverter.ConvertFromString("#3FB8D8"),45)};
        var side=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,15,0)};
        if(still)side.Children.Add(new Border{Width=40,Height=3,CornerRadius=new(1.5),Background=UI.Brush("#66FFFFFF")});
        else foreach(double bar in new[]{9d,15,11,23,16,21,12,17})side.Children.Add(new Border{Width=3,Height=bar,CornerRadius=new(1.5),Margin=new(1,0,1,0),Background=SettingsTheme.NeutralAccent,VerticalAlignment=VerticalAlignment.Center});
        var island=new Border{Width=166,Height=42,CornerRadius=new(0,0,15,15),Background=UI.Brush("#0B0C10"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,
            Child=new Grid{Children={cover,side}}};
        MayFinderAppearance.Preserve(island);
        return new Border{Child=island,Height=112,ClipToBounds=true,CornerRadius=new(14),Background=PreviewCardWallpaper,IsHitTestVisible=false};
    }

    private static Border MotionArt(Canvas body,double height,bool dim)
    {
        body.HorizontalAlignment=HorizontalAlignment.Center;body.Height=height;body.IsHitTestVisible=false;
        var inside=new Grid{Children={body}};
        if(dim)inside.Children.Insert(0,new Border{Background=UI.Brush("#8C0A0F18")});
        return new Border{Child=inside,Height=height,ClipToBounds=true,CornerRadius=new(14,14,0,0),Background=PreviewCardWallpaper,IsHitTestVisible=false};
    }
    private static void Put(Canvas body,UIElement part,double x,double y){Canvas.SetLeft(part,x);Canvas.SetTop(part,y);body.Children.Add(part);}
    private static Border MotionChip(string text,double width)
    {
        var words=UI.Text(text,11.5,Brushes.White);words.FontWeight=FontWeights.SemiBold;words.TextAlignment=TextAlignment.Center;words.VerticalAlignment=VerticalAlignment.Center;
        return new Border{Width=width,Height=24,CornerRadius=new(9),Background=UI.Brush("#D914161B"),Child=words};
    }

    // The outlines are the frames on the way; the bar is the time they take.
    private static Border PaceArt(double speed,int frames)
    {
        var body=new Canvas{Width=200};
        for(int frame=frames-1;frame>=0;frame--)
        {
            double part=frame/(frames-1d),width=64+136*part,height=22+54*part;
            bool last=frame==frames-1;
            Put(body,new Path{Data=IslandGeometry.Create(width,height,10+10*part,true),Fill=last?UI.Brush("#0B0C0F"):null,
                Stroke=last?UI.Brush("#55FFFFFF"):SettingsTheme.NeutralAccent,StrokeThickness=last?1:1.5,Opacity=last?1:.45+.45*(1-part)},(200-width)/2,-1);
        }
        var bar=new Grid{Width=96,Height=6,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,Margin=new(9,0,0,0),Children=
        {
            new Border{CornerRadius=new(3),Background=UI.Brush("#26FFFFFF")},
            new Border{CornerRadius=new(3),Background=SettingsTheme.NeutralAccent,Width=96*speed/480,HorizontalAlignment=HorizontalAlignment.Left}
        }};
        var words=UI.Text(Localization.Format("{0} ms¦speed",speed),11,Brushes.White);words.FontWeight=FontWeights.SemiBold;words.HorizontalAlignment=HorizontalAlignment.Right;words.VerticalAlignment=VerticalAlignment.Center;words.Margin=new(0,0,9,0);
        Put(body,new Border{Width=172,Height=22,CornerRadius=new(9),Background=UI.Brush("#D914161B"),Child=new Grid{Children={bar,words}}},14,88);
        return MotionArt(body,124,false);
    }

    private static Border PressArt(int strength)
    {
        var body=new Canvas{Width=200};
        double scale=strength switch{0=>1,1=>.93,_=>.84},width=80*scale,height=40*scale;
        void Ring(double grow,string color)=>Put(body,new Border{Width=width+grow*2,Height=height+grow*2,CornerRadius=new(13+grow*.8),Background=UI.Brush(color)},100-width/2-grow,56-height/2-grow);
        if(strength==1)Ring(5,"#40FFFFFF");
        if(strength==2){Ring(11,"#45F2A07C");Ring(5,"#90F2A07C");}
        var words=UI.Text(Localization.Text("Pause"),13*scale,UI.Brush("#15161A"));words.FontWeight=FontWeights.Bold;words.HorizontalAlignment=HorizontalAlignment.Center;words.VerticalAlignment=VerticalAlignment.Center;
        var button=new Border{Width=width,Height=height,CornerRadius=new(13*scale),Background=UI.Brush("#F6F3EE"),Child=words};
        if(strength==0)button.Effect=new DropShadowEffect{BlurRadius=14,ShadowDepth=5,Direction=270,Opacity=.5};
        Put(body,button,100-width/2,56-height/2);
        Put(body,new Path{Data=Geometry.Parse("M0,0 L0,19.2 5.2,14.8 8.6,22 12.4,20.2 9,13.2 15.6,12.6 Z"),Fill=Brushes.White,Stroke=UI.Brush("#111111"),StrokeThickness=1.3,StrokeLineJoin=PenLineJoin.Round,
            Effect=new DropShadowEffect{BlurRadius=4,ShadowDepth=2,Direction=270,Opacity=.6}},116,62);
        return MotionArt(body,124,false);
    }

    private static Border FrameArt(int frames,string caption)
    {
        var body=new Canvas{Width=216};
        for(int frame=0;frame<frames;frame++)
        {
            double part=frame/(frames-1d);
            Put(body,new Ellipse{Width=12,Height=12,Fill=SettingsTheme.NeutralAccent,Opacity=.3+.7*part},8+190*part,58-30*(1-(1-part)*(1-part)));
        }
        Put(body,MotionChip(Localization.Text(caption),118),49,84);
        return MotionArt(body,124,true);
    }

    // ---- Preview

    private void ShowMotionStage()
    {
        if(motionStage==null)motionStage=new(app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter){Changed=MotionCaption};
        motionStage.Show(Draft);
        motionStage.Scene.Height=CardSceneHeight;
        desktopOverviewScene=motionStage.Scene;
        appearancePreviewBody.Child=motionStage.Scene;
        MotionCaption();
    }

    private void MotionCaption()
    {
        if(motionStage==null||inspectedSetting!=null)return;
        bool closing=motionStage.Closing;
        appearancePreviewName.Text=desktopOverviewTitle=Localization.Text(closing?"The island closes¦preview":"The island opens¦preview");
        appearancePreviewValue.Text=Localization.Format("{0} ms¦speed",Math.Round(closing?OpenCloseSpeed.Close(Draft):OpenCloseSpeed.Open(Draft)));
    }

    // Three moments of the real island opening, and the opening itself on request.
    private sealed class MotionStage
    {
        private const double Scale=.6;
        private readonly bool assistant,character;
        private readonly Canvas frames=new(),film=new(){Visibility=Visibility.Collapsed,IsHitTestVisible=false};
        private readonly DispatcherTimer wait=new();
        private readonly System.Diagnostics.Stopwatch clock=new();
        private Settings shown=new();
        private IslandSurface? surface;
        private FrameworkElement? small,large;
        private bool running;
        internal CardScene Scene {get;}
        internal bool Closing {get;private set;}
        internal Action? Changed {get;init;}

        internal MotionStage(bool assistant,bool character)
        {
            this.assistant=assistant;this.character=character;
            var words=new StackPanel{Orientation=Orientation.Horizontal};
            var ink=UI.Brush("#33190D");
            words.Children.Add(new Path{Data=Geometry.Parse("M0,0 L9,5.5 0,11 Z"),Fill=ink,Margin=new(0,1,8,0),VerticalAlignment=VerticalAlignment.Center});
            var caption=UI.Text(Localization.Text("Play¦motion"),13,ink);caption.FontWeight=FontWeights.SemiBold;words.Children.Add(caption);
            var play=UI.CaptionButton("Play¦motion",()=>Play(shown,false,0));play.Content=words;play.Background=SettingsTheme.NeutralAccent;play.BorderThickness=new(0);play.Padding=new(16,6,18,7);play.Tag=new CornerRadius(10);
            play.HorizontalAlignment=HorizontalAlignment.Center;play.VerticalAlignment=VerticalAlignment.Bottom;play.Margin=new(0,0,0,12);
            AutomationProperties.SetAutomationId(play,"motion-play");MayFinderAppearance.Preserve(play);
            // The card caption ("The island opens · 420 ms") sits on a dark band; the islands hang from its lower edge.
            var band=new Border{Height=46*Accessibility.TextScale,VerticalAlignment=VerticalAlignment.Top,Background=Accessibility.HighContrast?Brushes.Transparent:UI.Brush("#E60C0E12"),IsHitTestVisible=false};
            frames.Margin=film.Margin=new(0,46*Accessibility.TextScale,0,0);
            Scene=new CardScene(band,frames,film,play){Background=Brushes.Transparent};
            Scene.Stage.SizeChanged+=(_,e)=>{if(e.WidthChanged)Draw();};
            wait.Tick+=(_,_)=>{wait.Stop();Start();};
            Scene.Unloaded+=(_,_)=>Stop();
        }

        internal void Show(Settings s)
        {
            shown=s;
            if(!running)Draw();
        }

        internal void Play(Settings s,bool closing,int delay)
        {
            shown=s;Closing=closing;Changed?.Invoke();
            wait.Stop();wait.Interval=TimeSpan.FromMilliseconds(Math.Max(1,delay));wait.Start();
        }

        private (Grid Island,IslandSurface Surface,FrameworkElement Small,FrameworkElement Large) Build()
        {
            var s=PreferenceReset.CloneOf(shown);
            s.ShowDate=false;s.DockEdge="Top";if(s.Preset!="Mac"){s.AlwaysTucked=false;s.SetIslandShape("Drop");}
            ActivityVisual Wave(double width,double height,bool slender){var wave=new ActivityVisual{Width=width,Height=height,WaveOnly=true,Slender=slender};wave.Pose();return wave;}
            var face=new IslandSurface{IsHitTestVisible=false,SharedMaterial=true};
            IslandProfilePreview.ApplySurface(face,s,false,"Top");
            var closed=new IslandProfilePreview(s,false,assistant,character).Closed(s.Width,s.Height,s.PanelWidth,face.Notch,Wave);
            var hover=new IslandProfilePreview(s,true,assistant,character).Hover(s.HoverWidth,s.HoverHeight,face.Notch,true,"media",null,Wave);
            hover.HorizontalAlignment=HorizontalAlignment.Center;hover.VerticalAlignment=VerticalAlignment.Top;closed.HorizontalAlignment=HorizontalAlignment.Center;closed.VerticalAlignment=VerticalAlignment.Top;
            var body=new Grid{Children={closed,hover}};
            return(new Grid{Children={face,body},LayoutTransform=new ScaleTransform(Scale,Scale),IsHitTestVisible=false},face,closed,hover);
        }

        private Size At(double open)=>new(shown.Width+(shown.HoverWidth-shown.Width)*open,shown.Height+(shown.HoverHeight-shown.Height)*open);

        private static void Pose(IslandSurface surface,FrameworkElement small,FrameworkElement large,Size size,double open)
        {
            surface.BeginUpdate();surface.Width=surface.SurfaceWidth=size.Width;surface.Height=surface.SurfaceHeight=size.Height;surface.EndUpdate();surface.Refresh();
            var body=(Grid)small.Parent;body.Width=size.Width;body.Height=size.Height;body.Clip=surface.Contour;
            small.Opacity=Math.Clamp(1-open*2.5,0,1);large.Opacity=Math.Clamp((open-.25)/.6,0,1);
        }

        private void Draw()
        {
            double width=Scene.Stage.ActualWidth;if(width<100)return;
            frames.Children.Clear();
            // The card stretches the whole stage in the large preview; the chips and the button keep their drawn size.
            double k=1/Math.Max(1,Scene.ActualHeight/CardScene.DesignHeight);
            foreach(var button in Scene.Stage.Children.OfType<Button>())button.LayoutTransform=new ScaleTransform(k,k);
            double speed=OpenCloseSpeed.Open(shown);
            // The buttons of the card keep the right corner, so the open island stands a little further in.
            double[] centers=[width*.13,width*.4,width*.7];
            for(int index=0;index<3;index++)
            {
                double open=index/2d;var size=At(open);
                var (island,face,closed,hover)=Build();Pose(face,closed,hover,size,open);
                Put(frames,island,centers[index]-size.Width*Scale/2,0);
                var chip=MotionChip(Localization.Format("{0} ms¦speed",Math.Round(speed*open)),64);
                chip.LayoutTransform=new ScaleTransform(k,k);
                Put(frames,chip,centers[index]-32*k,size.Height*Scale+8);
                if(index==2)continue;
                double from=centers[index]+size.Width*Scale/2,to=centers[index+1]-At((index+1)/2d).Width*Scale/2,middle=(from+to)/2;
                Put(frames,new Path{Data=Geometry.Parse("M0,6 H18 M12,0 L18,6 12,12"),Stroke=SettingsTheme.NeutralAccent,StrokeThickness=2,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round},middle-9,size.Height*Scale/2-6);
            }
        }

        private void Start()
        {
            if(!Scene.IsVisible)return;
            film.Children.Clear();
            var (island,face,closed,hover)=Build();surface=face;small=closed;large=hover;
            film.Children.Add(island);film.Visibility=Visibility.Visible;frames.Visibility=Visibility.Collapsed;
            clock.Restart();
            if(!running){running=true;CompositionTarget.Rendering+=Frame;}
        }

        private void Frame(object? sender,EventArgs args)
        {
            if(surface==null||small==null||large==null){Stop();return;}
            const double before=350,hold=900;
            bool still=!Motion.Enabled||shown.ReduceMotion||shown.AnimationMs<=0;
            double open=still?1:Math.Max(1,OpenCloseSpeed.Open(shown)),close=still?1:Math.Max(1,OpenCloseSpeed.Close(shown)),time=clock.Elapsed.TotalMilliseconds-before;
            bool leaving=time>open+hold;
            if(leaving!=Closing&&time>=0){Closing=leaving;Changed?.Invoke();}
            double part=leaving?1-Ease((time-open-hold)/close):Ease(time/open);
            var size=At(part);Pose(surface,small,large,size,part);
            Canvas.SetLeft((FrameworkElement)film.Children[0],(Scene.Stage.ActualWidth-size.Width*Scale)/2);
            if(time>open+hold+close+before)Stop();
        }
        private static double Ease(double part){part=Math.Clamp(part,0,1);return 1-Math.Pow(1-part,3);}

        private void Stop()
        {
            wait.Stop();
            if(!running)return;
            running=false;CompositionTarget.Rendering-=Frame;clock.Stop();
            film.Visibility=Visibility.Collapsed;film.Children.Clear();frames.Visibility=Visibility.Visible;surface=null;small=large=null;
            Closing=false;Draw();Changed?.Invoke();
        }
    }
}

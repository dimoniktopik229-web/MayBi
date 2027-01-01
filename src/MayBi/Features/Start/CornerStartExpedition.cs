using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// Spark leaves the corner drop ledge for a finite expedition. This window
// never owns focus or input, and only exists for the finite expedition.
internal sealed class StartExpeditionWindow : Window
{
    private readonly StartExpeditionDrawing drawing=new();
    private IntPtr handle;
    internal StartExpeditionWindow()
    {
        Title=Localization.Text("Spark");Width=Height=96;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true;Background=Brushes.Transparent;ShowActivated=false;
        ShowInTaskbar=false;Topmost=true;IsHitTestVisible=false;Content=drawing;
        SourceInitialized+=(_,_)=>
        {
            handle=new WindowInteropHelper(this).Handle;
            Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)|0x08000000|0x20|0x80);
            HwndSource.FromHwnd(handle)?.AddHook((IntPtr h,int m,IntPtr w,IntPtr l,ref bool done)=>
            {if(m==0x84){done=true;return new(-1);}if(m==0x21){done=true;return new(3);}return IntPtr.Zero;});
        };
    }
    internal void Place(StartExpeditionSample sample,double scale,double phase,double direction,int scene,Point firstGrip,Point secondGrip)
    {
        var center=sample.Center;
        drawing.ShowFrame(sample,scale,phase,direction,scene,firstGrip,secondGrip);
        if(!IsVisible)Show();
        Native.SetWindowPos(handle,new IntPtr(-1),(int)Math.Round(center.X-48*scale),(int)Math.Round(center.Y-48*scale),(int)Math.Ceiling(96*scale),(int)Math.Ceiling(96*scale),0x10);
    }
}

internal sealed class StartExpeditionDrawing:FrameworkElement
{
    private double Phase,Direction;
    private int Scene;
    private StartExpeditionSample Sample;
    private Point FirstGrip,SecondGrip;

    internal void ShowFrame(StartExpeditionSample sample,double scale,double phase,double direction,int scene,Point firstGrip,Point secondGrip)
    {
        Point center=sample.Center;
        Phase=phase;
        Direction=direction;
        Scene=scene;
        Sample=sample;
        FirstGrip=new Point()+((firstGrip-center)/scale)+new Vector(48,48);
        SecondGrip=new Point()+((secondGrip-center)/scale)+new Vector(48,48);
        InvalidateVisual();
    }
    private static readonly System.Collections.Generic.Dictionary<string,ImageSource> images=LoadImages();
    private static System.Collections.Generic.Dictionary<string,ImageSource> LoadImages()
    {
        var result=new System.Collections.Generic.Dictionary<string,ImageSource>();
        foreach(string name in new[]{"body","faceplate","antenna","left-foot","right-foot","arm-broad"})
        {
            var image=new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/Spark/"+name+".png"));image.Freeze();result.Add(name,image);
        }
        return result;
    }
    private static void Layer(DrawingContext dc,string name,Rect rect,double angle,double x,double y)
    {dc.PushTransform(new RotateTransform(angle,x,y));dc.DrawImage(images[name],rect);dc.Pop();}
    private static readonly Brush screenInk=UI.Brush("#151618"),amberInk=UI.Brush("#FFC86F");
    private static readonly Brush soleShadow=new SolidColorBrush(Color.FromArgb(86,0,0,0));
    private static readonly Pen armHousing=new(UI.Brush("#24262A"),5),armJoint=new(UI.Brush("#777675"),1.5);

    private static void DrawLedgeArm(DrawingContext dc,Point shoulder,Point target,double grip,double direction)
    {
        Point hanging=shoulder+new Vector(direction*9,14);
        Point hand=hanging+(target-hanging)*Math.Clamp((grip-.1)/.7,0,1);
        Point elbow=new(shoulder.X+direction*(8+grip*5),(shoulder.Y+hand.Y)/2+5);
        dc.DrawLine(armHousing,shoulder,elbow);dc.DrawLine(armHousing,elbow,hand);
        dc.DrawLine(armJoint,shoulder,elbow);dc.DrawLine(armJoint,elbow,hand);
        Layer(dc,"arm-broad",new Rect(hand.X-4,hand.Y-5,8,9),-direction*65*grip,hand.X,hand.Y);
        if(grip>.65)dc.DrawRectangle(amberInk,null,new Rect(hand.X-1.2,hand.Y-1.2,2.4,2.4));
    }

    protected override void OnRender(DrawingContext dc)
    {
        double p=Phase,walk=Sample.Walk;
        double grip=Sample.Grip,curious=Sample.Curiosity;
        dc.PushOpacity(Math.Min(1,Math.Min(p/.035,(1-p)/.035)));
        double landing=Sample.Squash;
        if(Scene<StartExpeditionChoreography.LongCount&&p>.16&&p<.91)
        {
            dc.PushOpacity(Math.Clamp(1+landing*1.4,.15,1));
            dc.DrawEllipse(soleShadow,null,new Point(48,92.5),21,3);
            dc.Pop();
        }
        dc.PushTransform(new TranslateTransform(0,-Math.Abs(walk)*2+landing*3));
        dc.PushTransform(new ScaleTransform(1+landing*.06,1-landing*.06,48,88));
        dc.PushTransform(new RotateTransform(curious*Direction*13,48,48));
        dc.PushTransform(new ScaleTransform(.96,.96));
        Layer(dc,"left-foot",new(30.6,82.7,17.9,13.7),walk*13,40,83);
        Layer(dc,"right-foot",new(48.8,82.7,19.1,13.7),-walk*13,60,83);
        bool atLedge=grip>.07&&(p<.11||p>.93||Scene>=StartExpeditionChoreography.LongCount);
        if(!atLedge)
        {
            dc.PushTransform(new ScaleTransform(-1,1,50,0));
            Layer(dc,"arm-broad",new(64.5,71.4,12.8,15.3),grip*110-walk*15,68,74);dc.Pop();
            if(Sample.Prop!=1)Layer(dc,"arm-broad",new(64.5,71.4,12.8,15.3),-grip*110+walk*15,68,74);
        }
        dc.DrawImage(images["body"],new(29.6,70,40.1,13.3));
        dc.DrawImage(images["faceplate"],new(19.8,21,59.9,49.5));
        Layer(dc,"antenna",new(18,5.7,14.9,15.7),curious*12,30,21);
        dc.DrawRoundedRectangle(Accessibility.HighContrast?SystemColors.WindowBrush:screenInk,null,new(33,34.7,34,26.6),5,5);
        var amber=Accessibility.HighContrast?SystemColors.WindowTextBrush:amberInk;
        for(int i=0;i<2;i++)dc.DrawRoundedRectangle(amber,null,new Rect(43.4+i*10+Sample.Look*3,44.7,3.2,i==0?5.6:5.6+curious*2),.5,.5);
        dc.DrawRectangle(amber,null,new(49,54,2,1.1));
        if(Sample.Prop==1)
        {
            // CRT glass taps and a tiny antenna transmission: addressed to the viewer.
            double signal=(Math.Sin(p*Math.PI*28)+1)/2;
            dc.PushOpacity(.3+.5*signal);dc.DrawEllipse(null,new Pen(amber,1.2),new(28,10),5+signal*5,4+signal*4);dc.Pop();
            if(p>.36&&p<.69)
            {
                double tapProgress=p>=.503?(p-.503)/.088:(p-.405)/.083;
                if(tapProgress>=0&&tapProgress<1)
                {
                    dc.PushOpacity((1-tapProgress)*.8);
                    dc.DrawEllipse(null,new Pen(amber,1.2),new(75,38),6+tapProgress*16,4+tapProgress*11);
                    dc.Pop();
                }
                var handY=61-19*grip;
                Layer(dc,"arm-broad",new(66,handY,12,20),-21+25*grip,71,handY+14);
            }
        }
        if(Sample.Prop==2)
        {
            // A runaway amber pixel; its orbit contracts into Spark's palm.
            double chase=Math.Clamp((p-.2)/.55,0,1),radius=22*(1-chase);
            double x=72+Math.Sin(p*32)*radius,y=70+Math.Cos(p*25)*radius;
            dc.PushOpacity(.18);dc.DrawEllipse(amber,null,new(x+2,y+2),8,8);dc.Pop();dc.DrawRectangle(amber,null,new(x,y,4,4));
        }
        if(Sample.Prop==3)
        {
            dc.DrawRoundedRectangle(amber,null,new(70,72,8,5),1,1);
            var beam=new StreamGeometry();using(var context=beam.Open()){context.BeginFigure(new(78,74),true,true);context.LineTo(new(96,64),true,false);context.LineTo(new(96,85),true,false);}
            dc.PushOpacity(.18);dc.DrawGeometry(amber,null,beam);dc.Pop();
        }
        dc.Pop();dc.Pop();dc.Pop();dc.Pop();
        if(atLedge)
        {
            // The wrists are pinned to the real ledge during the hold.
            // Only the shoulders follow the body as it loads the jump.
            Matrix body=Matrix.Identity;
            body.Scale(.96,.96);body.RotateAt(curious*Direction*13,48,48);
            body.ScaleAt(1+landing*.06,1-landing*.06,48,88);body.Translate(0,-Math.Abs(walk)*2+landing*3);
            DrawLedgeArm(dc,body.Transform(new Point(34,74)),FirstGrip,grip,-1);
            DrawLedgeArm(dc,body.Transform(new Point(66,74)),SecondGrip,grip,1);
        }
        dc.Pop();
    }
}

internal sealed partial class CornerStartWindow
{
    private StartExpeditionWindow? expedition;
    private StartSparkRimWindow? rimExpedition;
    private bool nextSparkTumble;
    private Window? expeditionDim;
    private IntPtr expeditionDimHandle;
    private RadialGradientBrush? expeditionSpotlight;
    private System.Windows.Shapes.Path? expeditionShadow;
    private DispatcherTimer? expeditionTimer;
    private long expeditionStarted,nextExpedition,nextShortExpedition;
    private int expeditionScene,nextExpeditionScene,nextShortExpeditionScene;
    private bool expeditionSeenIdle,shortExpeditionSeenIdle;
    private double expeditionFaceBlend;
    private Point expeditionHome,expeditionFloor,expeditionVisit,expeditionSurvey,expeditionGripLeft,expeditionGripRight;
    private bool ExpeditionSafe=>
        !app.WindowsSessionLocked&&!app.GameForegroundPaused&&!disposed&&!opened&&!trigger.IsMouseOver&&Progress<.001&&IsVisible&&environmentVisible==true&&
        Motion.Enabled&&spark!=null&&ExpeditionEnabled(app.Settings)&&
        workArea.Width>=340*positionScale&&workArea.Height>=250*positionScale&&
        !(app.PowerTimer.Due is DateTimeOffset due&&due-DateTimeOffset.UtcNow<=TimeSpan.FromSeconds(30))&&
        !visibilityCoordinator.Current.FullscreenManaged&&!visibilityCoordinator.Current.GameOn(screen)&&!visibilityCoordinator.Current.Covers(screen,true,false);
    internal static bool ExpeditionEnabled(Settings settings)=>
        settings.StartMenuEnabled&&settings.StartMenuPlayful&&settings.StartMenuIconStyle==CornerStartIcon.SparkStyle;
    private void ExpeditionTick()
    {
        if(diagnostic)return;
        double idle=PetIdleInput.Seconds();
        if(idle<2)expeditionSeenIdle=shortExpeditionSeenIdle=false;
        if(ExpeditionActive){if(!ExpeditionSafe||ExpeditionInputResumed(idle))StopExpedition();return;}
        if(!ExpeditionSafe)return;
        long now=Environment.TickCount64;
        if(idle>=900&&!expeditionSeenIdle&&now>=nextExpedition)
        {expeditionSeenIdle=true;nextExpedition=now+45*60*1000;expeditionScene=nextExpeditionScene++%StartExpeditionChoreography.LongCount;}
        else if(idle>=360&&idle<720&&!shortExpeditionSeenIdle&&now>=nextShortExpedition)
        {shortExpeditionSeenIdle=true;nextShortExpedition=now+20*60*1000;expeditionScene=StartExpeditionChoreography.LongCount+nextShortExpeditionScene++%StartExpeditionChoreography.ShortCount;}
        else return;
        var frame=expeditionScene==0&&!visibilityCoordinator.Current.Maximized&&visibilityCoordinator.Current.Monitor==screen.DeviceName?visibilityCoordinator.Current.Frame:Rect.Empty;
        BeginExpedition(frame,expeditionScene==0?FindSecondWindow():Rect.Empty);
    }
    private Rect FindSecondWindow()
    {
        Rect found=Rect.Empty;int count=0;
        ExpeditionEnum((window,_)=>
        {
            if(++count>256)return false;
            if(window==visibilityCoordinator.Current.RuleWindow||!Native.IsExternalWindow(window)||!Native.GetWindowRect(window,out var rect))return true;
            if(ExpeditionCloaked(window,14,out int cloaked,4)!=0||cloaked!=0)return true;
            var frame=new Rect(rect.Left,rect.Top,Math.Max(0,rect.Right-rect.Left),Math.Max(0,rect.Bottom-rect.Top));
            if(frame.Width<160||frame.Height<100||!workArea.IntersectsWith(frame))return true;
            var foreground=visibilityCoordinator.Current.Frame;
            var edge=new Point(CornerStartLayout.Left(app.Settings.StartMenuCorner)?frame.Left+8:frame.Right-8,frame.Bottom-8);
            if(visibilityCoordinator.Current.Monitor==screen.DeviceName&&!foreground.IsEmpty&&foreground.Contains(edge))return true;
            found=frame;return false;
        },IntPtr.Zero);return found;
    }
    private delegate bool ExpeditionEnumCallback(IntPtr window,IntPtr state);
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="EnumWindows")]private static extern bool ExpeditionEnum(ExpeditionEnumCallback callback,IntPtr state);
    [System.Runtime.InteropServices.DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]private static extern int ExpeditionCloaked(IntPtr window,int attribute,out int value,int size);
    private void BeginExpedition(Rect target,Rect second=default,bool diagnosticRim=false,SparkLanding variant=SparkLanding.Tumble)
    {
        StopExpedition();
        bool left=CornerStartLayout.Left(app.Settings.StartMenuCorner),top=CornerStartLayout.Top(app.Settings.StartMenuCorner);
        expeditionHome=new(left?workArea.Left+30*positionScale:workArea.Right-30*positionScale,top?workArea.Top+30*positionScale:workArea.Bottom-30*positionScale);
        var grip=StartExpeditionChoreography.LedgeGrip(app.Settings.StartMenuCorner);
        Point ledgeOrigin=expeditionHome-new Vector(30*positionScale,30*positionScale);
        expeditionGripLeft=ledgeOrigin+(Vector)grip.Left*positionScale;
        expeditionGripRight=ledgeOrigin+(Vector)grip.Right*positionScale;
        double inset=52*positionScale;
        double ClampX(double x)=>Math.Clamp(x,workArea.Left+inset,workArea.Right-inset);
        double ClampY(double y)=>Math.Clamp(y,workArea.Top+inset,workArea.Bottom-inset);
        expeditionFloor=new(ClampX(expeditionHome.X+(left?95:-95)*positionScale),ClampY(expeditionHome.Y+(top?150:-90)*positionScale));
        expeditionVisit=target.IsEmpty?new(ClampX(workArea.Left+workArea.Width*.45),expeditionFloor.Y):new(ClampX(left?target.Left+29*positionScale:target.Right-29*positionScale),ClampY(target.Bottom-42*positionScale));
        expeditionSurvey=second.IsEmpty||second.Width<=0?new(ClampX(expeditionVisit.X+(left?100:-100)*positionScale),ClampY(expeditionVisit.Y-45*positionScale)):new(ClampX(left?second.Left+29*positionScale:second.Right-29*positionScale),ClampY(second.Bottom-42*positionScale));
        // Keep the stroll within a local stage even on very wide/high-DPI displays.
        double LocalX(double x)=>Math.Clamp(x,Math.Max(workArea.Left+inset,expeditionFloor.X-320*positionScale),Math.Min(workArea.Right-inset,expeditionFloor.X+320*positionScale));
        double LocalY(double y)=>Math.Clamp(y,Math.Max(workArea.Top+inset,expeditionFloor.Y-205*positionScale),Math.Min(workArea.Bottom-inset,expeditionFloor.Y+205*positionScale));
        expeditionVisit=new(LocalX(expeditionVisit.X),LocalY(expeditionVisit.Y));expeditionSurvey=new(LocalX(expeditionSurvey.X),LocalY(expeditionSurvey.Y));
        if(expeditionScene==2&&(!diagnostic||diagnosticRim))
        {
            var landing=diagnosticRim?variant:nextSparkTumble?SparkLanding.Tumble:SparkLanding.Clean;
            if(!diagnosticRim)nextSparkTumble=!nextSparkTumble;
            rimExpedition=new();rimExpedition.Place(workArea,positionScale,!left,top,landing);
        }
        else expedition=new();
        faceHost.Opacity=0;trigger.IsHitTestVisible=true;
        expeditionStarted=Environment.TickCount64;DrawExpedition(0);
        if(diagnostic)return;
        expeditionTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(rimExpedition!=null?33:40)};
        expeditionTimer.Tick+=AdvanceExpedition;expeditionTimer.Start();
    }
    private void AdvanceExpedition(object? sender,EventArgs args)
    {
        if(!ExpeditionSafe||ExpeditionInputResumed(PetIdleInput.Seconds())){StopExpedition();return;}
        double duration=rimExpedition!=null?rimExpedition.Duration*1000:StartExpeditionChoreography.DurationMilliseconds(expeditionScene);
        double p=(Environment.TickCount64-expeditionStarted)/duration;
        if(p>=1){StopExpedition();return;}DrawExpedition(p);
    }
    private void DrawExpedition(double p)
    {
        if(rimExpedition!=null)
        {
            expeditionFaceBlend=StartSparkRimWindow.Fade(p*rimExpedition.Duration,rimExpedition.Duration);
            faceHost.Opacity=1-expeditionFaceBlend;
            rimExpedition.ShowFrame(p,!CornerStartLayout.Left(app.Settings.StartMenuCorner));
            return;
        }
        expeditionFaceBlend=Math.Clamp(Math.Min(p/.035,(1-p)/.035),0,1);faceHost.Opacity=1-expeditionFaceBlend;
        var sample=StartExpeditionChoreography.Sample(expeditionScene,p,expeditionHome,expeditionFloor,expeditionVisit,expeditionSurvey,positionScale);
        DrawExpeditionDim(p,sample);
        expedition?.Place(sample,positionScale,p,expeditionVisit.X>=expeditionHome.X?1:-1,expeditionScene,expeditionGripLeft,expeditionGripRight);
    }
    private void DrawExpeditionDim(double progress,StartExpeditionSample sample)
    {
        if(expeditionScene!=3||progress<=.27||progress>=.78)
        {expeditionDim?.Close();expeditionDim=null;expeditionDimHandle=IntPtr.Zero;expeditionSpotlight=null;expeditionShadow=null;return;}
        if(expeditionDim==null)
        {
            expeditionSpotlight=new RadialGradientBrush
            {
                MappingMode=BrushMappingMode.Absolute,RadiusX=165,RadiusY=130,
                GradientStops=new GradientStopCollection{new(Colors.Transparent,0),new(Color.FromArgb(15,0,0,0),.3),new(Colors.Black,1)}
            };
            var stage=new System.Windows.Controls.Canvas();
            var silhouette=new GeometryGroup();silhouette.Children.Add(new RectangleGeometry(new Rect(-28,-45,56,43),9,9));
            silhouette.Children.Add(new RectangleGeometry(new Rect(-18,-5,36,24),4,4));
            silhouette.Children.Add(new RectangleGeometry(new Rect(-19,15,12,15),3,3));silhouette.Children.Add(new RectangleGeometry(new Rect(7,15,12,15),3,3));
            expeditionShadow=new System.Windows.Shapes.Path{Data=silhouette,Fill=Brushes.Black,Opacity=.75,IsHitTestVisible=false};stage.Children.Add(expeditionShadow);
            expeditionDim=new Window
            {
                Title=Localization.Text("Spark"),WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                AllowsTransparency=true,Background=expeditionSpotlight,Content=stage,ShowActivated=false,ShowInTaskbar=false,
                Topmost=true,IsHitTestVisible=false,Opacity=0,Width=workArea.Width/positionScale,Height=workArea.Height/positionScale
            };
            expeditionDim.SourceInitialized+=(_,_)=>
            {
                expeditionDimHandle=new WindowInteropHelper(expeditionDim).Handle;
                Native.SetWindowLong(expeditionDimHandle,-20,Native.GetWindowLong(expeditionDimHandle,-20)|0x08000000|0x20|0x80);
                HwndSource.FromHwnd(expeditionDimHandle)?.AddHook((IntPtr h,int m,IntPtr w,IntPtr l,ref bool handled)=>
                {if(m==0x84){handled=true;return new(-1);}if(m==0x21){handled=true;return new(3);}return IntPtr.Zero;});
            };
            expeditionDim.Show();
            Native.SetWindowPos(expeditionDimHandle,new IntPtr(-1),(int)workArea.Left,(int)workArea.Top,(int)workArea.Width,(int)workArea.Height,0x10);
        }
        double fade=Math.Clamp(Math.Min((progress-.27)/.07,(.78-progress)/.07),0,1);
        double x=(sample.Center.X-workArea.Left)/positionScale,y=(sample.Center.Y-workArea.Top)/positionScale;
        double direction=Math.Abs(sample.Look)>.1?sample.Look:1;
        if(expeditionSpotlight!=null){expeditionSpotlight.Center=new(x+direction*135,y+30);expeditionSpotlight.GradientOrigin=new(x+direction*110,y+22);}
        if(expeditionShadow!=null)expeditionShadow.RenderTransform=new TransformGroup{Children=new TransformCollection{new ScaleTransform(1.3,.65),new TranslateTransform(x-direction*62,y+48)}};
        expeditionDim.Opacity=.20*fade;
    }
    private void StopExpedition()
    {
        if(!ExpeditionActive&&expeditionTimer==null&&expeditionDim==null)return;
        expeditionTimer?.Stop();if(expeditionTimer!=null)expeditionTimer.Tick-=AdvanceExpedition;expeditionTimer=null;
        expeditionDim?.Close();expeditionDim=null;expeditionDimHandle=IntPtr.Zero;expeditionSpotlight=null;expeditionShadow=null;
        expedition?.Close();expedition=null;rimExpedition?.Close();rimExpedition=null;expeditionFaceBlend=0;skin.Opacity=1;trigger.IsHitTestVisible=!opened;Paint();
    }
    // Synthetic caller supplies a fake window frame; no desktop/window enumeration.
    internal void DiagnosticExpedition(double progress,Rect syntheticWindow,Rect second=default,int scene=0)
    {
        if(!diagnostic)throw new InvalidOperationException("An isolated diagnostic window is required.");
        if(progress<0){StopExpedition();return;}expeditionScene=Math.Clamp(scene,0,StartExpeditionChoreography.LongCount+StartExpeditionChoreography.ShortCount-1);if(expedition==null)BeginExpedition(syntheticWindow,second);DrawExpedition(Math.Clamp(progress,0,1));
    }
    private bool ExpeditionInputResumed(double idleSeconds)=>idleSeconds<(expeditionScene>=StartExpeditionChoreography.LongCount?360:900);
    internal void DiagnosticExpeditionInput(double idleSeconds)
    {
        if(!diagnostic)throw new InvalidOperationException("An isolated diagnostic window is required.");
        if(ExpeditionActive&&ExpeditionInputResumed(idleSeconds))StopExpedition();
    }
    internal StartSparkRimWindow DiagnosticRimFrame(double progress,SparkLanding variant=SparkLanding.Tumble)
    {
        if(!diagnostic)throw new InvalidOperationException("An isolated diagnostic window is required.");
        expeditionScene=2;
        if(rimExpedition==null)BeginExpedition(Rect.Empty,diagnosticRim:true,variant:variant);
        DrawExpedition(progress);
        return rimExpedition!;
    }
    internal bool ExpeditionActive=>expedition!=null||rimExpedition!=null;
    internal Window? ExpeditionSurface=>expedition;
    internal Window? ExpeditionDimSurface=>expeditionDim;
    internal Rect ExpeditionWorkArea=>workArea;
    internal Point ExpeditionHome=>expeditionHome;
}

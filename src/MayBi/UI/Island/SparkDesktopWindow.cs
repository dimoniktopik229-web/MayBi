using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// Spark as she appears outside the island: the full character with a soft
// shadow under her feet, squashed and tilted around the feet. The window and the
// CI snapshots draw this same figure.
internal sealed class SparkDesktopFigure:Canvas
{
    internal const double WidthDip=120,HeightDip=118,SparkDip=72,FeetX=60,FeetY=112;
    internal readonly AssistantOrb Spark=new(){Character="Spark",Presentation=PetPresentation.FullCharacter,TrackPointerLocally=false,PreviewMode=true,Width=SparkDip,Height=SparkDip,IsHitTestVisible=false};
    internal readonly Ellipse Body=new(){Width=52,Height=64,Fill=new SolidColorBrush(Color.FromArgb(1,0,0,0)),Cursor=Cursors.Hand};
    private readonly ScaleTransform squash=new();
    private readonly RotateTransform tilt=new();
    private readonly ScaleTransform shadowWidth=new(1,1,21,4.5);
    private readonly Ellipse shadow=new(){Width=42,Height=9,IsHitTestVisible=false,Fill=new RadialGradientBrush(Color.FromArgb(80,0,0,0),Colors.Transparent)};

    internal SparkDesktopFigure()
    {
        Width=WidthDip;Height=HeightDip;
        SetLeft(shadow,FeetX-shadow.Width/2);SetTop(shadow,FeetY-shadow.Height/2);shadow.RenderTransform=shadowWidth;Children.Add(shadow);
        // The orb draws her feet at about 96% of its height.
        SetLeft(Spark,FeetX-SparkDip/2);SetTop(Spark,FeetY-SparkDip*.963);Children.Add(Spark);
        Spark.RenderTransformOrigin=new Point(.5,.963);Spark.RenderTransform=new TransformGroup{Children={squash,tilt}};
        // Only her body takes clicks; the transparent margin lets the cursor through.
        SetLeft(Body,FeetX-Body.Width/2);SetTop(Body,FeetY-Body.Height-2);Children.Add(Body);
    }

    internal void Pose(double scaleX,double scaleY,double angle,double shadowStrength)
    {
        squash.ScaleX=scaleX;squash.ScaleY=scaleY;tilt.Angle=angle;
        shadow.Opacity=Math.Clamp(shadowStrength,0,1);shadowWidth.ScaleX=.5+.5*shadow.Opacity;
    }
}

// The small window that carries Spark around the desktop. It never takes focus
// and stays out of Alt+Tab. A click pokes her and a double click sends her home.
internal sealed class SparkDesktopWindow:Window
{
    private readonly SparkDesktopFigure figure=new();
    private IntPtr handle;
    private int placedX=int.MinValue,placedY=int.MinValue;
    internal event Action? Poked,SentHome;
    internal AssistantOrb Spark=>figure.Spark;

    internal SparkDesktopWindow()
    {
        Title="MayBi Spark";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
        Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;Focusable=false;
        WindowStartupLocation=WindowStartupLocation.Manual;Left=-32000;Top=-32000;
        Width=SparkDesktopFigure.WidthDip;Height=SparkDesktopFigure.HeightDip;Content=figure;
        figure.Body.MouseLeftButtonDown+=(_,e)=>
        {
            e.Handled=true;
            if(e.ClickCount>=2){Spark.Press(false);SentHome?.Invoke();return;}
            Spark.Press(true);
        };
        figure.Body.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;if(Spark.Pressed){Spark.Press(false);Poked?.Invoke();}};
        figure.Body.MouseLeave+=(_,_)=>{if(Spark.Pressed)Spark.Press(false);};
        SourceInitialized+=(_,_)=>
        {
            handle=new WindowInteropHelper(this).Handle;
            // Never activated, absent from Alt+Tab; layered by AllowsTransparency.
            Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)|0x08000000|0x80);
        };
    }

    internal void Pose(double scaleX,double scaleY,double angle,double shadowStrength)=>figure.Pose(scaleX,scaleY,angle,shadowStrength);

    // Puts Spark's feet on a point in physical screen pixels.
    internal void PlaceFeet(Point feet,double scale)
    {
        if(handle==IntPtr.Zero)return;
        int x=(int)Math.Round(feet.X-SparkDesktopFigure.FeetX*scale),y=(int)Math.Round(feet.Y-SparkDesktopFigure.FeetY*scale);
        if(x==placedX&&y==placedY)return;
        placedX=x;placedY=y;
        // Topmost again on each move, so a window brought forward never hides her.
        Native.SetWindowPos(handle,new IntPtr(-1),x,y,0,0,0x0001|0x0010);
    }

    internal void ShowAt(Point feet,double scale)
    {
        if(!IsVisible){Show();placedX=placedY=int.MinValue;}
        PlaceFeet(feet,scale);
    }

    internal void Put()
    {
        if(Spark.Pressed)Spark.Press(false);
        Spark.StopCountdownGesture();
        if(IsVisible)Hide();
        placedX=placedY=int.MinValue;
    }
}

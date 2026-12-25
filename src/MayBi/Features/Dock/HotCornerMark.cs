using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Drawing=System.Drawing;

namespace MayBi;

// How a corner answers (approved mockup wn-corner): a glow that gathers while the pointer waits and flashes when the
// action runs, or a wave that leaves the corner. The window never takes the pointer or the focus.
internal sealed class HotCornerMark:HotCornerAnswer
{
    internal const double Reach=170;
    private static readonly DependencyProperty HoldProperty=Register("Hold"),FlashProperty=Register("Flash"),WaveProperty=Register("Wave"),LeaveProperty=Register("Leave");
    private static DependencyProperty Register(string name)=>DependencyProperty.Register(name,typeof(double),typeof(HotCornerMark),new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
    private readonly HotCorner corner;private readonly bool wave;private readonly Color color;
    internal HotCornerMark(HotCorner corner,bool wave,Color color){this.corner=corner;this.wave=wave;this.color=color;Width=Reach;Height=HotCornerPolicy.Side(corner)?2*Reach:Reach;IsHitTestVisible=false;}
    private double Value(DependencyProperty property)=>(double)GetValue(property);
    internal override void Hold(int milliseconds)=>Run(HoldProperty,1,Math.Max(120,milliseconds),new CubicEase{EasingMode=EasingMode.EaseOut});
    internal override void Fire(Action done)
    {
        if(wave)Run(WaveProperty,1,620,new CubicEase{EasingMode=EasingMode.EaseOut},done);
        else{Run(FlashProperty,1,150,new QuadraticEase{EasingMode=EasingMode.EaseOut},()=>Run(LeaveProperty,1,380,new QuadraticEase{EasingMode=EasingMode.EaseInOut},done));}
    }
    internal override void Leave(Action done)=>Run(LeaveProperty,1,180,new QuadraticEase{EasingMode=EasingMode.EaseOut},done);
    private void Run(DependencyProperty property,double to,int milliseconds,IEasingFunction ease,Action? done=null)
    {
        if(!Motion.Enabled){SetValue(property,to);done?.Invoke();return;}
        var animation=new DoubleAnimation(to,TimeSpan.FromMilliseconds(milliseconds)){EasingFunction=ease};
        if(done!=null)animation.Completed+=(_,_)=>done();
        BeginAnimation(property,animation);
    }
    internal void DiagnosticSet(double hold,double flash,double waveAt){SetValue(HoldProperty,hold);SetValue(FlashProperty,flash);SetValue(WaveProperty,waveAt);}
    protected override void OnRender(DrawingContext d)
    {
        var at=new Point(corner is HotCorner.TopRight or HotCorner.BottomRight or HotCorner.RightMiddle?ActualWidth:0,HotCornerPolicy.Side(corner)?ActualHeight/2:corner is HotCorner.BottomLeft or HotCorner.BottomRight?ActualHeight:0);
        double leave=1-Value(LeaveProperty);if(leave<=0)return;
        Color Fade(double alpha)=>Color.FromArgb((byte)Math.Round(255*Math.Clamp(alpha*leave,0,1)),color.R,color.G,color.B);
        d.PushClip(new RectangleGeometry(new Rect(RenderSize)));
        double hold=Value(HoldProperty),flash=Value(FlashProperty);
        // The mockup: 58 px at rest, 90 px and almost solid for the chosen corner; the glow is gone at 72 % of its box.
        double box=(wave?34:40+18*hold)+(wave?0:50*flash),strength=(wave?.5:.2+.46*hold)+(wave?0:.29*flash);
        if(hold>0||flash>0)
        {
            double radius=box*Math.Sqrt(2);
            var glow=new RadialGradientBrush{MappingMode=BrushMappingMode.Absolute,Center=at,GradientOrigin=at,RadiusX=radius,RadiusY=radius};
            glow.GradientStops.Add(new(Fade(strength),0));glow.GradientStops.Add(new(Fade(strength*.42),.34));glow.GradientStops.Add(new(Fade(0),.72));
            d.DrawEllipse(glow,null,at,radius,radius);
        }
        double run=Value(WaveProperty);
        if(run>0)for(int ring=0;ring<2;ring++)
        {
            double part=Math.Clamp((run-ring*.16)/(1-ring*.16),0,1);if(part<=0)continue;
            double radius=8+(Reach-26)*part;
            d.DrawEllipse(null,new Pen(new SolidColorBrush(Fade((ring==0?.95:.5)*(1-part))),2+9*(1-part)),at,radius,radius);
        }
        d.Pop();
    }

    // The pixels a mark of this size takes at its corner or at the middle of its edge.
    internal static Drawing.Rectangle Place(HotCorner corner,Drawing.Rectangle screen,Size size,double scale)
    {
        int width=(int)Math.Ceiling(size.Width*scale),height=(int)Math.Ceiling(size.Height*scale);
        bool right=corner is HotCorner.TopRight or HotCorner.BottomRight or HotCorner.RightMiddle,bottom=corner is HotCorner.BottomLeft or HotCorner.BottomRight;
        return new(right?screen.Right-width:screen.X,HotCornerPolicy.Side(corner)?screen.Y+(screen.Height-height)/2:bottom?screen.Bottom-height:screen.Y,width,height);
    }
    internal static Window Window(HotCorner corner,Drawing.Rectangle screen,FrameworkElement content,Size size,bool clickable)
    {
        var window=new StableWindow{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=clickable?new SolidColorBrush(Color.FromArgb(1,0,0,0)):Brushes.Transparent,
            ShowInTaskbar=false,ShowActivated=false,Topmost=true,Focusable=false,IsHitTestVisible=clickable,Title="MayBi",WindowStartupLocation=WindowStartupLocation.Manual,
            Left=screen.X,Top=screen.Y,Width=size.Width,Height=size.Height,Content=content};
        window.SourceInitialized+=(_,_)=>
        {
            var handle=new WindowInteropHelper(window).Handle;
            Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)|(clickable?0:0x20)|0x80|0x08000000);
            double scale=Native.Scale(System.Windows.Forms.Screen.FromPoint(new(screen.X+screen.Width/2,screen.Y+screen.Height/2)));
            var place=Place(corner,screen,size,clickable?1:scale);
            SetWindowPos(handle,new IntPtr(-1),place.X,place.Y,place.Width,place.Height,0x0010);
        };
        return window;
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]private static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
}

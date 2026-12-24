using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace MayBi;

// The name over the icon (approved mockup dk-move): one capsule for the whole
// dock that glides from icon to icon and changes its width on the way. The
// pointer passes through it.
internal sealed partial class MayDockWindow
{
    private const double NameHeight=26,NameRoom=14,NameRise=5,NameGlideMs=300;
    private readonly ConditionalWeakTable<Button,string> names=new();
    private NameCapsule? nameCapsule;
    private Button? namedButton;
    private readonly DispatcherTimer nameDelay=new(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(60)};
    private bool nameDelayShows;

    internal string? DiagnosticName=>coordinator.Fixture&&nameCapsule?.Shown==true?nameCapsule.Text:null;
    internal FrameworkElement? DiagnosticNameVisual=>coordinator.Fixture?nameCapsule?.Visual:null;
    internal void DiagnosticShowName(Button button)
    {
        if(!coordinator.Fixture)throw new InvalidOperationException();
        PresentName(button);
    }
    internal void DiagnosticHideName(){if(coordinator.Fixture)HideName(true);}

    private void WireName(Button button)
    {
        button.MouseEnter+=(_,_)=>
        {
            nameDelay.Stop();
            if(nameCapsule?.Shown==true){PresentName(button);return;}
            namedButton=button;nameDelayShows=true;nameDelay.Start();
        };
        button.MouseLeave+=(_,_)=>
        {
            if(!ReferenceEquals(namedButton,button))return;
            // A gap of a few pixels between two icons must not blink the name.
            nameDelay.Stop();nameDelayShows=false;nameDelay.Start();
        };
    }
    private void NameDelayElapsed(object? sender,EventArgs e)
    {
        nameDelay.Stop();
        if(nameDelayShows&&namedButton is {IsMouseOver:true} button)PresentName(button);
        else if(namedButton?.IsMouseOver!=true)HideName(false);
    }
    private void PresentName(Button button)
    {
        if(!IsVisible||Dragging||dragOver||openMenu?.IsOpen==true||windowPreview?.IsVisible==true&&ReferenceEquals(previewTile?.Root,button)
            ||button.ToolTip is ToolTip&&SurfaceSettings.MayDockFolderHoverPreview||!names.TryGetValue(button,out var text)||string.IsNullOrWhiteSpace(text)){HideName(false);return;}
        namedButton=button;
        nameCapsule??=new(surface);
        nameCapsule.Show(text,SurfaceSettings.MayDockEdge,()=>
        {
            if(!button.IsVisible||PresentationSource.FromVisual(button)==null)return double.NaN;
            var center=button.TranslatePoint(new Point(button.ActualWidth/2,button.ActualHeight/2),surface);
            return horizontal?center.X:center.Y;
        });
    }
    private void HideName(bool immediate)
    {
        nameDelay.Stop();namedButton=null;nameCapsule?.Hide(immediate);
    }

    private sealed class NameCapsule
    {
        private readonly FrameworkElement owner;
        private readonly Popup popup;
        private readonly ContentControl host=new(){Focusable=false,IsHitTestVisible=false};
        private readonly Canvas canvas=new();
        private readonly Grid capsule=new(){Height=NameHeight,IsHitTestVisible=false};
        private readonly TextBlock label=new(){FontSize=12,FontWeight=FontWeights.SemiBold,FontFamily=new("Segoe UI Variable Text, Segoe UI"),TextTrimming=TextTrimming.CharacterEllipsis,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,0,1)};
        private readonly TranslateTransform rise=new();
        private Func<double> target=()=>double.NaN;
        private double center=double.NaN,width,targetWidth;
        private string edge="Bottom";
        private bool subscribed;
        private long tick;
        internal bool Shown {get;private set;}
        internal string Text=>label.Text;
        internal FrameworkElement Visual=>canvas;
        private bool Horizontal=>DockPlacement.Horizontal(edge);
        internal NameCapsule(FrameworkElement owner)
        {
            this.owner=owner;
            var back=new Border{CornerRadius=new(NameHeight/2),BorderThickness=new(.7)};
            back.SetResourceReference(Border.BackgroundProperty,"DockMenuFill");back.SetResourceReference(Border.BorderBrushProperty,"DockMenuBorder");
            if(!Accessibility.HighContrast&&!Motion.SimplifyEffects)back.Effect=new DropShadowEffect{BlurRadius=12,ShadowDepth=4,Direction=270,Opacity=.38,Color=Colors.Black,RenderingBias=RenderingBias.Performance};
            label.SetResourceReference(TextBlock.ForegroundProperty,"DockMenuInk");
            capsule.Children.Add(back);capsule.Children.Add(label);capsule.RenderTransform=rise;capsule.Opacity=0;
            canvas.Children.Add(capsule);host.Content=canvas;
            popup=new Popup{AllowsTransparency=true,StaysOpen=true,Focusable=false,IsHitTestVisible=false,PopupAnimation=PopupAnimation.None,PlacementTarget=owner,Placement=PlacementMode.Custom,Child=host};
            popup.CustomPopupPlacementCallback=Place;
            popup.Opened+=(_,_)=>
            {
                if(PresentationSource.FromVisual(host) is not HwndSource source)return;
                // Click-through, never active, not in Alt+Tab.
                Native.SetWindowLong(source.Handle,-20,Native.GetWindowLong(source.Handle,-20)|0x20|0x80|0x08000000);
            };
        }
        private CustomPopupPlacement[] Place(Size size,Size bounds,Point offset)
        {
            double x=(bounds.Width-size.Width)/2,y=(bounds.Height-size.Height)/2;
            var point=edge switch{"Top"=>new Point(x,bounds.Height),"Left"=>new Point(bounds.Width,y),"Right"=>new Point(-size.Width,y),_=>new Point(x,-size.Height)};
            return [new CustomPopupPlacement(point,PopupPrimaryAxis.None)];
        }
        internal void Show(string text,string side,Func<double> locate)
        {
            if(side!=edge&&popup.IsOpen)Hide(true);
            edge=side;target=locate;
            MayDockMenuLook.Paint(host,false);
            label.Text=text;label.MaxWidth=260;
            label.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            targetWidth=Math.Ceiling(Math.Min(260,label.DesiredSize.Width))+24;
            // The popup covers the whole dock, so only the capsule moves.
            canvas.Width=Horizontal?Math.Max(owner.ActualWidth,320):targetWidth+NameRoom*2;
            canvas.Height=Horizontal?NameHeight+NameRoom*2:Math.Max(owner.ActualHeight,80);
            bool still=!Motion.Enabled||Motion.SimplifyEffects,fresh=!Shown&&capsule.Opacity<.02||double.IsNaN(center);
            Shown=true;
            if(!popup.IsOpen)popup.IsOpen=true;
            if(still||fresh){center=target();width=targetWidth;Arrange();}
            Fade(1,still?0:200);
            if(!still)Follow();
        }
        internal void Hide(bool immediate)
        {
            if(!Shown&&!immediate)return;
            Shown=false;
            if(immediate||!Motion.Enabled||Motion.SimplifyEffects){Stop();Fade(0,0);popup.IsOpen=false;return;}
            Fade(0,180);
        }
        private void Fade(double opacity,int duration)
        {
            double away=opacity>0?0:edge switch{"Top"=>-NameRise,"Left"=>-NameRise,"Right"=>NameRise,_=>NameRise};
            var axis=Horizontal?TranslateTransform.YProperty:TranslateTransform.XProperty;
            double current=capsule.Opacity;
            if(duration==0)
            {
                capsule.BeginAnimation(UIElement.OpacityProperty,null);rise.BeginAnimation(axis,null);capsule.Opacity=opacity;rise.X=rise.Y=0;return;
            }
            var ease=new QuarticEase{EasingMode=EasingMode.EaseOut};
            if(current<.02&&opacity>0){double from=edge is "Top" or "Left"?-NameRise:NameRise;rise.BeginAnimation(axis,new DoubleAnimation(from,0,TimeSpan.FromMilliseconds(duration)){EasingFunction=ease});}
            else rise.BeginAnimation(axis,new DoubleAnimation(away,TimeSpan.FromMilliseconds(duration)){EasingFunction=ease});
            var fade=new DoubleAnimation(opacity,TimeSpan.FromMilliseconds(duration));
            if(opacity==0)fade.Completed+=(_,_)=>{if(!Shown){Stop();popup.IsOpen=false;center=double.NaN;}};
            capsule.BeginAnimation(UIElement.OpacityProperty,fade);
        }
        // The icon itself moves while its neighbours grow, so the capsule
        // follows the real icon instead of a point fixed at the start.
        private void Follow()
        {
            if(subscribed)return;subscribed=true;tick=Stopwatch.GetTimestamp();CompositionTarget.Rendering+=Frame;
        }
        /// <summary>The icons moved: keep up with the one that is named.</summary>
        internal void Nudge(){if(Shown&&Motion.Enabled&&!Motion.SimplifyEffects)Follow();}
        private void Stop(){if(!subscribed)return;subscribed=false;CompositionTarget.Rendering-=Frame;}
        private void Frame(object? sender,EventArgs e)
        {
            var now=Stopwatch.GetTimestamp();double elapsed=Stopwatch.GetElapsedTime(tick,now).TotalSeconds;
            if(elapsed<.004)return;tick=now;
            double wanted=target();if(double.IsNaN(wanted)){Hide(true);return;}
            double blend=DockMotionMath.Blend(elapsed,(int)NameGlideMs);
            double nextCenter=DockMotionMath.Sample(center,wanted,blend,.1),nextWidth=DockMotionMath.Sample(width,targetWidth,blend,.2);
            if(nextCenter==center&&nextWidth==width){Stop();return;}
            center=nextCenter;width=nextWidth;Arrange();
        }
        private void Arrange()
        {
            if(double.IsNaN(center))return;
            capsule.Width=width;
            if(Horizontal)
            {
                double inset=(canvas.Width-owner.ActualWidth)/2;
                Canvas.SetLeft(capsule,Math.Clamp(center+inset-width/2,0,Math.Max(0,canvas.Width-width)));Canvas.SetTop(capsule,NameRoom);
            }
            else
            {
                double inset=(canvas.Height-owner.ActualHeight)/2;
                Canvas.SetLeft(capsule,edge=="Left"?NameRoom:canvas.Width-NameRoom-width);Canvas.SetTop(capsule,center+inset-NameHeight/2);
            }
        }
    }
}

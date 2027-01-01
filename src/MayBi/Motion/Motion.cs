using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MayBi;

internal static class Motion
{
    private static readonly ExponentialEase easeOut=Frozen(new ExponentialEase{Exponent=5,EasingMode=EasingMode.EaseOut});
    private static readonly CubicEase fadeOut=Frozen(new CubicEase{EasingMode=EasingMode.EaseOut});
    private static T Frozen<T>(T value) where T:Freezable {value.Freeze();return value;}
    private static bool enabled=true;
    public static bool Enabled {get=>enabled && SystemParameters.ClientAreaAnimation;set=>enabled=value;}
    internal static bool SimplifyEffects {get;private set;}
    public static double Duration {get;set;}=420;
    internal static int FrameLimit {get;set;}=180;
    // For what the person has just set in motion: opening Start, the dock sliding in. The display's own rate, also while the island rests.
    internal static int ActionFrameLimit {get;set;}=180;
    internal static string Interaction {get;private set;}="Subtle";
    public static void Configure(Settings s)
    {
        SimplifyEffects=MonitoringPolicy.SimplifyEffects(s);
        Enabled=!SimplifyEffects && !s.ReduceMotion && SystemParameters.ClientAreaAnimation && s.AnimationMs>0;Duration=s.AnimationMs;Interaction=s.InteractionMotion;
        if(Application.Current!=null)Application.Current.Resources["PopupMotion"]=Enabled?System.Windows.Controls.Primitives.PopupAnimation.Fade:System.Windows.Controls.Primitives.PopupAnimation.None;
    }
    public static void To(Animatable target,DependencyProperty property,double value,double milliseconds=180,double delay=0,Action? completed=null)
    {
        var current=(double)target.GetValue(property);
        target.BeginAnimation(property,null);target.SetValue(property,value);
        if(!Enabled || Math.Abs(current-value)<.001){completed?.Invoke();return;}
        var animation=new DoubleAnimation(current,value,TimeSpan.FromMilliseconds(milliseconds))
        {BeginTime=TimeSpan.FromMilliseconds(delay),EasingFunction=easeOut,FillBehavior=FillBehavior.Stop};
        if(completed!=null)animation.Completed+=(_,_)=>completed();else animation.Freeze();target.BeginAnimation(property,animation);
    }
    public static void Fade(UIElement element,double value,double milliseconds=150,double delay=0,Action? completed=null)
    {
        double current=element.Opacity;element.BeginAnimation(UIElement.OpacityProperty,null);element.Opacity=value;
        if(Enabled && Math.Abs(current-value)>.001)
        {
            var animation=new DoubleAnimation(current,value,TimeSpan.FromMilliseconds(milliseconds)){BeginTime=TimeSpan.FromMilliseconds(delay),EasingFunction=fadeOut,FillBehavior=FillBehavior.Stop};
            if(completed!=null)animation.Completed+=(_,_)=>completed();element.BeginAnimation(UIElement.OpacityProperty,animation);
        }
        else completed?.Invoke();
    }
    public static void Enter(FrameworkElement element,double distance=8,double delay=0)
    {
        if(!Enabled) {element.BeginAnimation(UIElement.OpacityProperty,null);element.Opacity=1;element.RenderTransform=Transform.Identity;return;}
        element.Opacity=0;var move=new TranslateTransform(0,distance);element.RenderTransform=move;
        Fade(element,1,220,delay);To(move,TranslateTransform.YProperty,0,300,delay);
    }
    public static void Text(TextBlock element,string value)
    {
        if(element.Text==value)return;
        element.Text=value;
        // Live values must never fade to zero on every timer/media update.
    }
    public static void Icon(Button button,string name,double size,Brush? brush=null)
    {
        string key=name+"|"+size+"|"+brush;
        if(button.GetValue(IconKeyProperty) as string==key)return;
        button.SetValue(IconKeyProperty,key);button.Content=Icons.Create(name,size,brush);
    }
    private static readonly DependencyProperty IconKeyProperty=DependencyProperty.RegisterAttached("IconKey",typeof(string),typeof(Motion));
    public static void Button(Button button)
    {
        var scale=new ScaleTransform(1,1);var lift=new TranslateTransform();button.RenderTransformOrigin=new(.5,.5);button.RenderTransform=new TransformGroup{Children={scale,lift}};
        void State(bool hover,bool pressed=false)
        {
            bool active=Enabled && Interaction!="Off" && button.IsEnabled;bool expressive=Interaction=="Expressive";
            double value=!active?1:pressed?(expressive?.94:.965):hover?(expressive?1.035:1.018):1;
            To(scale,ScaleTransform.ScaleXProperty,value,pressed?100:220);To(scale,ScaleTransform.ScaleYProperty,value,pressed?100:220);To(lift,TranslateTransform.YProperty,active && hover && !pressed?(expressive?-1.5:-.6):0,180);
        }
        button.MouseEnter+=(_,_)=>State(true);button.MouseLeave+=(_,_)=>State(false);
        button.PreviewMouseLeftButtonDown+=(_,_)=>State(false,true);button.PreviewMouseLeftButtonUp+=(_,_)=>State(button.IsMouseOver);
        button.LostMouseCapture+=(_,_)=>State(button.IsMouseOver);button.IsEnabledChanged+=(_,_)=>State(button.IsMouseOver);
        button.PreviewKeyDown+=(_,e)=>{if(e.Key is Key.Space or Key.Enter)State(false,true);};button.PreviewKeyUp+=(_,_)=>State(false);
        button.Unloaded+=(_,_)=>State(false);
    }
    public static void Progress(System.Windows.Controls.Primitives.RangeBase bar,double value)
    {
        var property=System.Windows.Controls.Primitives.RangeBase.ValueProperty;
        double current=bar.Value;bool animate=Enabled && bar.IsVisible;
        // A repeated sample must not restart the progress clock from its
        // intermediate value and endlessly ease toward the same destination.
        if((double)bar.GetAnimationBaseValue(property)==value && (animate || current==value))return;
        bar.BeginAnimation(property,null);bar.Value=value;
        if(animate && Math.Abs(current-value)>.05){var animation=new DoubleAnimation(current,value,TimeSpan.FromMilliseconds(360)){EasingFunction=fadeOut,FillBehavior=FillBehavior.Stop};animation.Freeze();bar.BeginAnimation(property,animation);}
    }
}

// Critically damped motion, integrated analytically so rapid reversals retain velocity.
// It drives only the painted surface. The native HWND never resizes on a render tick.
internal sealed class SurfaceMotion : IDisposable
{
    private sealed class Channel
    {
        public DependencyObject Target=null!;public DependencyProperty Property=null!;
        public double Value,Velocity,Destination;
    }
    private readonly List<Channel> channels=new();
    private readonly List<IslandSurface> surfaces=new();
    private bool subscribed;
    private TimeSpan? lastFrame;
    private double omega=16;
    private Action? completed;
    private readonly FramePacer pacer=new();
    internal bool Active=>subscribed;
    public void Go(DependencyObject target,DependencyProperty property,double destination,double milliseconds)
    {
        // A live destination can be requested by multiple state updates per
        // frame. Avoid allocating a capturing predicate for that common lookup.
        Channel? channel=null;
        foreach(var candidate in channels)if(candidate.Target==target && candidate.Property==property){channel=candidate;break;}
        if(channel==null)
        {
            double current=(double)target.GetValue(property);if(current==destination)return;
            if(!subscribed&&!Motion.Enabled){target.SetValue(property,destination);return;}
            channel=new(){Target=target,Property=property,Value=current};channels.Add(channel);
            if(target is IslandSurface surface&&!surfaces.Contains(surface))surfaces.Add(surface);
        }
        else if(channel.Destination==destination && (subscribed || (double)target.GetValue(property)==destination))return;
        else if(!subscribed){channel.Value=(double)target.GetValue(property);channel.Velocity=0;}
        channel.Destination=destination;
        omega=7/Math.Max(.12,milliseconds/1000);
        if(!Motion.Enabled) {channel.Value=destination;channel.Velocity=0;target.SetValue(property,destination);return;}
        if(!subscribed){lastFrame=null;pacer.Reset();CompositionTarget.Rendering+=Render;subscribed=true;}
    }
    public void OnComplete(Action action)
    {completed=action;if(!subscribed){completed=null;action();}}
    private void Render(object? sender,EventArgs args)
    {
        var time=((RenderingEventArgs)args).RenderingTime;
        if(!pacer.Accept(time,Motion.FrameLimit))return;
        double dt=lastFrame.HasValue?Math.Clamp((time-lastFrame.Value).TotalSeconds,0,.05):1/60d;lastFrame=time;
        if(dt==0)return;
        bool finished=true,enabled=Motion.Enabled;
        // All channels use the same spring coefficient for this frame. Compute
        // its analytic decay once; neither the easing nor reversal velocity changes.
        double decay=enabled?Math.Exp(-omega*dt):0;
        foreach(var surface in surfaces)surface.BeginUpdate();
        try
        {
        foreach(var c in channels)
        {
            if(!enabled){c.Value=c.Destination;c.Velocity=0;}
            else if(!Step(ref c.Value,ref c.Velocity,c.Destination,omega,dt,decay))finished=false;
            if((double)c.Target.GetValue(c.Property)!=c.Value)c.Target.SetValue(c.Property,c.Value);
        }
        }
        finally{foreach(var surface in surfaces)surface.EndUpdate();}
        if(finished){Stop();channels.Clear();surfaces.Clear();var callback=completed;completed=null;callback?.Invoke();}
    }
    internal static bool Step(ref double value,ref double velocity,double destination,double omega,double dt,double decay)
    {
        // Channels settled on a prior frame do not need another integration.
        if(value==destination && velocity==0)return true;
        double delta=value-destination,temp=(velocity+omega*delta)*dt;
        value=destination+(delta+temp)*decay;velocity=(velocity-omega*temp)*decay;
        if(Math.Abs(value-destination)<.05 && Math.Abs(velocity)<.5){value=destination;velocity=0;return true;}
        return false;
    }
    public void Snap(DependencyObject target,DependencyProperty property,double value)
    {
        bool remainingTarget=false;
        for(int i=channels.Count-1;i>=0;i--){var c=channels[i];if(c.Target!=target)continue;if(c.Property==property)channels.RemoveAt(i);else remainingTarget=true;}
        if(target is IslandSurface surface&&!remainingTarget)surfaces.Remove(surface);
        target.SetValue(property,value);
        if(channels.Count==0){Stop();completed=null;}
    }
    private void Stop() {if(subscribed)CompositionTarget.Rendering-=Render;subscribed=false;lastFrame=null;}
    public void Dispose(){Stop();channels.Clear();surfaces.Clear();completed=null;}
}

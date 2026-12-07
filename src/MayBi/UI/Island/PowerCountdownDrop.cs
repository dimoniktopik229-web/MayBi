using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Input;
using System.Windows.Documents;
using System.Windows.Media.Animation;

namespace MayBi;

internal static class PowerDropPlacement
{
    internal const double Width=96,Height=38,OvalHeight=32,Gap=6;
    // Permanent slot between the original island and the MayFinder controls.
    // It does not depend on the current digits or the reveal/close progress.
    internal const double MayFinderOffset=Width+Gap*2;
    internal static (Rect Bounds,bool Left)? Place(Rect island,Rect screen,double scale)
    {
        double width=Width*scale,height=Height*scale,gap=Gap*scale;
        bool left=island.Right+gap+width>screen.Right;
        double x=left?island.Left-gap-width:island.Right+gap;
        if(x<screen.Left||x+width>screen.Right||height>screen.Height)return null;
        double y=Math.Clamp(island.Top+(island.Height-height)/2,screen.Top,screen.Bottom-height);
        return (new Rect(x,y,width,height),left);
    }
    internal static string Remaining(double seconds)
    {
        int total=(int)Math.Ceiling(Math.Max(0,seconds));
        return total>=3600?$"{total/3600}:{total/60%60:00}:{total%60:00}":$"{total/60:00}:{total%60:00}";
    }
}

internal sealed partial class PowerCountdownDrop:StableWindow,IDisposable
{
    private readonly Grid body=new();
    private readonly TextBlock time=UI.Text("00:00",13);
    private readonly Button open;
    private readonly Action cancelTimer;
    private readonly ScaleTransform scale=new(1,1);
    private static readonly DependencyProperty RevealProperty=DependencyProperty.Register("Reveal",typeof(double),typeof(PowerCountdownDrop),new PropertyMetadata(0d,(d,_)=>((PowerCountdownDrop)d).PaintDrop()));
    internal double RevealProgress=>(double)GetValue(RevealProperty);
    internal bool NumbersVisible=>time.Opacity>.99;
    private TimerAppearance appearance;
    private Geometry shape=Geometry.Empty;
    private IntPtr handle;
    private bool disposed,left,closing;
    private int revision;
    private Rect placed=Rect.Empty;
    internal string DisplayedTime=>time.Text;
    internal bool OnLeft=>left;
    internal Rect ScreenBounds{get{if(handle==IntPtr.Zero)return Rect.Empty;Native.GetWindowRect(handle,out var bounds);double dpi=VisualTreeHelper.GetDpi(this).DpiScaleX;return new(bounds.Left+32*dpi,bounds.Top+32*dpi,96*dpi,38*dpi);}}
    internal PowerCountdownDrop(Window owner,Action openTimer,Action cancelTimer)
    {
        this.cancelTimer=cancelTimer;PreviewMouseDown+=(_,_)=>StopDodge();MouseEnter+=(_,_)=>StopDodge();Owner=owner;Title=Localization.Text("Power countdown");Width=PowerDropPlacement.Width;Height=PowerDropPlacement.Height;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;
        body.RenderTransform=scale;body.Width=96;body.Height=38;body.HorizontalAlignment=HorizontalAlignment.Left;body.VerticalAlignment=VerticalAlignment.Top;body.Margin=new(32);var outer=new Grid();outer.Children.Add(body);Content=outer;
        time.FontFamily=new("Cascadia Mono, Consolas");time.FontWeight=FontWeights.Medium;Typography.SetNumeralAlignment(time,FontNumeralAlignment.Tabular);time.TextWrapping=TextWrapping.NoWrap;time.TextAlignment=TextAlignment.Center;
        open=UI.CaptionButton("Power timer",openTimer);open.Content=time;open.Padding=new(5,0,5,0);open.Margin=new(0);open.MinHeight=0;open.Background=Brushes.Transparent;open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetBinding(ContentPresenter.MarginProperty,new System.Windows.Data.Binding("Padding"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});presenter.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);var hitSurface=new FrameworkElementFactory(typeof(Border));hitSurface.SetValue(Border.BackgroundProperty,Brushes.Transparent);hitSurface.AppendChild(presenter);open.Template=new ControlTemplate(typeof(Button)){VisualTree=hitSurface};
        body.Children.Add(new PowerTimerSkin());body.Children.Add(open);
        SourceInitialized+=(_,_)=>{handle=new WindowInteropHelper(this).Handle;Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)|0x80|0x08000000);HwndSource.FromHwnd(handle)?.AddHook(Message);};
        InitializeMaterial();
    }
    private Geometry DropShape(bool left,double progress=1)=>PowerCountdownAnimation.Shape(progress,appearance);
    private void PaintDrop(){shape=DropShape(left,RevealProgress);var skin=(PowerTimerSkin)body.Children[0];skin.Mode=appearance;skin.Progress=RevealProgress;skin.Refresh();body.Opacity=appearance==TimerAppearance.Liquid?Math.Clamp(RevealProgress*3,0,1):Math.Clamp(RevealProgress,0,1);RenderMaterial(this,EventArgs.Empty);}
    private void RevealTo(double target,int milliseconds,Action? completed=null)
    {
        double current=RevealProgress;BeginAnimation(RevealProperty,null);SetValue(RevealProperty,target);
        if(!Motion.Enabled){completed?.Invoke();return;}
        var animation=PowerCountdownAnimation.Reveal(current,target,milliseconds,appearance);if(completed!=null)animation.Completed+=(_,_)=>completed();BeginAnimation(RevealProperty,animation);
    }
    internal void Update(StartPowerTimer timer,DateTimeOffset now)
    {
        if(timer.Due is not DateTimeOffset due)return;
        string value=PowerDropPlacement.Remaining((due-now).TotalSeconds);
        bool fresh=lastDue!=due||lastSessionId!=timer.Reactions.Id;if(fresh){StopFace();lastDue=due;lastSessionId=timer.Reactions.Id;appearance=timer.Reactions.Appearance;burstPlayed=false;lastMood=null;}
        RefreshMaterial();if(time.Text==value&&!fresh)return;time.Text=value;time.FontSize=(due-now).TotalSeconds>=3600?12:13;
        AnimateMood(PowerCountdownState.Mood((due-now).TotalSeconds));
        string label=Localization.Text(StartPower.Name(timer.Action))+" · "+value;open.ToolTip=label;System.Windows.Automation.AutomationProperties.SetName(open,label);
    }
    internal void Place(Rect bounds,bool onLeft)
    {
        if(disposed)return;
        if(shape==Geometry.Empty||left!=onLeft){left=onLeft;PaintDrop();open.Padding=new(5,0,5,0);body.RenderTransformOrigin=new(left?1:0,.5);}
        bool entering=!IsVisible||closing;if(entering){closing=false;revision++;BeginAnimation(OpacityProperty,null);Show();}
        if(placed!=bounds){placed=bounds;var work=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)(bounds.X+bounds.Width/2),(int)(bounds.Y+bounds.Height/2))).WorkingArea;reactionScreen=new(work.X,work.Y,work.Width,work.Height);Native.SetWindowPos(handle,new IntPtr(-1),(int)Math.Round(bounds.X-32*bounds.Width/96),(int)Math.Round(bounds.Y-32*bounds.Width/96),(int)Math.Ceiling(bounds.Width+64*bounds.Width/96),(int)Math.Ceiling(bounds.Height+64*bounds.Width/96),0x10);}
        if(entering){int version=revision;Opacity=1;scale.ScaleX=scale.ScaleY=1;time.BeginAnimation(OpacityProperty,null);time.Opacity=0;RevealTo(1,appearance==TimerAppearance.Liquid?650:220,()=>{if(version==revision&&!closing)Motion.Fade(time,1,110);});}
        RenderMaterial(this,EventArgs.Empty);
    }
    internal void Dismiss(bool immediate=false)
    {
        StopDodge();if(!IsVisible||disposed)return;
        if(immediate||!Motion.Enabled){revision++;closing=false;BeginAnimation(OpacityProperty,null);RevealTo(0,0);StopFace();time.Opacity=0;Hide();return;}
        if(closing)return;closing=true;int version=++revision;
        Motion.Fade(time,0,70,completed:()=>{if(version!=revision)return;RevealTo(0,260,()=>{if(version==revision){closing=false;StopFace();Hide();}});});
    }
    private IntPtr Message(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled)
    {
        if(message==0x21){handled=true;return new IntPtr(3);}
        if(message==0x84){long bits=lp.ToInt64();var point=PointFromScreen(new((short)(bits&0xffff),(short)((bits>>16)&0xffff)));point.Offset(-32,-32);if(RevealProgress<.05||!shape.FillContains(point)){handled=true;return new IntPtr(-1);}}
        return IntPtr.Zero;
    }
    private readonly TranslateTransform dodge=new();
    internal void PlayDodge()
    {
        if(!Motion.Enabled)return;var skin=(PowerTimerSkin)body.Children[0];skin.RenderTransform=dodge;time.RenderTransform=dodge;
        PowerCountdownAnimation.Dodge(dodge);
    }

    internal void StopDecorativeMotion()=>StopDodge();
    private void StopDodge(){BeginAnimation(ReactionProperty,null);dodge.BeginAnimation(TranslateTransform.YProperty,null);dodge.X=dodge.Y=0;reactionScale.ScaleX=reactionScale.ScaleY=1;var skin=(PowerTimerSkin)body.Children[0];skin.ReactionScene=null;skin.ReactionProgress=1;skin.Refresh();}
    internal void DiagnosticCancel()=>cancelTimer();
    public void Dispose(){if(disposed)return;disposed=true;StopDodge();revision++;StopFace();BeginAnimation(RevealProperty,null);scale.BeginAnimation(ScaleTransform.ScaleXProperty,null);BeginAnimation(OpacityProperty,null);Close();}
}

public sealed partial class OverlayWindow
{
    private PowerCountdownDrop? powerCountdown;
    private StartPowerTimer? observedPowerTimer;
    private DateTimeOffset? diagnosticCountdownNow;
    private DateTimeOffset? petLastPowerDue;
    internal Rect PowerCountdownAnchor {get;private set;}=Rect.Empty;
    private void InitializePowerCountdown(StartPowerTimer? fixture=null)
    {
        if(observedPowerTimer!=null)observedPowerTimer.Changed-=PowerCountdownChanged;
        closedAssistant.ResetCountdownSession();diagnosticCountdownNow=null;observedPowerTimer=fixture??app.PowerTimer;observedPowerTimer.Changed+=PowerCountdownChanged;SyncPowerCountdown();
    }
    internal void DiagnosticPowerCountdown(StartPowerTimer timer)=>InitializePowerCountdown(timer);
    internal PowerCountdownDrop? PowerCountdown=>powerCountdown;
    private void PowerCountdownChanged()=>SyncPowerCountdown();
    private void SyncPowerCountdown()
    {
        RefreshActivitiesVisibility();
        if(observedPowerTimer==null)return;
        var now=diagnosticCountdownNow??DateTimeOffset.UtcNow;
        if(observedPowerTimer.Due is not DateTimeOffset due||due<=now){diagnosticCountdownNow=null;closedAssistant.ReactToCountdown(null,0,petLastPowerDue is {} previousDue&&previousDue<=now);petLastPowerDue=null;powerCountdown?.Dismiss();return;}
        petLastPowerDue=due;
        if(!IsVisible||userHidden||TuckRequested||expanded||peeking||!positionContextReady){closedAssistant.StopCountdownGesture();powerCountdown?.Dismiss(true);return;}
        var bounds=surface.Contour.Bounds;if(bounds.IsEmpty||!surface.IsLoaded)return;
        var point=surface.PointToScreen(bounds.TopLeft);var island=new Rect(point.X,point.Y,bounds.Width*positionScale,bounds.Height*positionScale);
        var anchor=island;
        if(app.Settings.PetLiveReactions){closedAssistant.CountdownSession(observedPowerTimer.Reactions.Id,observedPowerTimer.Reactions.Pack);closedAssistant.ReactToCountdown(PowerCountdownState.Mood((due-now).TotalSeconds),(int)Math.Ceiling((due-now).TotalSeconds));}else closedAssistant.ResetCountdownSession();
        if(observedPowerTimer.Reactions.TakeScene(now,observedPowerTimer.Due,app.Settings.PetReactionChance>0&&app.Settings.PetRareReactions&&app.Settings.PetLiveReactions&&app.StartMenu?.IsOpen!=true&&closedAssistant.CanPlayAmbientCue&&!IsMouseOver&&Motion.Enabled))
        {closedAssistant.PlayCountdownScene(observedPowerTimer.Reactions.RareScene);powerCountdown?.PlayReaction(observedPowerTimer.Reactions.RareScene);}
        PowerCountdownAnchor=anchor;
        if(app.Tools!=null&&ReferenceEquals(observedPowerTimer,app.PowerTimer)){powerCountdown?.Dismiss(true);return;}
        var screen=new Rect(positionBounds.X,positionBounds.Y,positionBounds.Width,positionBounds.Height);
        var placement=PowerDropPlacement.Place(anchor,screen,positionScale);
        if(placement is {Left:true})placement=PowerDropPlacement.Place(island,screen,positionScale);
        if(placement is not { } target){powerCountdown?.Dismiss(true);return;}
        powerCountdown??=new PowerCountdownDrop(this,app.OpenPowerTimer,()=>observedPowerTimer?.Cancel());
        powerCountdown.Update(observedPowerTimer,now);powerCountdown.Place(target.Bounds,target.Left);
    }
    private void CleanupPowerCountdown(){if(observedPowerTimer!=null)observedPowerTimer.Changed-=PowerCountdownChanged;observedPowerTimer=null;powerCountdown?.Dispose();powerCountdown=null;}
}

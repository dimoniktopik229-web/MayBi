using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
namespace MayBi;
internal sealed class MayFinderLeftWheel
{
    private string action="None";
    private int remainder;
    internal void Configure(string next)
    {
        if(action==next)return;
        action=next;Reset();
    }
    internal void Reset()=>remainder=0;
    internal int Consume(int delta)
    {
        if(action is not ("Next" or "Volume")||delta==0)return 0;
        if(Math.Sign(delta)!=Math.Sign(remainder))remainder=0;
        long total=(long)remainder+delta;
        remainder=(int)(total%Mouse.MouseWheelDeltaForOneLine);
        return (int)(total/Mouse.MouseWheelDeltaForOneLine);
    }
}
internal sealed partial class MayFinderWindow
{
    private DispatcherTimer? slotClickDelay;
    private FrameworkElement? pendingSlotInvoker;
    private FrameworkElement? pressedSlotInvoker;
    private string? pendingSlotClickAction,pendingSlotDoubleClickAction;
    private bool suppressSlotUp;
    private readonly MayFinderLeftWheel slotWheel=new();
    private void ConfigureLeftInteractions(FrameworkElement source)
    {
        CancelSlotClick();pressedSlotInvoker=null;suppressSlotUp=false;slotWheel.Reset();
        if(slotClickDelay==null)
        {
            slotClickDelay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(Math.Min(ActivityCapsuleSurface.DoubleClickWaitMs,System.Windows.Forms.SystemInformation.DoubleClickTime))};
            slotClickDelay.Tick+=(_,_)=>
            {
                var invoker=pendingSlotInvoker;var action=pendingSlotClickAction;var doubleAction=pendingSlotDoubleClickAction;
                CancelSlotClick();
                if(!disposed&&invoker?.IsVisible==true&&action==app.Settings.CapsuleLeftClick&&doubleAction==app.Settings.CapsuleLeftDoubleClick)
                    LeftAction(app.Settings.CapsuleLeftClick,invoker);
            };
        }
        source.MouseLeftButtonDown+=(_,e)=>
        {
            pressedSlotInvoker=source;
            if(e.ClickCount!=2||app.Settings.CapsuleLeftDoubleClick=="None"||!ReferenceEquals(pendingSlotInvoker,source)||
                pendingSlotDoubleClickAction!=app.Settings.CapsuleLeftDoubleClick||pendingSlotClickAction!=app.Settings.CapsuleLeftClick){suppressSlotUp=false;return;}
            CancelSlotClick();suppressSlotUp=true;LeftAction(app.Settings.CapsuleLeftDoubleClick,source);e.Handled=true;
        };
        source.MouseLeftButtonUp+=(_,e)=>
        {
            if(!ReferenceEquals(pressedSlotInvoker,source))return;
            pressedSlotInvoker=null;
            if(suppressSlotUp){suppressSlotUp=false;return;}
            CancelSlotClick();if(app.Settings.CapsuleLeftDoubleClick=="None"){LeftAction(app.Settings.CapsuleLeftClick,source);return;}
            pendingSlotInvoker=source;pendingSlotClickAction=app.Settings.CapsuleLeftClick;pendingSlotDoubleClickAction=app.Settings.CapsuleLeftDoubleClick;slotClickDelay.Start();
        };
        source.MouseLeave+=(_,_)=>{if(ReferenceEquals(pressedSlotInvoker,source))pressedSlotInvoker=null;slotWheel.Reset();};
        source.PreviewMouseWheel+=(_,e)=>
        {
            string action=app.Settings.CapsuleLeftWheel;slotWheel.Configure(action);
            if(action is not ("Next" or "Volume"))return;
            int steps=slotWheel.Consume(e.Delta);
            if(steps!=0)
            {
                CancelSlotClick();pressedSlotInvoker=null;
                if(action=="Next")CycleLeftSlot(-steps);
                else if(!diagnostics)app.Audio.SetVolume(app.Audio.Volume+steps*app.Settings.VolumeStep/100d);
            }
            e.Handled=true;
        };
    }
    private void CancelSlotClick(){slotClickDelay?.Stop();pendingSlotInvoker=null;pendingSlotClickAction=pendingSlotDoubleClickAction=null;}
    private void ResetSlotInput(){CancelSlotClick();pressedSlotInvoker=null;suppressSlotUp=false;slotWheel.Reset();}
    private void LeftAction(string action,FrameworkElement source){switch(action){case "Open":OpenSlot(source);break;case "Mixer":ShowPanel("sound",source);break;case "Next":CycleLeftSlot(1);break;}}
    private void CycleLeftSlot(int steps)
    {
        string previous=MayFinderSlotSettings.ActiveSource(app.Settings);
        MayFinderSlotSettings.Cycle(app.Settings,steps);
        if(previous!=MayFinderSlotSettings.ActiveSource(app.Settings))app.ChangeSettings();
    }
}

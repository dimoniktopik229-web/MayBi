using System;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
namespace MayBi;

// The mouse wheel moves a Settings slider only when the person means it: the pointer has rested on the
// slider for a moment, or they are holding or focused on it. While the page is already scrolling, the
// wheel keeps scrolling the page, so passing over a slider never changes a setting by accident.
internal static class SettingsSliderWheel
{
    private const long RestMilliseconds=300,PageScrollMilliseconds=450;
    private static readonly ConditionalWeakTable<RangeBase,StrongBox<long>> enteredAt=new();
    private static long lastPageWheel=long.MinValue/2;
    private static int consumedStamp=int.MinValue;
    private static bool installed;

    internal static void Install()
    {
        if(installed)return;
        installed=true;
        EventManager.RegisterClassHandler(typeof(Slider),UIElement.MouseEnterEvent,new MouseEventHandler((sender,_)=>
            enteredAt.AddOrUpdate((RangeBase)sender,new StrongBox<long>(Environment.TickCount64))));
        EventManager.RegisterClassHandler(typeof(Slider),UIElement.PreviewMouseWheelEvent,new MouseWheelEventHandler(OnWheel));
        // Any wheel turn that reaches a scrolling page and was not taken by a slider counts as page scrolling.
        EventManager.RegisterClassHandler(typeof(ScrollViewer),UIElement.PreviewMouseWheelEvent,new MouseWheelEventHandler((_,e)=>
        {
            if(e.Timestamp!=consumedStamp && !InsideSlider(e.OriginalSource as DependencyObject))lastPageWheel=Environment.TickCount64;
        }),true);
    }

    private static bool InsideSlider(DependencyObject? node)
    {
        for(int depth=0;node!=null&&depth<40;depth++,node=node is Visual or System.Windows.Media.Media3D.Visual3D?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node))
            if(node is Slider)return true;
        return false;
    }

    private static void OnWheel(object sender,MouseWheelEventArgs e)
    {
        if(e.Handled||sender is not Slider slider||!slider.IsEnabled||Window.GetWindow(slider) is not SettingsWindow)return;
        long now=Environment.TickCount64;
        bool held=slider.IsKeyboardFocusWithin||slider.IsMouseCaptureWithin;
        bool rested=enteredAt.TryGetValue(slider,out var since)&&now-since.Value>=RestMilliseconds;
        bool pageScrolling=now-lastPageWheel<PageScrollMilliseconds;
        if(!held&&(!rested||pageScrolling))
        {
            // Leave the turn to the page and keep the page's scrolling going.
            lastPageWheel=now;
            return;
        }
        double tick=slider.IsSnapToTickEnabled?slider.TickFrequency:0;
        if(Next(slider.Value,slider.Minimum,slider.Maximum,slider.SmallChange,slider.LargeChange,tick,
            Math.Sign(e.Delta),(Keyboard.Modifiers&ModifierKeys.Shift)!=0) is not {} next)return;
        slider.Value=next;
        consumedStamp=e.Timestamp;
        e.Handled=true;
    }

    // Where one turn leads; null when the slider has nowhere to go. A tick of zero means that it does not snap.
    internal static double? Next(double value,double minimum,double maximum,double small,double large,double tick,int direction,bool big)
    {
        double step=small>0?small:(maximum-minimum)/100;
        if(step<=0)return null;
        if(big)step=large>step?large:step*5;
        // A step below half a tick would be rounded back to where it started.
        if(tick>0)step=Math.Max(step,tick);
        double next=value+direction*step;
        if(tick>0)next=minimum+Math.Round((next-minimum)/tick)*tick;
        return Math.Clamp(next,minimum,maximum);
    }
}

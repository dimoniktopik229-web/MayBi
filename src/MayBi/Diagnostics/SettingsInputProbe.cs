using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace MayBi;

// An isolated Settings window for checking real pointer and keyboard input: it logs what every slider receives.
internal static class SettingsInputProbe
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        island.Hide();app.Settings.UiLanguage="ru";Localization.Configure(app.Settings);app.Settings.ReduceMotion=false;app.ChangeSettings();
        string log=Path.Combine(directory,"input.log");
        void Write(string line)=>File.AppendAllText(log,$"{DateTime.Now:HH:mm:ss.fff} {line}{Environment.NewLine}");
        var window=new SettingsWindow(app){Width=1230,Height=750,Title="MayBi input probe"};
        var apply=(Button)typeof(SettingsWindow).GetField("applyDraft",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(window)!;
        static string Name(object slider)=>UI.Identity((FrameworkElement)slider)??"?";
        void Hook(RoutedEvent routed)=>window.AddHandler(routed,new RoutedEventHandler((_,e)=>
        {
            var source=e.OriginalSource as DependencyObject;
            while(source!=null&&source is not Slider)source=System.Windows.Media.VisualTreeHelper.GetParent(source);
            if(source is Slider s)Write($"{routed.Name} {s.GetType().Name} '{Name(s)}' value={s.Value:0.##} captured={s.IsMouseCaptureWithin} apply={apply.IsEnabled}");
        }),true);
        foreach(var routed in new[]{UIElement.PreviewMouseLeftButtonDownEvent,UIElement.PreviewMouseLeftButtonUpEvent,UIElement.PreviewMouseWheelEvent,UIElement.PreviewKeyDownEvent,
            UIElement.LostMouseCaptureEvent,Thumb.DragStartedEvent,Thumb.DragCompletedEvent,RangeBase.ValueChangedEvent})Hook(routed);
        // Every press, release, click and wheel in the window, so a swallowed input is visible even outside sliders.
        static string Describe(object? source)=>source is FrameworkElement f?$"{f.GetType().Name} '{UI.Identity(f)??f.Name}' enabled={f.IsEnabled}":source?.GetType().Name??"null";
        foreach(var routed in new[]{UIElement.PreviewMouseLeftButtonDownEvent,UIElement.PreviewMouseLeftButtonUpEvent,UIElement.MouseLeftButtonDownEvent,UIElement.PreviewMouseWheelEvent,ButtonBase.ClickEvent,UIElement.GotMouseCaptureEvent})
            window.AddHandler(routed,new RoutedEventHandler((_,e)=>Write($"window {routed.Name} source={Describe(e.OriginalSource)} captured={Describe(Mouse.Captured)} handled={e.Handled}")),true);
        window.Show();window.OpenCategory("MayDock");
        Write("ready");
        for(int i=0;i<900&&window.IsVisible;i++)await Task.Delay(1000);
        check("Input probe closed",true);
    }
}

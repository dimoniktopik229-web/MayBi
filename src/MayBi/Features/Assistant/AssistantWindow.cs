using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace MayBi;

// The chat in its own window: one glass pane whose header is the chat's own (mockup mk42-ai).
// The island and this window share the same runtime and UI.
internal sealed class AssistantWindow : StableWindow
{
    internal const double PaneWidth=520,PaneHeight=690,Radius=24;
    private const double HeaderHeight=62;
    internal AssistantView Chat {get;}
    internal AssistantWindow(App app)
    {
        Title=Localization.Text("MayBi · Companion");
        AssistantWindowChrome.Place(this,app.Settings,PaneWidth,PaneHeight);
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.CanResize;AllowsTransparency=true;Background=Brushes.Transparent;UseLayoutRounding=true;SnapsToDevicePixels=true;
        var palette=MayFinderAppearance.Live;Foreground=palette.Ink;ThemeInk.SetTone(this,Tone.Fixed);
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=HeaderHeight,ResizeBorderThickness=new(6),GlassFrameThickness=new(0),CornerRadius=new(Radius),UseAeroCaptionButtons=false});
        MayFinderGlass.Attach(this,Radius,scaleBackdropWithThemeOpacity:false);MayFinderGlass.Blur(this,.8);
        var view=Chat=new AssistantView(app,window:this);
        // The bar itself stays hidden: only a very low window with large text scrolls as a whole.
        var outer=new ScrollViewer{Content=view,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        var pane=new Border{Child=outer,CornerRadius=new(Radius),BorderThickness=new(1),Background=CornerStartVisual.Surface(palette),BorderBrush=CornerStartVisual.Line(palette)};
        MayFinderAppearance.Preserve(pane);Content=pane;
        // Screenshots and shared screens never contain the conversation.
        SourceInitialized+=(_,_)=>AssistantWindowChrome.HideFromCapture(this);
        AddHandler(Keyboard.KeyDownEvent,new KeyEventHandler((_,e)=>
        {if(e.Key==Key.Escape){app.Assistant.StopSession();e.Handled=true;}}),true);
        StateChanged+=(_,_)=>
        {
            if(WindowState==WindowState.Minimized)app.Assistant.StopSession();
            bool full=WindowState==WindowState.Maximized;pane.Margin=new(full?7:0);pane.CornerRadius=new(full?0:Radius);MayFinderGlass.Radius(this,full?0:Radius);
        };
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)app.Assistant.StopSession();};
        Closed+=(_,_)=>{view.Dispose();app.Assistant.StopSession();};
    }

    // Provider settings retain their existing button styling API.
    internal static Button Pill(string text,Action action,bool primary=false)=>AssistantView.Pill(text,action,primary);
}

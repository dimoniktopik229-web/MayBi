using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class PanelNavigationDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode || !Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Panel navigation checks require an isolated synthetic profile.");
        var s=app.Settings;s.CompactLayout=true;s.PanelAutoHeight=false;s.PanelWidth=384;s.PanelMaxHeight=408;s.PanelPadding=26;s.PanelScale=1;
        s.ReduceMotion=true;s.HideFullscreen=s.HideMaximized=s.AlwaysTucked=false;s.NotificationDelivery="Off";s.PanelSwipe=true;
        foreach(var widget in s.Widgets)widget.Enabled=true;
        app.ChangeSettings();island.Reveal();island.SelectPage("stopwatch",false);
        async Task Settle(){await Task.Delay(100);island.UpdateLayout();}
        void Check(string name,bool pass)=>check("Panel navigation: "+name,pass);
        ScrollViewer Strip()=>Diagnostics.Descendants(island).OfType<ScrollViewer>().Single(view=>view.Tag as string=="panel-navigation-scroll");
        Button[] Tabs()=>((StackPanel)Strip().Content).Children.OfType<Button>().ToArray();
        void Key(Button button,Key key)=>button.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(island),Environment.TickCount,key){RoutedEvent=Keyboard.PreviewKeyDownEvent});
        foreach(string style in new[]{"Dots","Bars","Icons","IconsLabels"})
        {
            string before=s.PanelNavigationStyle;var draft=new SettingsDraft(s);draft.Working.PanelNavigationStyle=style;
            Check("draft keeps live navigation before Apply "+style,s.PanelNavigationStyle==before);
            draft.ApplyTo(s,candidate=>app.Store.Save("settings",candidate));app.ChangeSettings();await Settle();
            Check("Apply persists and renders "+style,s.PanelNavigationStyle==style && app.Store.Load<Settings>("settings").PanelNavigationStyle==style);
            var tabs=Tabs();Check("ordered accessible navigation set "+style,tabs.Length>8 && tabs.Select((button,index)=>AutomationProperties.GetPositionInSet(button)==index+1 && AutomationProperties.GetSizeOfSet(button)==tabs.Length && AutomationProperties.GetName(button).Length>0 && button.Focusable).All(value=>value));
            Check("single selected panel "+style,tabs.Count(button=>AutomationProperties.GetItemStatus(button)==Localization.Text("Selected"))==1);
            Check("renders requested content "+style,tabs.All(button=>style is "Dots" or "Bars"?button.Content is System.Windows.Shapes.Rectangle mark && mark.Height==(style=="Bars"?3:5):button.Content is StackPanel row && row.Children.Count==(style=="IconsLabels"?2:1)));
            var selected=tabs.Single(button=>AutomationProperties.GetItemStatus(button)==Localization.Text("Selected"));
            Check("selected panel remains visible after Apply "+style,Visible(selected,Strip()));
            Save(style);
        }
        var viewport=Strip();var buttons=Tabs();
        Check("labels overflow into a finite horizontal viewport",viewport.ScrollableWidth>100 && viewport.ViewportWidth>60 && viewport.ActualWidth<island.PaintedWidth);
        Check("labels keep complete text without ellipsis",buttons.All(button=>button.Content is StackPanel row && row.Children.OfType<TextBlock>().Single() is var label && label.Text==AutomationProperties.GetName(button) && label.TextTrimming==TextTrimming.None));
        viewport.ScrollToHorizontalOffset(0);await Settle();double offset=viewport.HorizontalOffset;string page=island.ActivePage;
        Check("vertical wheel belongs to overflowing strip",island.RoutePanelWheel(-120,false,buttons[0]));await Settle();
        Check("vertical wheel scrolls labels without switching content",viewport.HorizontalOffset>offset && island.ActivePage==page);
        s.PanelSwipe=false;offset=viewport.HorizontalOffset;
        Check("horizontal wheel still works when panel swiping is disabled",island.RoutePanelWheel(120,true,buttons[0]));await Settle();
        Check("horizontal wheel scrolls labels without switching content",viewport.HorizontalOffset>offset && island.ActivePage==page);
        island.Activate();bool focused=buttons[0].Focus();await Settle();Check("navigation accepts keyboard focus",focused && buttons[0].IsKeyboardFocusWithin);
        Key(buttons[0],System.Windows.Input.Key.End);await Settle();
        Check("End activates and reveals last panel",buttons[^1].IsKeyboardFocusWithin && AutomationProperties.GetItemStatus(buttons[^1])==Localization.Text("Selected") && viewport.HorizontalOffset>0 && Visible(buttons[^1],viewport));
        Key(buttons[^1],System.Windows.Input.Key.Home);await Settle();
        Check("Home activates and reveals first panel",buttons[0].IsKeyboardFocusWithin && AutomationProperties.GetItemStatus(buttons[0])==Localization.Text("Selected") && Visible(buttons[0],viewport));
        Key(buttons[0],System.Windows.Input.Key.Right);await Settle();
        Check("Right activates the next panel",buttons[1].IsKeyboardFocusWithin && AutomationProperties.GetItemStatus(buttons[1])==Localization.Text("Selected"));
        Key(buttons[1],System.Windows.Input.Key.Left);await Settle();
        Check("Left returns to the previous panel",buttons[0].IsKeyboardFocusWithin && AutomationProperties.GetItemStatus(buttons[0])==Localization.Text("Selected"));
        Save("keyboard-home");
        var rapid=new SettingsDraft(s);foreach(string style in new[]{"Icons","Bars","Dots","IconsLabels"}){rapid.Working.PanelNavigationStyle=style;rapid.ApplyTo(s,candidate=>app.Store.Save("settings",candidate));app.ChangeSettings();}
        await Settle();Check("rapid Apply settles on the last chosen style",s.PanelNavigationStyle=="IconsLabels" && app.Store.Load<Settings>("settings").PanelNavigationStyle=="IconsLabels" && Tabs().All(button=>button.Content is StackPanel row && row.Children.OfType<TextBlock>().Any()));
        File.WriteAllText(Path.Combine(directory,"panel-navigation-notes.txt"),"Native WPF checks use the isolated diagnostic profile and application-owned synthetic content. Styles, Apply persistence, old-independent launch settings, complete labels, both wheel axes, disabled swipe mode, keyboard focus/selection and scrolling are exercised. Captures use the real island visual tree; no physical multi-monitor or DPI change was performed.");
        static bool Visible(FrameworkElement element,FrameworkElement viewport)
        {var rect=element.TransformToAncestor(viewport).TransformBounds(new Rect(element.RenderSize));return rect.Left>=-1 && rect.Right<=viewport.ActualWidth+1;}
        void Save(string name)
        {
            island.UpdateLayout();var full=new RenderTargetBitmap((int)Math.Ceiling(island.ActualWidth),(int)Math.Ceiling(island.ActualHeight),96,96,PixelFormats.Pbgra32);full.Render(island);
            int width=Math.Min(full.PixelWidth,(int)Math.Ceiling(island.PaintedWidth)),height=Math.Min(full.PixelHeight,(int)Math.Ceiling(island.PaintedHeight));
            var crop=new CroppedBitmap(full,new Int32Rect(Math.Max(0,(full.PixelWidth-width)/2),0,width,height));var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(crop));using var file=File.Create(Path.Combine(directory,"panel-navigation-"+name+".png"));encoder.Save(file);
        }
    }
}

using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
namespace MayBi;

public sealed partial class SettingsWindow
{
    private ScrollViewer? tabsViewport;
    private Border? sidebarReadingSurface;
    private void ApplySidebarReadingMaterial(){if(sidebarReadingSurface!=null)sidebarReadingSurface.Background=!Accessibility.HighContrast&&Draft.MayFinderStyle=="Glass"?GlassTransparency.Apply(UI.Brush("#C0172D3D"),Draft,.4):SettingsTheme.Void;}
    private FrameworkElement SidebarNavigation(StackPanel navigation)
    {
        navigation.Margin=new(12,10,12,12);
        tabsViewport=new ScrollViewer{Content=navigation,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,CanContentScroll=false};
        UI.LocalizedName(tabsViewport,"Settings category viewport");
        navigation.PreviewKeyDown+=(_,e)=>
        {
            if(e.Key is not (Key.Up or Key.Down or Key.Home or Key.End))return;
            var buttons=navigationButtons.Values.Where(b=>b.Visibility==Visibility.Visible).ToArray();int at=Array.FindIndex(buttons,b=>b.IsKeyboardFocusWithin);if(at<0)return;
            int next=e.Key==Key.Home?0:e.Key==Key.End?buttons.Length-1:Math.Clamp(at+(e.Key==Key.Up?-1:1),0,buttons.Length-1);
            buttons[next].Focus();buttons[next].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;
        };
        var border=sidebarReadingSurface=new Border{Child=tabsViewport,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(0,0,1,0),Background=SettingsTheme.Void};
        UI.LocalizedName(border,"Settings sidebar");return border;
    }
    private void EnsureActiveTab()
    {
        if(tabsViewport==null||!navigationButtons.TryGetValue(current,out var button))return;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>
        {
            if(!button.IsLoaded||tabsViewport==null)return;
            var point=button.TranslatePoint(new Point(),tabsViewport);
            if(point.Y<0)tabsViewport.ScrollToVerticalOffset(tabsViewport.VerticalOffset+point.Y);
            else if(point.Y+button.ActualHeight>tabsViewport.ViewportHeight)tabsViewport.ScrollToVerticalOffset(tabsViewport.VerticalOffset+point.Y+button.ActualHeight-tabsViewport.ViewportHeight);
        });
    }
}

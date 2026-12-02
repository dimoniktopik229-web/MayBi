using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class MayStageWindow
{
    private ContextMenu? openMenu;
    private DockWindowIdentity menuWindow;
    private IntPtr foregroundAtMenuOpen;
    private string menuMonitor="";

    private void PresentStageMenu(StageCard card,ContextMenu menu)
    {
        CloseStageMenu();
        var anchor=card.Root;
        if(closed||!IsVisible||!anchor.IsLoaded||!anchor.IsVisible)return;
        foregroundAtMenuOpen=Native.GetForegroundWindow();
        menuWindow=new(card.Window.Handle,card.Window.Pid);
        menuMonitor=Monitor;
        openMenu=menu;
        MenuOpen=true;
        menu.PlacementTarget=anchor;
        menu.Background=MayFinderAppearance.Surface;
        menu.Foreground=MayFinderAppearance.Ink;
        menu.BorderBrush=MayFinderAppearance.Line;
        menu.Closed+=StageMenuClosed;
        anchor.Unloaded+=StageMenuAnchorUnloaded;
        anchor.ContextMenu=menu;
        menu.IsOpen=true;
        if(!menu.IsOpen)CloseStageMenu();
    }

    private void StageMenuClosed(object sender,RoutedEventArgs args)
    {
        if(ReferenceEquals(sender,openMenu))CloseStageMenu();
    }

    private void StageMenuAnchorUnloaded(object sender,RoutedEventArgs args)
    {
        if(ReferenceEquals(sender,openMenu?.PlacementTarget))CloseStageMenu();
    }

    private void CloseStageMenu()
    {
        if(openMenu is not {} menu)return;
        openMenu=null;
        MenuOpen=false;
        menuWindow=default;
        foregroundAtMenuOpen=IntPtr.Zero;
        menuMonitor="";
        menu.Closed-=StageMenuClosed;
        if(menu.PlacementTarget is FrameworkElement anchor)
        {
            anchor.Unloaded-=StageMenuAnchorUnloaded;
            menu.IsOpen=false;
            if(ReferenceEquals(anchor.ContextMenu,menu))anchor.ContextMenu=null;
        }
        else menu.IsOpen=false;
    }

    private void ObserveStageMenuForeground(IntPtr foreground,IntPtr stage)
    {
        // Stage is non-activating. The app that was already foreground when
        // the menu opened is benign, as are this menu and its own child HWNDs.
        if(openMenu is not {} menu||foreground==IntPtr.Zero||foreground==foregroundAtMenuOpen||foreground==stage)return;
        if(PresentationSource.FromVisual(menu) is HwndSource source&&source.Handle==foreground)return;
        if(!ContainsOpenSubmenu(menu,foreground))CloseStageMenu();
    }

    private static bool ContainsOpenSubmenu(ItemsControl menu,IntPtr foreground)
    {
        foreach(var item in menu.Items.OfType<MenuItem>())
        {
            if(!item.IsSubmenuOpen)continue;
            if(item.Template?.FindName("PART_Popup",item) is Popup {Child:Visual child}&&
                PresentationSource.FromVisual(child) is HwndSource source&&source.Handle==foreground)return true;
            if(ContainsOpenSubmenu(item,foreground))return true;
        }
        return false;
    }
}

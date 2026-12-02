using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

internal static class MayStageMenuDiagnostics
{
    internal static async Task Run(App app,MayDockCoordinator manager,MayStageWindow stage,DockWindow[] entries,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!manager.Fixture||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Stage menu probes require isolated synthetic windows.");

        ContextMenu Open(DockWindow window)
        {
            var button=(Button)(stage.DiagnosticCardRoot(window.Handle)??throw new InvalidOperationException("Missing synthetic card."));
            button.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Right){RoutedEvent=UIElement.PreviewMouseRightButtonUpEvent});
            return button.ContextMenu??throw new InvalidOperationException("Stage card did not present a menu.");
        }

        var prior=Native.GetForegroundWindow();
        var menu=Open(entries[0]);await Task.Delay(70);
        stage.ObserveForeground(prior);
        var branch=menu.Items.OfType<MenuItem>().First(item=>item.HasItems);
        branch.IsSubmenuOpen=true;await Task.Delay(90);
        if(branch.Template?.FindName("PART_Popup",branch) is Popup {Child:Visual visual}&&PresentationSource.FromVisual(visual) is HwndSource submenu)
        {
            stage.ObserveForeground(submenu.Handle);
            check("Stage keeps the root menu open when focus moves into its child popup",menu.IsOpen&&branch.IsSubmenuOpen&&stage.MenuOpen);
        }
        else check("Stage keeps the root menu open when focus moves into its child popup",false);
        stage.ObserveForeground(entries.First(entry=>entry.Handle!=prior).Handle);
        check("Changing to an outside foreground HWND closes Stage menu and releases its reveal lease",!menu.IsOpen&&!stage.MenuOpen);
        menu.IsOpen=false;

        menu=Open(entries[0]);await Task.Delay(50);
        manager.SetFixture(entries.Skip(1).ToArray());
        check("A Stage menu closes as soon as its source card leaves Stage",!menu.IsOpen&&!stage.MenuOpen);
        menu.IsOpen=false;
        manager.SetFixture(entries);await Task.Delay(60);

        menu=Open(entries[0]);await Task.Delay(50);
        stage.SetVisible(false,true);
        check("Hiding Stage closes the menu and clears its reveal lease",!menu.IsOpen&&!stage.MenuOpen&&!stage.IsVisible);
        stage.SetVisible(true,true);await Task.Delay(60);

        var visibility=VisibilityCoordinator.For(app);var snapshot=visibility.Current;
        bool hideFullscreen=app.Settings.HideFullscreen;
        menu=Open(entries[0]);await Task.Delay(50);
        try
        {
            app.Settings.HideFullscreen=true;
            visibility.DiagnosticPublish(snapshot with{Eligible=true,Monitor=stage.Monitor,Captioned=false,Frame=stage.ScreenPixels,WindowBounds=stage.ScreenPixels,RuleWindow=entries[1].Handle,Foreground=Native.GetForegroundWindow()});
            check("Stage menu closes when a fullscreen window suppresses the surface",visibility.Current.FullscreenManaged&&!menu.IsOpen&&!stage.MenuOpen&&!stage.IsVisible);
        }
        finally{app.Settings.HideFullscreen=hideFullscreen;menu.IsOpen=false;visibility.DiagnosticPublish(snapshot);}
    }
}

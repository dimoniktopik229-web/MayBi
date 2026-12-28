using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace MayBi;

internal static class MayFinderRightCapsuleDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Right capsule fixtures require an isolated profile.");
        var finder=app.MayFinder??throw new InvalidOperationException("MayFinder is unavailable.");
        bool right=app.Settings.MayFinderRightCapsuleEnabled,left=app.Settings.MayFinderTrafficEnabled;
        string source=app.Settings.MayFinderLeftSlot;
        bool visible=island.IsVisible;
        try
        {
            app.Settings.MayFinderRightCapsuleEnabled=true;
            app.Settings.MayFinderTrafficEnabled=true;app.Settings.MayFinderLeftSlot="Network";
            if(!island.IsVisible)island.Show();app.ChangeSettings();await Task.Delay(80);
            check("Right capsule begins visible in the isolated fixture",finder.ToolsWindow.IsVisible);
            finder.ShowPanel("control",finder.ToolsWindow);await Task.Delay(80);
            check("Right capsule opens its owned control panel",finder.FlyoutWindow.IsVisible);
            app.Settings.MayFinderRightCapsuleEnabled=false;app.ChangeSettings();await Task.Delay(80);
            check("Disabling right capsule closes its panel and preserves left capsule",!finder.ToolsWindow.IsVisible&&!finder.FlyoutWindow.IsVisible&&finder.TrafficWindow.IsVisible);
            int builds=finder.PanelBuildCount;
            finder.ShowPanel("control",finder.ToolsWindow);
            check("A stale right capsule invoker cannot reopen its hidden panel",finder.PanelBuildCount==builds&&!finder.FlyoutWindow.IsVisible);
            island.Hide();island.Show();finder.DiagnosticPositionCapsules();app.ChangeSettings();await Task.Delay(80);
            check("Island reveal, positioning and settings rebuild keep right capsule off",!finder.ToolsWindow.IsVisible&&finder.TrafficWindow.IsVisible);
            finder.ShowPanel("control",finder.TrafficWindow);await Task.Delay(80);
            check("Left capsule can still open quick controls while right capsule is off",finder.FlyoutWindow.IsVisible);
            app.ChangeSettings();await Task.Delay(80);
            check("Rebuilding settings preserves a left-owned popup",finder.FlyoutWindow.IsVisible);
            finder.HidePanel();
            finder.ShowPanel("tools");await Task.Delay(80);
            check("Programmatic tool launches remain available while right capsule is off",finder.FlyoutWindow.IsVisible);
            finder.HidePanel();
            app.Settings.MayFinderRightCapsuleEnabled=true;app.ChangeSettings();await Task.Delay(80);
            check("Reenabling right capsule restores controls without changing left content",finder.ToolsWindow.IsVisible&&app.Settings.MayFinderLeftSlot=="Network");
        }
        finally
        {
            finder.HidePanel();app.Settings.MayFinderRightCapsuleEnabled=right;
            app.Settings.MayFinderTrafficEnabled=left;app.Settings.MayFinderLeftSlot=source;app.ChangeSettings();
            if(!visible)island.Hide();
        }
    }
}

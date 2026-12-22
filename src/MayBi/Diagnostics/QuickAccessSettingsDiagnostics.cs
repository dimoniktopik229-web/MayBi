using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Interop;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MayBi;

internal static class QuickAccessSettingsDiagnostics
{
    internal static async Task Capture(App app,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Quick access Settings checks require an isolated profile.");
        var s=app.Settings;s.QuickAccessTiles=QuickAccessCatalog.Defaults();s.SettingsMaterial="Solid";s.SettingsShowAll=false;s.UiLanguage="ru";Localization.Configure(s);app.ChangeSettings();
        string[] pages=s.Widgets.Select(widget=>widget.Id+":"+widget.Enabled).ToArray();
        string[] hover=s.HoverViews.Select(widget=>widget.Id+":"+widget.Enabled).ToArray();
        string[] tools=s.Tools.Select(widget=>widget.Id+":"+widget.Enabled).ToArray();
        var window=new SettingsWindow(app){Width=1100,Height=850};
        Border Section()=>Diagnostics.Descendants(window).OfType<Border>().Single(border=>border.Tag as string=="Quick access tiles");
        CheckBox[] Switches()=>Diagnostics.Descendants(Section()).OfType<CheckBox>().ToArray();
        Button[] Grips()=>Diagnostics.Descendants(Section()).OfType<Button>().Where(button=>button.Content as string=="⠿").ToArray();
        Settings Read(){var settings=app.Store.Load<Settings>("settings");settings.Normalize();return settings;}
        async Task Settled(){await Task.Delay(450);window.UpdateLayout();}
        void Evidence(string stage)
        {
            var persisted=Read();
            var evidence=new{stage,ui=Switches().Select(toggle=>new{caption=UI.Identity(toggle),enabled=toggle.IsChecked}).ToArray(),live=s.QuickAccessTiles.Select(tile=>new{tile.Id,tile.Enabled}).ToArray(),saved=persisted.QuickAccessTiles.Select(tile=>new{tile.Id,tile.Enabled}).ToArray(),active=window.IsActive,foreground=Native.GetForegroundWindow()==new WindowInteropHelper(window).Handle,focus=Keyboard.FocusedElement is DependencyObject focused?UI.Identity(focused):"",saveSucceeded=app.SettingsSaveSucceeded};
            File.AppendAllText(Path.Combine(directory,"quick-access-settings-state.jsonl"),JsonSerializer.Serialize(evidence)+Environment.NewLine);
        }
        async Task Toggle(CheckBox target)
        {
            target.BringIntoView();target.Focus();
            // The isolated diagnostics runner cancels physical key input globally.
            // Reproduce ToggleButton's state-before-Click sequence, then run the
            // real production Click handler and wait for its normal Save timer.
            target.IsChecked=target.IsChecked!=true;target.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            await Settled();Evidence("toggle:"+UI.Identity(target));
        }
        async Task MoveUp(Button target)
        {
            target.BringIntoView();target.Focus();
            // This is the exact routed command executed by the grip's Alt+Up handler.
            SettingsWindow.WidgetOrderMoveUp.Execute(null,target);
            await Settled();Evidence("move-up");
        }
        void Save(string name)
        {
            window.UpdateLayout();var form=Diagnostics.Descendants(window).OfType<ScrollViewer>().Single(view=>UI.Identity(view)=="Settings form viewport");
            double top=Section().TransformToAncestor(form).Transform(new Point()).Y+form.VerticalOffset;
            form.ScrollToVerticalOffset(Math.Max(0,top-12));window.UpdateLayout();
            StartVisualDiagnostics.Save(window,Path.Combine(directory,"quick-access-settings-"+name+".png"));
        }
        try
        {
            window.Show();await Task.Delay(150);window.OpenCategory("Content");await Task.Delay(150);Save("default");
            Diagnostics.Descendants(Section()).OfType<Button>().Single(button=>UI.Identity(button)=="quick-access-add").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            check("Quick access Settings section is visible in the real essentials page",Section().IsVisible && Switches().Length==QuickAccessCatalog.Entries.Count && Grips().Length==QuickAccessCatalog.Entries.Count);
            Evidence("initial");await Toggle(Switches()[0]);
            check("Quick access production switch callback persists through debounce and Normalize",!Read().QuickAccessTiles.Single(tile=>tile.Id=="tools-record").Enabled && !s.QuickAccessTiles[0].Enabled);
            // The original settings page remains open after Normalize replaced its lists.
            // Alt+Up must act on the new live tile collection, retaining the disabled tile.
            await MoveUp(Grips()[1]);
            var reordered=Read();
            check("Quick access Alt+Up production command persists the live tile order after an earlier save",reordered.QuickAccessTiles[0].Id=="tools-ocr" && reordered.QuickAccessTiles[1].Id=="tools-record" && !reordered.QuickAccessTiles[1].Enabled);
            await Toggle(Switches()[1]);
            check("Quick access native toggle after reorder saves the matching tile",Read().QuickAccessTiles.Single(tile=>tile.Id=="tools-record").Enabled);
            Save("reordered");
            // Use the actual switch handler for every tile, including the final unchecked row.
            foreach(var toggle in Switches().Where(toggle=>toggle.IsChecked==true).ToArray())await Toggle(toggle);
            var empty=Read();
            check("Quick access native all-unchecked selection survives save and reload",empty.QuickAccessTiles.Count==QuickAccessCatalog.Entries.Count && empty.QuickAccessTiles.All(tile=>!tile.Enabled));
            check("Quick access tile edits preserve the full existing page order and states",empty.Widgets.Select(widget=>widget.Id+":"+widget.Enabled).SequenceEqual(pages));
            check("Quick access tile edits never reorder or toggle hover pages or legacy tools",empty.HoverViews.Select(widget=>widget.Id+":"+widget.Enabled).SequenceEqual(hover) && empty.Tools.Select(widget=>widget.Id+":"+widget.Enabled).SequenceEqual(tools));
            Save("empty");
            File.WriteAllText(Path.Combine(directory,"quick-access-settings-capture-notes.txt"),"Real native Settings window in an isolated synthetic profile. Screenshots use its actual form viewport and scroll position. The diagnostic runner cancels all physical keyboard input. Switch checks invoke the actual production Click callback after the normal checkbox state change; reorder invokes the exact routed command used by the grip Alt+Up handler. UI/live/saved values and focus/foreground evidence are written to quick-access-settings-state.jsonl. Each change waits for the normal 180 ms debounced save; persistence is checked by Store.Load followed by Normalize. No manual preference save is used for these interactions.");
        }
        finally{window.Close();}
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

internal static class StatusTabDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Status tab checks require isolated diagnostics.");
        var s=app.Settings;
        s.UiLanguage="ru";s.SettingsShowAll=true;s.CompactLayout=true;s.StatusTabEnabled=true;
        s.ReduceMotion=true;s.HideFullscreen=s.HideMaximized=s.AlwaysTucked=false;s.NotificationDelivery="Off";
        s.Clock24Hour=true;s.PanelAutoHeight=false;s.PanelWidth=526;s.PanelMaxHeight=417;s.PanelScale=1;s.PanelPadding=26;s.Width=320;s.Height=34;
        s.Widgets=[new(){Id="clock"},new(){Id="battery"},new(){Id="media"},new(){Id="system"}];
        s.Normalize();Localization.Configure(s);
        foreach(var widget in s.Widgets)widget.Enabled=widget.Id is "clock" or "battery" or "media" or "system";
        string originalWidgets=JsonSerializer.Serialize(s.Widgets);
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        T Field<T>(object host,string name)=>(T)host.GetType().GetField(name,flags)!.GetValue(host)!;
        Dictionary<string,Button> Tabs()=>Field<Dictionary<string,Button>>(island,"compactTabs");
        async Task Settle(){await Task.Delay(120);island.UpdateLayout();}
        app.ChangeSettings();island.Reveal(false);island.SelectPage("status",false);await Settle();
        check("Status is initially available and selected",Tabs().ContainsKey("status")&&island.ActivePage=="status");
        StartVisualDiagnostics.Save(island,Path.Combine(directory,"status-tab-panel-visible.png"));
        var window=new SettingsWindow(app){Width=1340,Height=900};
        try
        {
            window.Show();window.OpenCategory("Content");await Settle();
            var section=SettingsWindow.SettingTree(window).OfType<Expander>().First(item=>UI.Identity(item)=="section:Enabled widgets & order");
            section.IsExpanded=true;window.UpdateLayout();
            var toggle=SettingsWindow.SettingTree(window).OfType<CheckBox>().First(item=>UI.Identity(item)=="Show Status tab");
            toggle.Focus();toggle.IsChecked=false;await Settle();
            var draft=Field<SettingsDraft>(window,"settingsDraft");
            check("Status switch edits the draft without hiding the live tab",!draft.Working.StatusTabEnabled&&s.StatusTabEnabled&&Tabs().ContainsKey("status"));
            check("Status switch has a localized accessible name",AutomationProperties.GetName(toggle)==Localization.Text("Show Status tab")&&toggle.Focusable);
            var preview=new IslandProfilePreview(draft.Working,false);
            check("Draft compact preview removes Status",!preview.PanelPages.Contains("status"));
            ActivityVisual Wave(double width,double height,bool slender)=>new(){Width=width,Height=height,Slender=slender};
            var fallback=preview.Panel(480,"status",null,Wave);
            fallback.Measure(new Size(480,double.PositiveInfinity));
            fallback.Arrange(new Rect(fallback.DesiredSize));
            fallback.UpdateLayout();
            var previewTabs=Diagnostics.Descendants(fallback).OfType<Button>().Where(button=>AutomationProperties.GetAutomationId(button).StartsWith("IslandProfilePanel:",StringComparison.Ordinal)).ToArray();
            check("Direct preview selection falls back to an available tab",previewTabs.Any(button=>AutomationProperties.GetItemStatus(button)==Localization.Text("Selected"))&&
                previewTabs.All(button=>AutomationProperties.GetAutomationId(button)!="IslandProfilePanel:status"));
            var closed=preview.Closed(320,34,480,false,Wave);
            check("Hidden Status preserves the closed preview clock",Diagnostics.Descendants(closed).OfType<TextBlock>().Any(text=>text.Visibility==Visibility.Visible&&text.Text.Contains("12:30",StringComparison.Ordinal)));
            StartVisualDiagnostics.Save(window,Path.Combine(directory,"status-tab-settings-hidden.png"));
            SettingsWindow.SettingTree(window).OfType<Button>().First(button=>UI.Identity(button)=="Apply changes").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Settle();
            check("Applying hidden Status removes runtime navigation and selects a safe fallback",!s.StatusTabEnabled&&!Tabs().ContainsKey("status")&&island.ActivePage!="status"&&Tabs().ContainsKey(island.ActivePage));
            check("Status changes preserve Clock and Battery preferences",JsonSerializer.Serialize(s.Widgets)==originalWidgets);
            island.SelectPage("status",false);await Settle();
            check("Direct route cannot reopen hidden Status",island.ActivePage!="status");
            island.Collapse();await Settle();
            check("Hidden Status preserves the live closed clock",Field<TextBlock>(island,"compactClock").Visibility==Visibility.Visible);
            island.Reveal(false);await Settle();
            StartVisualDiagnostics.Save(island,Path.Combine(directory,"status-tab-panel-hidden.png"));
        }
        finally{window.Close();}
        s.Widgets.First(widget=>widget.Id=="media").Enabled=false;app.ChangeSettings();island.Reveal(false);await Settle();
        check("Hiding the last available Status page leaves a safe empty panel",Tabs().Count==0&&island.ActivePage=="media");
        s.Widgets=JsonSerializer.Deserialize<List<WidgetSetting>>(originalWidgets)!;
        s.CompactLayout=false;app.ChangeSettings();island.Reveal(false);await Settle();
        check("Classic layout preserves clock and battery cards while Status is hidden",IslandPanelPresentation.Widgets(s).Any(widget=>widget.Id=="clock")&&IslandPanelPresentation.Widgets(s).Any(widget=>widget.Id=="battery"));
        check("System monitor stays excluded from all island layouts",!IslandPanelPresentation.Widgets(s).Any(widget=>widget.Id=="system"));
        s.CompactLayout=true;s.StatusTabEnabled=true;app.ChangeSettings();island.Reveal(false);island.SelectPage("status",false);await Settle();
        check("Re-enabling Status restores the original tab and preferences",Tabs().ContainsKey("status")&&island.ActivePage=="status"&&JsonSerializer.Serialize(s.Widgets)==originalWidgets);
        foreach(bool compact in new[]{true,false})
        {
            string layout=compact?"compact":"classic";
            s.CompactLayout=compact;s.StatusTabEnabled=true;
            s.Widgets=JsonSerializer.Deserialize<List<WidgetSetting>>(originalWidgets)!;
            app.ChangeSettings();island.Reveal(false);if(compact)island.SelectPage("status",false);await Settle();
            var monitorSettings=new SettingsWindow(app){Width=1340,Height=900};
            try
            {
                monitorSettings.Show();monitorSettings.OpenCategory("Content");await Settle();
                CheckBox FindSystem()
                {
                    var section=SettingsWindow.SettingTree(monitorSettings).OfType<Expander>().First(
                        item=>UI.Identity(item)=="section:Enabled widgets & order");
                    section.IsExpanded=true;monitorSettings.UpdateLayout();
                    return SettingsWindow.SettingTree(monitorSettings).OfType<CheckBox>().First(
                        item=>item.IsVisible&&AutomationProperties.GetAutomationId(item)=="widget-order:widgets:system");
                }
                void Command(string id)=>SettingsWindow.SettingTree(monitorSettings).OfType<Button>().First(
                    button=>UI.Identity(button)==id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var systemToggle=FindSystem();
                systemToggle.Focus();await Settle();
                string[] PreviewText()=>Diagnostics.Descendants(Field<Border>(monitorSettings,"appearancePreviewBody")).OfType<TextBlock>().Select(text=>text.Text).ToArray();
                bool Metrics()=>PreviewText().Any(text=>text.Contains("CPU",StringComparison.Ordinal)||text.Contains("RAM",StringComparison.Ordinal));
                check("Enabled System monitor has a contextual metrics sample: "+layout,Metrics());
                StartVisualDiagnostics.Save(monitorSettings,Path.Combine(directory,"system-widget-enabled-"+layout+".png"));
                systemToggle.IsChecked=false;systemToggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));await Settle();
                var monitorDraft=Field<SettingsDraft>(monitorSettings,"settingsDraft");
                check("Disabling System monitor removes preview metrics without applying or hiding Status: "+layout,
                    !Metrics()&&PreviewText().Contains(Localization.Text("Off"))&&!monitorDraft.Working.Widgets.Single(widget=>widget.Id=="system").Enabled&&
                    s.Widgets.Single(widget=>widget.Id=="system").Enabled&&monitorDraft.Working.StatusTabEnabled&&s.StatusTabEnabled);
                StartVisualDiagnostics.Save(monitorSettings,Path.Combine(directory,"system-widget-disabled-"+layout+".png"));
                Command("Apply changes");await Settle();
                var liveBody=Field<StackPanel>(island,"body");
                check("Applying disabled System monitor removes runtime metrics while preserving other Status widgets: "+layout,
                    !s.Widgets.Single(widget=>widget.Id=="system").Enabled&&!island.MonitorPolling&&
                    !Field<StackPanel>(island,"monitorRows").IsDescendantOf(liveBody)&&!Field<TextBlock>(island,"cpu").IsDescendantOf(liveBody)&&
                    !Field<TextBlock>(island,"ram").IsDescendantOf(liveBody)&&Field<TextBlock>(island,"clock").IsDescendantOf(liveBody)&&
                    s.StatusTabEnabled&&s.Widgets.Single(widget=>widget.Id=="battery").Enabled&&(!compact||Tabs().ContainsKey("status")));
                var persisted=app.Store.Load<Settings>("settings");
                check("Saved System monitor remains off when preferences are reloaded: "+layout,
                    app.SettingsSaveSucceeded&&!persisted.Widgets.Single(widget=>widget.Id=="system").Enabled);
                systemToggle=FindSystem();systemToggle.Focus();await Settle();
                systemToggle.IsChecked=true;systemToggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));await Settle();
                check("Enabling System monitor in the draft restores its metrics sample: "+layout,
                    Metrics()&&monitorDraft.Working.Widgets.Single(widget=>widget.Id=="system").Enabled&&
                    !s.Widgets.Single(widget=>widget.Id=="system").Enabled);
                Command("Discard changes");await Settle();
                check("Cancel returns to the saved disabled System monitor: "+layout,
                    FindSystem().IsChecked==false&&!s.Widgets.Single(widget=>widget.Id=="system").Enabled);
            }
            finally{monitorSettings.Close();}
        }
        s.Widgets=JsonSerializer.Deserialize<List<WidgetSetting>>(originalWidgets)!;s.CompactLayout=true;s.StatusTabEnabled=true;app.ChangeSettings();
    }
}

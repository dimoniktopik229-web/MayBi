using System;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace MayBi;

internal static class SettingsPreviewRoutingTests
{
    internal static void Run(Action<string,Action> test)
    {
        test("Status tab stays visible when loading legacy settings",()=>
        {
            foreach(string json in new[]{"{}","{\"CompactLayout\":true}","{\"CompactLayout\":false}"})
                if(!JsonSerializer.Deserialize<Settings>(json)!.StatusTabEnabled)
                    throw new InvalidOperationException("A legacy profile hid the Status tab.");
        });
        test("Hidden Status tab removes its compact pages without changing widget and hover preferences",()=>
        {
            var settings=new Settings{StatusTabEnabled=false};
            settings.Widgets=[new(){Id="clock"},new(){Id="battery"},new(){Id="system"},new(){Id="media"}];
            var saved=JsonSerializer.Serialize(settings.Widgets);
            var hover=HoverPagePolicy.Pages(settings);
            if(!IslandPanelPresentation.Pages(IslandPanelPresentation.Widgets(settings,"clock")).SequenceEqual(new[]{"media"}) ||
                !settings.Widgets.Where(widget=>widget.Id is "clock" or "battery").All(widget=>widget.Enabled))
                throw new InvalidOperationException("Status remained in compact navigation or a widget was disabled.");
            settings.StatusTabEnabled=true;
            if(!IslandPanelPresentation.Pages(IslandPanelPresentation.Widgets(settings)).SequenceEqual(new[]{"status","media"}) ||
                JsonSerializer.Serialize(settings.Widgets)!=saved || !HoverPagePolicy.Pages(settings).SequenceEqual(hover))
                throw new InvalidOperationException("Re-enabling Status did not restore the same widget preferences.");
        });
        test("Status visibility preserves classic cards and invalidates compact content only",()=>
        {
            var settings=new Settings{CompactLayout=false,StatusTabEnabled=false};
            settings.Widgets=[new(){Id="clock"},new(){Id="battery"},new(){Id="system"}];
            if(!IslandPanelPresentation.Widgets(settings).Select(widget=>widget.Id).SequenceEqual(new[]{"clock","battery"}))
                throw new InvalidOperationException("Classic cards changed or system monitor returned to the island.");
            var classic=OverlaySettingsState.Capture(settings);
            settings.StatusTabEnabled=true;
            if(OverlaySettingsState.Capture(settings)!=classic)
                throw new InvalidOperationException("Status visibility rebuilt a classic panel that has no tabs.");
            settings.CompactLayout=true;
            var visible=OverlaySettingsState.Capture(settings);
            settings.StatusTabEnabled=false;
            var hidden=OverlaySettingsState.Capture(settings);
            if(visible.Content==hidden.Content || visible.Reflow!=hidden.Reflow || visible.Geometry!=hidden.Geometry || visible.Hotkeys!=hidden.Hotkeys)
                throw new InvalidOperationException("Status visibility did not invalidate compact content independently.");
        });
        test("Status visibility participates in drafts, layout profiles, reset and undo",()=>
        {
            var live=new Settings();
            var draft=new SettingsDraft(live);
            draft.Working.StatusTabEnabled=false;
            if(!live.StatusTabEnabled || !draft.IsDirty || !draft.ApplyTo(live) || live.StatusTabEnabled)
                throw new InvalidOperationException("Status visibility bypassed draft application.");
            var profile=new Settings();
            CustomizationProfile.Import(CustomizationProfile.Export(live),profile);
            if(profile.StatusTabEnabled || !PreferenceReset.ResetCandidate(live,"Content").StatusTabEnabled)
                throw new InvalidOperationException("Status visibility was omitted from a profile or Content reset.");
            if(!SettingsWindow.ChangedUndoValues(JsonSerializer.SerializeToElement(new Settings()),JsonSerializer.SerializeToElement(live)).ContainsKey(nameof(Settings.StatusTabEnabled)))
                throw new InvalidOperationException("Status visibility was omitted from visual Undo.");
        });
        test("Compact island pet grows without reaching the maximum silhouette height",()=>
        {
            if(IslandPanelPresentation.CharacterSize(28)!=26 ||
                IslandPanelPresentation.CharacterSize(32)!=30 ||
                IslandPanelPresentation.CharacterSize(41)!=35 ||
                IslandPanelPresentation.CharacterSize(72)!=35)
                throw new InvalidOperationException("The compact character should grow by 2–3 DIPs and keep clearance.");
        });
        var context=typeof(SettingsWindow).GetMethod("UsesContextRail",BindingFlags.Static|BindingFlags.NonPublic)!;
        foreach(var category in SettingsWindow.AuditCategories)
        {
            string id=category.Id;
            test("Settings contextual preview route for "+id,()=>
            {
                // Settings v3: every live page, the studio pages included, uses the shared full-width preview card.
                // Sounds has nothing to look at: its cards play instead (mockup v3-27). Speed and profiles
                // show their own tiles instead of the card (mockup mk34-34).
                bool usesSharedPreview=id is not ("Home" or "Updates" or "Colors" or "Sounds" or "Performance" or "ModeFeatures");
                if((bool)context.Invoke(null,[id])! != usesSharedPreview)
                    throw new InvalidOperationException("Unexpected shared preview route: "+id);
            });
        }
    }
}

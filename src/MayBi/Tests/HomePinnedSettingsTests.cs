using System;
using System.Linq;

namespace MayBi;

internal static class HomePinnedSettingsTests
{
    internal static void Run(Action<string,Action> test)
    {
        test("Home pins keep the first eight known unique IDs in order",()=>
        {
            var settings=new Settings
            {
                HomePinnedSettings=["unknown","island.hover-delay","island.hover-delay",null!,"start.content",
                    "capsules.left-auto-hide","appearance.reduce-motion","notifications.animation",
                    "dock.shared-app-icons","island.hover-preview","start.greeting","notifications.quiet-hours"]
            };
            settings.Normalize();
            Assert(settings.HomePinnedSettings.SequenceEqual(new[]{"island.hover-delay","start.content",
                "capsules.left-auto-hide","appearance.reduce-motion","notifications.animation","dock.shared-app-icons",
                "island.hover-preview","start.greeting"}),"The saved order or cap changed.");
            settings.HomePinnedSettings=null!;
            settings.Normalize();
            Assert(settings.HomePinnedSettings.Count==0,"Null pins should load as an empty list.");
        });
        test("Home pins registry IDs are unique and every control round-trips",()=>
        {
            var entries=HomePinRegistry.All;
            Assert(entries.Count>=20 && entries.Select(entry=>entry.Id).Distinct(StringComparer.Ordinal).Count()==entries.Count,
                "Too few settings or duplicate IDs.");
            foreach(var entry in entries)
            {
                var settings=new Settings();
                switch(entry)
                {
                    case HomePinToggle toggle:
                        bool initial=toggle.Get(settings);
                        toggle.Set(settings,!initial);
                        Assert(toggle.Get(settings)==!initial,entry.Id);
                        toggle.Set(settings,initial);
                        Assert(toggle.Get(settings)==initial,entry.Id);
                        break;
                    case HomePinSlider slider:
                        double original=slider.Get(settings);
                        Assert(slider.Step>0 && slider.Min<slider.Max && original>=slider.Min && original<=slider.Max,entry.Id);
                        foreach(double value in new[]{slider.Min,slider.Max,original})
                        {
                            slider.Set(settings,value);
                            Assert(Math.Abs(slider.Get(settings)-value)<.0001,entry.Id);
                        }
                        break;
                    case HomePinChoice choice:
                        string previous=choice.Get(settings);
                        Assert(choice.Options.Count>1 && choice.Options.Any(option=>option.Key==previous),entry.Id);
                        foreach(var option in choice.Options)
                        {
                            choice.Set(settings,option.Key);
                            Assert(choice.Get(settings)==option.Key,entry.Id);
                        }
                        choice.Set(settings,previous);
                        Assert(choice.Get(settings)==previous,entry.Id);
                        break;
                    default: throw new InvalidOperationException(entry.Id);
                }
            }
        });
        test("Home pins move one slot and preserve the order at both ends",()=>
        {
            var pins=new Settings{HomePinnedSettings=["island.hover-delay","start.content","start.greeting"]}.HomePinnedSettings;
            Assert(HomePinRegistry.Move(pins,"start.content",-1),"Could not move the middle pin up.");
            Assert(pins.SequenceEqual(new[]{"start.content","island.hover-delay","start.greeting"}),"Wrong order after moving up.");
            Assert(!HomePinRegistry.Move(pins,"start.content",-1) && !HomePinRegistry.Move(pins,"start.greeting",1)
                && !HomePinRegistry.Move(pins,"unknown",1),"An out-of-bounds or missing pin moved.");
            Assert(HomePinRegistry.Move(pins,"start.content",1),"Could not move the first pin down.");
            Assert(pins.SequenceEqual(new[]{"island.hover-delay","start.content","start.greeting"}),"Wrong order after moving down.");
        });
        test("Home pins and their values stay in the draft until applied",()=>
        {
            var live=new Settings();
            var draft=new SettingsDraft(live);
            var pin=(HomePinToggle)HomePinRegistry.Get("appearance.reduce-motion");
            bool initial=pin.Get(live);
            draft.Working.HomePinnedSettings.Add(pin.Id);
            pin.Set(draft.Working,!initial);
            Assert(draft.IsDirty && live.HomePinnedSettings.Count==0 && pin.Get(live)==initial,"Draft changed live settings.");
            draft.ResetFrom(live);
            Assert(!draft.IsDirty && draft.Working.HomePinnedSettings.Count==0 && pin.Get(draft.Working)==initial,"Cancel left staged edits.");
            draft.Working.HomePinnedSettings.Add(pin.Id);
            pin.Set(draft.Working,!initial);
            Assert(draft.ApplyTo(live) && live.HomePinnedSettings.SequenceEqual(new[]{pin.Id}) && pin.Get(live)==!initial,
                "Apply missed the pin or its value.");
        });
    }

    private static void Assert(bool condition,string reason)
    {
        if(!condition)throw new InvalidOperationException(reason);
    }
}

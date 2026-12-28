using System;
using System.Windows;

namespace MayBi;

internal static class PetWindowReactionTests
{
    internal static void Run(Action<string,bool> check)
    {
        const string local = "local";
        var a = new IntPtr(1);
        var b = new IntPtr(2);
        Rect frame = new(25, 30, 830, 540);
        VisibilitySnapshot Window(IntPtr id, bool maximized = false, string monitor = local) =>
            new(1, 0, id, id, id, frame, frame, monitor, maximized, true);

        var reactions = new PetWindowReactionTracker();
        check("Pet window reactions seed the first foreground quietly", reactions.Observe(Window(a), local) == null);
        check("Pet window reactions ignore a location-only update", reactions.Observe(Window(a) with { Frame = new(50, 30, 830, 540) }, local) == null);
        check("Pet window reactions notice a different local window once", reactions.Observe(Window(b), local) == PetCue.WindowFocus && reactions.Observe(Window(b), local) == null);
        check("Pet window reactions distinguish maximize and restore", reactions.Observe(Window(b, true), local) == PetCue.WindowMaximized && reactions.Observe(Window(b, true), local) == null && reactions.Observe(Window(b), local) == PetCue.WindowRestored);

        var shell = Window(b) with { Foreground = new IntPtr(3), ExternalForeground = IntPtr.Zero };
        check("Pet window reactions ignore the transient shell and its dismissal", reactions.Observe(shell, local) == null && reactions.Observe(Window(b), local) == null);
        check("Pet window reactions ignore the foreground on another monitor", reactions.Observe(Window(a, monitor: "other"), local) == null && reactions.Observe(Window(a, true, "other"), local) == null);
        check("Pet window reactions ignore fullscreen and game windows", reactions.Observe(Window(b) with { FullscreenManaged = true }, local) == null && reactions.Observe(Window(a) with { Game = true }, local) == null);
        check("Pet window reactions ignore a cloaked or frame-less window", reactions.Observe(Window(b) with { Eligible = false }, local) == null && reactions.Observe(Window(b) with { Frame = Rect.Empty }, local) == null);
        check("Pet window reactions see an already-maximized window as a focus change", reactions.Observe(Window(b, true), local) == PetCue.WindowFocus);

        var policy=new PetReactionPolicy(_=>0);
        var settings=new Settings{PetCharacter="Orb"};
        check("Pet window reactions are exclusive to Spark",!policy.Accept(PetCue.WindowFocus,0,settings,true));
        settings.PetCharacter="Spark";
        check("Pet window reactions share a cooldown and wait for the active scene",!policy.Accept(PetCue.WindowFocus,0,settings,false) &&
            policy.Accept(PetCue.WindowFocus,0,settings,true) && !policy.Accept(PetCue.WindowMaximized,11_999,settings,true) &&
            policy.Accept(PetCue.WindowRestored,12_000,settings,true));
    }
}

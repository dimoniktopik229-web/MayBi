using System;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Input;

namespace MayBi;

public sealed partial class OverlayWindow
{
    private ContextMenu? quickMenu;

    private void InitializeQuickMenu()
    {
        root.MouseRightButtonUp+=(_,e)=>
        {
            if(e.Handled||QuickSettingsMenu.OwnedByControl(e.OriginalSource,root))return;
            OpenQuickMenu();e.Handled=true;
        };
        // The keyboard menu key on the closed island opens the same menu.
        compact.ContextMenu=new ContextMenu();
        compact.ContextMenuOpening+=(_,e)=>{e.Handled=true;OpenQuickMenu();};
        QuickSettingsMenu.AltClick(root,()=>app.Settings.AltClickSettings,()=>app.ShowSettings("Layout"));
    }

    // Static so the previews can draw it without a live island.
    internal static ContextMenu BuildQuickMenu(App app)
    {
        var quick=new QuickSettingsMenu(app,"menu-island",Localization.Text("Island"));
        quick.Stepper(Localization.Text("Width"),s=>(int)Math.Round(s.Width),(s,v)=>s.Width=v,20,(int)Settings.ClosedWidthMin,(int)Settings.ClosedWidthMax);
        var clock=Settings.ClosedClockPositions.Where(p=>p!="Center"||app.Settings.ClosedClockPosition=="Center")
            .Select(p=>(p,p=="Automatic"?"Auto":p)).ToList();
        quick.Choice(Localization.Text("Clock"),clock,s=>s.ClosedClockPosition,(s,v)=>s.ClosedClockPosition=v);
        quick.Toggle(Localization.Text("Tuck away to the edge"),s=>s.AlwaysTucked,(s,v)=>s.AlwaysTucked=v);
        quick.LocalToggle(Localization.Text("Pet on the island"),app.Assistant.Options.IslandCharacter,app.Assistant.SetIslandCharacter);
        quick.Menu.Items.Add(MayDockMenuLook.Line());
        quick.Menu.Items.Add(MayDockMenuLook.Toggle("menu-move",Localization.Text("Move & resize island"),app.Settings.DockUnlocked,_=>{app.Settings.DockUnlocked=!app.Settings.DockUnlocked;app.ChangeSettings();}));
        quick.Footer();
        quick.Menu.Items.Add(MayDockMenuLook.Row("menu-gear",Localization.Text("All island settings…"),()=>app.ShowSettings("Layout"),"MenuAccent"));
        return quick.Menu;
    }

    private void OpenQuickMenu()
    {
        if(userHidden)return;
        if(quickMenu!=null)quickMenu.IsOpen=false;
        StopHoverTimers();
        var menu=BuildQuickMenu(app);quickMenu=menu;
        menu.Closed+=(_,_)=>
        {
            if(quickMenu==menu)quickMenu=null;
            // The pointer may have left while the menu was open.
            if(peeking&&!PointerInside())leaveDelay.Start();
        };
        QuickSettingsMenu.Show(menu,root);
    }
}

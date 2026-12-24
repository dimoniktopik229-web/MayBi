using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal sealed partial class MayFinderWindow
{
    private ContextMenu? quickMenu;

    // Right click and Alt + click on either capsule.
    private void InitializeCapsuleQuickMenu()
    {
        foreach(var capsule in new Window[]{traffic,tools})
        {
            var host=capsule;
            host.MouseRightButtonUp+=(_,e)=>
            {
                if(e.Handled||host.Content is not FrameworkElement owner||QuickSettingsMenu.OwnedByControl(e.OriginalSource,host))return;
                HidePanel();
                if(quickMenu!=null)quickMenu.IsOpen=false;
                var menu=BuildCapsuleQuickMenu(app,host==traffic?"left":"right");quickMenu=menu;
                menu.Closed+=(_,_)=>{if(quickMenu==menu)quickMenu=null;QueueSmartHide();};
                QuickSettingsMenu.Show(menu,owner);e.Handled=true;
            };
            QuickSettingsMenu.AltClick(host,()=>app.Settings.AltClickSettings,()=>{HidePanel();app.ShowSettings("MayFinder");});
        }
    }

    internal static ContextMenu BuildCapsuleQuickMenu(App app,string capsule)
    {
        bool activity=capsule=="activity";
        var quick=new QuickSettingsMenu(app,"menu-capsule",Localization.Text("Capsules"));
        quick.Toggle(Localization.Text("Right capsule"),s=>s.MayFinderRightCapsuleEnabled,(s,v)=>s.MayFinderRightCapsuleEnabled=v);
        quick.Toggle(Localization.Text("Move with the mouse"),s=>s.CapsuleMove,(s,v)=>s.CapsuleMove=v);
        // These belong to the MayFinder capsules; the activity capsule hides with the island.
        if(!activity)
        {
            quick.Toggle(Localization.Text("Hide left capsule near windows"),s=>s.MayFinderLeftCapsuleAutoHide,(s,v)=>s.MayFinderLeftCapsuleAutoHide=v);
            quick.Toggle(Localization.Text("Hide right capsule near windows"),s=>s.MayFinderControlsAutoHide,(s,v)=>s.MayFinderControlsAutoHide=v);
        }
        quick.Menu.Items.Add(MayDockMenuLook.Line());
        quick.Footer();
        var back=MayDockMenuLook.Row("menu-link",Localization.Text("Return to the island"),()=>{if(app.Settings.CapsulePositions.Remove(capsule))app.ChangeSettings();});
        back.IsEnabled=app.Settings.CapsulePositions.ContainsKey(capsule);quick.Menu.Items.Add(back);
        quick.Menu.Items.Add(MayDockMenuLook.Row("menu-gear",Localization.Text(activity?"Capsule settings":"All capsule settings…"),()=>app.ShowSettings(activity?"ActivityCapsules":"MayFinder"),"MenuAccent"));
        return quick.Menu;
    }
}

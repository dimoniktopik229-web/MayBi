using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal sealed partial class MayDockWindow
{
    private bool GlassDockMenus=>app.Settings.ContextMenuStyle=="Glass";
    private static MenuItem DockMenuHeading(string caption)=>new()
    {
        Header=caption,IsEnabled=false,FontWeight=FontWeights.SemiBold,
        ToolTip=caption,MaxWidth=360
    };
    private static MenuItem DockParameters()=>new()
    {
        Header=Localization.Text("Parameters"),Icon=Icons.Create("settings",14,MayFinderAppearance.Ink)
    };
    private static bool DockMenuCaption(object item,params string[] captions)
        =>item is MenuItem row&&captions.Any(c=>Equals(row.Header,Localization.Text(c)));
    private MenuItem MayBiDockMenu()
    {
        var maybi=new MenuItem{Header="MayBi",Icon=Icons.Create("nav-launch",14,MayFinderAppearance.Ink)};
        var source=CreateDockMenu();var parameters=DockParameters();
        // Reuse the real dock actions and setting controls, including their
        // checked states and event handlers. No duplicate settings logic.
        foreach(object item in source.Items.Cast<object>().ToArray())
        {
            source.Items.Remove(item);
            if(item is Separator)continue;
            if(DockMenuCaption(item,"Add to MayDock","New application folder","New launch set"))maybi.Items.Add(item);
            else parameters.Items.Add(item);
        }
        maybi.Items.Add(Menu("Application library",()=>coordinator.OpenLibrary(this)));
        maybi.Items.Add(Menu("MayBi Start",()=>coordinator.OpenStart()));
        parameters.Items.Add(new Separator());
        parameters.Items.Add(Menu("MayBi settings",()=>{if(!coordinator.Fixture)app.ShowSettings();}));
        maybi.Items.Add(new Separator());maybi.Items.Add(parameters);
        maybi.Items.Add(new Separator());maybi.Items.Add(Menu("Quit MayBi",()=>{if(!coordinator.Fixture)app.Quit();}));
        return maybi;
    }
    private void OrganizeGlassItemMenu(ContextMenu menu,string caption,params string[] settings)
    {
        var parameters=DockParameters();
        foreach(object item in menu.Items.Cast<object>().ToArray())
            if(DockMenuCaption(item,settings)){menu.Items.Remove(item);parameters.Items.Add(item);}
        // Keep ordinary close and explicit forced termination separate from
        // app parameters. Pinning stays adjacent to the terminal actions.
        var terminal=menu.Items.Cast<object>().Where(item=>DockMenuCaption(item,
            "Keep in MayDock","Remove from MayDock","Close window","End application")).ToArray();
        foreach(object item in terminal)menu.Items.Remove(item);
        while(menu.Items.Count>0&&menu.Items[menu.Items.Count-1] is Separator)menu.Items.RemoveAt(menu.Items.Count-1);
        menu.Items.Insert(0,DockMenuHeading(caption));menu.Items.Insert(1,new Separator());
        if(parameters.Items.Count>0)menu.Items.Add(parameters);
        menu.Items.Add(MayBiDockMenu());
        if(terminal.Length>0)
        {
            menu.Items.Add(new Separator());
            foreach(object item in terminal)menu.Items.Add(item);
        }
    }
    private void OrganizeGlassDockMenu(ContextMenu menu)
    {
        var parameters=DockParameters();
        foreach(object item in menu.Items.Cast<object>().ToArray())
        {
            menu.Items.Remove(item);
            if(item is Separator)continue;
            // These actions live in the MayBi submenu; the rest are settings.
            if(!DockMenuCaption(item,"Add to MayDock","New application folder","New launch set"))parameters.Items.Add(item);
        }
        menu.Items.Add(DockMenuHeading("MayDock"));menu.Items.Add(new Separator());
        menu.Items.Add(parameters);menu.Items.Add(MayBiDockMenu());
    }
}

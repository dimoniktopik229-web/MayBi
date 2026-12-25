using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Quick settings in the right-click menu of the open Start.
internal sealed partial class CornerStartWindow
{
    private Shortcut? menuShortcut;

    private void AddQuickSettings(ContextMenu menu)
    {
        var refresh=new List<Action>();
        MenuItem Item(string title,string? icon,Action click)
        {
            var item=new MenuItem{Header=Localization.Text(title)};if(icon!=null)item.Icon=StartLineIcons.Create(icon,17);
            UI.LocalizedName(item,title);item.Click+=(_,_)=>click();return item;
        }
        MenuItem Toggle(string title,Func<bool> read,Action<bool> write)
        {
            var item=new MenuItem{Header=Localization.Text(title),IsCheckable=true};UI.LocalizedName(item,title);
            item.Click+=(_,_)=>{write(item.IsChecked);ApplyQuickSetting();};refresh.Add(()=>item.IsChecked=read());return item;
        }

        // Shown only when the click landed on a pinned app.
        var unpin=Item("Remove from pinned","trash",()=>{if(menuShortcut!=null){app.Settings.Shortcuts.Remove(menuShortcut);ApplyQuickSetting();RefreshActions();}});
        var unpinLine=new Separator();unpin.Visibility=unpinLine.Visibility=Visibility.Collapsed;menu.Items.Insert(0,unpin);menu.Items.Insert(1,unpinLine);
        menu.Items.Add(new Separator());

        var s=app.Settings;
        var sections=new MenuItem{Header=Localization.Text("Sections"),Icon=StartLineIcons.Create("grid",17)};UI.LocalizedName(sections,"Sections");
        sections.Items.Add(Toggle("Greeting",()=>s.StartShowGreeting,v=>s.StartShowGreeting=v));
        sections.Items.Add(Toggle("Pinned apps",()=>s.StartShowPinned,v=>s.StartShowPinned=v));
        sections.Items.Add(Toggle("Recent items",()=>s.StartContentEnabled,v=>s.StartContentEnabled=v));
        sections.Items.Add(Toggle("Tool row",()=>s.StartShowTools,v=>s.StartShowTools=v));
        sections.Items.Add(Toggle("Phone panel",()=>s.StartMenuPhonePanel,v=>s.StartMenuPhonePanel=v));
        sections.Items.Add(new Separator());
        sections.Items.Add(Toggle("Hide empty sections",()=>s.StartHideEmpty,v=>s.StartHideEmpty=v));
        menu.Items.Add(sections);

        var colors=new MenuItem{Header=Localization.Text("Colors"),Icon=StartLineIcons.Create("photo-style",17)};UI.LocalizedName(colors,"Colors");
        colors.Items.Add(Toggle("Same colour as the rest of MayBi",()=>ThemePalette.Follows(ThemeSurface.Start,s),
            v=>ThemePalette.SetOwn(ThemeSurface.Start,s,v?null:ThemePalette.Hex(ThemeSurface.Start,s))));
        colors.Items.Add(Item("Choose colours",null,()=>Run(()=>app.ShowSettings("Colors"))));
        menu.Items.Add(colors);

        menu.Items.Add(Toggle("Keep Start open",()=>s.StartMenuKeepOpen,v=>s.StartMenuKeepOpen=v));
        if(app.FinderWidgets!=null)menu.Items.Add(Item("Choose monitoring","recent",()=>app.FinderWidgets.Configure(content)));
        menu.Items.Add(Item("Manage pinned apps","grid",()=>Run(()=>app.ShowSettings("Launch"))));
        var size=Item("Reset Start size",null,()=>{s.StartMenuWidth=s.StartMenuHeight=0;ApplyQuickSetting();});menu.Items.Add(size);

        content.ContextMenuOpening+=(_,e)=>
        {
            menuShortcut=null;
            for(var at=e.OriginalSource as DependencyObject;at!=null;at=at is Visual?VisualTreeHelper.GetParent(at):LogicalTreeHelper.GetParent(at))
                if(at is Button{DataContext:Shortcut pinned}){menuShortcut=pinned;break;}
            unpin.Visibility=unpinLine.Visibility=menuShortcut==null?Visibility.Collapsed:Visibility.Visible;
            foreach(var update in refresh)update();
            size.IsEnabled=s.StartMenuWidth>0||s.StartMenuHeight>0;
        };
    }

    private void ApplyQuickSetting()
    {
        app.ChangeSettings();ApplySettings();RefreshPinButton();RefreshSections();
    }

    private void RefreshSections()
    {
        if(!ContentBuilt)return;
        if(dropFace!=null)dropFace.Visibility=app.Settings.StartShowGreeting?Visibility.Visible:Visibility.Hidden;
        MeasureViewport();Paint();PositionCompanion();SyncCompanion();RenderEntries();
    }
}

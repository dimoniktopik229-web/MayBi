using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

// These utility windows share the launcher's neutral material. Their controls
// must not inherit a light Settings palette underneath light launcher text.
internal static class DockAppGroupTheme
{
    internal static Brush Ink=>Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#F2F5F7");
    internal static Brush Muted=>Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#C4C4C9");
    internal static Brush Surface=>Accessibility.HighContrast?SystemColors.WindowBrush:GlassTransparency.Apply(UI.Brush("#F51B1B1E"),minimumAlpha:.94);
    internal static Brush Fill=>Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#2A2A2E");
    internal static Brush Line=>Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#4A4A50");
    private static Brush Selection=>Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush("#44444A");
    private static Brush SelectedInk=>Accessibility.HighContrast?SystemColors.HighlightTextBrush:Ink;
    // Own colours may be dark, so the text on them follows their lightness.
    private static Brush ReadableOnAccent(){var c=ThemePalette.LiveAccent(ThemeSurface.Dock);return UI.Brush(.2126*c.R+.7152*c.G+.0722*c.B>140?"#1D1D20":"#FFFFFF");}
    internal static void Apply(StableWindow window)
    {
        MayFinderAppearance.Preserve(window);ThemeInk.SetTone(window,Tone.Fixed);
        window.Background=Surface;window.Foreground=Ink;
        foreach(var (key,brush) in new (string,Brush)[]{("ControlFill",Fill),("ControlBorder",Line),("ControlText",Ink),("SelectionFill",Selection),("SelectionText",SelectedInk),
            ("PopupFill",Fill),("PopupText",Ink),("PopupBorder",Line),("PopupSelectionFill",Selection),("PopupSelectionText",SelectedInk),
            ("Accent",Accessibility.HighContrast?SystemColors.HighlightBrush:ThemePalette.LiveAccentBrush(ThemeSurface.Dock)),("AccentText",Accessibility.HighContrast?SystemColors.HighlightTextBrush:ReadableOnAccent()),
            ("CheckedFill",Selection),("CheckedText",SelectedInk),("SwitchKnob",Ink)})window.Resources[key]=brush;
        window.SourceInitialized+=(_,_)=>
        {
            var handle=new WindowInteropHelper(window).Handle;SettingsBackdrop.ApplyColorMode(handle,!Accessibility.HighContrast);
            SettingsBackdrop.Resolve(MayFinderAppearance.EffectiveStyle=="Glass"&&!Motion.SimplifyEffects?"Native Acrylic":"Solid",SettingsBackdrop.ReadConditions(),type=>SettingsBackdrop.Apply(handle,type));
        };
    }
    internal static void List(ListBox list)
    {
        list.Background=Fill;list.Foreground=Ink;list.BorderBrush=Line;list.BorderThickness=new(.8);list.Padding=new(4);
        var item=new Style(typeof(ListBoxItem));item.Setters.Add(new Setter(Control.BackgroundProperty,Brushes.Transparent));item.Setters.Add(new Setter(Control.ForegroundProperty,Ink));
        item.Setters.Add(new Setter(Control.BorderBrushProperty,Brushes.Transparent));item.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(1)));
        item.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));item.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(3)));
        var frame=new FrameworkElementFactory(typeof(Border));frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));
        foreach(var (property,path) in new[]{(Border.BackgroundProperty,"Background"),(Border.BorderBrushProperty,"BorderBrush"),(Border.BorderThicknessProperty,"BorderThickness"),(Border.PaddingProperty,"Padding")})
            frame.SetBinding(property,new Binding(path){RelativeSource=new(RelativeSourceMode.TemplatedParent)});
        var content=new FrameworkElementFactory(typeof(ContentPresenter));content.SetValue(ContentPresenter.HorizontalAlignmentProperty,HorizontalAlignment.Stretch);frame.AppendChild(content);
        var template=new ControlTemplate(typeof(ListBoxItem)){VisualTree=frame};
        foreach(var property in new[]{ListBoxItem.IsSelectedProperty,UIElement.IsKeyboardFocusWithinProperty})
        {
            var trigger=new Trigger{Property=property,Value=true};trigger.Setters.Add(new Setter(Control.BackgroundProperty,Selection));trigger.Setters.Add(new Setter(Control.ForegroundProperty,SelectedInk));trigger.Setters.Add(new Setter(Control.BorderBrushProperty,Line));template.Triggers.Add(trigger);
        }
        var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(Control.BorderBrushProperty,Line));template.Triggers.Add(hover);
        item.Setters.Add(new Setter(Control.TemplateProperty,template));list.ItemContainerStyle=item;
    }
}

internal static class DockAppGroupArtwork
{
    internal static Border AppIcon(App app,Shortcut item,double size,IMayDockSurfaceSettings? surface=null)
    {
        var icon=DockIconVisual.Create(size,true,"nav-launch",MayFinderAppearance.Ink);bool pending=false,ready=false;
        bool tile=DockIconVisual.Tiled((surface??app.Settings).MayDockIconStyle!="Original",DockAppearancePolicy.Get(surface??app.Settings,DockPinPolicy.Identity(item)));
        icon.Loaded+=async(_,_)=>
        {
            if(pending||ready)return;pending=true;
            try
            {
                string id=DockPinPolicy.Identity(item);var custom=DockPersonalization.Icon(surface??app.Settings,id);
                var source=custom==null?await MayDockLibraryIcons.GetAsync(item,256):await DockFiles.Icon(custom,256);
                source??=custom==null?null:await MayDockLibraryIcons.GetAsync(item,256);
                if(source!=null&&icon.IsLoaded){DockIconVisual.SetImage(icon,source,size,true,tile:tile,kind:DockTileLook.Kind(item));ready=true;}
            }
            catch(Exception ex){app.Store.Log(ex);}
            finally{pending=false;}
        };
        return icon;
    }
    internal static Border Create(App app,MayDockAppGroup group,double size,IMayDockSurfaceSettings? surface=null)
    {
        var preferences=surface??app.Settings;
        var frame=CreateVisual(app.Settings,preferences,group,size,(item,width)=>AppIcon(app,item,width,surface));
        var appearance=DockAppearancePolicy.Get(preferences,DockAppGroupPolicy.Identity(group));bool pending=false,ready=false;
        string id=DockAppGroupPolicy.Identity(group);
        frame.Loaded+=async(_,_)=>
        {
            if(pending||ready||DockPersonalization.Icon(surface??app.Settings,id) is not {} path)return;pending=true;
            try{if(await DockFiles.Icon(path,256) is {} source&&frame.IsLoaded){DockIconVisual.SetImage(frame,source,size,true,tile:DockIconVisual.Tiled(preferences.MayDockIconStyle!="Original",appearance));DockAppearancePolicy.ApplyArtwork(frame,appearance,DockPlacement.Horizontal((surface??app.Settings).MayDockEdge));ready=true;}}
            catch(Exception ex){app.Store.Log(ex);}finally{pending=false;}
        };
        return frame;
    }
    private static readonly Brush FolderGlass=CreateFolderGlass();
    private static Brush CreateFolderGlass()
    {
        var brush=new LinearGradientBrush(Color.FromArgb(0x4D,255,255,255),Color.FromArgb(0x24,255,255,255),90);brush.Freeze();return brush;
    }
    internal static Border CreateVisual(Settings settings,IMayDockSurfaceSettings surface,MayDockAppGroup group,double size,Func<Shortcut,double,FrameworkElement> iconFor)
    {
        var frame=DockIconVisual.Create(size,true,group.Kind==MayDockAppGroupKind.Folder?"folder":"nav-launch",MayFinderAppearance.Ink);
        var grid=new Grid{Width=size,Height=size};
        // Four small icons on a light glass tile (approved mockup dk-group).
        double mini=size*26/76,gap=size*7/76;
        grid.Width=grid.Height=mini*2+gap;grid.HorizontalAlignment=HorizontalAlignment.Center;grid.VerticalAlignment=VerticalAlignment.Center;
        for(int i=0;i<3;i++)
        {
            var length=new GridLength(i==1?gap:mini);
            grid.RowDefinitions.Add(new(){Height=length});grid.ColumnDefinitions.Add(new(){Width=length});
        }
        var members=DockAppGroupPolicy.Members(settings,group).Take(4).ToArray();
        for(int i=0;i<members.Length;i++){var icon=iconFor(members[i],mini);Grid.SetRow(icon,i/2*2);Grid.SetColumn(icon,i%2*2);grid.Children.Add(icon);}
        if(members.Length>0){frame.Background=Accessibility.HighContrast||MayFinderAppearance.Light?MayFinderAppearance.Tile:FolderGlass;frame.Child=grid;}
        string id=DockAppGroupPolicy.Identity(group);var appearance=DockAppearancePolicy.Get(surface,id);
        if(group.Kind==MayDockAppGroupKind.Folder&&appearance.FolderStyle!="Mosaic")DockAppearancePolicy.FolderArtwork(frame,appearance.FolderStyle,size);
        DockAppearancePolicy.ApplyArtwork(frame,appearance,DockPlacement.Horizontal((surface).MayDockEdge));
        return frame;
    }
    internal static StableWindow Window(Window owner,string caption,double width,double height,UIElement content)
    {
        var window=new StableWindow{Title=Localization.Text(caption),Width=width,Height=height,MinWidth=Math.Min(width,430),MinHeight=Math.Min(height,390),
            WindowStyle=WindowStyle.ToolWindow,ResizeMode=ResizeMode.CanResize,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Background=DockAppGroupTheme.Surface,Foreground=DockAppGroupTheme.Ink,Content=content};
        if(owner.IsVisible)window.Owner=owner;
        DockAppGroupTheme.Apply(window);
        return window;
    }
}

internal sealed class MayDockAppGroupContents
{
    private readonly StableWindow window;
    internal Shortcut? Selected {get;private set;}
    internal bool EditRequested {get;private set;}
    internal bool LaunchAllRequested {get;private set;}
    internal MayDockAppGroupContents(App app,MayDockCoordinator coordinator,Window owner,MayDockAppGroup group)
    {
        var layout=new DockPanel{Margin=new(20)};
        var heading=new StackPanel();heading.Children.Add(UI.Text(DockPersonalization.Name(app.Settings,DockAppGroupPolicy.Identity(group),group.Name),21,DockAppGroupTheme.Ink));
        heading.Children.Add(UI.Caption("Choose an app to open it.",12,DockAppGroupTheme.Muted));heading.Margin=new(0,0,0,16);DockPanel.SetDock(heading,Dock.Top);layout.Children.Add(heading);
        var actions=new WrapPanel{Margin=new(0,16,0,0)};DockPanel.SetDock(actions,Dock.Bottom);layout.Children.Add(actions);
        var panel=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};layout.Children.Add(new ScrollViewer{Content=panel,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        window=DockAppGroupArtwork.Window(owner,"Application folder",540,480,layout);
        actions.Children.Add(UI.CaptionButton("Edit app group",()=>{EditRequested=true;window.Close();}));
        var launch=UI.Button(Localization.Format("Launch {0} apps",group.Items.Count),()=>{LaunchAllRequested=true;window.Close();});launch.IsEnabled=group.Items.Count>0;actions.Children.Add(launch);
        var close=UI.CaptionButton("Close",()=>window.Close());close.IsCancel=true;actions.Children.Add(close);
        foreach(var item in DockAppGroupPolicy.Members(app.Settings,group))
        {
            var appItem=item;string caption=DockPersonalization.Name(app.Settings,DockPinPolicy.Identity(item),item.Name);
            var button=UI.Button(caption,()=>{Selected=appItem;window.Close();});button.Width=145;button.MinHeight=116;button.Margin=new(3);button.Padding=new(7);
            var content=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};content.Children.Add(DockAppGroupArtwork.AppIcon(app,item,54));
            var name=UI.Text(caption,12,DockAppGroupTheme.Ink);name.TextAlignment=TextAlignment.Center;name.TextTrimming=TextTrimming.CharacterEllipsis;name.MaxHeight=38;name.Margin=new(0,7,0,0);content.Children.Add(name);button.Content=content;button.ToolTip=caption;panel.Children.Add(button);
        }
        if(group.Items.Count==0)panel.Children.Add(UI.Caption("This group is empty. Edit it to add apps.",13,DockAppGroupTheme.Muted));
    }
    internal void ShowDialog()=>window.ShowDialog();
}

internal sealed class MayDockAppGroupEditor
{
    private readonly StableWindow window;
    private readonly App app;
    private readonly MayDockAppGroup draft;
    private readonly ListBox members=new(){MinHeight=120};
    private readonly ListBox available=new(){MinHeight=110};
    private readonly TextBox search=UI.Input("Search apps","");
    private readonly TextBox name=UI.Input("Group name","");
    private readonly Button save;
    internal MayDockAppGroupEditor(App app,Window owner,MayDockAppGroup draft)
    {
        this.app=app;this.draft=draft;
        DockAppGroupTheme.List(members);DockAppGroupTheme.List(available);
        var layout=new DockPanel{Margin=new(20)};
        window=DockAppGroupArtwork.Window(owner,"Edit app group",650,700,layout);
        var heading=new StackPanel();heading.Children.Add(UI.Caption(draft.Kind==MayDockAppGroupKind.Folder?"Application folder":"Launch set",21,DockAppGroupTheme.Ink));
        heading.Children.Add(UI.Caption(draft.Kind==MayDockAppGroupKind.Folder?"Keep apps together and choose one when opening the folder.":"Open these apps together in the order shown.",12,DockAppGroupTheme.Muted));
        heading.Children.Add(UI.Caption("Group name",12,DockAppGroupTheme.Muted));name.Text=draft.Name;name.MaxLength=120;name.Margin=new(0,5,0,8);heading.Children.Add(name);
        var destinations=new WrapPanel();
        var dock=new CheckBox{Content=Localization.Text("Show in MayDock"),IsChecked=draft.ShowInDock,Margin=new(0,0,16,0)};
        var library=new CheckBox{Content=Localization.Text("Show in application library"),IsChecked=draft.ShowInLibrary};destinations.Children.Add(dock);destinations.Children.Add(library);heading.Children.Add(destinations);
        heading.Margin=new(0,0,0,12);DockPanel.SetDock(heading,Dock.Top);layout.Children.Add(heading);
        var footer=new DockPanel{Margin=new(0,12,0,0)};DockPanel.SetDock(footer,Dock.Bottom);layout.Children.Add(footer);
        var cancel=UI.CaptionButton("Cancel",()=>window.DialogResult=false);cancel.IsCancel=true;DockPanel.SetDock(cancel,Dock.Right);footer.Children.Add(cancel);
        save=UI.CaptionButton("Save",()=>{draft.Name=name.Text.Trim();draft.ShowInDock=dock.IsChecked==true;draft.ShowInLibrary=library.IsChecked==true;window.DialogResult=true;},true);save.IsDefault=true;DockPanel.SetDock(save,Dock.Right);footer.Children.Add(save);
        footer.Children.Add(UI.Caption("Existing app icons stay in place.",11,DockAppGroupTheme.Muted));
        var body=new Grid();body.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});body.RowDefinitions.Add(new(){Height=GridLength.Auto});body.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});layout.Children.Add(body);
        body.Children.Add(members);
        var controls=new StackPanel{Margin=new(0,10,0,10)};Grid.SetRow(controls,1);body.Children.Add(controls);
        var actions=new WrapPanel();actions.Children.Add(UI.CaptionButton("Move earlier",()=>Move(-1)));actions.Children.Add(UI.CaptionButton("Move later",()=>Move(1)));actions.Children.Add(UI.CaptionButton("Remove from group",Remove));
        actions.Children.Add(UI.CaptionButton("Add installed app",()=>new AppPicker(window,Add).ShowDialog()));
        actions.Children.Add(UI.CaptionButton("Add file or application",PickFile));controls.Children.Add(actions);
        controls.Children.Add(UI.Caption("Add apps from your dock or library",12,DockAppGroupTheme.Muted));search.Margin=new(0,5,0,0);controls.Children.Add(search);
        Grid.SetRow(available,2);body.Children.Add(available);
        name.TextChanged+=(_,_)=>UpdateSave();search.TextChanged+=(_,_)=>RefreshAvailable();
        window.Loaded+=(_,_)=>{name.Focus();name.SelectAll();};
        RefreshMembers();RefreshAvailable();UpdateSave();
    }
    private void UpdateSave()=>save.IsEnabled=DockPersonalization.ValidName(name.Text);
    private FrameworkElement Row(Shortcut item)
    {
        var row=new DockPanel{Margin=new(4)};var icon=DockAppGroupArtwork.AppIcon(app,item,28);icon.Margin=new(0,0,10,0);row.Children.Add(icon);
        var text=UI.Text(DockPersonalization.Name(app.Settings,DockPinPolicy.Identity(item),item.Name),13,DockAppGroupTheme.Ink);text.TextWrapping=TextWrapping.NoWrap;text.TextTrimming=TextTrimming.CharacterEllipsis;row.Children.Add(text);return row;
    }
    private void RefreshMembers()
    {
        int index=members.SelectedIndex;members.Items.Clear();
        foreach(var item in draft.Items)members.Items.Add(new ListBoxItem{Content=Row(item),Tag=item,ToolTip=item.Target});
        members.SelectedIndex=Math.Min(index,members.Items.Count-1);
    }
    private void RefreshAvailable()
    {
        available.Items.Clear();string query=search.Text.Trim();
        var chosen=draft.Items.Select(DockPinPolicy.Identity).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(var item in app.Settings.MayDockPins.Concat(app.Settings.MayDockLibraryApps).Concat(app.Settings.MayDockLibraryCatalog).Where(DockPinPolicy.Valid).DistinctBy(DockPinPolicy.Identity,StringComparer.OrdinalIgnoreCase)
            .Where(a=>!chosen.Contains(DockPinPolicy.Identity(a))&&(query.Length==0||a.Name.Contains(query,StringComparison.CurrentCultureIgnoreCase)||DockPersonalization.Name(app.Settings,DockPinPolicy.Identity(a),a.Name).Contains(query,StringComparison.CurrentCultureIgnoreCase)))
            .OrderBy(a=>a.Name,StringComparer.CurrentCultureIgnoreCase).Take(80))
        {
            var shortcut=item;var button=UI.Button(item.Name,()=>Add(shortcut));button.Content=Row(item);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Margin=new(0,1,0,1);available.Items.Add(button);
        }
        if(available.Items.Count==0)available.Items.Add(new ListBoxItem{Content=UI.Caption("No matching apps. Use Add installed app.",12,DockAppGroupTheme.Muted),IsEnabled=false});
    }
    private void Add(Shortcut item)
    {
        if(!DockPinPolicy.Valid(item)||draft.Items.Count>=DockAppGroupPolicy.MaxItems||draft.Items.Any(a=>DockPinPolicy.Identity(a).Equals(DockPinPolicy.Identity(item),StringComparison.OrdinalIgnoreCase)))return;
        draft.Items.Add(DockAppGroupPolicy.Copy(item));RefreshMembers();members.SelectedIndex=members.Items.Count-1;RefreshAvailable();
    }
    private void Remove(){if(members.SelectedIndex is var index&&index>=0){draft.Items.RemoveAt(index);RefreshMembers();RefreshAvailable();}}
    private void Move(int delta)
    {
        int from=members.SelectedIndex,to=from+delta;if(from<0||to<0||to>=draft.Items.Count)return;
        var item=draft.Items[from];draft.Items.RemoveAt(from);draft.Items.Insert(to,item);RefreshMembers();members.SelectedIndex=to;
    }
    private void PickFile()
    {
        var picker=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Add file or application"),Filter=Localization.Text("All files")+"|*.*",Multiselect=true};
        if(picker.ShowDialog(window)!=true)return;
        foreach(string path in picker.FileNames)Add(new(){Name=System.IO.Path.GetFileNameWithoutExtension(path),Target=path});
    }
    internal bool? ShowDialog()=>window.ShowDialog();
    internal Window DiagnosticWindow
    {
        get
        {
            if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("App group fixtures require isolated diagnostics.");
            return window;
        }
    }
    internal int DiagnosticMemberCount=>members.Items.Count;
}

internal sealed class MayDockAppGroupManager
{
    private readonly StableWindow window;
    internal MayDockAppGroupManager(App app,MayDockCoordinator coordinator,Window owner)
    {
        var layout=new DockPanel{Margin=new(20)};
        var header=new StackPanel();header.Children.Add(UI.Caption("App folders and launch sets",21,DockAppGroupTheme.Ink));header.Children.Add(UI.Caption("Groups keep their own app lists. Existing dock and Mine icons stay in place.",12,DockAppGroupTheme.Muted));header.Margin=new(0,0,0,14);DockPanel.SetDock(header,Dock.Top);layout.Children.Add(header);
        var actions=new WrapPanel{Margin=new(0,14,0,0)};DockPanel.SetDock(actions,Dock.Bottom);layout.Children.Add(actions);
        var rows=new StackPanel();layout.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        window=DockAppGroupArtwork.Window(owner,"App folders and launch sets",620,460,layout);
        void Refresh()
        {
            rows.Children.Clear();
            foreach(var group in app.Settings.MayDockAppGroups.ToArray())
            {
                string id=DockAppGroupPolicy.Identity(group);var row=new DockPanel{Margin=new(0,4,0,4)};
                var remove=Icons.Button("trash","Delete app group",()=>{coordinator.RemoveAppGroup(id);Refresh();},false,30);DockPanel.SetDock(remove,Dock.Right);row.Children.Add(remove);
                var edit=UI.CaptionButton("Edit app group",()=>{coordinator.EditAppGroup(window,group.Kind,id);Refresh();});DockPanel.SetDock(edit,Dock.Right);row.Children.Add(edit);
                var open=UI.Button(group.Name,()=>coordinator.OpenAppGroup(window,id));open.HorizontalContentAlignment=HorizontalAlignment.Left;
                var content=new DockPanel();var icon=DockAppGroupArtwork.Create(app,group,32);icon.Margin=new(0,0,12,0);content.Children.Add(icon);
                var text=new StackPanel();text.Children.Add(UI.Text(DockPersonalization.Name(app.Settings,id,group.Name),13,DockAppGroupTheme.Ink));text.Children.Add(UI.Text(Localization.Text(group.Kind==MayDockAppGroupKind.Folder?"Application folder":"Launch set")+" · "+group.Items.Count,11,DockAppGroupTheme.Muted));content.Children.Add(text);open.Content=content;row.Children.Add(open);rows.Children.Add(row);
            }
            if(rows.Children.Count==0)rows.Children.Add(UI.Caption("Create a folder or a launch set to keep your apps together.",13,DockAppGroupTheme.Muted));
        }
        actions.Children.Add(UI.CaptionButton("New application folder",()=>{coordinator.EditAppGroup(window,MayDockAppGroupKind.Folder);Refresh();}));
        actions.Children.Add(UI.CaptionButton("New launch set",()=>{coordinator.EditAppGroup(window,MayDockAppGroupKind.LaunchSet);Refresh();}));
        var close=UI.CaptionButton("Close",()=>window.Close());close.IsCancel=true;actions.Children.Add(close);Refresh();
    }
    internal void ShowDialog()=>window.ShowDialog();
}

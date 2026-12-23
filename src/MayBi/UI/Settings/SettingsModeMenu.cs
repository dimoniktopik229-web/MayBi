using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
namespace MayBi;

public sealed partial class SettingsWindow
{
    private Action? paintModeBar;

    // Top bar: two compact buttons. The display button says which screen the page's settings are for;
    // the preset button opens the PC mode and the person's own saved presets.
    private FrameworkElement ModeBar()
    {
        var monitorLabel=UI.Caption("",12,SettingsTheme.Bone);
        var monitor=TopMenuButton("Display to configure",Icons.Create("screen",16,SettingsTheme.Bone),monitorLabel);
        AutomationProperties.SetAutomationId(monitor,"top-monitor-menu");
        paintModeBar=()=>
        {
            monitor.IsEnabled=current!="Wallpapers"||wallpaperDisplayPicker?.SelectedItem!=null;
            monitorLabel.Text=current=="Wallpapers"?WallpaperCaption(wallpaperDisplayPicker?.SelectedItem as ComboBoxItem):MonitorCaption(MonitorTarget().Id);
            AutomationProperties.SetItemStatus(monitor,monitorLabel.Text);
        };
        paintModeBar();
        monitor.Click+=(_,_)=>OpenGlassMenu(monitor,MonitorMenuItems);
        // Presets sit right beside the mode as one small round button; the tooltip and the menu name it.
        var preset=UI.CaptionButton("Presets",()=>{});
        var presetIcon=Icons.Create("layers",15,SettingsTheme.Bone);
        presetIcon.HorizontalAlignment=HorizontalAlignment.Center;presetIcon.VerticalAlignment=VerticalAlignment.Center;
        preset.Content=presetIcon;preset.Width=34;preset.Height=34;preset.MinHeight=34;preset.Padding=new(0);preset.Tag=new CornerRadius(17);
        preset.BorderThickness=new(.7);preset.BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Line;
        preset.Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#14FFFFFF");
        preset.Cursor=System.Windows.Input.Cursors.Hand;
        preset.ToolTip=Localization.Text("Presets");
        UI.Named(preset,Localization.Text("Presets"));
        MayFinderAppearance.Preserve(preset);
        preset.Margin=new(6,0,0,0);
        preset.Click+=(_,_)=>OpenGlassMenu(preset,close=>ModeMenuItems(close).Append(GlassDivider()).Concat(PresetMenuItems(close)));
        AutomationProperties.SetAutomationId(preset,"top-preset-menu");
        var bar=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(12,0,0,0),VerticalAlignment=VerticalAlignment.Center,Children={monitor,preset}};
        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(bar,true);
        Grid.SetColumn(bar,3);
        return bar;
    }

    // Icon, caption and chevron in one wide, easy-to-hit pill.
    private static Button TopMenuButton(string name,FrameworkElement icon,TextBlock caption)
    {
        caption.Margin=new(7,0,0,1);caption.VerticalAlignment=VerticalAlignment.Center;MayFinderAppearance.Preserve(caption);
        icon.VerticalAlignment=VerticalAlignment.Center;
        var chevron=new TextBlock{Text="\u2304",FontSize=11,Margin=new(7,-5,0,0),Foreground=SettingsTheme.Quiet,VerticalAlignment=VerticalAlignment.Center};
        var button=UI.CaptionButton(name,()=>{});
        button.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={icon,caption,chevron}};
        button.Padding=new(11,6,10,6);button.MinHeight=34;button.Tag=new CornerRadius(17);
        button.BorderThickness=new(.7);button.BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Line;
        button.Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#14FFFFFF");
        button.Cursor=System.Windows.Input.Cursors.Hand;
        MayFinderAppearance.Preserve(button);
        return button;
    }

    private Popup? glassMenu;

    // Reserve space for the border, padding, shadow and gap beside the anchor.
    internal static ScrollViewer GlassMenuViewport(StackPanel list,double availableHeight)=>new()
    {
        Content=list,MaxHeight=Math.Max(1,availableHeight-36),CanContentScroll=false,
        VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled
    };

    // A floating glass panel under the button; each row closes it after its action.
    private void OpenGlassMenu(FrameworkElement anchor,Func<Action,IEnumerable<UIElement>> rows)
    {
        if(glassMenu is {IsOpen:true}){glassMenu.IsOpen=false;return;}
        var list=new StackPanel{MinWidth=240,MaxWidth=320};
        var popup=new Popup{PlacementTarget=anchor,Placement=PlacementMode.Custom,StaysOpen=false,AllowsTransparency=true,
            PopupAnimation=SystemParameters.ClientAreaAnimation&&!Draft.ReduceMotion?PopupAnimation.Fade:PopupAnimation.None};
        // Right edges line up, so the menu never runs past the window's right side.
        popup.CustomPopupPlacementCallback=(size,target,_)=>[
            new CustomPopupPlacement(new Point(target.Width-size.Width+12,target.Height+6),PopupPrimaryAxis.Horizontal),
            new CustomPopupPlacement(new Point(target.Width-size.Width+12,-size.Height-6),PopupPrimaryAxis.Horizontal)];
        void Close()=>popup.IsOpen=false;
        foreach(var row in rows(Close))list.Children.Add(row);
        var top=anchor.PointToScreen(new Point());
        var bottom=anchor.PointToScreen(new Point(0,anchor.ActualHeight));
        var screen=System.Windows.Forms.Screen.FromPoint(new((int)top.X,(int)top.Y));
        double room=Math.Max(top.Y-screen.WorkingArea.Top,screen.WorkingArea.Bottom-bottom.Y)/Native.Scale(screen);
        popup.Child=new Border{Child=GlassMenuViewport(list,room),Padding=new(6),CornerRadius=new(14),BorderThickness=new(.8),
            Background=SettingsTheme.FloatingSurface,BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Line,
            Effect=Accessibility.HighContrast?null:new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=24,ShadowDepth=6,Opacity=.35,Color=Colors.Black},Margin=new(0,0,12,14)};
        popup.Closed+=(_,_)=>{if(ReferenceEquals(glassMenu,popup))glassMenu=null;};
        glassMenu=popup;popup.IsOpen=true;
        (list.Children.OfType<Button>().FirstOrDefault(b=>b.IsEnabled))?.Focus();
    }

    private static Button GlassRow(string glyph,string title,string? detail,Action action,Action close,bool selected=false,bool enabled=true)
    {
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var head=UI.Caption(title,13,SettingsTheme.Bone);head.TextTrimming=TextTrimming.CharacterEllipsis;text.Children.Add(head);
        if(!string.IsNullOrEmpty(detail)){var sub=UI.Caption(detail,11,SettingsTheme.Quiet);sub.TextTrimming=TextTrimming.CharacterEllipsis;sub.Margin=new(0,1,0,0);text.Children.Add(sub);}
        var icon=new Border{Width=28,Height=28,CornerRadius=new(9),Margin=new(0,0,10,0),Background=selected?SettingsTheme.LimeWash:UI.Brush("#12FFFFFF"),
            Child=Icons.Create(glyph,15,selected?SettingsTheme.Lime:SettingsTheme.Bone)};
        ((FrameworkElement)icon.Child).HorizontalAlignment=HorizontalAlignment.Center;((FrameworkElement)icon.Child).VerticalAlignment=VerticalAlignment.Center;
        var row=new DockPanel{LastChildFill=true};
        row.Children.Add(icon);DockPanel.SetDock(icon,Dock.Left);
        if(selected){var check=new TextBlock{Text="\u2713",FontSize=13,Foreground=SettingsTheme.Lime,VerticalAlignment=VerticalAlignment.Center,Margin=new(8,0,2,0)};DockPanel.SetDock(check,Dock.Right);row.Children.Add(check);}
        row.Children.Add(text);
        var button=UI.CaptionButton(title,()=>{close();action();});
        button.Content=row;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Padding=new(8,6,10,6);button.Margin=new(0,1,0,1);
        button.Tag=new CornerRadius(10);button.BorderThickness=new(0);button.Background=Brushes.Transparent;button.IsEnabled=enabled;button.Opacity=enabled?1:.5;
        AutomationProperties.SetItemStatus(button,selected?Localization.Text("Selected"):"");
        MayFinderAppearance.Preserve(button);
        return button;
    }

    private static FrameworkElement GlassDivider()=>new Border{Height=1,Margin=new(8,5,8,5),Background=SettingsTheme.Line,Opacity=.7};

    private static FrameworkElement GlassHeading(string text)
    {
        var label=UI.Caption(text,10,SettingsTheme.Quiet);label.Margin=new(10,6,10,4);label.FontWeight=FontWeights.SemiBold;
        return label;
    }

    private IEnumerable<UIElement> ModeMenuItems(Action close)
    {
        yield return GlassHeading("PC mode");
        yield return GlassRow("screen","Normal","Full glass and motion.",()=>SetGamingMode(false),close,!GamingMode);
        yield return GlassRow("gamepad","Gaming","Economy mode, hiding over games and game boosts.",()=>SetGamingMode(true),close,GamingMode);
        yield return GlassDivider();
        yield return GlassRow("settings","Game mode settings",null,()=>NavigateFromSettingsNavigation("Performance"),close);
    }

    // An empty ID selects Primary. Follow has no fixed display and keeps the saved monitor.
    internal static string? IslandMonitorId(Settings draft)=>draft.DisplayMode switch
    {
        "Follow"=>null,"Selected"=>draft.Monitor,_=>""
    };

    private (string? Id,Action<string> Choose) MonitorTarget()
    {
        bool apart=Draft.MayDockIndependentDisplays&&current is "MayDock" or "MayStage";
        if(apart)return (mayDockSettingsMonitor,value=>{mayDockSettingsMonitor=value;OpenCategory(current);});
        void Store(Action change){change();Save();Navigate(current);}
        return current switch
        {
            "MayDock"=>(Draft.MayDockMonitor,value=>Store(()=>Draft.MayDockMonitor=value)),
            "MayStage"=>(Draft.MayStageMonitor,value=>Store(()=>Draft.MayStageMonitor=value)),
            "StartMenu"=>(Draft.StartMenuMonitor,value=>Store(()=>Draft.StartMenuMonitor=value)),
            _=>(IslandMonitorId(Draft),value=>Store(()=>{Draft.Monitor=value;Draft.DisplayMode=value.Length>0?"Selected":"Primary";}))
        };
    }

    internal static string MonitorCaption(string? id)
    {
        if(id==null)return Localization.Text("Follow cursor");
        int index=Array.FindIndex(System.Windows.Forms.Screen.AllScreens,screen=>screen.DeviceName.Equals(id,StringComparison.OrdinalIgnoreCase));
        return index<0?Localization.Text("Primary"):Localization.Format("Display {0}",index+1);
    }

    private static string WallpaperCaption(ComboBoxItem? option)=>option?.Tag switch
    {
        WallpaperMonitor display=>Localization.Format("Display {0}",display.Index+1),
        "All"=>Localization.Text("All displays"),
        _=>Localization.Text("Wallpaper display")
    };

    // The wallpaper service uses its own stable IDs and can also target all displays.
    internal static IEnumerable<(string Title,string? Detail,bool Selected,Action Choose)> WallpaperChoices(ComboBox picker)
    {
        foreach(var option in picker.Items.OfType<ComboBoxItem>())
            yield return (WallpaperCaption(option),(option.Tag as WallpaperMonitor)?.Name,option==picker.SelectedItem,
                ()=>picker.SelectedItem=option);
    }

    private IEnumerable<UIElement> MonitorMenuItems(Action close)
    {
        yield return GlassHeading("Display to configure");
        if(current=="Wallpapers")
        {
            if(wallpaperDisplayPicker is {} picker)
                foreach(var choice in WallpaperChoices(picker))
                    yield return GlassRow("screen",choice.Title,choice.Detail,choice.Choose,close,choice.Selected);
            yield break;
        }
        var target=MonitorTarget();
        if(target.Id==null)yield return GlassRow("screen","Follow cursor",null,()=>{},close,true);
        yield return GlassRow("screen","Primary display",null,()=>target.Choose(""),close,target.Id=="");
        var screens=System.Windows.Forms.Screen.AllScreens;
        for(int i=0;i<screens.Length;i++)
        {
            string device=screens[i].DeviceName;
            yield return GlassRow("screen",Localization.Format("Display {0}",i+1),screens[i].Bounds.Width+" × "+screens[i].Bounds.Height,
                ()=>target.Choose(device),close,device.Equals(target.Id,StringComparison.OrdinalIgnoreCase));
        }
    }

    private bool GamingMode=>Draft.EcoMode&&Draft.GameBoostEnabled&&Draft.HideFullscreen;

    private void SetGamingMode(bool gaming)
    {
        // "Normal" still has something to switch off when only part of the gaming set is on.
        if(gaming?GamingMode:!Draft.EcoMode&&!Draft.GameBoostEnabled){paintModeBar?.Invoke();return;}
        Draft.EcoMode=gaming;Draft.GameBoostEnabled=gaming;
        if(gaming)Draft.HideFullscreen=true;
        Save();Navigate(current);
    }

    private SettingsPresetLibrary LoadPresets()=>SettingsPresetPolicy.Normalize(app.Store.Load<SettingsPresetLibrary>(SettingsPresetPolicy.Document));
    private void StorePresets(SettingsPresetLibrary library)
    {
        try{app.Store.Save(SettingsPresetPolicy.Document,library);}catch(Exception ex) when(ex is System.IO.IOException or UnauthorizedAccessException){app.Store.Log(ex);}
    }

    // Puts a preset into the draft; Apply keeps it, Cancel or "Back to before" return the old settings.
    private void ApplySettingsPreset(SettingsPreset preset)
    {
        var library=LoadPresets();
        library.Before=SettingsPresetPolicy.Capture(Draft);
        StorePresets(library);
        if(SettingsPresetPolicy.Apply(SettingsPresetPolicy.Snapshot(preset,Draft),Draft)){Save();Navigate(current);}
    }

    private void RestoreBeforePreset()
    {
        var library=LoadPresets();
        if(library.Before is not {} before)return;
        library.Before=null;StorePresets(library);
        if(SettingsPresetPolicy.Apply(before,Draft)){Save();Navigate(current);}
    }

    private IEnumerable<UIElement> PresetMenuItems(Action close)
    {
        var library=LoadPresets();
        yield return GlassHeading("My presets");
        if(library.Presets.Count==0)
        {
            var empty=UI.Caption("No presets yet. Save your current settings to switch back to them in one click.",12,SettingsTheme.Quiet);
            empty.TextWrapping=TextWrapping.Wrap;empty.Margin=new(10,2,10,8);empty.MaxWidth=280;
            yield return empty;
        }
        foreach(var preset in library.Presets.Take(8))
        {
            var chosen=preset;
            yield return GlassRow("layers",preset.Name,preset.Saved.ToLocalTime().ToString("d MMM, HH:mm",Localization.DisplayCulture),()=>ApplySettingsPreset(chosen),close);
        }
        yield return GlassDivider();
        yield return GlassRow("save-file","Save current as preset",null,()=>OpenPresets(true),close);
        yield return GlassRow("rotate-right","Back to before",null,RestoreBeforePreset,close,enabled:library.Before!=null);
        yield return GlassRow("folder","Import preset",null,()=>{OpenPresets();PickPresetFile();},close);
        yield return GlassRow("widget-more","All presets…",null,()=>OpenPresets(),close);
    }

    private void RefreshModeMenu()=>paintModeBar?.Invoke();

    // A small pill of mutually exclusive choices; the chosen one is filled.
    private static (Border Host,Action<int> Select) Segmented(string name,string[] labels,int selected,Action<int> chosen)
    {
        var row=new UniformGrid{Rows=1,Columns=labels.Length};
        var buttons=new List<Button>();
        void Paint(int at)
        {
            for(int i=0;i<buttons.Count;i++)
            {
                bool on=i==at;
                buttons[i].Background=on?(Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.Line):Brushes.Transparent;
                if(buttons[i].Content is TextBlock text)text.Foreground=on?(Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.Bone):SettingsTheme.Quiet;
                AutomationProperties.SetItemStatus(buttons[i],on?Localization.Text("Selected"):"");
            }
        }
        for(int i=0;i<labels.Length;i++)
        {
            int index=i;
            var button=UI.CaptionButton(labels[i],()=>{Paint(index);chosen(index);});
            var text=UI.Caption(labels[i],12,SettingsTheme.Quiet);MayFinderAppearance.Preserve(text);
            button.Content=text;button.BorderThickness=new(0);button.Padding=new(12,4,12,5);button.MinHeight=26;button.Tag=new CornerRadius(10);
            MayFinderAppearance.Preserve(button);
            buttons.Add(button);row.Children.Add(button);
        }
        var host=new Border{Child=row,CornerRadius=new(13),Padding=new(2),BorderThickness=new(.7),
            BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Line,VerticalAlignment=VerticalAlignment.Center};
        UI.LocalizedName(host,name);
        Paint(selected);
        return (host,Paint);
    }
}

using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static Brush WindowsEditorFill()=>Accessibility.HighContrast?SystemColors.WindowBrush:
        UI.Brush(MayFinderAppearance.Light?"#F6F3EF":"#232326");

    private static string WindowsEditorGlyph(GeneralOption option)=>option.Id switch
    {
        "windowsTaskbars" or "dockTaskbar"=>"settings-edge",
        "windowsTaskbarModifiers" or "windowsTaskbarKey"=>"settings-keyboard",
        "desktopContextMenu"=>"lyrics",
        "winStart"=>"nav-launch",
        "volumeKeys"=>"volume",
        "mediaRegistration"=>"image",
        "mediaExpanded"=>"eye",
        "mediaPinned"=>"settings-pin",
        _=>option.Glyph
    };

    private FrameworkElement WindowsIntegrationOverview()
    {
        var choices=new GeneralPreviewGrid(3,146){MaxWidth=760,HorizontalAlignment=HorizontalAlignment.Left};
        foreach(var (title,art,glyph) in new[]
        {
            ("Windows File Explorer","setup-windows-explorer","folder"),
            ("Original Windows taskbars","tile-dock-windows-links","screen"),
            ("Desktop and Start","setup-start","home"),
            ("Windows volume keys","setup-volume","volume"),
            ("Windows media defaults","tile-media-sources","music"),
            ("Windows appearance mods","tile-appearance-theme","palette")
        })
        {
            FrameworkElement mark=Accessibility.HighContrast?GeneralGlyph(glyph,24,SettingsTheme.Bone):QuickSetupWindow.Art(art,46,37);
            DockPanel.SetDock(mark,Dock.Left);
            var row=new DockPanel{Children={mark,GeneralCaption(title,12,bold:true)}};
            var tile=WindowsSpecimen(row);
            tile.Margin=new(0,0,8,8);
            choices.Children.Add(tile);
        }
        AutomationProperties.SetAutomationId(choices,"windows-integration-overview");
        return choices;
    }

    private FrameworkElement WindowsIntegrationPreview(string id) => id switch
    {
        "macos-minimize-animation"=>MayDockGenieAnimationPreview(),
        "file-operation-styler"=>AuthorFileOperationLivePreview(),
        "explorer-steam-games"=>SteamExplorerIntegrationPreview(),
        "windows-11-settings-styler"=>NativeSettingsStylerAuthorPreview(),
        "modern-run-dialog-ui"=>NativeRunMenuLivePreview(),
        "invisible-borders"=>NativeWindowBorderLivePreview(),
        _=>WindhawkCatalog.Find(id) is {} entry
            ? WindhawkAuthorPreview.Create(entry,app.DiagnosticMode)
            : QuickSetupWindowsPreview(id,app.Settings,Draft,app.WindowsShell?.Hidden==true,app)
    };

    private FrameworkElement MayDockGenieAnimationPreview()
    {
        bool MotionAllowed()=>!Draft.ReduceMotion&&SystemParameters.ClientAreaAnimation;
        var animation=DockGeniePreview.Create(MotionAllowed, () => DockGenieOptions.From(Draft));
        AutomationProperties.SetAutomationId(animation,"maydock-genie-preview");
        animation.Loaded+=(_,_)=>animation.Replay();
        var replay=GeneralAction("Replay animation","Replay animation",animation.Replay);
        replay.IsEnabled=MotionAllowed();
        return new StackPanel{Children={animation,replay}};
    }

    internal static FrameworkElement QuickSetupWindowsPreview(string id,Settings live,Settings draft,bool hidden,App? runtime = null)
    {
        if(id is "explorerReplacement" or "explorerReplacementRestore")
            return FileManagerLivePreview(id,live,draft,runtime);
        if(id is "mediaRegistration" or "mediaDefaults")
            return NativeMediaDefaultsLivePreview(id,runtime);
        if(id is "mediaExpanded" or "mediaPinned" or "mediaAutoPlay" or "mediaRewind" or "mediaForward" or "mediaMenuColors")
            return NativePlayerLivePreview(id,draft,runtime);
        string shortcut=Localization.Format("Recovery shortcut: {0}",WindowsShortcut(draft));
        var (title,before,after,note)=id switch
        {
            "desktopContextMenu"=>
                ("Desktop context menu", DesktopMenuLivePreview(draft, false, nativeWindows: runtime is { DiagnosticMode: false }),
                    DesktopMenuLivePreview(draft, true), "Move the pointer to Windows to use its live menu. MayBi commands run on a sample."),
            "winStart"=>
                ("Windows key behavior", StartControlLivePreview(live,false,runtime),StartControlLivePreview(live,true,runtime),
                    draft.StartMenuEnabled?"Other Win shortcuts keep working.":"MayBi Start is disabled; Win opens Windows Start"),
            "windowsTaskbars"=>
                ("Original Windows taskbars", TaskbarLivePreview(runtime,hidden),
                    TaskbarDraft(draft.WindowsTaskbarHideEnabled?"Hidden taskbars":"Visible taskbars"),
                    "A working recovery shortcut is required before hiding them."),
            "windowsTaskbarToggle"=>
                ("Immediate taskbar action", TaskbarLivePreview(runtime,hidden),
                    TaskbarDraft(hidden?"Visible taskbars":"Hidden taskbars"),
                    "Hide / show uses the saved permission and registered shortcut. Apply the permission first."),
            "windowsTaskbarRestore"=>
                ("Restore Windows taskbars", TaskbarLivePreview(runtime,hidden),TaskbarDraft("Visible taskbars"),
                    "Recovery is also available from the MayBi tray menu."),
            "dockTaskbar"=>
                ("MayDock and Windows taskbar", TaskbarLivePreview(runtime,hidden),
                    TaskbarDraft(draft.MayDockRespectTaskbar?"MayDock stays above the visible taskbar":"MayDock can extend into the taskbar area"),
                    "This setting applies when the Windows taskbar is visible."),
            "windowsTaskbarModifiers" or "windowsTaskbarKey"=>
                ("Recovery shortcut", ShortcutSpecimen(live),ShortcutSpecimen(draft),
                    "A working recovery shortcut is required before hiding them."),
            "volumeKeys"=>
                ("Volume feedback", VolumeControlLivePreview(draft,false),VolumeControlLivePreview(draft,true),
                    "MayBi handles volume keys when volume feedback and system audio are available."),
            _=>throw new ArgumentOutOfRangeException(nameof(id),id,"Unknown Windows integration preview")
        };

        var (leftLabel,rightLabel)=id switch
        {
            "desktopContextMenu"=>WindowsPreviewLabels(live.DesktopContextMenuEnabled,draft.DesktopContextMenuEnabled),
            "winStart"=>WindowsPreviewLabels(live.StartMenuEnabled&&live.StartMenuWinKey,draft.StartMenuEnabled&&draft.StartMenuWinKey),
            "windowsTaskbars" or "dockTaskbar"=>("Current","After Apply"),
            "volumeKeys"=>WindowsPreviewLabels(VolumeUsesMayBi(live),VolumeUsesMayBi(draft)),
            "windowsTaskbarToggle" or "windowsTaskbarRestore"=>("Current","After the action"),
            _=>("Current","After Apply")
        };
        var comparison=new GeneralPreviewGrid(2,(int)Math.Ceiling(180*Accessibility.TextScale))
            {MaxWidth=720,HorizontalAlignment=HorizontalAlignment.Left};
        bool desktop = id == "desktopContextMenu";
        comparison.Children.Add(WindowsComparisonColumn(id,leftLabel,before,"before",desktop ? "Windows" : null));
        comparison.Children.Add(WindowsComparisonColumn(id,rightLabel,after,"after",desktop ? "MayBi" : null));
        var footer=GeneralCaption(note,11,SettingsTheme.Quiet);
        footer.Margin=new(0,4,0,0);
        var content=new StackPanel{Children={comparison,footer}};
        if(id is "windowsTaskbars" or "windowsTaskbarToggle" or "windowsTaskbarRestore")
        {
            var recoveryShortcut=UI.Text(shortcut,11,SettingsTheme.Quiet);
            recoveryShortcut.Margin=new(0,3,0,0);
            content.Children.Add(recoveryShortcut);
        }
        var surface=new GeneralPreviewSurface{Child=content};
        AutomationProperties.SetName(surface,Localization.Text(title));
        AutomationProperties.SetAutomationId(surface,"general-scene:"+id);
        return surface;
    }

    private static (string Windows,string MayBi) WindowsPreviewLabels(bool live,bool draft) => (live,draft) switch
    {
        (false,false)=>("Current and after Apply","If enabled"),
        (false,true)=>("Current","After Apply"),
        (true,false)=>("After Apply","Current"),
        (true,true)=>("If disabled","Current and after Apply")
    };

    private static FrameworkElement WindowsComparisonColumn(string id,string label,FrameworkElement specimen,string position,string? provider = null)
    {
        var heading=GeneralCaption(label,11,SettingsTheme.Quiet,true);
        if (provider != null) heading.Text = $"{provider} · {heading.Text}";
        heading.Margin=new(0,0,0,5);
        AutomationProperties.SetAutomationId(heading,$"general-scene-{position}:{id}");
        return new StackPanel{Margin=new(0,0,8,7),Children={heading,specimen}};
    }

    private static Border WindowsSpecimen(UIElement content)=>new()
    {
        Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(MayFinderAppearance.Light?"#F6F3EF":"#252528"),
        BorderBrush=NeutralRowDivider(),BorderThickness=new(1),CornerRadius=new(10),Padding=new(9),Child=content
    };

    private static FrameworkElement WindowsLine(string glyph,string name,double size=11,bool bold=false)
    {
        var icon=GeneralGlyph(glyph,14,SettingsTheme.Quiet);
        icon.Margin=new(0,0,7,0);
        icon.VerticalAlignment=VerticalAlignment.Center;
        DockPanel.SetDock(icon,Dock.Left);
        return new DockPanel{MinHeight=22,Children={icon,GeneralCaption(name,size,bold:bold)}};
    }

    private static StackPanel WindowsSpecimenBody(string glyph,string title)
    {
        var header=WindowsLine(glyph,title,12,true);
        var rule=new Border{Height=1,Margin=new(0,4,0,3),Background=NeutralRowDivider()};
        return new StackPanel{Children={header,rule}};
    }

    private static FrameworkElement TaskbarDraft(string status)
    {
        var body=WindowsSpecimenBody("screen","Original Windows taskbars");
        body.Children.Add(GeneralCaption(status,11,SettingsTheme.Quiet));
        return WindowsSpecimen(body);
    }

    private static FrameworkElement ShortcutSpecimen(Settings source)
    {
        var body=WindowsSpecimenBody("settings-keyboard","Recovery shortcut");
        body.Children.Add(GeneralCaption(WindowsShortcut(source),14,bold:true));
        return WindowsSpecimen(body);
    }

    private static string WindowsShortcut(Settings source)=>source.WindowsTaskbarHotkeyModifiers+"+"+source.WindowsTaskbarHotkeyKey;

    private static bool VolumeUsesMayBi(Settings source)=>source.ReplaceSystemVolumeKeys&&source.ReactiveFeedback&&source.VolumeFeedback;
}

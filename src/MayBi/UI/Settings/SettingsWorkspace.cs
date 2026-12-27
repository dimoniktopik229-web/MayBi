using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private sealed record WorkspaceTile(Border Frame, Expander Disclosure, string Section, int Index);

    private readonly Dictionary<Expander, WorkspaceTile> workspaceTiles = new();
    private readonly Dictionary<string, string> openSections = new(StringComparer.Ordinal);
    private WorkspaceTile? workspaceSelection;
    private SettingsTabStrip? sectionStrip;
    private Action? restoreWorkspacePreview;
    private FrameworkElement? desktopOverviewScene;
    private string? desktopOverviewTitle;
    private bool desktopOverviewRefreshQueued;

    private void ClearWorkspaceTiles()
    {
        workspaceSelection = null;
        workspaceTiles.Clear();
        studioStages.Clear();
        sectionStrip = null;
        restoreWorkspacePreview = null;
        desktopOverviewScene = null;
        desktopOverviewTitle = null;
    }

    // Every page shows its sections as tabs above the preview; the open section's settings sit right
    // under the preview. MayDock and the Settings window group their sections into tabs of their own.
    private void ArrangeWorkspaceTiles()
    {
        var sections = page.Children.OfType<Border>().Where(frame => frame is { Tag: string, Child: Expander { Content: FrameworkElement } }).ToArray();
        if (!UsesContextRail(current) || sections.Length == 0) return;
        bool ownTabs = pageTabsHost.Content is SettingsTabStrip && current != "Appearance";
        foreach (var frame in sections)
        {
            var disclosure = (Expander)frame.Child;
            var body = (FrameworkElement)disclosure.Content;
            frame.Padding = new(0); frame.Margin = new(0); frame.CornerRadius = new(0); frame.MinHeight = 0;
            frame.BorderThickness = new(0); frame.Background = Brushes.Transparent;
            body.Margin = new(0, 4, 0, 4);
            disclosure.Margin = new(0);
            disclosure.Template = SectionBodyTemplate();
            if (studioStages.ContainsKey((string)frame.Tag) && body is Panel studio) DressRows(studio);
            InsetLooseNotes(body);
            if (ownTabs)
            {
                if (current == "MayDock" && body is StackPanel stack) stack.Children.Insert(0, SectionTitle(AutomationProperties.GetName(disclosure)));
                disclosure.IsExpanded = true;
                continue;
            }
            workspaceTiles.Add(disclosure, new(frame, disclosure, (string)frame.Tag, workspaceTiles.Count));
            disclosure.Expanded += (_, args) =>
            {
                if (ReferenceEquals(args.OriginalSource, disclosure) && workspaceTiles.TryGetValue(disclosure, out var tile)) OpenWorkspaceTile(tile);
            };
        }
        if (ownTabs) return;
        if (sections.Length > 1 || pageTabsHost.Content != null)
        {
            sectionStrip = new SettingsTabStrip();
            foreach (var tile in workspaceTiles.Values)
                sectionStrip.Add(AutomationProperties.GetName(tile.Disclosure), "section-tab:" + tile.Section, () => ShowSection(tile));
            pageTabsHost.Content = sectionStrip;
            foreach (var tile in workspaceTiles.Values)
            {
                void Follow() => sectionStrip?.Hide(tile.Index, tile.Frame.Visibility == Visibility.Collapsed);
                Follow();
                var visibility = System.ComponentModel.DependencyPropertyDescriptor.FromProperty(VisibilityProperty, typeof(Border));
                EventHandler changed = (_, _) => Follow();
                visibility.AddValueChanged(tile.Frame, changed);
                tile.Frame.Unloaded += (_, _) => visibility.RemoveValueChanged(tile.Frame, changed);
            }
        }
        var first = workspaceTiles.Values.FirstOrDefault(tile => tile.Section == openSections.GetValueOrDefault(current) && tile.Frame.Visibility == Visibility.Visible)
            ?? workspaceTiles.Values.FirstOrDefault(tile => tile.Frame.Visibility == Visibility.Visible) ?? workspaceTiles.Values.First();
        bool restoring = restoringAppearanceDisclosures;
        restoringAppearanceDisclosures = true;
        try { OpenWorkspaceTile(first); }
        finally { restoringAppearanceDisclosures = restoring; }
    }

    // A short note between rows starts where the row names start, as the help text inside a row does (mockup v3-1).
    private static void InsetLooseNotes(FrameworkElement body)
    {
        if (body is not StackPanel { Orientation: Orientation.Vertical } panel) return;
        foreach (var child in panel.Children.OfType<FrameworkElement>())
        {
            if (child is StackPanel) { InsetLooseNotes(child); continue; }
            // A lone action button sits where row names start, at its own width, not as a bar across the page.
            if (child is Button { HorizontalAlignment: HorizontalAlignment.Stretch } action && action.Margin.Left < RowTextInset)
            {
                action.HorizontalAlignment = HorizontalAlignment.Left;
                action.Margin = new(RowTextInset + 2, Math.Max(action.Margin.Top, 6), action.Margin.Right, Math.Max(action.Margin.Bottom, 10));
                continue;
            }
            if (child is not TextBlock { FontSize: <= 12.5 } note || note.FontWeight > FontWeights.Normal || note.Margin.Left >= RowTextInset) continue;
            note.Margin = new(RowTextInset + 2, Math.Max(note.Margin.Top, 4), note.Margin.Right, Math.Max(note.Margin.Bottom, 10));
            note.TextWrapping = TextWrapping.Wrap;
            // Long notes keep a readable line length instead of running under the controls on the right.
            note.MaxWidth = 640;
            note.HorizontalAlignment = HorizontalAlignment.Left;
        }
    }

    private void ShowSection(WorkspaceTile tile)
    {
        settingsScroll.ScrollToTop();
        OpenWorkspaceTile(tile);
    }

    private void OpenWorkspaceTile(WorkspaceTile tile)
    {
        if (ReferenceEquals(workspaceSelection, tile)) return;
        workspaceSelection = tile;
        openSections[current] = tile.Section;
        foreach (var other in workspaceTiles.Values)
        {
            bool open = ReferenceEquals(other, tile);
            other.Disclosure.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            if (!open) other.Disclosure.IsExpanded = false;
            AutomationProperties.SetItemStatus(other.Disclosure, open ? Localization.Text("Selected") : string.Empty);
        }
        tile.Disclosure.IsExpanded = true;
        sectionStrip?.Select(tile.Index);
        if (ShowOpenStudioStage()) return;
        if (UsesDesktopPreviewRail(current) && !UsesIllustratedSettings(current) && !restoringAppearanceDisclosures)
        {
            if (sectionDefaultPreview.TryGetValue(tile.Section, out var show)) show();
            else ShowDesktopOverview();
        }
    }

    internal static DependencyObject? SettingsParent(DependencyObject element) => LogicalTreeHelper.GetParent(element);

    private static FrameworkElement SectionTitle(string name)
    {
        var title = UI.Text(name, 15, SettingsTheme.Bone);
        title.FontWeight = FontWeights.SemiBold; title.Margin = new(6, 18, 0, 6);
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level2);
        return title;
    }

    // The tab names the section, so the disclosure itself only holds its settings.
    private static ControlTemplate SectionBodyTemplate()
    {
        var content = new FrameworkElementFactory(typeof(ContentPresenter), "ExpandSite");
        content.SetValue(ContentPresenter.ContentSourceProperty, "Content");
        return new ControlTemplate(typeof(Expander)) { VisualTree = content };
    }

    private bool SettingsUsesGlass => MaterialResult.Native || MaterialResult.Actual=="Simulated glass";

    private Brush WorkspacePaper()
    {
        if(Accessibility.HighContrast)return SystemColors.WindowBrush;
        if(MayFinderAppearance.Light)return UI.Brush("#F7F5F2");
        if(!SettingsUsesGlass)return UI.Brush("#19191C");
        // Solid even under a system material: glass belongs over pictures only (mockup v3-6).
        return new LinearGradientBrush(UI.Brush("#403D39").Color,UI.Brush("#22211F").Color,141);
    }

    private Brush WorkspaceRim()=>Accessibility.HighContrast?SystemColors.WindowTextBrush:
        UI.Brush(MayFinderAppearance.Light?"#C6C2BD":SettingsUsesGlass?"#80736D65":"#3B3A3E");

    private void RestoreWorkspaceOverview()
    {
        if (ShowOpenStudioStage()) return;
        if (restoreWorkspacePreview is { } restore)
        {
            restore();
            return;
        }
        if (current == "WidgetBuilder") return;
        ShowDesktopOverview();
    }

    private void RequestDesktopOverviewRefresh()
    {
        if(!UsesDesktopPreviewRail(current)||UsesIllustratedSettings(current))return;
        desktopOverviewScene=null;
        if(inspectedSetting!=null||desktopOverviewRefreshQueued)return;
        desktopOverviewRefreshQueued=true;
        int revision=navigationRevision;
        Dispatcher.BeginInvoke(DispatcherPriority.Render,()=>
        {
            desktopOverviewRefreshQueued=false;
            if(revision==navigationRevision&&inspectedSetting==null&&appearanceRailScroll?.IsVisible==true)
                ShowDesktopOverview();
        });
    }

    private void ShowDesktopOverview()
    {
        if(inspectedSetting!=null)CloseSettingInspector();
        if(current==StartMenuAppearanceCategory){ShowStartLook();return;}
        if(UsesStartStage(current)){ShowStartStage();return;}
        if(current=="MayFinder"){ShowFinderStage();return;}
        if(current=="Motion"){ShowMotionStage();return;}
        if(current=="Ambience"){ShowAmbienceStage();return;}
        if(current=="Weather"){ShowWeatherStage();return;}
        if(current=="FrameGlow"){ShowFrameGlowStage();return;}
        if(current=="Content"){ShowContentStage();return;}
        if(current=="Clipboard"){ShowClipboardStage();return;}
        if(current=="System"){ShowSystemStage();return;}
        if(current=="ActivityCapsules"){ShowCapsuleStage();return;}
        if(current=="Visibility")
        {
            if(openSections.GetValueOrDefault(current) is null or "Content places"){ShowCapsuleStage();return;}
            if(ReferenceEquals(desktopOverviewScene,capsuleStage))desktopOverviewScene=null;
        }
        if(current=="CaptureTools"){ShowCaptureStage();return;}
        if(current=="DesktopTools"){ShowDesktopToolsStage();return;}
        if(current=="OrganizationTools"){ShowHistoryStage();return;}
        if(current=="Effects"){ShowEffectsStage();return;}
        if(current=="Audio"){ShowMusicStage();return;}
        if(current is "Notifications" or "SmartWarnings"){ShowNoticeStage();return;}
        if(desktopOverviewScene!=null)
        {
            appearancePreviewName.Text=desktopOverviewTitle??categoryHeading.Text;
            appearancePreviewValue.Text="";
            appearancePreviewBody.Child=desktopOverviewScene;
            return;
        }
        if(UsesCardDesktop(current))
        {
            appearancePreviewName.Text=desktopOverviewTitle=current=="MayDock"?Localization.Text(DockTabChip(dockTab)):current=="MayStage"?Localization.Text("Live thumbnails¦preview"):CategoryTitle(current);
            appearancePreviewValue.Text="";
            appearancePreviewBody.Child=desktopOverviewScene=CardDesktop(current);
            return;
        }
        string? overview = current switch
        {
            "MayDock" => "MayDockEnabled", "MayStage" => "MayStageEnabled",
            "MayFinder" => "MayFinderLeftSlot",
            _ => null
        };
        foreach(var candidate in desktopOverviewRows.OrderByDescending(row=>row.Id==overview))
        {
            var scene=candidate.Draw(false);
            if(scene is SettingEffectPreview.Sample {HasVisualEffect:false})continue;
            appearancePreviewName.Text=desktopOverviewTitle=Localization.Text(FriendlySection(candidate.Section));
            appearancePreviewValue.Text="";
            appearancePreviewBody.Child=desktopOverviewScene=StageForCard(scene);
            return;
        }
        appearancePreviewName.Text = desktopOverviewTitle = categoryHeading.Text;
        appearancePreviewValue.Text = "";
        // The wallpaper preview also works in isolation, without a controller or
        // a library selection. Never substitute another category's island theme.
        appearancePreviewBody.Child = desktopOverviewScene = current=="Wallpapers" ? ToolSettingsPreview.WallpaperOverview(Draft) : UI.Caption(Category(current).Description,12,SettingsTheme.Quiet);
    }
}

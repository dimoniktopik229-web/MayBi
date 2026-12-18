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
    private sealed record WorkspaceTile(Border Frame, Expander Disclosure, FrameworkElement Body,
        string Title, SettingsCross Mark, Border InnerOutline);

    private static readonly DependencyProperty WorkspaceBodyProperty = DependencyProperty.RegisterAttached(
        "WorkspaceBody", typeof(FrameworkElement), typeof(SettingsWindow));
    private static readonly DependencyProperty WorkspaceOwnerProperty = DependencyProperty.RegisterAttached(
        "WorkspaceOwner", typeof(Expander), typeof(SettingsWindow));
    private readonly Dictionary<Expander, WorkspaceTile> workspaceTiles = new();
    private readonly Border workspaceEditorBody = new();
    private readonly TextBlock workspaceEditorTitle = UI.Caption("Parameters", 16, SettingsTheme.Bone);
    private readonly TextBlock workspaceEditorHint = UI.Caption("Choose a tile to edit its settings.", 12, SettingsTheme.Quiet);
    private Border? workspaceEditor;
    private ScrollViewer? workspaceEditorScroll;
    private Button? workspaceEditorClose;
    private WorkspaceTile? workspaceSelection;
    private Action? restoreWorkspacePreview;
    private FrameworkElement? desktopOverviewScene;
    private string? desktopOverviewTitle;
    private bool desktopOverviewRefreshQueued;
    private GridSplitter? workspaceEditorSplitter;
    // A temporary narrow window must not erase the width the user chose.
    // This is window layout state, independent of the settings draft.
    private double? preferredWorkspaceEditorWidth;

    private void InitializeWorkspaceEditor(Grid workspace)
    {
        workspaceEditorClose = Icons.Button("x", Localization.Text("Close settings editor"), CloseWorkspaceEditor, false, 30);
        AutomationProperties.SetAutomationId(workspaceEditorClose, "settings-editor-close");
        DockPanel.SetDock(workspaceEditorClose, Dock.Right);
        workspaceEditorTitle.FontWeight = FontWeights.Bold;
        workspaceEditorTitle.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetHeadingLevel(workspaceEditorTitle, AutomationHeadingLevel.Level2);
        var header = new DockPanel { Margin = new(10,7,10,7), Children = { workspaceEditorClose, workspaceEditorTitle } };
        var content = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        content.Children.Add(header);
        var body = new Grid { Margin = new(9,0,9,8) };
        workspaceEditorBody.Padding = new(0,6,0,0);
        workspaceEditorBody.BorderThickness = new(0,1,0,0);
        workspaceEditorBody.BorderBrush = SettingsTheme.Line;
        workspaceEditorHint.Margin = new(4,12,4,0);
        workspaceEditorHint.VerticalAlignment = VerticalAlignment.Top;
        body.Children.Add(workspaceEditorHint);
        body.Children.Add(workspaceEditorBody);
        workspaceEditorScroll = UI.Scroll(body);
        workspaceEditorScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        AutomationProperties.SetAutomationId(workspaceEditorScroll, "settings-editor-viewport");
        workspaceEditorScroll.SetValue(PreviewEditorScopeProperty,true);
        content.Children.Add(workspaceEditorScroll);
        workspaceEditor = new Border
        {
            Child = content, BorderBrush = SettingsTheme.Line, BorderThickness = new(1),
            CornerRadius = new(13), ClipToBounds = true, Visibility = Visibility.Collapsed
        };
        UI.LocalizedName(workspaceEditor, "Settings editor");
        AutomationProperties.SetAutomationId(workspaceEditor, "settings-editor");
        Grid.SetColumn(workspaceEditor, 1);
        Grid.SetRow(workspaceEditor, 1);
        Grid.SetRowSpan(workspaceEditor, 2);
        workspace.Children.Add(workspaceEditor);
        InitializeWorkspaceEditorSplitter(workspace);
        workspaceEditorClose.Visibility = Visibility.Hidden;
    }

    private void InitializeWorkspaceEditorSplitter(Grid workspace)
    {
        var splitter = workspaceEditorSplitter = new GridSplitter
        {
            Width = 10, HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Stretch, Margin = new(0,4,0,14),
            ResizeDirection = GridResizeDirection.Columns,
            ResizeBehavior = GridResizeBehavior.PreviousAndCurrent,
            ShowsPreview = false, DragIncrement = 1, KeyboardIncrement = 12,
            Focusable = true, Cursor = Cursors.SizeWE, Background = Brushes.Transparent,
            FocusVisualStyle = (Style)FindResource("KeyboardFocusOutline"),
            Visibility = Visibility.Collapsed,
            ToolTip = Localization.Text("Resize settings editor") + " · " +
                Localization.Text("Drag or use Left and Right arrow keys")
        };
        UI.LocalizedName(splitter, "Resize settings editor");
        AutomationProperties.SetAutomationId(splitter, "settings-editor-resize");
        AutomationProperties.SetHelpText(splitter, Localization.Text("Drag or use Left and Right arrow keys"));
        var surface = new FrameworkElementFactory(typeof(Border));
        surface.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        var grip = new FrameworkElementFactory(typeof(Border));
        grip.SetValue(WidthProperty, 2d);
        grip.SetValue(HeightProperty, 44d);
        grip.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        grip.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        grip.SetValue(Border.BackgroundProperty, SettingsTheme.Quiet);
        grip.SetValue(Border.CornerRadiusProperty, new CornerRadius(1));
        surface.AppendChild(grip);
        splitter.Template = new ControlTemplate(typeof(GridSplitter)) { VisualTree = surface };
        Grid.SetColumn(splitter, 1);
        Grid.SetRow(splitter, 1);
        Grid.SetRowSpan(splitter, 2);
        workspace.Children.Add(splitter);
        void RememberWidth()
        {
            var editorColumn = workspace.ColumnDefinitions[1];
            preferredWorkspaceEditorWidth = editorColumn.Width.IsAbsolute
                ? editorColumn.Width.Value : editorColumn.ActualWidth;
            // GridSplitter can convert the other column to pixels. Restore its
            // star sizing so the next window resize still fills the workspace.
            workspace.ColumnDefinitions[0].Width = new(1, GridUnitType.Star);
            refreshSettingsLayout?.Invoke();
        }
        splitter.DragCompleted += (_, args) => { if (!args.Canceled) RememberWidth(); };
        splitter.KeyUp += (_, args) => { if (args.Key is Key.Left or Key.Right) RememberWidth(); };
    }

    private double ArrangeWorkspaceEditor(Grid workspace, double inset)
    {
        // The editor slides in only while a tile is open; otherwise the settings use the full width.
        bool show = UsesContextRail(current) && workspaceSelection != null;
        workspaceEditor!.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        workspaceEditorSplitter!.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        var editorColumn = workspace.ColumnDefinitions[1];
        if (!show)
        {
            editorColumn.MinWidth = 0;
            editorColumn.MaxWidth = double.PositiveInfinity;
            workspace.ColumnDefinitions[0].MinWidth = 0;
            return 0;
        }
        workspaceEditor.Margin = new(12,4,inset,14);
        workspaceEditor.Background = WorkspacePaper();
        workspaceEditor.BorderBrush = WorkspaceRim();
        double available = Math.Max(0, workspace.ActualWidth);
        // Keep the scene/section tiles reachable while permitting a roomy
        // editor. Text scaling also raises the preferred minimum form width.
        double leftMinimum = Math.Min(250, available * .42);
        double maximum = Math.Max(0, available - leftMinimum);
        double minimum = Math.Min(maximum, 225 + inset);
        workspace.ColumnDefinitions[0].MinWidth = leftMinimum;
        editorColumn.MaxWidth = Math.Max(editorColumn.MinWidth, maximum);
        editorColumn.MinWidth = minimum;
        editorColumn.MaxWidth = maximum;
        return Math.Clamp(preferredWorkspaceEditorWidth ?? Math.Max(available * .36, 280 * Accessibility.TextScale + inset),
            minimum, maximum);
    }

    private void ClearWorkspaceTiles()
    {
        workspaceEditorBody.Child = null;
        workspaceSelection = null;
        workspaceTiles.Clear();
        restoreWorkspacePreview = null;
        desktopOverviewScene = null;
        desktopOverviewTitle = null;
        ResetWorkspaceEditorHeader();
    }

    private void ResetWorkspaceEditorHeader()
    {
        workspaceEditorTitle.Text = Localization.Text("Parameters");
        workspaceEditorClose!.Visibility = Visibility.Hidden;
        workspaceEditorHint.Visibility = Visibility.Visible;
        workspaceEditorBody.Visibility = Visibility.Collapsed;
    }

    private void CloseWorkspaceEditor()
    {
        if (workspaceSelection is not { } tile) return;
        tile.Disclosure.IsExpanded = false;
        tile.Disclosure.ApplyTemplate();
        (tile.Disclosure.Template.FindName("HeaderSite", tile.Disclosure) as ToggleButton)?.Focus();
    }

    private void ArrangeWorkspaceTiles()
    {
        if (!UsesContextRail(current)) return;
        var original = page.Children.Cast<UIElement>().ToArray();
        page.Children.Clear();
        UniformGrid? grid = null;
        foreach (var element in original)
        {
            if (element is not Border { Child: Expander { Content: FrameworkElement body } disclosure } frame ||
                frame.Tag is not string)
            {
                page.Children.Add(element);
                grid = null;
                continue;
            }
            if (grid == null)
            {
                grid = new UniformGrid { Columns = 2, Margin = new(-5,0,-5,0) };
                var tiles = grid;
                tiles.SizeChanged += (_, _) =>
                {
                    // Appearance reads as a list of rows, like the mockups; the other pages keep two columns.
                    int columns = current != "Appearance" && tiles.ActualWidth >= 450 * Accessibility.TextScale ? 2 : 1;
                    if (tiles.Columns != columns) tiles.Columns = columns;
                };
                page.Children.Add(grid);
            }
            grid.Children.Add(frame);
            RegisterWorkspaceTile(frame, disclosure, body);
        }
    }

    private void RegisterWorkspaceTile(Border frame, Expander disclosure, FrameworkElement body)
    {
        string title = AutomationProperties.GetName(disclosure);
        var mark = new SettingsCross { VerticalAlignment = VerticalAlignment.Center, Margin = new(5,0,0,0) };
        var header = new DockPanel();
        DockPanel.SetDock(mark, Dock.Right);
        header.Children.Add(mark);
        header.Children.Add(UnifiedTileHeader((string)frame.Tag,disclosure));
        disclosure.Content = null;
        disclosure.SetValue(WorkspaceBodyProperty, body);
        body.SetValue(WorkspaceOwnerProperty,disclosure);
        disclosure.SetValue(SectionHeaderHeightProperty, 96d);
        disclosure.Template = CreateWorkspaceTileTemplate();
        var innerOutline = new Border
        {
            Padding = new(8,5,8,5), CornerRadius = new(12),
            BorderBrush = Brushes.Transparent, BorderThickness = new(1.5), Child = header
        };
        MayFinderAppearance.Preserve(innerOutline);
        disclosure.Header = innerOutline;
        disclosure.Margin = new(0);
        frame.Padding = new(0);
        frame.Margin = new(5,0,5,10);
        frame.MinHeight = 98;
        frame.VerticalAlignment = VerticalAlignment.Stretch;
        frame.Background = Brushes.Transparent;
        frame.BorderBrush = Brushes.Transparent;
        frame.BorderThickness = new(0);
        MayFinderAppearance.Preserve(frame);
        body.Margin = new(0,3,0,4);
        var tile = new WorkspaceTile(frame, disclosure, body, title, mark, innerOutline);
        workspaceTiles.Add(disclosure, tile);
        disclosure.Expanded += (_, args) =>
        {
            if (ReferenceEquals(args.OriginalSource, disclosure)) OpenWorkspaceTile(tile);
        };
        disclosure.Collapsed += (_, args) =>
        {
            if (!ReferenceEquals(args.OriginalSource, disclosure)) return;
            PaintWorkspaceTile(tile, false);
            if (!ReferenceEquals(workspaceSelection, tile)) return;
            workspaceEditorBody.Child = null;
            workspaceSelection = null;
            ResetWorkspaceEditorHeader();
            RestoreWorkspaceOverview();
            refreshSettingsLayout?.Invoke();
        };
        if (current == "Appearance")
        {
            // A compact row with a hairline under it instead of a tall tile.
            frame.MinHeight = 0; frame.Margin = new(0); frame.CornerRadius = new(0);
            disclosure.SetValue(SectionHeaderHeightProperty, 60d);
            frame.BorderThickness = new(0,0,0,1); frame.BorderBrush = SettingsTheme.LineSoft;
        }
        PaintWorkspaceTile(tile, false);
        if (disclosure.IsExpanded) OpenWorkspaceTile(tile);
    }

    internal static DependencyObject? SettingsParent(DependencyObject element)
        => element.GetValue(WorkspaceOwnerProperty) as Expander ?? LogicalTreeHelper.GetParent(element);

    private void OpenWorkspaceTile(WorkspaceTile tile)
    {
        if (ReferenceEquals(workspaceSelection, tile)) return;
        var previous = workspaceSelection;
        workspaceSelection = tile;
        if (previous != null) previous.Disclosure.IsExpanded = false;
        workspaceEditorBody.Child = tile.Body;
        workspaceEditorBody.Visibility = Visibility.Visible;
        workspaceEditorTitle.Text = tile.Title;
        workspaceEditorHint.Visibility = Visibility.Collapsed;
        workspaceEditorClose!.Visibility = Visibility.Visible;
        workspaceEditorScroll?.ScrollToTop();
        PaintWorkspaceTile(tile, true);
        refreshSettingsLayout?.Invoke();
        if (UsesDesktopPreviewRail(current) && !UsesIllustratedSettings(current) && !restoringAppearanceDisclosures)
        {
            if (sectionDefaultPreview.TryGetValue((string)tile.Frame.Tag,out var show))show();
            else ShowDesktopOverview();
        }
    }

    private void PaintWorkspaceTile(WorkspaceTile tile, bool selected)
    {
        tile.InnerOutline.BorderBrush = selected ? SettingsTheme.NeutralAccent : Brushes.Transparent;
        tile.Mark.Opacity = selected || Accessibility.HighContrast ? 1 : .6;
        AutomationProperties.SetItemStatus(tile.Disclosure,selected?Localization.Text("Selected"):string.Empty);
        bool motion = !Draft.ReduceMotion && SystemParameters.ClientAreaAnimation;
        tile.Mark.ShowState(selected, motion);
    }

    private bool SettingsUsesGlass => MaterialResult.Native || MaterialResult.Actual=="Simulated glass";

    private Brush WorkspacePaper()
    {
        if(Accessibility.HighContrast)return SystemColors.WindowBrush;
        if(MayFinderAppearance.Light)return UI.Brush("#F7F5F2");
        if(!SettingsUsesGlass)return UI.Brush("#19191C");
        return new LinearGradientBrush(
            UI.Brush("#B94B4742").Color,UI.Brush("#C422211F").Color,141);
    }

    private Brush WorkspaceRim()=>Accessibility.HighContrast?SystemColors.WindowTextBrush:
        UI.Brush(MayFinderAppearance.Light?"#C6C2BD":SettingsUsesGlass?"#80736D65":"#3B3A3E");

    private void RestoreWorkspaceOverview()
    {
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
        if(desktopOverviewScene!=null)
        {
            appearancePreviewName.Text=desktopOverviewTitle??categoryHeading.Text;
            appearancePreviewValue.Text="";
            appearancePreviewBody.Child=desktopOverviewScene;
            return;
        }
        if(UsesCardDesktop(current))
        {
            appearancePreviewName.Text=desktopOverviewTitle=CategoryTitle(current);
            appearancePreviewValue.Text="";
            appearancePreviewBody.Child=desktopOverviewScene=CardDesktop(current);
            return;
        }
        string? overview = current switch
        {
            "MayDock" => "MayDockEnabled", "MayStage" => "MayStageEnabled",
            "MayFinder" => "MayFinderLeftSlot", "StartMenu" => "StartMenuEnabled",
            "Content" => WidgetOrderPrefix+"widgets:media", _ => null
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
        appearancePreviewBody.Child = desktopOverviewScene = current=="Wallpapers" ? ToolSettingsPreview.WallpaperOverview(Draft) :
            current=="Weather" ? StageForCard(WeatherSettingsOverview()) : UI.Caption(Category(current).Description,12,SettingsTheme.Quiet);
    }

    private ControlTemplate CreateWorkspaceTileTemplate()
    {
        var hitBackground = new FrameworkElementFactory(typeof(Border));
        hitBackground.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        hitBackground.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        hitBackground.AppendChild(content);
        var toggle = new FrameworkElementFactory(typeof(ToggleButton), "HeaderSite");
        toggle.SetValue(Control.TemplateProperty, new ControlTemplate(typeof(ToggleButton)) { VisualTree = hitBackground });
        toggle.SetValue(Control.FocusVisualStyleProperty, (Style)FindResource("KeyboardFocusOutline"));
        toggle.SetValue(CursorProperty, Cursors.Hand);
        toggle.SetValue(MinHeightProperty, current == "Appearance" ? 60d : 96d);
        toggle.SetBinding(ContentControl.ContentProperty, new Binding(nameof(Expander.Header))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
        });
        toggle.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(Expander.IsExpanded))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent), Mode = BindingMode.TwoWay
        });
        return new ControlTemplate(typeof(Expander)) { VisualTree = toggle };
    }

    private sealed class SettingsCross : Canvas
    {
        private readonly List<(TranslateTransform Shift, double X, double Y)> arms = new();

        internal SettingsCross()
        {
            Width = Height = 12;
            IsHitTestVisible = false;
            var art = QuickSetupWindow.LoadArt("tile-cross");
            for (int quadrant = 0; quadrant < 4; quadrant++)
            {
                int x = quadrant % 2, y = quadrant / 2;
                var shift = new TranslateTransform(x == 0 ? -1 : 1, y == 0 ? -1 : 1);
                var arm = new Image
                {
                    Width = 12, Height = 12, Source = art,
                    Clip = new RectangleGeometry(new Rect(x*6,y*6,6,6)),
                    RenderTransform = shift
                };
                if (Accessibility.HighContrast)
                {
                    Children.Add(new System.Windows.Shapes.Line
                    {
                        X1=6,Y1=6,X2=1+x*10,Y2=1+y*10,
                        Stroke=SystemColors.WindowTextBrush,StrokeThickness=1.5,RenderTransform=shift
                    });
                }
                else Children.Add(arm);
                arms.Add((shift,shift.X,shift.Y));
            }
        }

        internal void ShowState(bool selected, bool motion)
        {
            foreach (var (shift, x, y) in arms)
            {
                Move(shift, TranslateTransform.XProperty, selected ? 0 : x);
                Move(shift, TranslateTransform.YProperty, selected ? 0 : y);
            }
            void Move(TranslateTransform shift, DependencyProperty axis, double end)
            {
                double start = (double)shift.GetValue(axis);
                shift.SetValue(axis, end);
                shift.BeginAnimation(axis, motion && Math.Abs(start-end) > .01
                    ? new DoubleAnimation(start,end,TimeSpan.FromMilliseconds(160)) { FillBehavior = FillBehavior.Stop } : null);
            }
        }
    }
}

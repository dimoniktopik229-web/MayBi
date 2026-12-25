using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class MediaTimelineWindow
{
    private Expander trimDetails = null!;

    private FrameworkElement BuildLayout()
    {
        var root = new Grid { Margin = new Thickness(12) };
        root.RowDefinitions.Add(new() { Height = GridLength.Auto });
        root.RowDefinitions.Add(new() { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new() { Height = GridLength.Auto });
        root.RowDefinitions.Add(new() { Height = GridLength.Auto });
        root.RowDefinitions.Add(new() { Height = GridLength.Auto });
        var header = new Grid { Margin = new Thickness(4, 0, 0, 12) };
        header.ColumnDefinitions.Add(new()); header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var heading = new StackPanel();
        projectName.Text = Localization.Text("Timeline studio"); projectName.FontSize = 22; projectName.Foreground = Ink; projectName.FontWeight = FontWeights.SemiBold;
        projectName.TextTrimming = TextTrimming.CharacterEllipsis; projectName.TextWrapping = TextWrapping.NoWrap;
        heading.Children.Add(projectName); projectInfo.FontSize = 11; projectInfo.Foreground = Muted;
        heading.Children.Add(projectInfo); header.Children.Add(heading);
        heading.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2) EditorOwner.WindowState = EditorOwner.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            else if (Mouse.LeftButton == MouseButtonState.Pressed) EditorOwner.DragMove();
        };
        var topActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (IsHosted) topActions.Children.Add(TimelineIconButton("Back to video", "back", ReturnToPlayer));
        topActions.Children.Add(TimelineIconButton("Open project…", "open", () => _ = OpenProjectAsync()));
        topActions.Children.Add(TimelineIconButton("Save project…", "save", () => _ = SaveProjectAsync()));
        topActions.Children.Add(TimelineIconButton("Import media", "import", ChooseImport));
        exportButton = ActionButton("Export MP4", () => _ = ExportAsync(), true); topActions.Children.Add(exportButton);
        var minimize = TimelineIconButton("Minimize editor", "minimize", () => EditorOwner.WindowState = WindowState.Minimized);
        var maximize = TimelineIconButton("Maximize editor", "maximize", () => EditorOwner.WindowState = EditorOwner.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
        var close = TimelineIconButton("Close editor", "close", CloseEditor);
        topActions.Children.Add(minimize); topActions.Children.Add(maximize); topActions.Children.Add(close);
        Grid.SetColumn(topActions, 1); header.Children.Add(topActions); root.Children.Add(header);

        var workspace = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        workspace.ColumnDefinitions.Add(new() { Width = new GridLength(220), MinWidth = 165 });
        workspace.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star), MinWidth = 340 });
        workspace.ColumnDefinitions.Add(new() { Width = new GridLength(260), MinWidth = 220 });
        var binPanel = BuildBin(); binPanel.Margin = new Thickness(0, 0, 10, 0); workspace.Children.Add(binPanel);
        var center = BuildPreview(); Grid.SetColumn(center, 1); workspace.Children.Add(center);
        var properties = BuildInspector(); properties.Margin = new Thickness(10, 0, 0, 0); Grid.SetColumn(properties, 2); workspace.Children.Add(properties);
        Grid.SetRow(workspace, 1); root.Children.Add(workspace);
        var tracks = BuildTracks(); Grid.SetRow(tracks, 2); root.Children.Add(tracks);
        Grid.SetRow(exportProgress, 3); exportProgress.Margin = new Thickness(0, 8, 0, 0); exportProgress.Foreground = AccentLine; root.Children.Add(exportProgress);

        var footer = new DockPanel { Margin = new Thickness(4, 10, 4, 0) };
        var exportActions = new StackPanel { Orientation = Orientation.Horizontal };
        cancelExportButton = ActionButton("Cancel export", () => exportCancellation?.Cancel()); cancelExportButton.Visibility = Visibility.Collapsed;
        openExportButton = ActionButton("Open exported video", OpenExport); openExportButton.Visibility = Visibility.Collapsed;
        exportActions.Children.Add(cancelExportButton); exportActions.Children.Add(openExportButton);
        DockPanel.SetDock(exportActions, Dock.Right); footer.Children.Add(exportActions);
        status.FontSize = 11; status.TextWrapping = TextWrapping.Wrap; status.VerticalAlignment = VerticalAlignment.Center;
        footer.Children.Add(status); Grid.SetRow(footer, 4); root.Children.Add(footer);
        return root;
    }

    private FrameworkElement BuildBin()
    {
        var panel = new DockPanel();
        var title = Caption("Media bin", 14); title.FontWeight = FontWeights.SemiBold; title.Margin = new Thickness(0, 0, 0, 12);
        DockPanel.SetDock(title, Dock.Top); panel.Children.Add(title);
        binFilter.Background = Surface; binFilter.Foreground = Ink; binFilter.BorderBrush = Line; binFilter.Padding = new Thickness(28, 8, 8, 8);
        UI.LocalizedName(binFilter, "Filter imported media"); binFilter.ToolTip = Localization.Text("Filter imported media");
        var searchFrame = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        searchFrame.Children.Add(binFilter);
        var glyph = Icons.Create("search", 12, Muted);
        glyph.HorizontalAlignment = HorizontalAlignment.Left; glyph.VerticalAlignment = VerticalAlignment.Center; glyph.Margin = new Thickness(8, 0, 0, 0);
        glyph.IsHitTestVisible = false; searchFrame.Children.Add(glyph);
        var cue = Caption("Search media", 11, true);
        cue.VerticalAlignment = VerticalAlignment.Center; cue.Margin = new Thickness(28, 0, 6, 0); cue.IsHitTestVisible = false;
        searchFrame.Children.Add(cue);
        void SetCue() => cue.Visibility = string.IsNullOrEmpty(binFilter.Text) && !binFilter.IsKeyboardFocusWithin ? Visibility.Visible : Visibility.Collapsed;
        binFilter.TextChanged += (_, _) => SetCue(); binFilter.IsKeyboardFocusWithinChanged += (_, _) => SetCue();
        DockPanel.SetDock(searchFrame, Dock.Top); panel.Children.Add(searchFrame);
        var add = TimelineIconButton("Insert selected media", "add-track", InsertSelectedAsset); add.Margin = new Thickness(0, 10, 0, 0);
        DockPanel.SetDock(add, Dock.Bottom); panel.Children.Add(add);
        bin.Background = Brushes.Transparent; bin.BorderThickness = new Thickness(0); bin.Foreground = Ink;
        bin.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        ScrollViewer.SetHorizontalScrollBarVisibility(bin, ScrollBarVisibility.Disabled);
        UI.LocalizedName(bin, "Imported media");
        bin.MouseDoubleClick += (_, _) => InsertSelectedAsset();
        Point start = default;
        bin.PreviewMouseLeftButtonDown += (_, e) => start = e.GetPosition(bin);
        bin.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(bin) - start).Length < 7 || bin.SelectedItem is not ListBoxItem { Tag: Asset asset }) return;
            DragDrop.DoDragDrop(bin, new DataObject("MayBiTimelineAsset", asset.Path), DragDropEffects.Copy);
        };
        panel.Children.Add(bin);
        return TimelineGlassFrame(panel);
    }

    private FrameworkElement BuildPreview()
    {
        var center = new Grid();
        center.RowDefinitions.Add(new() { Height = GridLength.Auto }); center.RowDefinitions.Add(new()); center.RowDefinitions.Add(new() { Height = GridLength.Auto });
        var heading = new DockPanel { Margin = new Thickness(2, 0, 0, 8), LastChildFill = true };
        BuildCropTools(heading);
        var previewHeading = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        previewHeading.Children.Add(Caption("Program preview", 12, true));
        previewNotice.TextWrapping = TextWrapping.Wrap; previewHeading.Children.Add(previewNotice);
        heading.Children.Add(previewHeading); center.Children.Add(heading);
        var stage = new Grid { Background = MediaPalette.Frame, ClipToBounds = true };
        UI.LocalizedName(stage, "Timeline preview");
        emptyPreview.Text = Localization.Text("Your story starts here"); emptyPreview.Foreground = MediaPalette.StageMuted; emptyPreview.FontSize = 40;
        programCanvas.Children.Add(video); programCanvas.Children.Add(photo); programCanvas.Children.Add(renderedPlayer);
        programCanvas.Children.Add(emptyPreview); programCanvas.Children.Add(textOverlay); programCanvas.Children.Add(cropLayer);
        stage.Children.Add(new Viewbox { Child = programCanvas, Stretch = Stretch.Uniform });
        var stageFrame = new Border { Child = stage, BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5) };
        Grid.SetRow(stageFrame, 1); center.Children.Add(stageFrame);
        var transport = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        transport.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); transport.ColumnDefinitions.Add(new()); transport.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        actions.Children.Add(TimelineIconButton("Go to start", "start", () => Seek(0)));
        playButton = TimelineIconButton("Play timeline", "play", TogglePlayback); actions.Children.Add(playButton); transport.Children.Add(actions);
        UI.LocalizedName(position, "Timeline playhead"); position.VerticalAlignment = VerticalAlignment.Center; position.Margin = new Thickness(8, 0, 12, 0);
        Grid.SetColumn(position, 1); transport.Children.Add(position);
        clock.FontFamily = new FontFamily("Cascadia Mono, Consolas"); clock.FontSize = 11; clock.Foreground = Muted; clock.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(clock, 2); transport.Children.Add(clock); Grid.SetRow(transport, 2); center.Children.Add(transport);
        return center;
    }

    private FrameworkElement BuildInspector()
    {
        var container = new DockPanel();
        var panel = new StackPanel();
        var title = Caption("Clip properties", 14);
        title.FontWeight = FontWeights.SemiBold; title.Margin = new Thickness(0, 0, 0, 12);
        DockPanel.SetDock(title, Dock.Top); container.Children.Add(title);
        applyInspector = ActionButton("Apply clip settings", ApplyActiveProperties, true);
        applyInspector.Margin = new Thickness(0, 10, 0, 0);
        DockPanel.SetDock(applyInspector, Dock.Bottom); container.Children.Add(applyInspector);
        selectionTitle.FontSize = 15; selectionTitle.Foreground = Ink; selectionTitle.FontWeight = FontWeights.SemiBold; selectionTitle.TextWrapping = TextWrapping.Wrap;
        panel.Children.Add(selectionTitle);
        selectionSource.FontSize = 11; selectionSource.Foreground = Muted; selectionSource.TextWrapping = TextWrapping.Wrap; selectionSource.Margin = new Thickness(0, 4, 0, 7); panel.Children.Add(selectionSource);
        var fields = new StackPanel(); inspector = fields; panel.Children.Add(fields);
        fields.Children.Add(standardClipFields);
        AddField(trimFields, "Source in (seconds)", trimIn);
        AddField(trimFields, "Source out (seconds)", trimOut);
        var trim = TimelineIconButton("Apply trim", "trim", ApplyTrim); trim.Margin = new Thickness(0, 6, 0, 8); trimFields.Children.Add(trim);
        trimDetails = new Expander { Header = Localization.Text("Precise trim"), Content = trimFields,
            Foreground = Ink, Margin = new Thickness(0, 8, 0, 4), IsExpanded = false };
        UI.LocalizedName(trimDetails, "Precise trim");
        standardClipFields.Children.Add(trimDetails);
        AddField(durationFields, "Photo or title duration (seconds)", clipDuration);
        var durationAction = ActionButton("Set clip duration", ApplyDuration);
        durationAction.Margin = new Thickness(0, 6, 0, 8); durationFields.Children.Add(durationAction);
        standardClipFields.Children.Add(durationFields);
        AddField(offsetFields, "Timeline offset (seconds)", offset);
        standardClipFields.Children.Add(offsetFields);
        AddField(standardClipFields, "Clip title or text", clipTitle); clipTitle.AcceptsReturn = true; clipTitle.TextWrapping = TextWrapping.Wrap; clipTitle.MinHeight = 48; clipTitle.MaxHeight = 96;
        var volumeLabel = Caption("Clip volume", 11, true); volumeLabel.Margin = new Thickness(0, 10, 0, 5); volumeFields.Children.Add(volumeLabel);
        UI.LocalizedName(clipVolume, "Clip volume"); volumeFields.Children.Add(clipVolume); standardClipFields.Children.Add(volumeFields);
        effectsButton = TimelineIconButton("Video effects…", "effects", OpenEffects);
        transitionButton = TimelineIconButton("Transition between clips", "transition", OpenTransition);
        var editTools = new WrapPanel { Orientation = Orientation.Horizontal };
        editTools.Children.Add(effectsButton); editTools.Children.Add(transitionButton);
        videoTools.Children.Add(editTools);
        videoTools.Margin = new Thickness(0, 8, 0, 8);
        fields.Children.Add(videoTools);
        BuildTrackEffectControls(fields);
        inspectorHint.Foreground = Muted; inspectorHint.FontSize = 11; inspectorHint.TextWrapping = TextWrapping.Wrap; panel.Children.Add(inspectorHint);
        inspectorScroll.Content = panel;
        container.Children.Add(inspectorScroll);
        return TimelineGlassFrame(container);
    }

    private static void AddField(Panel parent, string caption, TextBox box)
    {
        var label = Caption(caption, 11, true); label.Margin = new Thickness(0, 8, 0, 5); parent.Children.Add(label);
        box.Background = Surface; box.Foreground = Ink; box.BorderBrush = Line; box.Padding = new Thickness(8, 6, 8, 6);
        UI.LocalizedName(box, caption); parent.Children.Add(box);
    }

    private FrameworkElement BuildTracks()
    {
        var dock = new DockPanel();
        var toolbar = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        var zoomTools = new StackPanel { Orientation = Orientation.Horizontal };
        zoomTools.Children.Add(Caption("Timeline zoom", 11, true));
        var zoom = new Slider { Minimum = 12, Maximum = 120, Value = pixelsPerSecond, Width = 120, Margin = new Thickness(12, 0, 0, 0) };
        UI.LocalizedName(zoom, "Timeline zoom"); zoom.ValueChanged += (_, _) => { if (trackTrimGesture != null) FinishTrackTrim(true); pixelsPerSecond = zoom.Value; RenderTimeline(); };
        zoomTools.Children.Add(zoom); DockPanel.SetDock(zoomTools, Dock.Right); toolbar.Children.Add(zoomTools);
        var edits = new WrapPanel();
        undoButton = TimelineIconButton("Undo", "undo", () => RunEdit(project.Undo, "Change undone.")); edits.Children.Add(undoButton);
        redoButton = TimelineIconButton("Redo", "redo", () => RunEdit(project.Redo, "Change restored.")); edits.Children.Add(redoButton);
        splitButton = TimelineIconButton("Split at playhead", "split", SplitSelected); edits.Children.Add(splitButton);
        removeButton = TimelineIconButton("Remove clip", "remove", RemoveSelected); edits.Children.Add(removeButton);
        edits.Children.Add(TimelineIconButton("Move earlier", "earlier", () => MoveSelected(-1)));
        edits.Children.Add(TimelineIconButton("Move later", "later", () => MoveSelected(1)));
        edits.Children.Add(TimelineIconButton("Add text", "text", AddText));
        toolbar.Children.Add(edits); DockPanel.SetDock(toolbar, Dock.Top); dock.Children.Add(toolbar);
        var lanes = new Grid(); lanes.ColumnDefinitions.Add(new() { Width = new GridLength(108) }); lanes.ColumnDefinitions.Add(new());
        var names = new Grid(); names.RowDefinitions.Add(new() { Height = new GridLength(28) });
        foreach (var key in new[] { "Picture", "Background audio", "Titles" })
        {
            names.RowDefinitions.Add(new() { Height = new GridLength(64) });
            var label = Caption(key,11,true);
            label.Margin = new Thickness(0,0,8,0);
            Grid.SetRow(label,names.RowDefinitions.Count-1);
            names.Children.Add(label);
        }
        lanes.Children.Add(names);
        timelineScroll.Content = timeline; UI.LocalizedName(timelineScroll, "Timeline tracks");
        timelineScroll.SizeChanged += (_, _) => RenderTimeline(); Grid.SetColumn(timelineScroll, 1); lanes.Children.Add(timelineScroll);
        timelineScroll.ScrollChanged += (_, e) => { if (Math.Abs(e.HorizontalChange) > .01) RenderTimeline(); };
        timeline.Background = Surface; UI.LocalizedName(timeline, "Editable timeline");
        timeline.MouseLeftButtonDown += (_, e) =>
        {
            Seek(e.GetPosition(timeline).X / pixelsPerSecond); timeline.CaptureMouse(); e.Handled = true;
        };
        timeline.MouseMove += (_, e) => { if (timeline.IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed) Seek(e.GetPosition(timeline).X / pixelsPerSecond); };
        timeline.MouseLeftButtonUp += (_, _) => timeline.ReleaseMouseCapture();
        timeline.AllowDrop = true;
        timeline.DragOver += (_, e) =>
        {
            if (e.Data.GetDataPresent("MayBiTimelineClip") || e.Data.GetDataPresent("MayBiTimelineAsset"))
            { e.Effects = e.Data.GetDataPresent("MayBiTimelineClip") ? DragDropEffects.Move : DragDropEffects.Copy; e.Handled = true; }
        };
        timeline.Drop += TimelineDrop;
        dock.Children.Add(lanes);
        return TimelineGlassFrame(dock, new Thickness(14));
    }

    private void RenderInspector()
    {
        updatingInspector = true;
        var item = Selected; inspector.IsEnabled = item != null;
        inspector.Visibility = item == null ? Visibility.Collapsed : Visibility.Visible;
        applyInspector.Visibility = inspector.Visibility;
        bool still = item != null && (item.Kind == MediaTimelineKind.Text || IsPhoto(item.Path));
        trimFields.Visibility = item != null && !still ? Visibility.Visible : Visibility.Collapsed;
        trimDetails.Visibility = trimFields.Visibility;
        durationFields.Visibility = still ? Visibility.Visible : Visibility.Collapsed;
        offsetFields.Visibility = item != null && item.Kind != MediaTimelineKind.Video ? Visibility.Visible : Visibility.Collapsed;
        volumeFields.Visibility = trimFields.Visibility;
        bool picture = item?.Kind == MediaTimelineKind.Video;
        videoTools.Visibility = picture ? Visibility.Visible : Visibility.Collapsed;
        transitionButton.IsEnabled = picture && FollowingVideo(item!) != null;
        cropButton.IsEnabled = picture;
        RenderTrackEffectControls(item);
        selectionTitle.Text = item == null ? Localization.Text("No clip selected") : ItemTitle(item);
        selectionSource.Text = item == null ? Localization.Text("Select a clip in the timeline to edit it.") :
            (item.Kind == MediaTimelineKind.Text ? Localization.Text("Text overlay") : System.IO.Path.GetExtension(item.Path).TrimStart('.').ToUpperInvariant()) + " · " + TimeText(Length(item));
        selectionSource.ToolTip = item?.Path;
        trimIn.Text = Number(item?.InSeconds ?? 0); trimOut.Text = Number(item?.OutSeconds ?? 0);
        offset.Text = Number(item?.OffsetSeconds ?? 0); offset.IsEnabled = item?.Kind != MediaTimelineKind.Video;
        clipTitle.Text = item?.Title ?? ""; clipVolume.Value = item?.Volume ?? 1;
        clipDuration.Text = Number(item == null ? 0 : Length(item));
        inspectorHint.Visibility = inspector.Visibility;
        inspectorHint.Text = Localization.Text(item?.Kind == MediaTimelineKind.Video
            ? "Drag the left or right edge of a video clip to trim. Use Precise trim for exact times."
            : "Audio and titles use their own timeline offset. Drag them to change their start time.");
        if (inspectedId != selectedId) { inspectorScroll.ScrollToTop(); inspectedId = selectedId; }
        splitButton.IsEnabled = item != null; removeButton.IsEnabled = item != null;
        updatingInspector = false;
    }
}

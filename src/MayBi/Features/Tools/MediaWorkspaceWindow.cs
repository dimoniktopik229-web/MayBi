using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using Microsoft.Win32;

namespace MayBi;

internal sealed partial class MediaWorkspaceWindow : StableWindow
{
    private enum Section { Home, Music, Videos, Queue, Playlists }
    private const string MediaFilter = "*.mp3;*.wav;*.m4a;*.aac;*.flac;*.ogg;*.opus;*.wma;*.mp4;*.m4v;*.wmv;*.avi;*.mkv;*.mov;*.webm";
    private Settings preferences;
    private readonly MediaLibraryCatalog catalog;
    private readonly Dictionary<Section, Button> tabs = new();
    private readonly CancellationTokenSource lifetime = new();
    private readonly StackPanel rows = new();
    private readonly TextBox search = new();
    private readonly ColumnDefinition viewingColumn = new();
    private readonly Grid workspace = new();
    private readonly Grid stage = new();
    private readonly TextBlock searchCue = Label(Localization.Text("Search media"), 12, Muted);
    private readonly Border stagePicture = new();
    private readonly Border navigation = new();
    private readonly Border stageFrame = new();
    private readonly Border libraryFrame = new();
    private readonly TextBlock status = Label("", 11, Muted);
    private readonly TextBlock heading = Label("", 30, Ink, true);
    private readonly TextBlock stageTitle = Label("", 17, Ink, true);
    private readonly TextBlock stageDetail = Label("", 11, Muted);
    private readonly Button primaryAction;
    private ListBox? currentRows;
    private Section page;
    private Guid? playlistId;
    private bool theater;
    private bool closed;

    private static Brush BackgroundInk => MediaPalette.Back;
    private static Brush Surface => MediaPalette.Surface;
    private static Brush Chip => MediaPalette.Chip;
    private static Brush Edge => MediaPalette.Edge;
    private static Brush Ink => MediaPalette.Ink;
    private static Brush Muted => MediaPalette.Muted;
    private static Brush Accent => MediaPalette.Accent;
    private static Brush AccentInk => MediaPalette.AccentInk;

    internal MediaWorkspaceWindow(Settings preferences, string dataDirectory, string? initialPath = null)
    {
        this.preferences = preferences;
        catalog = new(dataDirectory);
        Title = Localization.Text("MayBi media library");
        Width = 1210;
        Height = 760;
        MinWidth = 760;
        MinHeight = 490;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        LocalMediaDisclosure.ApplyWindowChrome(this, themed: true);
        Background = BackgroundInk;

        var root = new DockPanel();
        var top = BuildTop();
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);
        DockPanel.SetDock(navigation, Dock.Top);
        root.Children.Add(navigation);
        var footer = BuildPlayback();
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        workspace.Margin = new Thickness(20, 14, 20, 14);
        workspace.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        workspace.ColumnDefinitions.Add(viewingColumn);
        workspace.Children.Add(libraryFrame);
        Grid.SetColumn(stageFrame, 1);
        workspace.Children.Add(stageFrame);
        root.Children.Add(workspace);
        Content = root;

        var library = new DockPanel();
        var headingBar = new DockPanel { Margin = new Thickness(0, 1, 0, 18) };
        primaryAction = Command("Open files…", "folder", PickMedia, primary: true);
        DockPanel.SetDock(primaryAction, Dock.Right);
        headingBar.Children.Add(primaryAction);
        headingBar.Children.Add(heading);
        DockPanel.SetDock(headingBar, Dock.Top);
        library.Children.Add(headingBar);
        status.Margin = new Thickness(0, 8, 0, 0);
        status.TextWrapping = TextWrapping.Wrap;
        DockPanel.SetDock(status, Dock.Bottom);
        library.Children.Add(status);
        library.Children.Add(new ScrollViewer
        {
            Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        });
        libraryFrame.Child = library;
        libraryFrame.Padding = new Thickness(4, 7, 8, 4);
        libraryFrame.SizeChanged += (_, _) => SizeRows();
        SetupStage();
        SelectPage(Section.Home);
        SizeChanged += (_, _) => UpdateStageLayout();
        PreviewKeyDown += HandleKeys;
        Activated += (_, _) =>
        {
            try { catalog.Refresh(); FollowCatalog(); RenderLibrary(); }
            catch (Exception error) when (StorageError(error)) { ShowStorageError(); }
        };
        void Repaint() { MediaPalette.Dress(playbackOptions); RenderLibrary(); }
        MediaPalette.Changed += Repaint;
        Closed += (_, _) =>
        {
            MediaPalette.Changed -= Repaint;
            closed = true;
            lifetime.Cancel();
            DisposePlayback();
            lifetime.Dispose();
            // The library runs in a process of its own that ends with this window.
            try { catalog.FinishPlayed(); }
            catch (Exception error) when (StorageError(error)) { (Application.Current as App)?.Store?.Log(error); }
        };
        AllowDrop = true;
        DragOver += (_, e) =>
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) ImportMedia(paths);
        };
        if (initialPath != null && Supported(initialPath))
        {
            RunCatalog(() => catalog.Add(new[] { initialPath }));
            LoadMedia(initialPath, preferences.LocalMediaAutoPlay);
        }
        UpdateStageLayout();
    }

    // The settings were changed in MayBi while this window is open.
    internal void UseSettings(Settings changed) => preferences = changed;

    private Border BuildTop()
    {
        var titleBar = new DockPanel { Height = 46, LastChildFill = true };
        var close = Command("Close", "x", Close, iconOnly: true);
        var maximize = Command("Maximize or restore", "fit-frame", ToggleMaximize, iconOnly: true);
        var minimize = Command("Minimize", "minus", () => WindowState = WindowState.Minimized, iconOnly: true);
        foreach (Button button in new[] { close, maximize, minimize })
        {
            button.Background = Brushes.Transparent;
            button.BorderThickness = new Thickness(0);
            button.Width = 44;
            button.Padding = new Thickness(5);
            DockPanel.SetDock(button, Dock.Right);
            titleBar.Children.Add(button);
        }
        var brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(21, 0, 0, 0) };
        brand.Children.Add(Icons.Create("settings-film", 18, MediaPalette.AccentLine));
        var title = Label(Localization.Text("MayBi media library"), 14, Ink, true);
        title.Margin = new Thickness(9, 0, 0, 0);
        brand.Children.Add(title);
        var drag = new Border { Background = Brushes.Transparent, Child = brand };
        drag.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2) ToggleMaximize();
            else if (e.LeftButton == MouseButtonState.Pressed) DragMove();
        };
        titleBar.Children.Add(drag);

        var bar = new DockPanel { LastChildFill = true, Margin = new Thickness(20, 8, 20, 0) };
        var edit = Command("Video editor", "crop", () => OpenEditor(playingPath));
        DockPanel.SetDock(edit, Dock.Right);
        bar.Children.Add(edit);
        search.ToolTip = Localization.Text("Search media");
        search.VerticalContentAlignment = VerticalAlignment.Center;
        search.Padding = new Thickness(32, 3, 8, 3);
        search.MaxLength = 160;
        UI.LocalizedName(search, "Search media");
        void SearchCue() => searchCue.Visibility = search.Text.Length == 0 && !search.IsKeyboardFocusWithin ? Visibility.Visible : Visibility.Collapsed;
        search.TextChanged += (_, _) => { SearchCue(); RenderLibrary(); };
        search.IsKeyboardFocusWithinChanged += (_, _) => SearchCue();
        var searchWrap = new Grid { Width = 192, Margin = new Thickness(14, 0, 8, 0) };
        searchWrap.Children.Add(search);
        var searchIcon = Icons.Create("search", 14, Muted);
        searchIcon.HorizontalAlignment = HorizontalAlignment.Left;
        searchIcon.VerticalAlignment = VerticalAlignment.Center;
        searchIcon.Margin = new Thickness(10, 0, 0, 0);
        searchIcon.IsHitTestVisible = false;
        searchWrap.Children.Add(searchIcon);
        searchCue.Margin = new Thickness(32, 0, 8, 0);
        searchCue.IsHitTestVisible = false;
        searchWrap.Children.Add(searchCue);
        DockPanel.SetDock(searchWrap, Dock.Right);
        bar.Children.Add(searchWrap);

        var tabStrip = new WrapPanel();
        foreach (Section section in Enum.GetValues<Section>())
        {
            var button = Command(SectionName(section), null, () => SelectPage(section));
            button.Margin = new Thickness(0, 0, 4, 0);
            tabs.Add(section, button);
            tabStrip.Children.Add(button);
        }
        bar.Children.Add(tabStrip);
        navigation.Child = bar;
        navigation.BorderBrush = Edge;
        navigation.BorderThickness = new Thickness(0, 0, 0, 1);
        navigation.Padding = new Thickness(0, 0, 0, 8);
        return new Border { Child = titleBar, Background = Surface, BorderBrush = Edge, BorderThickness = new Thickness(0, 0, 0, 1) };
    }

    private void SetupStage()
    {
        stageFrame.Background = Surface;
        stageFrame.CornerRadius = new CornerRadius(14);
        stageFrame.BorderBrush = Edge;
        stageFrame.BorderThickness = new Thickness(1);
        stageFrame.Margin = new Thickness(14, 0, 0, 0);
        stageFrame.Padding = new Thickness(10);
        var stack = new DockPanel();
        var context = new StackPanel { Margin = new Thickness(5, 12, 5, 6) };
        context.Children.Add(stageTitle);
        context.Children.Add(stageDetail);
        DockPanel.SetDock(context, Dock.Bottom);
        stack.Children.Add(context);
        stage.Background = MediaPalette.Stage;
        stage.ClipToBounds = true;
        stage.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 2 && playingPath != null) ToggleTheater(); };
        stagePicture.CornerRadius = new CornerRadius(10);
        // A rounded border does not cut its child by itself.
        stage.SizeChanged += (_, _) => stage.Clip = new RectangleGeometry(new Rect(stage.RenderSize), 10, 10);
        stagePicture.Child = stage;
        stack.Children.Add(stagePicture);
        stageFrame.Child = stack;
        stageFrame.SizeChanged += (_, _) => SizeStagePicture();
        FormatStage(null);
    }

    private void UpdateStageLayout()
    {
        if (theater)
        {
            navigation.Visibility = libraryFrame.Visibility = Visibility.Collapsed;
            stageFrame.Visibility = Visibility.Visible;
            Grid.SetColumn(stageFrame, 0);
            Grid.SetColumnSpan(stageFrame, 2);
            stageFrame.Margin = new Thickness(0);
            viewingColumn.Width = new GridLength(0);
            SizeStagePicture();
            return;
        }
        navigation.Visibility = libraryFrame.Visibility = Visibility.Visible;
        Grid.SetColumn(stageFrame, 1);
        Grid.SetColumnSpan(stageFrame, 1);
        stageFrame.Margin = new Thickness(14, 0, 0, 0);
        bool show = ActualWidth >= 940;
        stageFrame.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        viewingColumn.Width = new GridLength(show ? Math.Clamp(ActualWidth * .36, 340, 550) : 0);
        SizeStagePicture();
    }

    private void SizeStagePicture()
    {
        stageFrame.VerticalAlignment = theater ? VerticalAlignment.Stretch : VerticalAlignment.Top;
        stagePicture.Height = theater ? double.NaN : Math.Max(150, (stageFrame.ActualWidth - 22) * .5625);
    }

    private void SelectPage(Section section)
    {
        page = section;
        playlistId = null;
        foreach (var (key, tab) in tabs)
        {
            tab.Background = key == page ? Accent : BackgroundInk;
            tab.Foreground = key == page ? AccentInk : Ink;
            System.Windows.Automation.AutomationProperties.SetItemStatus(tab, key == page ? Localization.Text("Current section") : "");
        }
        RenderLibrary();
    }

    private static string SectionName(Section page) => page switch
    {
        Section.Music => "Music library", Section.Videos => "Video library", Section.Queue => "Playback queue",
        Section.Playlists => "Playlists", _ => "Home"
    };

    private IEnumerable<MediaLibraryItem> VisibleItems()
    {
        var items = catalog.Items;
        var indexed = items.ToDictionary(item => item.Path, StringComparer.OrdinalIgnoreCase);
        var selectedList = playlistId is Guid id ? catalog.Playlists.FirstOrDefault(list => list.Id == id) : null;
        var visible = page switch
        {
            Section.Music => items.Where(item => item.IsAudio),
            Section.Videos => items.Where(item => item.IsVideo),
            Section.Queue => catalog.Queue.Where(indexed.ContainsKey).Select(path => indexed[path]),
            Section.Playlists when selectedList != null => selectedList.Paths.Where(indexed.ContainsKey).Select(path => indexed[path]),
            Section.Playlists => Enumerable.Empty<MediaLibraryItem>(),
            _ => items.OrderByDescending(item => item.PlayedAt ?? item.AddedAt).Take(60)
        };
        string query = search.Text.Trim();
        if (query.Length > 0) visible = visible.Where(item =>
            System.Globalization.CultureInfo.CurrentCulture.CompareInfo.IndexOf(DisplayName(item.Path), query,
                System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0);
        return visible;
    }

    private void RenderLibrary()
    {
        if (primaryAction == null || closed) return;
        rows.Children.Clear();
        currentRows = null;
        var selectedList = playlistId is Guid id ? catalog.Playlists.FirstOrDefault(list => list.Id == id) : null;
        heading.Text = selectedList?.Name ?? Localization.Text(SectionName(page));
        primaryAction.Visibility = page is Section.Queue or Section.Playlists ? Visibility.Collapsed : Visibility.Visible;

        if (page == Section.Playlists)
        {
            var listTools = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            listTools.Children.Add(Command("New playlist…", "plus", CreatePlaylist));
            if (selectedList != null)
            {
                listTools.Children.Add(Command("Back to playlists", null, () => { playlistId = null; RenderLibrary(); }));
                listTools.Children.Add(Command("Play playlist", "play", () => PlaySequence(MediaPlaybackOrder.Source.Playlist, selectedList.Id, selectedList.Paths)));
                listTools.Children.Add(Command("Rename playlist…", null, () => RenamePlaylist(selectedList.Id, selectedList.Name)));
                listTools.Children.Add(Command("Delete playlist", "trash", () => RunCatalog(() => { catalog.DeletePlaylist(selectedList.Id); playlistId = null; })));
            }
            rows.Children.Add(listTools);
            if (selectedList == null)
            {
                foreach (var playlist in catalog.Playlists.Where(item => item.Name.Contains(search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase)))
                {
                    var item = Command(playlist.Name, "music", () => { playlistId = playlist.Id; RenderLibrary(); }, rawText: true);
                    item.HorizontalContentAlignment = HorizontalAlignment.Left;
                    item.HorizontalAlignment = HorizontalAlignment.Stretch;
                    item.Margin = new Thickness(0, 0, 0, 5);
                    rows.Children.Add(item);
                }
                if (rows.Children.Count == 1) AddEmpty("Create a playlist and add tracks from the media menu.");
                return;
            }
        }
        else if (page == Section.Queue)
        {
            var tools = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            tools.Children.Add(Command("Play queue", "play", () => PlaySequence(MediaPlaybackOrder.Source.Queue, null, catalog.Queue)));
            tools.Children.Add(Command("Clear queue", "trash", () => RunCatalog(() => catalog.SetQueue(Array.Empty<string>()))));
            rows.Children.Add(tools);
        }
        else
        {
            var tools = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var import = Command("Add folder…", "folder", PickFolder);
            DockPanel.SetDock(import, Dock.Right);
            tools.Children.Add(import);
            tools.Children.Add(Label(Localization.Text(page == Section.Home ? "Recent media" : "Local files"), 14, Muted, true));
            rows.Children.Add(tools);
        }

        var items = VisibleItems().ToArray();
        if (items.Length == 0)
        {
            AddEmpty(search.Text.Trim().Length > 0 ? "No matching media." : page switch
            {
                Section.Queue => "Add a file to the queue from its media menu.",
                Section.Playlists => "Add tracks from their media menus.",
                _ => "Open files, add a folder or drop media here."
            });
            return;
        }

        // The list is virtualized so importing a folder does not instantiate a row
        // or request a thumbnail for every file.
        var list = new ListBox
        {
            ItemsSource = items, Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            Padding = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        currentRows = list;
        SizeRows();
        VirtualizingPanel.SetIsVirtualizing(list, true);
        VirtualizingPanel.SetVirtualizationMode(list, VirtualizationMode.Standard);
        ScrollViewer.SetCanContentScroll(list, true);
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        UI.LocalizedName(list, "Media files");
        list.ItemTemplate = MediaRowTemplate();
        list.MouseDoubleClick += (_, e) =>
        {
            if (list.SelectedItem is MediaLibraryItem item && !FromButton(e.OriginalSource as DependencyObject))
                PlayItem(item.Path);
        };
        list.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && list.SelectedItem is MediaLibraryItem item)
            { PlayItem(item.Path); e.Handled = true; }
        };
        rows.Children.Add(list);
    }

    private void SizeRows()
    {
        if (currentRows == null) return;
        double height = libraryFrame.ActualHeight;
        currentRows.MaxHeight = height > 170 ? Math.Max(100, height - 126) : 410;
    }

    private void AddEmpty(string guidance)
    {
        var box = new Border { Padding = new Thickness(20, 24, 20, 24), Background = Surface,
            CornerRadius = new CornerRadius(12), BorderBrush = Edge, BorderThickness = new Thickness(1) };
        var content = new StackPanel();
        content.Children.Add(Icons.Create("settings-film", 31, MediaPalette.AccentLine));
        var text = Label(Localization.Text(guidance), 14, Muted);
        text.TextWrapping = TextWrapping.Wrap;
        text.TextAlignment = TextAlignment.Center;
        text.Margin = new Thickness(0, 11, 0, 0);
        content.Children.Add(text);
        box.Child = content;
        rows.Children.Add(box);
    }

    private void CreatePlaylist()
    {
        if (NamePrompt("New playlist…", "") is string name)
            RunCatalog(() => playlistId = catalog.CreatePlaylist(name));
    }

    private void RenamePlaylist(Guid id, string name)
    {
        if (NamePrompt("Rename playlist…", name) is string chosen)
            RunCatalog(() => catalog.RenamePlaylist(id, chosen));
    }

    private string? NamePrompt(string title, string value)
    {
        var dialog = new StableWindow { Owner = this, Title = Localization.Text(title), WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = 360, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, Background = Surface, Foreground = Ink, ShowInTaskbar = false };
        var box = new TextBox { Text = value, MaxLength = 100, MinHeight = 34, Margin = new Thickness(0, 7, 0, 15) };
        UI.LocalizedName(box, "Playlist name");
        var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(Label(Localization.Text("Playlist name"), 13, Ink, true));
        panel.Children.Add(box);
        var confirm = Command("Save", null, () => dialog.DialogResult = true, primary: true);
        confirm.IsDefault = true;
        confirm.IsEnabled = box.Text.Trim().Length > 0;
        box.TextChanged += (_, _) => confirm.IsEnabled = box.Text.Trim().Length > 0;
        var cancel = Command("Cancel", null, () => dialog.DialogResult = false);
        cancel.IsCancel = true;
        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancel);
        buttons.Children.Add(confirm);
        panel.Children.Add(buttons);
        dialog.Content = panel;
        dialog.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        return dialog.ShowDialog() == true ? box.Text.Trim() : null;
    }

    private void PickMedia()
    {
        var dialog = new OpenFileDialog { Filter = Localization.Text("Audio and video") + "|" + MediaFilter, Multiselect = true, CheckFileExists = true };
        // The Windows picker itself can fail, for example on a disconnected network drive.
        try { if (dialog.ShowDialog(this) != true) return; }
        catch (Exception error) { (Application.Current as App)?.Store?.Log(error); status.Text = Localization.Text("The folder could not be opened."); return; }
        ImportMedia(dialog.FileNames);
    }

    private async void PickFolder()
    {
        // async void: whatever leaves this method would end MayBi, so every failure becomes a line in the window.
        int imported = 0;
        try
        {
            var dialog = new OpenFolderDialog { Title = Localization.Text("Add folder…") };
            if (dialog.ShowDialog(this) != true) return;
            status.Text = Localization.Text("Scanning media folder…");
            long nextRedraw = 0;
            await foreach (var unused in catalog.ScanFolder(dialog.FolderName, lifetime.Token))
            {
                ++imported;
                // Every redraw rebuilds the whole list, so a big folder is redrawn by time, not by count of files.
                if (closed || Environment.TickCount64 < nextRedraw) continue;
                long started = Environment.TickCount64;
                RenderLibrary();
                nextRedraw = Environment.TickCount64 + Math.Max(1000, 10 * (Environment.TickCount64 - started));
            }
            if (!closed) { RenderLibrary(); status.Text = Localization.Format("{0} files added", imported); }
        }
        catch (OperationCanceledException) { }
        catch (Exception error) when (StorageError(error)) { if (!closed) ShowStorageError(); }
        catch (Exception error) { (Application.Current as App)?.Store?.Log(error); if (!closed) status.Text = Localization.Text("The folder could not be opened."); }
    }

    private void ImportMedia(IEnumerable<string> paths)
    {
        var filtered = paths.Where(Supported).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (filtered.Length == 0) { status.Text = Localization.Text("No supported local audio or video files."); return; }
        RunCatalog(() => catalog.Add(filtered));
        if (playingPath == null) LoadMedia(filtered[0], preferences.LocalMediaAutoPlay);
    }

    private void FollowCatalog() => order.Follow(catalog.Queue, catalog.Playlists, playingPath);

    private void RunCatalog(Action update)
    {
        try { update(); FollowCatalog(); status.Text = ""; RenderLibrary(); }
        catch (Exception error) when (StorageError(error)) { ShowStorageError(); }
    }

    private static bool StorageError(Exception error) => error is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.Text.Json.JsonException;
    private void ShowStorageError() => status.Text = Localization.Text("The media library could not be saved.");
    private static bool Supported(string path) => LocalMiniPlayerWindow.IsLocalFile(path)
        && MediaFilter.Split(';').Contains("*" + Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    private static string DisplayName(string path) => Path.GetFileNameWithoutExtension(path);
    private void ToggleMaximize() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void OpenEditor(string? path)
    {
        PausePlayback();
        new MediaTimelineWindow(path != null && !LocalAudioQueue.IsAudio(path) ? path : null) { Owner = this }.Show();
    }

    private static TextBlock Label(string text, double size, Brush brush, bool strong = false) => new()
    {
        Text = text, FontSize = size, Foreground = brush, TextTrimming = TextTrimming.CharacterEllipsis,
        VerticalAlignment = VerticalAlignment.Center, FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal
    };

    private static Button Command(string text, string? icon, Action action, bool primary = false, bool iconOnly = false, bool rawText = false)
    {
        var button = new Button
        {
            Foreground = primary ? AccentInk : Ink, Background = primary ? Accent : Chip, BorderBrush = Edge,
            MinHeight = 33, MinWidth = 36, VerticalAlignment = VerticalAlignment.Center,
            FontSize = 12, Padding = new Thickness(iconOnly ? 6 : 10, 5, iconOnly ? 6 : 10, 5),
            Margin = new Thickness(0, 0, 4, 0)
        };
        string caption = rawText ? text : Localization.Text(text);
        if (rawText) UI.Named(button, caption); else UI.LocalizedName(button, text);
        if (icon != null)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(Icons.Create(icon, 14, button.Foreground));
            if (!iconOnly)
            {
                var label = new TextBlock { Text = caption, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 0, 0, 0) };
                label.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding(nameof(Foreground)) { Source = button });
                content.Children.Add(label);
            }
            button.Content = content;
        }
        else button.Content = caption;
        if (iconOnly) button.ToolTip = caption;
        button.Click += (_, _) => action();
        return button;
    }

    private static bool FromButton(DependencyObject? source)
    {
        while (source is Visual)
        {
            if (source is Button) return true;
            source = VisualTreeHelper.GetParent(source);
        }
        return false;
    }
}

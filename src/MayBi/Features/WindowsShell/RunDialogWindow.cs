using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace MayBi;

// Approved mockup wn-run: dark glass, one large field, rows with a coloured tile and the matched letters in the accent.
internal sealed class RunDialogWindow : StableWindow
{
    internal const double PaneWidth = 648, Radius = 26, RowHeight = 49.5;
    private const int VisibleRows = 5;
    private readonly RunDialogHistory history;
    private readonly Func<string, bool, Task<string?>> launch;
    private readonly bool live;
    private readonly MayFinderAppearance.Palette palette = MayFinderAppearance.Live;
    private readonly SolidColorBrush accent = StartCards.Accent();
    private readonly TextBox command;
    private readonly TextBlock hint, status, suggestionsTitle;
    private readonly Button run, browse, recent, clear;
    private readonly ListBox suggestions;
    private readonly FrameworkElement suggestionsPanel;
    private readonly RunSuggestions.Catalog? sampleCatalog;
    private RunSuggestions.Catalog? Names => sampleCatalog ?? RunSuggestions.Loaded;
    private bool showHistory, suggestionsDismissed, launching, closed, chosen, filling;
    // The row the person marked, or none on purpose, until they type again. Rows are redrawn when names of programs or folders arrive.
    private bool marked;
    private string? markedText;
    private int pathRequest, visit;
    // Opening a hidden window takes a quarter of the time of a new one, so the app keeps its window between two openings.
    internal bool Keep { get; init; }
    internal bool Resting { get; private set; }
    private (string Input, RunSuggestion[] Items) paths = ("", []);

    internal RunDialogWindow(RunDialogHistory history, Func<string, bool, Task<string?>> launch, bool live, RunSuggestions.Catalog? sampleCatalog = null)
    {
        this.sampleCatalog = sampleCatalog;
        this.history = history;
        this.launch = launch;
        this.live = live;
        Title = Localization.Text("Run");
        AutomationProperties.SetAutomationId(this, "run-dialog-window");
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Height;
        Width = PaneWidth;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        FontFamily = StartCards.Font;
        Foreground = palette.Ink;
        ThemeInk.SetTone(this, Tone.Fixed);
        MayFinderGlass.Attach(this, Radius, scaleBackdropWithThemeOpacity: false);
        MayFinderGlass.Blur(this, .8);

        var body = new StackPanel();
        var pane = new Border
        {
            Child = body, CornerRadius = new(Radius), BorderThickness = new(1), ClipToBounds = false,
            Background = CornerStartVisual.Surface(palette), BorderBrush = CornerStartVisual.Line(palette)
        };
        MayFinderAppearance.Preserve(pane);
        Content = pane;

        var header = new DockPanel { Margin = new(22, 16, 17, 12), Background = Brushes.Transparent };
        header.MouseLeftButtonDown += (_, e) => { if (e.LeftButton == MouseButtonState.Pressed) DragMove(); };
        var controls = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(controls, Dock.Right);
        header.Children.Add(controls);
        browse = Tool("folder-open", "Browse…", "run-dialog-browse", Browse);
        browse.IsEnabled = live;
        recent = Tool("history", "Recent commands", "run-dialog-history", ToggleHistory);
        controls.Children.Add(browse);
        controls.Children.Add(recent);
        controls.Children.Add(Tool("close", "Close", "run-dialog-close", Leave));
        var title = StartCards.Text(Title, 18.5, palette.Ink, FontWeights.Bold);
        title.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level1);
        header.Children.Add(title);
        body.Children.Add(header);

        var bar = new DockPanel { Margin = new(17, 0, 17, 0), Height = Math.Max(45, 45 * Accessibility.TextScale) };
        run = UI.Button("Run", () => Run(Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift)));
        run.Content = StartCards.Text(Localization.Text("Run it"), 15.5, StartCards.OnAccent(), FontWeights.Bold);
        run.Background = accent;
        run.BorderThickness = new(0);
        run.Tag = new CornerRadius(bar.Height / 2);
        run.MinWidth = 116;
        run.Padding = new(20, 0, 20, 0);
        run.Margin = new(9, 0, 0, 0);
        AutomationProperties.SetAutomationId(run, "run-dialog-run");
        DockPanel.SetDock(run, Dock.Right);
        bar.Children.Add(run);
        var line = new DockPanel();
        var console = StartLineIcons.Fixed("console", 17, palette.Ink);
        console.Margin = new(18, 0, 10, 0);
        console.VerticalAlignment = VerticalAlignment.Center;
        console.IsHitTestVisible = false;
        line.Children.Add(console);
        var field = new Grid { Margin = new(0, 0, 14, 0) };
        command = new TextBox
        {
            MaxLength = RunDialogCommand.MaxLength, Background = Brushes.Transparent, BorderThickness = new(0), Padding = new(0),
            FocusVisualStyle = null, VerticalContentAlignment = VerticalAlignment.Center, FontFamily = StartCards.Font, FontWeight = FontWeights.Medium,
            FontSize = 16 * Accessibility.TextScale, Foreground = palette.Ink, CaretBrush = StartCards.AccentInk(palette), SelectionBrush = accent, SelectionOpacity = .35
        };
        UI.LocalizedName(command, "Command, path, or link");
        AutomationProperties.SetAutomationId(command, "run-dialog-command");
        field.Children.Add(command);
        hint = StartCards.Text(Localization.Text("Program, folder, document or web address"), 15, StartCards.Muted(palette), FontWeights.Normal);
        hint.IsHitTestVisible = false;
        hint.VerticalAlignment = VerticalAlignment.Center;
        hint.Margin = new(4, 0, 0, 0);
        field.Children.Add(hint);
        line.Children.Add(field);
        var pill = new Border
        {
            Child = line, CornerRadius = new(bar.Height / 2), Background = StartCards.Chip(palette), BorderBrush = accent,
            BorderThickness = new(Accessibility.HighContrast ? 2 : 1.5), Cursor = Cursors.IBeam
        };
        pill.MouseLeftButtonDown += (_, _) => command.Focus();
        bar.Children.Add(pill);
        body.Children.Add(bar);

        var list = new StackPanel { Margin = new(17, 11, 17, 0) };
        var listHeader = new DockPanel { Margin = new(11, 0, 3, 2), Height = 24 * Accessibility.TextScale };
        suggestionsTitle = StartCards.Text("", 13, StartCards.Muted(palette), FontWeights.SemiBold);
        suggestionsTitle.VerticalAlignment = VerticalAlignment.Center;
        clear = StartCards.Plain("Clear command history", ClearHistory, StartCards.Text(Localization.Text("Clear history"), 13, StartCards.Muted(palette)), 8);
        clear.Padding = new(8, 2, 8, 2);
        AutomationProperties.SetAutomationId(clear, "run-dialog-clear-history");
        DockPanel.SetDock(clear, Dock.Right);
        listHeader.Children.Add(clear);
        listHeader.Children.Add(suggestionsTitle);
        list.Children.Add(listHeader);
        suggestions = new ListBox
        {
            Background = Brushes.Transparent, BorderThickness = new(0), Padding = new(0), Foreground = palette.Ink,
            MaxHeight = VisibleRows * RowHeight * Accessibility.TextScale + 2, ItemContainerStyle = RowStyle(), FocusVisualStyle = null
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(suggestions, ScrollBarVisibility.Disabled);
        AutomationProperties.SetAutomationId(suggestions, "run-dialog-suggestions");
        AutomationProperties.SetName(suggestions, Localization.Text("Suggestions"));
        suggestions.SelectionChanged += (_, e) =>
        {
            foreach (var item in e.RemovedItems.OfType<ListBoxItem>()) Badge(item, false);
            foreach (var item in e.AddedItems.OfType<ListBoxItem>()) Badge(item, true);
            if (!filling) (marked, markedText) = (true, Marked?.Text);
        };
        suggestions.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(suggestions, source) is ListBoxItem { Tag: RunSuggestion picked })
                Choose(picked.Text);
        };
        list.Children.Add(suggestions);
        suggestionsPanel = list;
        body.Children.Add(list);

        status = StartCards.Text("", 13, palette.Ink);
        status.TextWrapping = TextWrapping.Wrap;
        status.Margin = new(28, 12, 28, 0);
        status.Visibility = Visibility.Collapsed;
        AutomationProperties.SetAutomationId(status, "run-dialog-status");
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        body.Children.Add(status);
        body.Children.Add(Footer());

        command.TextChanged += (_, _) =>
        {
            showHistory = suggestionsDismissed = chosen = marked = false;
            SetStatus(null);
            Refresh();
        };
        PreviewKeyDown += HandleKeyboard;
        ContentRendered += (_, _) => FocusCommand();
        Closed += (_, _) => closed = true;
        Begin();
        if (live) LoadCatalog();
    }

    // Like the Windows dialog, the last command waits in the field, selected: typing replaces it, Enter repeats it.
    private void Begin()
    {
        bool known = history.Entries.Count > 0;
        command.Text = known ? history.Entries[0].Text : "";
        launching = chosen = showHistory = marked = false;
        suggestionsDismissed = known;
        markedText = null;
        pathRequest++;
        paths = ("", []);
        command.IsReadOnly = false;
        browse.IsEnabled = live;
        suggestions.IsEnabled = clear.IsEnabled = true;
        // What was typed the last time does not come back with Ctrl + Z.
        command.IsUndoEnabled = false;
        command.IsUndoEnabled = true;
        command.SelectAll();
        SetStatus(null);
        Refresh();
    }

    internal void Leave()
    {
        if (!Keep) { Close(); return; }
        visit++;
        Resting = true;
        Hide();
    }

    // In the middle of the display again, like a new window, also when it was dragged away the last time.
    internal void Return(System.Drawing.Rectangle area, double scale)
    {
        Resting = false;
        Begin();
        Appear(true);
        UpdateLayout();
        double height = ((FrameworkElement)Content).DesiredSize.Height;
        Native.SetWindowPos(new WindowInteropHelper(this).Handle, IntPtr.Zero, (int)Math.Round(area.Left + (area.Width - PaneWidth * scale) / 2),
            (int)Math.Round(area.Top + (area.Height - height * scale) / 2), 0, 0, 0x15);
        Show();
        MayFinderGlass.Apply(this);
        FocusCommand();
        if (live) LoadCatalog();
    }

    // The real window with an example typed into it, as a picture for Settings.
    internal static System.Windows.Media.Imaging.BitmapSource Sample()
    {
        var history = new RunDialogHistory(null);
        history.Update(@"D:\Notes", DateTime.Now.AddDays(-1));
        var window = new RunDialogWindow(history, (_, _) => Task.FromResult<string?>(null), live: false,
            new(new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["notepad++.exe"] = "Notepad++" }, new System.Collections.Generic.HashSet<string>()));
        window.command.Text = "note";
        window.browse.IsEnabled = true;
        var pane = (Border)window.Content;
        window.Content = null;
        window.Close();
        var holder = new Border { Child = pane, Width = PaneWidth };
        System.Windows.Documents.TextElement.SetFontFamily(holder, StartCards.Font);
        // The picture is shown smaller than drawn: ideal metrics keep the small words whole.
        TextOptions.SetTextFormattingMode(holder, TextFormattingMode.Ideal);
        TextOptions.SetTextRenderingMode(holder, TextRenderingMode.Grayscale);
        System.Windows.Documents.TextElement.SetForeground(holder, window.palette.Ink);
        holder.Measure(new Size(PaneWidth, double.PositiveInfinity));
        holder.Arrange(new Rect(holder.DesiredSize));
        holder.UpdateLayout();
        var picture = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(PaneWidth * 2), Math.Max(1, (int)Math.Ceiling(holder.ActualHeight * 2)), 192, 192, PixelFormats.Pbgra32);
        picture.Render(holder);
        picture.Freeze();
        return picture;
    }

    private Button Tool(string icon, string caption, string automationId, Action action)
    {
        var button = UI.CaptionButton(caption, action);
        button.Content = StartLineIcons.Fixed(icon, 14, palette.Ink);
        button.ToolTip = Localization.Text(caption);
        button.Width = button.Height = 30;
        button.MinWidth = button.MinHeight = 0;
        button.Padding = new(0);
        button.Margin = new(7.5, 0, 0, 0);
        button.Tag = new CornerRadius(10);
        button.Background = StartCards.Raised(palette);
        button.BorderThickness = new(0);
        AutomationProperties.SetAutomationId(button, automationId);
        return button;
    }

    private Border Footer()
    {
        var row = new DockPanel { Margin = new(22, 0, 22, 0), LastChildFill = false, VerticalAlignment = VerticalAlignment.Center };
        var groups = new[] { (new[] { "↑", "↓" }, "choose"), (["Enter"], "start it"), (["Ctrl", "Shift", "Enter"], "as administrator"), (["Esc"], "close it") };
        var line = new Grid();
        foreach (var (keys, caption) in groups)
        {
            var group = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (string key in keys) { var cap = Key(key); cap.Margin = new(0, 0, 6, 0); group.Children.Add(cap); }
            var label = StartCards.Text(Localization.Text(caption), 13, StartCards.Muted(palette), FontWeights.Normal);
            label.VerticalAlignment = VerticalAlignment.Center;
            group.Children.Add(label);
            line.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            Grid.SetColumn(group, line.ColumnDefinitions.Count - 1);
            line.Children.Add(group);
            if (caption != "close it") line.ColumnDefinitions.Add(new());
        }
        // Long translations or large text must never push a key out of the window.
        var fit = new Viewbox { Child = line, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly };
        line.Width = PaneWidth - 46;
        return new Border
        {
            Child = fit, Height = 48 * Math.Min(1.3, Accessibility.TextScale), Margin = new(0, 16, 0, 0), Padding = new(22, 0, 22, 0),
            CornerRadius = new(0, 0, Radius - 1, Radius - 1),
            Background = Accessibility.HighContrast ? SystemColors.WindowBrush : UI.Brush(palette.Light ? "#0D1B2430" : "#2B000000")
        };
    }

    private Border Key(string text)
    {
        FrameworkElement face = text is "↑" or "↓" ? StartLineIcons.Fixed(text == "↑" ? "up" : "down", 11, palette.Ink) : StartCards.Text(text, 12, palette.Ink, FontWeights.Bold);
        face.HorizontalAlignment = HorizontalAlignment.Center;
        face.VerticalAlignment = VerticalAlignment.Center;
        return new Border { Child = face, MinWidth = 24, Height = 22 * Accessibility.TextScale, Padding = new(7, 0, 7, 0), CornerRadius = new(7), Background = StartCards.Raised(palette), VerticalAlignment = VerticalAlignment.Center };
    }

    private Style RowStyle()
    {
        var plate = new FrameworkElementFactory(typeof(Border), "Plate");
        plate.SetValue(Border.CornerRadiusProperty, new CornerRadius(14));
        plate.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        plate.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
        plate.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        plate.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        var template = new ControlTemplate(typeof(ListBoxItem)) { VisualTree = plate };
        var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, StartCards.Fill(palette), "Plate"));
        var selected = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Border.BackgroundProperty, StartCards.Raised(palette), "Plate"));
        selected.Setters.Add(new Setter(Border.BorderBrushProperty, StartCards.Line(palette), "Plate"));
        template.Triggers.Add(hover);
        template.Triggers.Add(selected);
        var style = new Style(typeof(ListBoxItem));
        style.Setters.Add(new Setter(TemplateProperty, template));
        style.Setters.Add(new Setter(FocusVisualStyleProperty, null));
        style.Setters.Add(new Setter(HeightProperty, RowHeight * Accessibility.TextScale));
        return style;
    }

    private ListBoxItem Row(RunSuggestion item, string query)
    {
        var row = new DockPanel { Margin = new(10, 0, 10, 0) };
        var tile = Tile(item);
        tile.Margin = new(0, 0, 13, 0);
        row.Children.Add(tile);
        var badge = Key("Enter");
        badge.Visibility = Visibility.Hidden;
        DockPanel.SetDock(badge, Dock.Right);
        badge.Margin = new(10, 0, 0, 0);
        row.Children.Add(badge);
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        bool named = RunSuggestions.Match(item.Title, query) >= 0;
        words.Children.Add(Line(item.Title, named ? query : "", 15, palette.Ink));
        var detail = Line(item.Detail, named ? "" : query, 12.5, StartCards.Muted(palette));
        detail.Margin = new(0, 1, 0, 0);
        words.Children.Add(detail);
        row.Children.Add(words);
        var result = new ListBoxItem { Content = row, Tag = item, Cursor = Cursors.Hand };
        AutomationProperties.SetName(result, item.Title + ", " + item.Detail);
        return result;
    }

    private TextBlock Line(string text, string query, double size, Brush ink)
    {
        var line = StartCards.Text(text, size, ink);
        int at = RunSuggestions.Match(text, query);
        if (at < 0) return line;
        line.Text = "";
        line.Inlines.Add(new Run(text[..at]));
        line.Inlines.Add(new Run(text.Substring(at, query.Length)) { Foreground = Accessibility.HighContrast ? ink : StartCards.AccentInk(MayFinderAppearance.Live), FontWeight = FontWeights.Bold });
        line.Inlines.Add(new Run(text[(at + query.Length)..]));
        return line;
    }

    private static Border Tile(RunSuggestion item)
    {
        if (item.Kind == RunKind.File && StartCards.FileKind(item.Text.Trim('"')) is { } kind) return StartCards.Tile(kind.Icon, UI.Brush(kind.Fill), 34, .5);
        var (icon, from, to) = item.Kind switch
        {
            RunKind.Notepad => ("notepad", "#59A9F8", "#2C7BE3"),
            RunKind.Console => ("console", "#6F7A8C", "#414A5A"),
            RunKind.Folder => ("folder", "#F8BC48", "#DF9A1C"),
            RunKind.Link => ("globe", "#8F7DF2", "#6551DC"),
            RunKind.Settings => ("settings", "#98A0AE", "#666E7D"),
            RunKind.File => ("document", "#7FA7C9", "#4F7CA3"),
            _ => ("app", "#5CCB9B", "#33A578")
        };
        return StartCards.Tile(icon, StartCards.Gradient(from, to), 34, .5);
    }

    private static void Badge(ListBoxItem item, bool visible)
    {
        if (item.Content is DockPanel { Children: { Count: > 1 } parts }) parts[1].Visibility = visible ? Visibility.Visible : Visibility.Hidden;
    }

    private async void LoadCatalog()
    {
        await RunSuggestions.Load();
        if (!closed && !launching && !chosen && command.Text.Length > 0 && !suggestionsDismissed) Refresh();
    }

    internal void FocusCommand()
    {
        Activate();
        var handle = new WindowInteropHelper(this).Handle;
        if (live && handle != IntPtr.Zero && Native.GetForegroundWindow() != handle) RunKeyHook.BringForward(handle);
        command.Focus();
    }

    private void SetStatus(string? message)
    {
        status.Text = message == null ? "" : Localization.Text(message);
        status.Visibility = message == null ? Visibility.Collapsed : Visibility.Visible;
        if (message != null)
            System.Windows.Automation.Peers.UIElementAutomationPeer.FromElement(status)?.RaiseAutomationEvent(
                System.Windows.Automation.Peers.AutomationEvents.LiveRegionChanged);
    }

    private void Refresh()
    {
        string text = command.Text;
        hint.Visibility = text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        recent.IsEnabled = history.Entries.Count != 0 && !launching;
        run.IsEnabled = RunDialogCommand.ValidText(text) && !launching;
        bool path = !showHistory && !suggestionsDismissed && RunDialogCommand.PathLike(text.Trim().TrimStart('"'));
        if (path && live && paths.Input != text) ReadPaths(text);
        RunSuggestion[] available = showHistory ? RunSuggestions.Recent(history.Entries, DateTime.Now, Names).ToArray()
            : text.Length == 0 || suggestionsDismissed ? []
            : RunSuggestions.Find(text, history.Entries, DateTime.Now, Names);
        if (path && paths.Input == text)
            available = available.Concat(paths.Items).Where(item => item.Text != text).DistinctBy(item => item.Text, StringComparer.OrdinalIgnoreCase).Take(RunSuggestions.Limit).ToArray();
        string query = showHistory ? "" : text.Trim().TrimStart('"');
        // The rows go away together with the focus one of them may have; the arrows work from the field as well.
        if (suggestions.IsKeyboardFocusWithin) command.Focus();
        filling = true;
        suggestions.Items.Clear();
        foreach (var item in available) suggestions.Items.Add(Row(item, query));
        // A marked command that is no longer offered leaves nothing marked: Enter must not start another one instead.
        if (marked) suggestions.SelectedIndex = markedText == null ? -1 : Array.FindIndex(available, item => item.Text == markedText);
        // Enter starts the marked row, so a row is marked only while the typed letters are not a command by themselves.
        else if (available.Length > 0 && !showHistory && !RunSuggestions.Complete(text, history.Commands, Names)) suggestions.SelectedIndex = 0;
        filling = false;
        suggestionsTitle.Text = Localization.Text(showHistory ? "Recent commands" : "Suggestions");
        clear.Visibility = history.Entries.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        suggestionsPanel.Visibility = available.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void ReadPaths(string text)
    {
        int request = ++pathRequest;
        await Task.Delay(90);
        if (closed || request != pathRequest) return;
        var found = await Task.Run(() => RunSuggestions.Paths(text));
        if (closed || request != pathRequest || command.Text != text || chosen) return;
        paths = (text, found);
        Refresh();
    }

    private void ToggleHistory()
    {
        showHistory = !showHistory;
        suggestionsDismissed = !showHistory;
        marked = false;
        Refresh();
        FocusCommand();
    }

    private void ClearHistory()
    {
        if (!history.Update(null)) SetStatus("Could not clear saved command history.");
        showHistory = marked = false;
        Refresh();
        FocusCommand();
    }

    private void Choose(string value)
    {
        command.Text = value;
        showHistory = marked = false;
        suggestionsDismissed = chosen = true;
        Refresh();
        command.CaretIndex = value.Length;
        FocusCommand();
    }

    // Like the Windows one, the window is gone at the press of Enter and comes back only with a reason. It stays the active one
    // meanwhile, so that Windows lets the started program come to the front.
    private void Appear(bool visible)
    {
        Opacity = visible ? 1 : 0;
        MayFinderGlass.Opacity(this, Opacity);
    }

    private RunSuggestion? Marked => (suggestions.SelectedItem as ListBoxItem)?.Tag as RunSuggestion;

    private void HandleKeyboard(object sender, KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; Leave(); return; }
        // The list of the last commands opens with the same keys as in Windows.
        if (!launching && history.Entries.Count != 0 && (e.Key == System.Windows.Input.Key.F4 && Keyboard.Modifiers == ModifierKeys.None ||
            e.Key == System.Windows.Input.Key.System && e.SystemKey is System.Windows.Input.Key.Down or System.Windows.Input.Key.Up && Keyboard.Modifiers == ModifierKeys.Alt))
        { e.Handled = true; ToggleHistory(); return; }
        if (launching || !command.IsKeyboardFocusWithin && !suggestions.IsKeyboardFocusWithin) return;
        var picked = Marked;
        if (e.Key == System.Windows.Input.Key.Enter && Keyboard.Modifiers is ModifierKeys.None or (ModifierKeys.Control | ModifierKeys.Shift))
        {
            e.Handled = true;
            Run(Keyboard.Modifiers != ModifierKeys.None);
        }
        else if (e.Key == System.Windows.Input.Key.Tab && Keyboard.Modifiers == ModifierKeys.None && picked != null && command.IsKeyboardFocusWithin)
        {
            e.Handled = true;
            command.Text = picked.Text;
            command.CaretIndex = picked.Text.Length;
        }
        else if (command.IsKeyboardFocusWithin && e.Key is System.Windows.Input.Key.Up or System.Windows.Input.Key.Down && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            if (suggestionsPanel.Visibility != Visibility.Visible && history.Entries.Count != 0) ToggleHistory();
            if (suggestions.Items.Count == 0) return;
            int selected = suggestions.SelectedIndex;
            suggestions.SelectedIndex = e.Key == System.Windows.Input.Key.Down ? Math.Min(selected + 1, suggestions.Items.Count - 1) : Math.Max(selected - 1, -1);
            if (suggestions.SelectedItem is { } item) suggestions.ScrollIntoView(item);
        }
    }

    private void Browse()
    {
        var picker = new OpenFileDialog { Title = Localization.Text("Browse…"), Filter = Localization.Text("All files") + "|*.*" };
        if (picker.ShowDialog(this) == true) Choose("\"" + picker.FileName + "\"");
    }

    private async void Run(bool administrator)
    {
        if (launching) return;
        string text = Marked?.Text ?? command.Text.Trim();
        if (!RunDialogCommand.ValidText(text)) { SetStatus("Enter a command, path, or link."); return; }
        launching = true;
        int mine = visit;
        command.IsReadOnly = true;
        browse.IsEnabled = recent.IsEnabled = run.IsEnabled = suggestions.IsEnabled = clear.IsEnabled = false;
        SetStatus(null);
        Appear(false);

        string? error;
        // async void: an exception here would leave the window read-only and stuck.
        try { error = await launch(text, administrator); }
        catch (Exception ex) { error = ex.Message; }
        if (error == null)
        {
            try { history.Update(text); }
            catch (Exception) { /* history is best effort */ }
        }
        if (closed || mine != visit) return;
        if (error == null) { Leave(); return; }

        launching = false;
        command.IsReadOnly = false;
        browse.IsEnabled = live;
        suggestions.IsEnabled = clear.IsEnabled = true;
        Refresh();
        SetStatus(error);
        Appear(true);
        FocusCommand();
    }
}

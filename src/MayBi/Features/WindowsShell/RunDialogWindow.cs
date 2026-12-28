using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Microsoft.Win32;

namespace MayBi;

internal sealed class RunDialogWindow : StableWindow
{
    private readonly RunDialogHistory history;
    private readonly Func<string, Task<string?>> launch;
    private readonly TextBox command;
    private readonly TextBlock hint, status, suggestionsTitle;
    private readonly Button run, browse, recent, clear;
    private readonly ListBox suggestions;
    private readonly Border suggestionsPanel;
    private bool showHistory, suggestionsDismissed, launching, closed;

    internal RunDialogWindow(RunDialogHistory history, Func<string, Task<string?>> launch, bool allowBrowse)
    {
        this.history = history;
        this.launch = launch;
        Title = Localization.Text("MayBi Run");
        AutomationProperties.SetAutomationId(this, "run-dialog-window");
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Height;
        Width = 560;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        FontFamily = SettingsTheme.Body;
        Foreground = SettingsTheme.Bone;
        Resources = SettingsTheme.ChromeResources();
        ThemeInk.SetTone(this, Tone.Fixed);

        var surface = new Border
        {
            Margin = new Thickness(15), Padding = new Thickness(15, 11, 15, 13),
            Background = SettingsTheme.FloatingSurface, BorderBrush = SettingsTheme.Line,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(19)
        };
        if (!Motion.SimplifyEffects && !Accessibility.HighContrast)
            surface.Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 3, Opacity = .34 };
        var body = new StackPanel();
        surface.Child = body;
        Content = surface;

        var header = new DockPanel { Margin = new Thickness(2, 0, 0, 9) };
        var controls = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(controls, Dock.Right);
        header.Children.Add(controls);
        browse = ToolButton("folder", "Browse…", "run-dialog-browse", Browse);
        browse.IsEnabled = allowBrowse;
        recent = ToolButton("clock", "Recent commands", "run-dialog-history", ToggleHistory);
        controls.Children.Add(browse);
        controls.Children.Add(recent);
        controls.Children.Add(ToolButton("x", "Close", "run-dialog-close", Close));
        var title = UI.Heading(Title, 16, SettingsTheme.Bone);
        title.FontWeight = FontWeights.SemiBold;
        title.FontFamily = SettingsTheme.Display;
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level1);
        title.MouseLeftButtonDown += (_, e) => { if (e.LeftButton == MouseButtonState.Pressed) DragMove(); };
        header.Children.Add(title);
        body.Children.Add(header);

        var bar = new Grid();
        bar.ColumnDefinitions.Add(new ColumnDefinition());
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var field = new Grid();
        command = new TextBox
        {
            MaxLength = RunDialogCommand.MaxLength,
            MinHeight = 43, Padding = new Thickness(39, 8, 12, 8),
            VerticalContentAlignment = VerticalAlignment.Center,
            FontFamily = SettingsTheme.Mono, FontSize = 13 * Accessibility.TextScale
        };
        UI.LocalizedName(command, "Command, path, or link");
        AutomationProperties.SetAutomationId(command, "run-dialog-command");
        field.Children.Add(command);
        var console = Icons.Create("settings-keyboard", 15, SettingsTheme.Quiet);
        console.Margin = new Thickness(14, 0, 0, 0);
        console.HorizontalAlignment = HorizontalAlignment.Left;
        console.VerticalAlignment = VerticalAlignment.Center;
        console.IsHitTestVisible = false;
        field.Children.Add(console);
        hint = UI.Caption("Command, path, or link", 13, SettingsTheme.Quiet);
        hint.Margin = new Thickness(40, 0, 13, 0);
        hint.IsHitTestVisible = false;
        hint.TextWrapping = TextWrapping.NoWrap;
        hint.TextTrimming = TextTrimming.CharacterEllipsis;
        field.Children.Add(hint);
        bar.Children.Add(field);
        run = UI.CaptionButton("Run", Run, primary: true);
        run.SetResourceReference(ForegroundProperty, "AccentText");
        run.MinWidth = 78;
        run.Padding = new Thickness(12, 6, 12, 6);
        run.Margin = new Thickness(7, 0, 0, 0);
        AutomationProperties.SetAutomationId(run, "run-dialog-run");
        Grid.SetColumn(run, 1);
        bar.Children.Add(run);
        body.Children.Add(bar);

        var suggestionContent = new StackPanel();
        var suggestionHeader = new DockPanel { Margin = new Thickness(5, 0, 0, 4) };
        suggestionsTitle = UI.Caption("Suggestions", 12, SettingsTheme.Quiet);
        clear = UI.CaptionButton("Clear command history", ClearHistory);
        clear.FontSize = 11 * Accessibility.TextScale;
        clear.Padding = new Thickness(7, 4, 7, 4);
        AutomationProperties.SetAutomationId(clear, "run-dialog-clear-history");
        DockPanel.SetDock(clear, Dock.Right);
        suggestionHeader.Children.Add(clear);
        suggestionHeader.Children.Add(suggestionsTitle);
        suggestionContent.Children.Add(suggestionHeader);
        suggestions = new ListBox
        {
            Background = Brushes.Transparent, Foreground = SettingsTheme.Bone, BorderThickness = new Thickness(0),
            FontFamily = SettingsTheme.Mono, FontSize = 12 * Accessibility.TextScale, MinHeight = 26, MaxHeight = 172
        };
        suggestions.ItemContainerStyle = SuggestionStyle();
        ScrollViewer.SetHorizontalScrollBarVisibility(suggestions, ScrollBarVisibility.Disabled);
        AutomationProperties.SetAutomationId(suggestions, "run-dialog-suggestions");
        suggestions.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(suggestions, source) is ListBoxItem { Content: string value })
                ChooseSuggestion(value);
        };
        suggestionContent.Children.Add(suggestions);
        suggestionsPanel = new Border
        {
            Child = suggestionContent, Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(7),
            Background = SettingsTheme.Card, BorderBrush = SettingsTheme.LineSoft, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12)
        };
        body.Children.Add(suggestionsPanel);
        status = UI.Text("", 12, SettingsTheme.Bone);
        status.Margin = new Thickness(3, 8, 3, 0);
        status.Visibility = Visibility.Collapsed;
        AutomationProperties.SetAutomationId(status, "run-dialog-status");
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        body.Children.Add(status);

        command.TextChanged += (_, _) =>
        {
            showHistory = false;
            suggestionsDismissed = false;
            SetStatus(null);
            RefreshSuggestions();
        };
        PreviewKeyDown += HandleKeyboard;
        ContentRendered += (_, _) => FocusCommand();
        Closed += (_, _) => closed = true;
        RefreshSuggestions();
    }

    private static Style SuggestionStyle()
    {
        var style = new Style(typeof(ListBoxItem));
        style.Setters.Add(new Setter(PaddingProperty, new Thickness(7, 4, 7, 4)));
        style.Setters.Add(new Setter(ForegroundProperty, SettingsTheme.Bone));
        style.Setters.Add(new Setter(HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        return style;
    }

    private static Button ToolButton(string icon, string caption, string automationId, Action action)
    {
        var button = UI.CaptionButton(caption, action);
        button.Content = Icons.Create(icon, 15, SettingsTheme.Bone);
        button.ToolTip = Localization.Text(caption);
        button.Width = 32;
        button.Height = 30;
        button.Padding = new Thickness(4);
        button.Margin = new Thickness(3, 0, 0, 0);
        AutomationProperties.SetAutomationId(button, automationId);
        return button;
    }

    internal void FocusCommand()
    {
        Activate();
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

    private void RefreshSuggestions()
    {
        hint.Visibility = command.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        recent.IsEnabled = history.Commands.Count != 0 && !launching;
        run.IsEnabled = RunDialogCommand.ValidText(command.Text) && !launching;
        string[] available = showHistory ? history.Commands.ToArray() : command.Text.Length == 0 || suggestionsDismissed
            ? [] : RunDialogCommand.Suggestions(command.Text, history.Commands);
        suggestions.ItemsSource = available;
        suggestionsTitle.Text = Localization.Text(showHistory ? "Recent commands" : "Suggestions");
        clear.Visibility = showHistory ? Visibility.Visible : Visibility.Collapsed;
        suggestionsPanel.Visibility = available.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ToggleHistory()
    {
        showHistory = !showHistory;
        suggestionsDismissed = !showHistory;
        RefreshSuggestions();
        FocusCommand();
    }

    private void ClearHistory()
    {
        if (!history.Update(null)) SetStatus("Could not clear saved command history.");
        showHistory = false;
        RefreshSuggestions();
        FocusCommand();
    }

    private void ChooseSuggestion(string value)
    {
        command.Text = value;
        showHistory = false;
        suggestionsDismissed = true;
        RefreshSuggestions();
        command.CaretIndex = value.Length;
        FocusCommand();
    }

    private void HandleKeyboard(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; Close(); return; }
        if (launching || !command.IsKeyboardFocusWithin && !suggestions.IsKeyboardFocusWithin) return;
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            if (suggestions.SelectedItem is string value) ChooseSuggestion(value);
            else Run();
        }
        else if (command.IsKeyboardFocusWithin && e.Key is Key.Up or Key.Down && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (suggestionsPanel.Visibility != Visibility.Visible && history.Commands.Count != 0) ToggleHistory();
            if (suggestions.Items.Count == 0) return;
            int selected = suggestions.SelectedIndex;
            suggestions.SelectedIndex = e.Key == Key.Down ? Math.Min(selected + 1, suggestions.Items.Count - 1) : Math.Max(selected - 1, -1);
            if (suggestions.SelectedItem is { } item) suggestions.ScrollIntoView(item);
            e.Handled = true;
        }
    }

    private void Browse()
    {
        var picker = new OpenFileDialog { Title = Localization.Text("Browse…"), Filter = Localization.Text("All files") + "|*.*" };
        if (picker.ShowDialog(this) == true) ChooseSuggestion("\"" + picker.FileName + "\"");
    }

    private async void Run()
    {
        if (launching) return;
        string text = command.Text.Trim();
        if (!RunDialogCommand.ValidText(text)) { SetStatus("Enter a command, path, or link."); return; }
        launching = true;
        command.IsReadOnly = true;
        bool canBrowse = browse.IsEnabled;
        browse.IsEnabled = false;
        suggestions.IsEnabled = false;
        clear.IsEnabled = false;
        SetStatus(null);
        RefreshSuggestions();

        string? error;
        // async void: an exception here would leave the window read-only and stuck.
        try { error = await launch(text); }
        catch (Exception ex) { error = ex.Message; }
        if (error == null)
        {
            try { history.Update(text); }
            catch (Exception) { /* history is best effort */ }
        }
        if (closed) return;
        if (error == null) { Close(); return; }

        launching = false;
        command.IsReadOnly = false;
        browse.IsEnabled = canBrowse;
        suggestions.IsEnabled = true;
        clear.IsEnabled = true;
        RefreshSuggestions();
        SetStatus(error);
        FocusCommand();
    }
}

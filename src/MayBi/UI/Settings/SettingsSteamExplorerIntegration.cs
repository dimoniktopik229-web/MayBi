using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void AddSteamExplorerIntegrationControls(string id, Dictionary<string, Control> controls,
        Dictionary<string, FrameworkElement> supplements)
    {
        void FocusPreview() => ShowIllustratedPreview(id);

        var enable = GeneralSwitch(Draft.SteamExplorerEnabled, value =>
        {
            Draft.SteamExplorerEnabled = value;
            FocusPreview();
        });
        AutomationProperties.SetAutomationId(enable, "steam-explorer-enable");
        controls[id] = enable;

        var navigation = new GeneralPreviewGrid(3, 140);
        AddNativeRunDialogField(navigation, "Navigation pane layout", "steam-explorer-layout",
            IllustratedChoice([("steam", "Separate Steam entry"), ("games", "Games with a Steam folder")],
                Draft.SteamExplorerLayout, value => { Draft.SteamExplorerLayout = value; FocusPreview(); }));
        AddNativeRunDialogField(navigation, "Navigation pane position", "steam-explorer-position",
            IllustratedChoice([("top", "At the top"), ("aboveThisPC", "Above This PC"), ("bottom", "At the bottom")],
                Draft.SteamExplorerPosition, value => { Draft.SteamExplorerPosition = value; FocusPreview(); }));
        AddNativeRunDialogField(navigation, "Game artwork", "steam-explorer-artwork",
            IllustratedChoice([("icon", "Game icon"), ("cover", "Cover art")],
                Draft.SteamExplorerIconStyle, value => { Draft.SteamExplorerIconStyle = value; FocusPreview(); }));

        var names = new GeneralPreviewGrid(2, 180);
        AddNativeRunDialogField(names, "Games entry name", "steam-explorer-name",
            SteamExplorerText("Games entry name", "Leave empty for Games.", Draft.SteamExplorerGamesName, 80,
                value => Draft.SteamExplorerGamesName = value));
        AddNativeRunDialogField(names, "Navigation pane icon", "steam-explorer-navigation-icon",
            SteamExplorerText("Navigation pane icon", "Enter a local ICO, EXE or DLL path and optional icon index.",
                Draft.SteamExplorerNavigationIcon, 260, value => Draft.SteamExplorerNavigationIcon = value));

        var collections = new GeneralPreviewGrid(2, 160);
        AddCollection("Recently played", "recent", Draft.SteamExplorerShowRecent,
            value => Draft.SteamExplorerShowRecent = value, "Recent period in days",
            () => Draft.SteamExplorerRecentDays, 365, value => Draft.SteamExplorerRecentDays = value);
        AddCollection("Never played", "never", Draft.SteamExplorerShowNeverPlayed,
            value => Draft.SteamExplorerShowNeverPlayed = value);
        AddCollection("Not played for a while", "stale", Draft.SteamExplorerShowStale,
            value => Draft.SteamExplorerShowStale = value, "Inactive period in months",
            () => Draft.SteamExplorerStaleMonths, 120, value => Draft.SteamExplorerStaleMonths = value);
        AddCollection("Largest games", "largest", Draft.SteamExplorerShowBiggest,
            value => Draft.SteamExplorerShowBiggest = value, "Maximum number of largest games",
            () => Draft.SteamExplorerBiggestCount, 100, value => Draft.SteamExplorerBiggestCount = value);
        AddCollection("Update pending", "updates", Draft.SteamExplorerShowUpdates,
            value => Draft.SteamExplorerShowUpdates = value);

        var cleanup = SteamExplorerCheck("Remove generated shortcuts when disabled", "steam-explorer-cleanup",
            Draft.SteamExplorerCleanupOnDisable, value => Draft.SteamExplorerCleanupOnDisable = value);
        var exclude = new StackPanel();
        AddNativeRunDialogField(exclude, "Excluded Steam AppIDs", "steam-explorer-exclusions",
            SteamExplorerText("Excluded Steam AppIDs", "Enter Steam AppIDs separated by commas.",
                Draft.SteamExplorerExcludedAppIds, 1024, value => Draft.SteamExplorerExcludedAppIds = value));

        var status = UI.Caption("", 11, SettingsTheme.Quiet);
        Accessibility.Live(status);
        Button refresh = null!;
        refresh = GeneralAction("Refresh Steam library", "Refresh Steam library", () => _ = RefreshLibrary());
        AutomationProperties.SetAutomationId(refresh, "steam-explorer-refresh");
        refresh.IsEnabled = !app.DiagnosticMode && app.Settings.SteamExplorerEnabled;
        refresh.Margin = new Thickness(0, 0, 8, 4);
        Button open = null!;
        open = GeneralAction("Open in File Explorer", "Open in File Explorer", () => _ = OpenRegisteredLibrary());
        AutomationProperties.SetAutomationId(open, "steam-explorer-open");
        open.IsEnabled = refresh.IsEnabled;
        var actions = new WrapPanel { Children = { refresh, open } };
        var notes = UI.Caption("Apply to add the section to Windows File Explorer. Open a new Explorer window to see it.", 11, SettingsTheme.Quiet);
        notes.Margin = new Thickness(0, 6, 0, 0);

        supplements[id] = new StackPanel
        {
            Children = { navigation, names, collections, exclude, cleanup, actions, notes, status }
        };

        void AddCollection(string label, string field, bool enabled, Action<bool> stage,
            string? numberLabel = null, Func<int>? draftNumber = null, int maximum = 0, Action<int>? stageNumber = null)
        {
            var check = SteamExplorerCheck(label, "steam-explorer-collection-" + field, enabled, stage);
            var row = new StackPanel { Margin = new Thickness(0, 4, 8, 3), Children = { check } };
            if (numberLabel != null && draftNumber != null && stageNumber != null)
            {
                const string hint = "Enter a positive whole number.";
                string FormatDraft() => draftNumber().ToString(CultureInfo.InvariantCulture);
                var input = UI.Input(numberLabel, FormatDraft(), hint);
                input.MaxLength = maximum.ToString(CultureInfo.InvariantCulture).Length;
                input.Margin = new Thickness(0);
                AutomationProperties.SetHelpText(input, Localization.Text(hint));
                input.TextChanged += (_, _) =>
                {
                    if (!int.TryParse(input.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int number) ||
                        number < 1 || number > maximum)
                    {
                        input.BorderBrush = Accessibility.HighContrast ? SystemColors.HighlightBrush : UI.Brush("#F08C85");
                        return;
                    }
                    input.ClearValue(Control.BorderBrushProperty);
                    if (number == draftNumber())
                        return;
                    stageNumber(number);
                    FocusPreview();
                    Save();
                };
                input.LostKeyboardFocus += (_, _) => input.Text = FormatDraft();
                input.IsEnabled = enabled;
                check.Checked += (_, _) => input.IsEnabled = true;
                check.Unchecked += (_, _) => input.IsEnabled = false;
                AddNativeRunDialogField(row, numberLabel, "steam-explorer-collection-limit-" + field, input);
            }
            collections.Children.Add(row);
        }

        CheckBox SteamExplorerCheck(string label, string automationId, bool initial, Action<bool> stage)
        {
            var check = new CheckBox { Content = UI.Caption(label, 12), IsChecked = initial, MinHeight = 28 };
            AutomationProperties.SetName(check, Localization.Text(label));
            AutomationProperties.SetAutomationId(check, automationId);
            check.Checked += (_, _) => Update(true);
            check.Unchecked += (_, _) => Update(false);
            return check;

            void Update(bool value)
            {
                stage(value);
                FocusPreview();
                Save();
            }
        }

        TextBox SteamExplorerText(string title, string hint, string initial, int maxLength, Action<string> stage)
        {
            var input = UI.Input(title, initial, hint);
            input.MaxLength = maxLength;
            input.Margin = new Thickness(0);
            AutomationProperties.SetHelpText(input, Localization.Text(hint));
            input.TextChanged += (_, _) =>
            {
                stage(input.Text);
                FocusPreview();
                Save();
            };
            return input;
        }

        async Task RefreshLibrary()
        {
            if (app.DiagnosticMode || !app.Settings.SteamExplorerEnabled)
                return;
            refresh.IsEnabled = false;
            Accessibility.Announce(status, Localization.Text("Looking for installed Steam games…"));
            try
            {
                var result = await app.RefreshSteamExplorerAsync();
                Accessibility.Announce(status, result?.GameCount > 0
                    ? Localization.Format("Installed Steam games: {0}", result.GameCount)
                    : Localization.Text("No installed Steam games found."));
            }
            catch (Exception error)
            {
                app.Store.Log(error);
                Accessibility.Announce(status, Localization.Text("Could not update the Steam games folder."));
            }
            finally { refresh.IsEnabled = app.Settings.SteamExplorerEnabled; }
        }

        async Task OpenRegisteredLibrary()
        {
            if (app.DiagnosticMode || !app.Settings.SteamExplorerEnabled)
                return;
            open.IsEnabled = false;
            try
            {
                bool opened = await Task.Run(() => SteamExplorerIntegration.TryOpenRegisteredFolder(app.Store.DirectoryPath));
                Accessibility.Announce(status, Localization.Text(opened ? "Opened Steam in File Explorer."
                    : "The Steam section is unavailable in File Explorer."));
            }
            catch (Exception error)
            {
                app.Store.Log(error);
                Accessibility.Announce(status, Localization.Text("The Steam section is unavailable in File Explorer."));
            }
            finally { open.IsEnabled = app.Settings.SteamExplorerEnabled; }
        }
    }

    private FrameworkElement SteamExplorerIntegrationPreview()
    {
        var options = SteamExplorerOptions.FromSettings(Draft);
        var rail = WindowsSpecimenBody("folder", "Navigation pane");
        var contents = WindowsSpecimenBody("screen", "Sample data");
        AddNode("top");
        rail.Children.Add(WindowsLine("home", "Home"));
        AddNode("aboveThisPC");
        rail.Children.Add(WindowsLine("screen", "This PC"));
        rail.Children.Add(WindowsLine("settings-network", "Network"));
        AddNode("bottom");

        if (Draft.SteamExplorerEnabled)
        {
            bool cover = options.IconStyle == "cover";
            var artwork = new GeneralPreviewGrid(2, 95);
            AddSyntheticGame("1572840", "Cloud Railway", "#216D85", "#EAB47A");
            AddSyntheticGame("2513940", "Winter Circuit", "#736486", "#6FA8A8");
            if (artwork.Children.Count != 0)
                contents.Children.Add(artwork);
            else
                contents.Children.Add(GeneralCaption("No games match the preview filters.", 11, SettingsTheme.Quiet));

            AddCollection(options.ShowRecent, Localization.Format("Recently played · {0} days", options.RecentDays));
            AddCollection(options.ShowNeverPlayed, Localization.Text("Never played"));
            AddCollection(options.ShowStale, Localization.Format("Not played for {0} months", options.StaleMonths));
            AddCollection(options.ShowBiggest, Localization.Format("Largest games · {0}", options.BiggestCount));
            AddCollection(options.ShowUpdates, Localization.Text("Update pending"));

            void AddSyntheticGame(string appId, string name, string light, string dark)
            {
                if (options.ExcludedAppIds.Split([',', ' ', ';', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                    .AsSpan().Contains(appId))
                    return;
                if (!cover)
                {
                    artwork.Children.Add(WindowsLine("gamepad", name));
                    return;
                }
                var thumbnail = new Border
                {
                    Width = 36,
                    Height = 48,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    CornerRadius = new CornerRadius(4),
                    Background = Accessibility.HighContrast ? SystemColors.HighlightBrush
                        : new LinearGradientBrush((Color)ColorConverter.ConvertFromString(light),
                            (Color)ColorConverter.ConvertFromString(dark), 55),
                    Child = Icons.Create("gamepad", 18, Accessibility.HighContrast
                        ? SystemColors.HighlightTextBrush : Brushes.White)
                };
                artwork.Children.Add(new StackPanel { Margin = new Thickness(0, 4, 6, 5), Children = { thumbnail, GeneralCaption(name, 11) } });
            }

            void AddCollection(bool visible, string name)
            {
                if (visible)
                    contents.Children.Add(WindowsLine("folder", name));
            }
        }
        else
        {
            contents.Children.Add(GeneralCaption("Steam section disabled", 11, SettingsTheme.Quiet));
        }

        var comparison = new GeneralPreviewGrid(2, 145);
        var navigationCard = WindowsSpecimen(rail);
        navigationCard.Margin = new Thickness(0, 0, 6, 5);
        comparison.Children.Add(navigationCard);
        comparison.Children.Add(WindowsSpecimen(contents));
        var surface = new GeneralPreviewSurface { Child = comparison };
        AutomationProperties.SetAutomationId(surface, "general-scene:explorer-steam-games");
        return surface;

        void AddNode(string position)
        {
            if (!Draft.SteamExplorerEnabled || options.Position != position)
                return;
            var node = new DockPanel { MinHeight = 24 };
            var icon = GeneralGlyph(options.NavigationIcon.Length == 0 ? "gamepad" : "image", 14, SettingsTheme.Bone);
            icon.Margin = new Thickness(0, 0, 7, 0);
            DockPanel.SetDock(icon, Dock.Left);
            node.Children.Add(icon);
            var label = UI.Text(SteamExplorerLibrary.NodeDisplayName(options), 11, SettingsTheme.Bone);
            label.FontWeight = FontWeights.SemiBold;
            label.TextWrapping = TextWrapping.Wrap;
            node.Children.Add(label);
            rail.Children.Add(node);
            if (options.Layout == "games")
            {
                var provider = WindowsLine("folder", "Steam");
                provider.Margin = new Thickness(16, 0, 0, 0);
                rail.Children.Add(provider);
            }
        }
    }
}

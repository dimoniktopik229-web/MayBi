using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace MayBi;

internal sealed class CustomWidgetBuilderPreview : ContentControl
{
    private static readonly string[] Environments = ["Desktop", "Foreground application", "Maximized application", "Fullscreen application", "Application library"];
    private static readonly DateTime SampleTime = new(2026, 11, 30, 10, 24, 0);
    private readonly Settings draft;
    private readonly ComboBox environment;
    private readonly Button reveal;
    private readonly Button readings;
    private readonly Button tryAction;
    private readonly TextBlock display = UI.Text("", 11, SettingsTheme.Quiet);
    private readonly TextBlock status = UI.Text("", 11, SettingsTheme.Quiet);
    private readonly Grid previewBody = new();
    private readonly Workspace scene = new();
    private (string Environment, Size Area)? backdropKey;
    private (string Id, bool Enabled, string Mode, bool AutoHide)? visibilityKey;
    private CustomWidgetDefinition? widget;
    private CustomWidgetCard? card;
    private bool forced, alternate, showingDetails;

    private readonly Func<FrameworkElement>? desktop;

    // With a desktop the preview is the settings card itself: the widget on the person's own desktop,
    // edge to edge, without the scenario picker and sample buttons.
    internal CustomWidgetBuilderPreview(Settings draft, Func<FrameworkElement>? desktop = null, Func<double>? height = null)
    {
        this.draft = draft;
        this.desktop = desktop;
        scene.FixedHeightSource = height;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Top;
        MayFinderAppearance.Preserve(this);
        var layout = new StackPanel();
        Content = layout;
        environment = new ComboBox
        {
            MinHeight = 30,
            Margin = new(0, 0, 0, 8)
        };
        for(int index=0;index<Environments.Length;index++)
        {
            string scenario=Environments[index];
            var option=new ComboBoxItem { Content=Localization.Text(scenario),Tag=scenario };
            UI.LocalizedName(option,scenario);
            AutomationProperties.SetAutomationId(option,"widget-builder-scenario:"+index);
            environment.Items.Add(option);
        }
        environment.SelectedIndex=0;
        UI.LocalizedName(environment, "Widget preview scenario");
        AutomationProperties.SetAutomationId(environment, "CustomWidgetPreviewScenario");
        environment.SelectionChanged += (_, _) => { forced = false; Render(); };

        reveal = PreviewButton("Show only in preview", "CustomWidgetPreviewForce", () =>
        {
            forced = !forced;
            Render();
        });
        readings = PreviewButton("Change sample readings", "CustomWidgetPreviewMetrics", () =>
        {
            alternate = !alternate;
            UpdateReadings(animate: true);
        });
        tryAction = PreviewButton("Show what the action opens", "CustomWidgetPreviewAction", () =>
        {
            var action = CustomWidgetCatalog.Actions.FirstOrDefault(item => item.Id == widget?.ClickAction);
            if (!string.IsNullOrEmpty(action.Id))
                Accessibility.Announce(status, Localization.Format("Widget action sample: {0}.", Localization.Text(action.Caption)));
        });
        var commands = new WrapPanel { Margin = new(0, 5, 0, 0) };
        commands.Children.Add(reveal);
        commands.Children.Add(readings);
        commands.Children.Add(tryAction);
        display.Margin = new(0, 0, 0, 6);
        status.Margin = new(0, 7, 0, 0);
        Accessibility.Live(status);
        AutomationProperties.SetAutomationId(status, "CustomWidgetPreviewStatus");
        var content = new StackPanel();
        if (desktop == null)
        {
            content.Children.Add(environment);
            content.Children.Add(display);
        }
        var frame = new Border
        {
            Child = scene,
            Background = SettingsTheme.Card,
            BorderBrush = desktop == null ? SettingsTheme.Line : null,
            BorderThickness = new(desktop == null ? 1 : 0),
            CornerRadius = new(12),
            Padding = new(desktop == null ? 1 : 0),
            ClipToBounds = true
        };
        UI.LocalizedName(frame, "Widget preview workspace");
        AutomationProperties.SetAutomationId(frame, "CustomWidgetPreviewWorkspace");
        content.Children.Add(frame);
        if (desktop == null) content.Children.Add(commands);
        previewBody.Children.Add(content);
        layout.Children.Add(previewBody);
        if (desktop == null) layout.Children.Add(status);
        Render();
    }

    internal void Refit() => scene.InvalidateMeasure();

    internal void ShowWidget(CustomWidgetDefinition? spec)
    {
        var previous = visibilityKey;
        widget = spec;
        visibilityKey = spec == null ? null : (spec.Id, spec.Enabled, spec.ShowWhen, spec.AutoHide);
        if (visibilityKey != previous) forced = false;
        if (visibilityKey?.Id != previous?.Id)
        {
            alternate = false;
            int preferred = spec?.ShowWhen == "Library" && draft.MayDockLibraryEnabled ? Environments.Length - 1 : 0;
            if (environment.SelectedIndex != preferred)
            {
                environment.SelectedIndex = preferred;
                return;
            }
        }
        Render();
    }

    internal static FrameworkElement Card(Settings draft, CustomWidgetDefinition spec, bool bodyVisible=true)
    {
        var surface = CreateCard(draft, spec, out var view);
        view.UpdateValues(id => SampleValue(draft, id, false), id => SampleAmount(id, false), animate: false);
        view.ShowDetails(bodyVisible);
        return surface;
    }

    private static FrameworkElement CreateCard(Settings draft, CustomWidgetDefinition spec, out CustomWidgetCard view)
    {
        var palette = MayFinderAppearance.For(draft);
        view = new(spec, palette);
        var surface = spec.Background.Length > 0 ? WidgetLook.Surface(spec.Background, view.Body, spec.Tint) : palette.Card(view.Body, 15);
        surface.Width = Math.Clamp(spec.Width, 160, 340);
        surface.IsHitTestVisible = false;
        MayFinderAppearance.Preserve(surface);
        return surface;
    }

    private void Render()
    {
        previewBody.Visibility = widget == null ? Visibility.Collapsed : Visibility.Visible;
        if (widget is not {} spec)
        {
            card = null;
            scene.SetCard(null, null);
            Accessibility.Announce(status, Localization.Text("Select or create a widget to preview it."));
            return;
        }

        string scenario = (environment.SelectedItem as ComboBoxItem)?.Tag as string ?? Environments[0];
        var screen = CustomWidgetWindow.Target(draft, spec);
        var work = ToRect(screen.WorkingArea);
        var bounds = ToRect(screen.Bounds);
        double dpi = Native.Scale(screen);
        var workArea = new Size(work.Width / dpi, work.Height / dpi);
        bool libraryRequested = scenario == "Application library";
        var libraryScreen = libraryRequested ? ResolveLibraryDisplay(screen) : null;
        bool library = libraryScreen != null;
        bool libraryOnWidgetDisplay = libraryScreen?.DeviceName == screen.DeviceName;
        bool external = scenario is "Foreground application" or "Maximized application" or "Fullscreen application";
        bool maximized = scenario == "Maximized application";
        Rect syntheticWindow = scenario switch
        {
            "Fullscreen application" => bounds,
            "Maximized application" => work,
            "Foreground application" => new Rect(work.X + work.Width * .12, work.Y + work.Height * .18, work.Width * .58, work.Height * .61),
            _ => Rect.Empty
        };
        var state = VisibilitySnapshot.Empty with
        {
            Eligible = external,
            Maximized = maximized,
            Monitor = screen.DeviceName,
            Frame = syntheticWindow,
            WindowBounds = syntheticWindow
        };
        bool covered = state.Covers(screen.DeviceName, bounds, work, draft.HideFullscreen, draft.HideMaximized);
        var hidden = CustomWidgetVisibility.HiddenReason(spec, library, external, covered);
        bool headerOnly = !WidgetPresentation.BodyVisible(spec.ShowWhen, hover: false);
        bool visible = forced || hidden == CustomWidgetHiddenReason.None;
        showingDetails = visible && (forced || !headerOnly);
        display.Text = Localization.Format("{0} · {1} DIP", DisplayName(screen), spec.Width);
        string shownScenario = libraryRequested && !libraryOnWidgetDisplay ? "Desktop" : scenario;
        var nextBackdrop = (shownScenario, workArea);
        if (nextBackdrop != backdropKey)
        {
            backdropKey = nextBackdrop;
            var background = libraryOnWidgetDisplay ? PanelSettingPreviewScene.CreateWidgetLibraryBackdrop(draft, environment, workArea) :
                shownScenario == "Desktop" && desktop != null ? desktop() : DesktopBackdrop(shownScenario);
            scene.SetBackdrop(background, work.Height / Math.Max(1, work.Width));
        }
        card = null;
        FrameworkElement? visual = null;
        if (visible)
        {
            var surface = CreateCard(draft, spec, out card);
            card.ShowDetails(showingDetails);
            UpdateReadings(animate: false);
            var sample = new AccessibleCard { Child = surface };
            UI.LocalizedName(sample, "Custom widget preview");
            AutomationProperties.SetAutomationId(sample, "CustomWidgetPreviewCard");
            visual = new Viewbox { Child = sample, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly };
        }
        scene.SetCard(visual, spec.Position);

        reveal.Visibility = hidden != CustomWidgetHiddenReason.None || headerOnly ? Visibility.Visible : Visibility.Collapsed;
        string label = forced ? "Restore scenario visibility" : hidden == CustomWidgetHiddenReason.None ? "Reveal widget contents" : "Show only in preview";
        reveal.Content = Localization.Text(label);
        UI.Named(reveal, Localization.Text(label));
        readings.Visibility = spec.Blocks.Any(WidgetPresentation.IsMeter) ? Visibility.Visible : Visibility.Collapsed;
        readings.IsEnabled = showingDetails;
        tryAction.Visibility = string.IsNullOrEmpty(spec.ClickAction) ? Visibility.Collapsed : Visibility.Visible;
        tryAction.IsEnabled = visible;
        string message = Reason(hidden, headerOnly);
        if (libraryRequested && !library) message = Localization.Text("MayDock library is unavailable in this draft. ") + message;
        if (libraryScreen != null && !libraryOnWidgetDisplay)
            message = Localization.Format("The MayDock library is open on {0}. ", DisplayName(libraryScreen)) + message;
        if (forced) message = Localization.Text("Shown temporarily in this preview. ") + message;
        Accessibility.Announce(status, message);
    }

    private void UpdateReadings(bool animate)
    {
        card?.UpdateValues(id => SampleValue(draft, id, alternate), id => SampleAmount(id, alternate),
            animate && widget?.AnimateFill == true && !draft.ReduceMotion && SystemParameters.ClientAreaAnimation && !MonitoringPolicy.SimplifyEffects(draft));
    }

    private static string Reason(CustomWidgetHiddenReason hidden, bool headerOnly) => Localization.Text(hidden switch
    {
        CustomWidgetHiddenReason.Disabled => "The widget is turned off.",
        CustomWidgetHiddenReason.LibraryClosed => "This widget appears when the MayDock library opens.",
        CustomWidgetHiddenReason.LibraryOpen => "This desktop widget hides while the MayDock library is open.",
        CustomWidgetHiddenReason.DesktopOnly => "This widget appears only when the desktop is active.",
        CustomWidgetHiddenReason.Covered => "The widget hides while an application covers this display.",
        CustomWidgetHiddenReason.Game => "The widget hides during a game on this display.",
        _ => headerOnly ? "The widget reveals its blocks on hover or keyboard focus." : "Sample readings · position and appearance follow the draft."
    });

    private Forms.Screen? ResolveLibraryDisplay(Forms.Screen widgetScreen)
    {
        if (!draft.MayDockLibraryEnabled) return null;
        var screens = Forms.Screen.AllScreens;
        if (!draft.MayDockIndependentDisplays)
            return draft.MayDockEnabled
                ? screens.FirstOrDefault(screen => screen.DeviceName.Equals(draft.MayDockMonitor, StringComparison.OrdinalIgnoreCase)) ?? Forms.Screen.PrimaryScreen ?? screens.FirstOrDefault()
                : null;

        bool DockEnabled(Forms.Screen screen) => draft.MayDockDisplayProfiles
            .FirstOrDefault(profile => profile.MonitorId.Equals(screen.DeviceName, StringComparison.OrdinalIgnoreCase))?.MayDockEnabled ?? draft.MayDockEnabled;
        return DockEnabled(widgetScreen) ? widgetScreen : screens.FirstOrDefault(DockEnabled);
    }

    private static string DisplayName(Forms.Screen screen)
    {
        if (screen.Primary) return Localization.Text("Primary display");
        int index = Array.FindIndex(Forms.Screen.AllScreens, item => item.DeviceName == screen.DeviceName);
        return index < 0 ? screen.DeviceName : $"{Localization.Text("Display")} {index + 1}";
    }

    private static Rect ToRect(System.Drawing.Rectangle area) => new(area.X, area.Y, area.Width, area.Height);

    private static FrameworkElement DesktopBackdrop(string scenario)
    {
        var background = new Grid { Background = PanelSettingPreviewScene.PanelPreviewBackdrop, IsHitTestVisible = false };
        if (scenario == "Desktop") return background;
        bool maximized = scenario is "Maximized application" or "Fullscreen application";
        var sample = new Border
        {
            Background = SettingsTheme.FloatingSurface,
            BorderBrush = SettingsTheme.Line,
            BorderThickness = new(1),
            CornerRadius = new(maximized ? 0 : 8),
            HorizontalAlignment = maximized ? HorizontalAlignment.Stretch : HorizontalAlignment.Left,
            VerticalAlignment = maximized ? VerticalAlignment.Stretch : VerticalAlignment.Top,
            Margin = maximized ? new(0) : new(13, 15, 8, 0),
            Padding = new(9, 7, 9, 9)
        };
        var body = new StackPanel();
        body.Children.Add(UI.Caption(scenario, 11, SettingsTheme.Bone));
        var document = UI.Caption("Synthetic document", 10, SettingsTheme.Quiet);
        document.Margin = new(0, 10, 0, 0);
        body.Children.Add(document);
        body.Children.Add(new Border { Height = 12, Background = SettingsTheme.Card, Margin = new(0, 7, 0, 3), CornerRadius = new(3) });
        body.Children.Add(new Border { Height = 12, Background = SettingsTheme.Card, CornerRadius = new(3) });
        sample.Child = body;
        background.Children.Add(sample);
        return background;
    }

    private static Button PreviewButton(string caption, string id, Action invoke)
    {
        var button = UI.CaptionButton(caption, invoke);
        button.Padding = new(8, 4, 8, 4);
        button.Margin = new(0, 4, 5, 0);
        AutomationProperties.SetAutomationId(button, id);
        return button;
    }

    // The number the preview card shows for a block.
    internal static string SampleText(Settings settings, string id) => SampleValue(settings, id, false);

    private static string SampleValue(Settings settings, string id, bool alternate) => id switch
    {
        "clock" => SampleTime.ToString(settings.Clock24Hour ? "HH:mm" : "h:mm tt", Localization.DisplayCulture),
        "clock-card" => CustomWidgetWindow.ClockCard(SampleTime, settings.Clock24Hour),
        "weather-card" => (settings.WeatherUnits == "Fahrenheit" ? "72°" : "22°") + "\n" + CustomWidgetWindow.City(settings) + "\n2\n1",
        "date" => SampleTime.ToString("ddd, d MMM", Localization.DisplayCulture),
        "network" => "↓ " + CustomWidgetWindow.Rate(4.2 * 1048576),
        "upload" => "↑ " + CustomWidgetWindow.Rate(820 * 1024),
        "focus" => EventCountdownText.Format(settings.FocusMinutes * 60),
        "uptime" => CustomWidgetWindow.FormatUptime(new TimeSpan(0, 2, 16, 9)),
        "bigdate" => CustomWidgetWindow.BigDate(SampleTime, true),
        "music" => Localization.Text("Track title")+"\n"+Localization.Text("Performer"),
        "brightness" => "60",
        "tasks" => "1\t"+Localization.Text("Sample task")+"\n2\t"+Localization.Text("Another sample task"),
        "event" => CustomWidgetWindow.FormatEvent(SampleTime.AddHours(2), Localization.Text("Sample calendar event")),
        "weather" => settings.WeatherUnits == "Fahrenheit" ? "70°" : "21°",
        "calendar-count" => "2",
        _ => CustomWidgetWindow.Percent(SampleAmount(id, alternate))
    };

    private static double? SampleAmount(string id, bool alternate) => id switch
    {
        "cpu" => alternate ? 49 : 23,
        "ram" => alternate ? 61 : 31,
        "gpu" => alternate ? 29 : 42,
        "disk" => alternate ? 73 : 68,
        "disk-activity" => alternate ? 42 : 12,
        "battery" => alternate ? 51 : 72,
        _ => null
    };

    private sealed class Workspace : Panel
    {
        private FrameworkElement? backdrop, card;
        private MonitoringPinPosition? position;
        private double aspect = .56;
        internal Func<double>? FixedHeightSource;
        private double FixedHeight => FixedHeightSource?.Invoke() ?? 0;

        internal void SetBackdrop(FrameworkElement next, double ratio)
        {
            if (backdrop != null) Children.Remove(backdrop);
            backdrop = next;
            aspect = ratio;
            Children.Insert(0, next);
        }

        internal void SetCard(FrameworkElement? next, MonitoringPinPosition? placement)
        {
            if (card != null) Children.Remove(card);
            card = next;
            position = placement;
            if (next != null) Children.Add(next);
        }

        protected override Size MeasureOverride(Size available)
        {
            double width = double.IsFinite(available.Width) ? available.Width : 520;
            card?.Measure(new(Math.Max(0, width - 16), FixedHeight > 0 ? Math.Max(0, FixedHeight - 16) : double.PositiveInfinity));
            double height = FixedHeight > 0 ? FixedHeight : Math.Max((card?.DesiredSize.Height ?? 0) + 16, Math.Clamp(width * aspect, 154, 360));
            backdrop?.Measure(new(width, height));
            return new(width, height);
        }

        protected override Size ArrangeOverride(Size size)
        {
            Clip = new RectangleGeometry(new Rect(size), 10, 10);
            backdrop?.Arrange(new Rect(size));
            if (card != null && position != null)
            {
                var pad = new Rect(8, 8, Math.Max(0, size.Width - 16), Math.Max(0, size.Height - 16));
                card.Arrange(MayFinderMonitoringPlacement.Restore(pad, 1, card.DesiredSize, position));
            }
            return size;
        }
    }

    private sealed class AccessibleCard : Decorator
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new CardPeer(this);

        private sealed class CardPeer(AccessibleCard owner) : FrameworkElementAutomationPeer(owner)
        {
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
            protected override string GetClassNameCore() => nameof(AccessibleCard);
            protected override bool IsControlElementCore() => true;
            protected override bool IsContentElementCore() => true;
        }
    }
}

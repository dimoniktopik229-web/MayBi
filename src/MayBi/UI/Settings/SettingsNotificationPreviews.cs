using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private sealed record PreviewNotice(string Glyph, string Source, string Title, string Body);
    private sealed record PreviewNoticeEntry(PreviewNotice Notice, string Time, int Count = 1);
    private enum PreviewNoticeSurface { Island, Windows, History }

    private static readonly PreviewNotice TimerNotice = new("timer", "Timer", "The timer has finished", "Tea · 5 min");
    private static readonly PreviewNotice FocusNotice = new("focus", "Focus", "Time for a short break", "Next stage · a 5-minute break");
    private static readonly PreviewNotice DownloadNotice = new("download", "Downloads", "File is ready", "Trip plan.pdf");
    private static readonly PreviewNotice UpdateNotice = new("update", "MayBi", "A MayBi update is available", "Information about the new version");
    private static readonly PreviewNotice FailureNotice = new("caution", "MayBi", "The downloads folder is unavailable", "Check access to the folder");
    private static readonly PreviewNotice TestNotice = new("bell", "MayBi", "Test alert", "Select the notification to open details.");
    private static readonly PreviewNotice MailNotice = new("send", "Mail", "Plan for tomorrow", "Lena · Can we move the meeting to 11:00?");
    private static readonly PreviewNotice TeamNotice = new("apps", "Team chat", "The build is ready", "Kirill · Attached a file for review");
    private static readonly PreviewNotice CalendarNotice = new("time", "Calendar", "Meeting in 10 minutes", "11:00 · Design review");

    private FrameworkElement BuildNotificationSettingPreview(string id) => id switch
    {
        "delivery" => NoticeDeliveryPreview(),
        "timer" => NoticeEventPreview(id, "timer", TimerNotice,
            NoticePlate(NoticeStack(CenteredNoticeText("Tea", 11), CenteredNoticeText("00:00", 23, true), CenteredNoticeText("The timer has finished", 11))),
            "The timer finishes in either state. This switch also allows its completion sound."),
        "focus" => NoticeEventPreview(id, "focus", FocusNotice,
            NoticePlate(NoticeColumns(NoticeStack(NoticeText("Focus", 11, muted: true), NoticeText("25 min", strong: true)),
                NoticePlate(NoticeStack(NoticeText("Break", 11), NoticeText("5 min", strong: true)), "#334434", radius: 5), gap: 6, threshold: 145)),
            "The focus schedule continues. This switch controls its alerts and completion sound."),
        "downloaded" => NoticeEventPreview(id, "downloads", DownloadNotice,
            NoticeFile("file", "Trip plan.pdf", "New file in the watched folder"), Draft.DownloadsEnabled
                ? "Folder watching is on in the draft. The notification follows the shared delivery route."
                : "Turn on folder watching under Downloads to receive these events."),
        "updates" => NoticeEventPreview(id, "updates", UpdateNotice,
            NoticeFile("package", "Manual check", "Example of receiving information about a new version"),
            "Built-in update checking is disabled in this MayBi build. The example shows the rule for that event."),
        "failures" => NoticeEventPreview(id, "failure", FailureNotice,
            NoticeFile("caution", "No access to the downloads folder", "Folder watching was interrupted"),
            "This switch controls the alert. The source of the event still reports the failure."),
        "test" => IllustratedScene(id, "sample", "Where the test notification appears",
            NoticeColumns(NoticeLabeled("Island is visible", NoticeDesktop(TestNotice, true, false, id)),
                NoticeLabeled("Island is hidden manually", NoticeDesktop(TestNotice, false, true, id, hidden: true)), threshold: 515),
            "An explicit test in MayBi works with every delivery mode and during quiet hours."),
        "center" => NoticeCenterPreview(),
        "animation" or "replay" => NoticeMotionPreview(id),
        "lifetime" => NoticeLifetimePreview(),
        "quiet" or "quietStart" or "quietEnd" => NoticeQuietPreview(id),
        "snoozed" or "resume" => NoticePausePreview(id),
        "sound" or "volume" or "wav" or "soundTest" => NoticeSoundPreview(id),
        "external" or "permission" or "externalPopup" or "externalText" or "externalQuiet" or "merge" or "apps" => NoticeExternalPreview(id),
        "watch" or "folder" or "defaultFolder" => NoticeDownloadPreview(id),
        "progressSteam" or "progressBrowser" or "progressCopy" => NoticeProgressPreview(id),
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null)
    };

    private FrameworkElement NoticeDeliveryPreview()
    {
        static string RouteName(string mode) => mode switch
        {
            "Both" => "Island and Windows",
            "Windows" => "Only Windows",
            "Off" => "No banners",
            _ => "Only island"
        };
        var route = InternalNotifications.Route(Draft.NotificationDelivery, false);
        var results = NoticeStack(
            NoticeText(RouteName(Draft.NotificationDelivery), 11, muted: true),
            NoticeOutcome("Island", route.Notch ? "Shows an indicator" : "No indicator", route.Notch),
            NoticeOutcome("Windows", route.Windows ? "Shows a banner" : "No banner", route.Windows),
            NoticeOutcome("MayBi center", "Keeps a session entry"));
        if (Draft.NotificationDelivery != app.Settings.NotificationDelivery)
            results.Children.Add(NoticeRaw(NoticeFormat("Applied now · {0}", Localization.Text(RouteName(app.Settings.NotificationDelivery))), 11, muted: true));
        return IllustratedScene("delivery", "send", "Where alerts appear on screen",
            NoticeColumns(NoticeDesktop(TimerNotice, route.Notch, route.Windows, "delivery"), results, ratio: 1.75),
            Draft.NotificationDelivery == "Notch"
                ? "Windows delivers the notification when the island is hidden manually."
                : "MayBi center keeps an entry. Windows shows its banner according to system settings.");
    }

    private FrameworkElement NoticeEventPreview(string id, string kind, PreviewNotice sample, FrameworkElement source, string note)
    {
        bool enabled = InternalNotifications.Enabled(Draft, kind) && (kind != "downloads" || Draft.DownloadsEnabled);
        var route = InternalNotifications.Route(Draft.NotificationDelivery, false);
        string resultLabel = !enabled ? "Result"
            : route.Notch ? (route.Windows ? "Island and Windows" : "Island")
            : route.Windows ? "Windows banner" : "MayBi center";
        string resultState = !enabled ? (kind == "downloads" && Draft.NotifyDownloads ? "Folder watching is off" : "This type of notification is off")
            : route.Notch || route.Windows ? resultLabel : "Keeps a session entry";
        FrameworkElement result = !enabled ? NoticeEmpty(resultState)
            : route.Notch ? NoticeMessage(sample, PreviewNoticeSurface.Island)
            : route.Windows ? NoticeMessage(sample, PreviewNoticeSurface.Windows)
            : NoticeCenter([new(sample, "10:42")]);
        if (enabled && route.Notch && route.Windows)
            result = NoticeStack(result, NoticeText("Windows receives its own banner.", 11, muted: true));
        var caption = NoticeText(resultLabel, 11, muted: true);
        AutomationProperties.SetAutomationId(caption, $"illustrated-scene-after:{id}");
        AutomationProperties.SetName(caption, Localization.Text(resultState));
        return IllustratedScene(id, sample.Glyph, "From event to notification",
            NoticeColumns(NoticeLabeled("Event source", source), NoticeLabeled(caption, result), ratio: .86, flow: true), note);
    }

    private FrameworkElement NoticeCenterPreview() => IllustratedScene("center", "inbox", "MayBi notification center",
        NoticeColumns(NoticeLabeled("How to open it in MayBi", NoticeStack(
                NoticeIconText("bell", NoticeText("Bell in the island panel")),
                NoticeIconText("windows", NoticeText("MayBi icon in the notification area")),
                NoticeIconText("search", NoticeText("Ctrl+K → Notifications")))),
            NoticeCenter([new(TimerNotice, "10:42"), new(CalendarNotice, "10:31"), new(DownloadNotice, "10:19")], filters: true),
            ratio: .86, flow: true),
        "In the standard mode, the center keeps up to 50 notifications from this session.");

    private FrameworkElement NoticeMotionPreview(string id)
    {
        bool replay = id == "replay";
        FrameworkElement motionTarget = NoticeMessage(TestNotice, PreviewNoticeSurface.Island);
        Action? reveal = null;
        var sample = replay ? NoticeDesktop(TestNotice, true, false, id, getDetails: (details, show) => { motionTarget = details; reveal = show; })
            : NoticeBackdrop(NoticeStack(NoticeIslandIndicator(false), motionTarget), 119);
        string mode = Draft.NotificationAnimation;
        void Play()
        {
            reveal?.Invoke();
            motionTarget.BeginAnimation(OpacityProperty, null);
            motionTarget.Opacity = 1;
            motionTarget.RenderTransform = Transform.Identity;
            if (NoticeMotionAllowed(Draft)) ControlFeedback.Notice(motionTarget, mode);
        }
        if (!replay || notificationReplayRequested)
        {
            if (replay) notificationReplayRequested = false;
            void OnLoaded(object sender, RoutedEventArgs args)
            {
                sample.Loaded -= OnLoaded;
                Play();
            }
            sample.Loaded += OnLoaded;
        }
        string label = mode switch { "Fade" => "Fade in", "Soft scale" => "Gentle scale", _ => "Lift in" };
        var controls = NoticeStack(NoticeText(label, strong: true), NoticeSceneButton(id, "replay", "Replay animation", Play));
        return IllustratedScene(id, "motion", replay ? "Sample appearance on the island" : "How the alert appears",
            NoticeColumns(sample, controls, ratio: 1.55),
            "The card appears immediately when animation or motion is turned off.");
    }

    private FrameworkElement NoticeLifetimePreview()
    {
        const string id = "lifetime";
        double seconds = Math.Clamp(Draft.NotificationSeconds, 4, 30);
        double bannerSeconds = OverlayWindow.BannerSeconds(Draft);
        var countdown = new Duration(TimeSpan.FromSeconds(bannerSeconds));
        var message = NoticeMessage(TimerNotice, PreviewNoticeSurface.Island);
        var progress = new ScaleTransform();
        var fill = new Border { Background = HomeAccentInk(), CornerRadius = new(3), RenderTransform = progress, RenderTransformOrigin = new(0, .5) };
        var track = new Border { Background = NoticeBrush("#34433D"), Height = 5, CornerRadius = new(3), Child = fill, Margin = new(0, 6, 0, 0) };
        var status = NoticeRaw(NoticeFormat("The banner folds in {0} s", NoticeNumber(bannerSeconds)), strong: true);
        Accessibility.Live(status);
        message.Unloaded += (_, _) =>
        {
            message.BeginAnimation(OpacityProperty, null);
            progress.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        };
        void Play()
        {
            Accessibility.Announce(status, NoticeFormat("The banner folds in {0} s", NoticeNumber(bannerSeconds)));
            var expiry = new DoubleAnimationUsingKeyFrames { Duration = countdown };
            expiry.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            expiry.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(countdown.TimeSpan)));
            expiry.Completed += (_, _) => Accessibility.Announce(status, Localization.Text("The banner folded. Its entry is still in the center."));
            message.BeginAnimation(OpacityProperty, expiry, HandoffBehavior.SnapshotAndReplace);
            var elapsed = new DoubleAnimationUsingKeyFrames { Duration = countdown };
            elapsed.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            elapsed.KeyFrames.Add(NoticeMotionAllowed(Draft)
                ? new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(countdown.TimeSpan))
                : new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(countdown.TimeSpan)));
            progress.BeginAnimation(ScaleTransform.ScaleXProperty, elapsed, HandoffBehavior.SnapshotAndReplace);
        }
        return IllustratedScene(id, "time", "How long the notification is available",
            NoticeStack(NoticeColumns(NoticeStack(message, track), NoticeStack(status, NoticeSceneButton(id, "replay", "Start countdown", Play)), ratio: 1.55),
                NoticeTiles(NoticeOutcome("Time for the island indicator", NoticeFormat("{0} s", NoticeNumber(seconds)), valueLocalized: true),
                    NoticeOutcome("Maximum open banner time", NoticeFormat("{0} s", "12"), valueLocalized: true))),
            "Open details and active interaction keep this notification available. Unread notifications stay in the center.");
    }

    private static bool NoticeMotionAllowed(Settings settings) => Motion.Enabled && !settings.ReduceMotion && settings.AnimationMs > 0 && !MonitoringPolicy.SimplifyEffects(settings);
    private static string NoticeHour(int hour) => hour.ToString("00", CultureInfo.InvariantCulture) + ":00";
    private static string NoticeNumber(double value) => value.ToString("0.##", CultureInfo.CurrentCulture);

    private FrameworkElement NoticeQuietPreview(string id)
    {
        int start = Math.Clamp(Draft.QuietStart, 0, 23);
        int end = Math.Clamp(Draft.QuietEnd, 0, 23);
        bool active = Draft.QuietHours && start != end;
        string period = $"{NoticeHour(start)} → {NoticeHour(end)}";
        string state = !Draft.QuietHours ? "Schedule is off" : start == end ? "Start and end are the same" : start < end ? "Within the same day" : "Across midnight";
        string accessible = active ? NoticeFormat("Quiet hours from {0} to {1}", NoticeHour(start), NoticeHour(end)) : Localization.Text("Quiet hours are inactive");
        var hours = new UniformGrid { Rows = 1, Columns = 24 };
        for (int hour = 0; hour < 24; hour++)
        {
            bool quiet = active && (start < end ? hour >= start && hour < end : hour >= start || hour < end);
            hours.Children.Add(new Border { Background = quiet ? NoticeBrush("#A9B8E9", selected: true) : NoticeBrush("#202724") });
        }
        var track = new NoticeQuietTrack { Child = hours, Height = 12, BorderBrush = NoticeLine, BorderThickness = new(1), CornerRadius = new(5) };
        AutomationProperties.SetAutomationId(track, $"notification-quiet-track:{id}");
        AutomationProperties.SetName(track, accessible);
        var ticks = new UniformGrid { Rows = 1 };
        for (int index = 0; index < 5; index++)
        {
            var tick = NoticeRaw(NoticeHour(index * 6), 10, muted: true);
            tick.TextAlignment = index == 0 ? TextAlignment.Left : index == 4 ? TextAlignment.Right : TextAlignment.Center;
            ticks.Children.Add(tick);
        }
        string title = id switch { "quietStart" => "Quiet hours start time", "quietEnd" => "Quiet hours end time", _ => "Quiet hours through the day" };
        return IllustratedScene(id, "moon", title, NoticeStack(NoticePaired(NoticeRaw(period, strong: true), NoticeText(state, 11, muted: true)),
            track, ticks, NoticeTiles(
                NoticeOutcome("MayBi banners and sound", active ? "Muted during quiet hours" : "Follow the usual rules", active),
                NoticeOutcome("MayBi center", "Receives an entry"),
                NoticeOutcome("Windows alerts from other apps", "Follow Windows settings", false))),
            "Times are local. Matching start and end hours disable the schedule.");
    }

    private FrameworkElement NoticePausePreview(string id)
    {
        bool resume = id == "resume";
        var now = DateTimeOffset.UtcNow;
        double remaining = Draft.NotificationsSnoozedUntil is { } until ? (until - now).TotalMinutes : 0;
        int minutes = (int)Math.Clamp(Math.Ceiling(remaining), 0, 60);
        string stop = new DateTime(2000, 1, 1, 10, 20, 0).AddMinutes(minutes).ToString("HH:mm", CultureInfo.InvariantCulture);
        bool schedule = Draft.QuietHours && Draft.QuietStart != Draft.QuietEnd;
        var duration = minutes > 0 ? NoticeRaw(NoticeFormat("{0} min", minutes)) : NoticeText("Normal delivery");
        var timeline = new WrapPanel();
        foreach (var item in new[] { NoticeText("10:20 · now", 11), NoticeIconText(minutes > 0 ? "pause" : "play", duration) })
        {
            item.Margin = new(0, 0, 16, 0);
            timeline.Children.Add(item);
        }
        if (minutes > 0) timeline.Children.Add(NoticeRaw(NoticeFormat("{0} · pause ends", stop), 11));
        return IllustratedScene(id, resume ? "play" : "pause", resume ? "Resuming delivery" : "Temporary MayBi pause",
            NoticeStack(NoticePlate(timeline), NoticeTiles(
                NoticeOutcome("Timer and Focus", "Keep running"),
                NoticeOutcome("Pause", minutes > 0 ? NoticeFormat("Until {0}", stop) : Localization.Text("Cleared"), minutes > 0, valueLocalized: true),
                NoticeOutcome("Quiet hours schedule", schedule ? $"{NoticeHour(Draft.QuietStart)} → {NoticeHour(Draft.QuietEnd)}" : Localization.Text("Off"), schedule, valueLocalized: true))),
            "In this example it is 10:20. The usual delivery rules return when the pause ends.");
    }

    private sealed class NoticeQuietTrack : Border
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new NoticeQuietTrackPeer(this);
        private sealed class NoticeQuietTrackPeer(NoticeQuietTrack owner) : FrameworkElementAutomationPeer(owner)
        {
            protected override string GetClassNameCore() => "QuietHoursTimeline";
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;
        }
    }

    private FrameworkElement NoticeSoundPreview(string id)
    {
        string sound = Draft.CountdownSound;
        double volume = Math.Clamp(Draft.CountdownSoundVolume, 0, 1);
        bool silent = sound == "Off" || volume == 0;
        bool hasWav = !string.IsNullOrEmpty(Draft.CountdownSoundFile);
        bool fallback = sound == "Custom" && !hasWav;
        string name = sound switch { "Off" => "No sound", "Bell" => "Handbell", "Custom" when fallback => "Chime · fallback tone", "Custom" => "Custom WAV", _ => "Built-in chime" };
        if (id == "wav")
            return IllustratedScene(id, "fileAudio", "File for the completion sound", NoticeStack(
                NoticeFile("fileAudio", hasWav ? "Example tone.wav" : "No WAV selected yet",
                    hasWav ? "Sample file · 2 s · 85 KB" : "Up to 15 seconds · up to 10 MB"),
                NoticeOutcome("Active sound", silent ? "Off" : name, !silent)),
                "If the selected WAV cannot be used, MayBi reports the error and plays the built-in chime.");

        var feedback = NoticeText(silent ? "No sound" : "", 11, muted: true);
        if (!silent) feedback.Text = NoticeFormat("{0}% · illustrative waveform", NoticeNumber(volume * 100));
        Accessibility.Live(feedback);
        var play = NoticeSceneButton(id, "sound", "Listen to the example", () =>
        {
            if (app.DiagnosticMode)
            {
                Accessibility.Announce(feedback, Localization.Text("The sound selection was checked in this example."));
                return;
            }
            app.CountdownAudio.Play(Draft);
            Accessibility.Announce(feedback, Localization.Text(app.CountdownAudio.LastError == null ? "Played through the current Windows output."
                : Draft.CountdownSound == "Custom" ? "The WAV could not be used. MayBi tried its built-in chime."
                : "MayBi could not play the selected sound. Check the output settings."));
        });
        play.IsEnabled = !silent;
        var content = NoticeStack(NoticeColumns(NoticeStack(NoticeText(name, strong: true), feedback), play, ratio: 1.6, threshold: 350),
            NoticeWaveform(fallback ? "Chime" : sound, silent ? 0 : volume));
        if (id == "volume")
        {
            var level = new ProgressBar { Minimum = 0, Maximum = 100, Value = volume * 100, Height = 10, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(level, Localization.Text("Completion sound volume"));
            var meter = new DockPanel();
            var left = NoticeRaw("0%", 10, muted: true);
            var right = NoticeRaw("100%", 10, muted: true);
            left.Margin = new(0, 0, 7, 0); right.Margin = new(7, 0, 0, 0);
            DockPanel.SetDock(right, Dock.Right);
            meter.Children.Add(left); meter.Children.Add(right); meter.Children.Add(level);
            content.Children.Add(meter);
        }
        string title = id switch { "volume" => "Completion sound volume", "soundTest" => "Listening to the completion sound", _ => "How completion sounds" };
        return IllustratedScene(id, id == "volume" ? "volume" : "sound", title, NoticePlate(content, "#1E2826"),
            fallback ? "No custom WAV is selected. MayBi uses its chime."
                : "Timer and Focus sounds play through the current Windows output.");
    }

    private static FrameworkElement NoticeWaveform(string sound, double volume)
    {
        int[] peaks = sound switch
        {
            "Bell" => [22, 21, 19, 17, 15, 14, 13, 12, 11, 10, 9, 8, 8, 7, 6, 6, 5, 5, 4, 4, 3, 3, 2, 2, 1],
            "Custom" => [0, 4, 7, 9, 6, 11, 15, 8, 5, 10, 7, 14, 19, 11, 6, 11, 17, 12, 8, 11, 5, 9, 7, 4, 1],
            _ => [0, 7, 12, 9, 5, 3, 3, 10, 19, 13, 8, 6, 6, 13, 22, 18, 14, 11, 8, 6, 5, 4, 3, 2, 1]
        };
        var waveform = new Grid { Height = 56, IsHitTestVisible = false };
        waveform.Children.Add(new Border { Height = 1, Background = NoticeLine, VerticalAlignment = VerticalAlignment.Center });
        var marks = new UniformGrid { Rows = 1 };
        var ink = NoticeBrush("#D4F1BC", selected: true);
        foreach (int peak in peaks)
            marks.Children.Add(new Border { Width = 2, Height = 2 * peak * volume, Background = ink, CornerRadius = new(1),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        waveform.Children.Add(marks);
        return waveform;
    }

    private FrameworkElement NoticeExternalPreview(string id)
    {
        bool routeAllowsIsland = InternalNotifications.Route(Draft.NotificationDelivery, false).Notch;
        bool allowed = NoticeSampleAllowed("Sample mail", MailNotice);
        bool imported = Draft.ExternalNotifications && allowed;
        bool popup = imported && routeAllowsIsland && Draft.ExternalNotificationPopup;
        bool brief = !Draft.ExternalNotificationText;
        FrameworkElement MailHistory() => NoticeCenter(imported ? [new(MailNotice, "10:42")] : [], empty: "Mail does not reach MayBi");
        string conditions = !Draft.ExternalNotifications ? "Windows import is off in the draft."
            : !allowed ? "Allow Mail in the app filter to receive the sample."
            : !routeAllowsIsland ? "The current delivery route excludes the island."
            : !Draft.ExternalNotificationPopup ? "Island pop-ups are off." : "";

        return id switch
        {
            "external" => IllustratedScene(id, "apps", "From Windows to the MayBi center",
                NoticeColumns(NoticeLabeled("Original Windows banner", NoticeMessage(MailNotice, PreviewNoticeSurface.Windows)),
                    NoticeLabeled("History of this session", MailHistory()), ratio: .86, flow: true),
                "Import requires Windows permission. MayBi keeps new entries from other apps for this session."),
            "externalPopup" => IllustratedScene(id, "island", "Mail alert in MayBi",
                NoticeColumns(NoticeLabeled("Banner on the island", popup ? NoticeMessage(MailNotice, PreviewNoticeSurface.Island, brief: brief) : NoticeEmpty("No Mail banner on the island")),
                    NoticeLabeled("Entry in the center", MailHistory()), ratio: .86, flow: true),
                conditions.Length > 0 ? conditions : "Windows already delivered the original notification. MayBi shows its own banner."),
            "externalText" => IllustratedScene(id, "mask", "What the banner and center show",
                NoticeColumns(NoticeLabeled(popup ? "Banner on the island" : "Example banner with pop-ups enabled", NoticeMessage(MailNotice, PreviewNoticeSurface.Island, brief: brief)),
                    NoticeLabeled("Details in the center", NoticeCenter([new(MailNotice, "10:42")]))),
                conditions.Length > 0 ? conditions : "The banner keeps the title. Full text is available in the center for the session."),
            "externalQuiet" => IllustratedScene(id, "moonBell", "A Mail message during quiet hours",
                NoticeColumns(NoticeLabeled("Island during quiet hours", popup && Draft.ExternalNotificationQuietHours
                        ? NoticeMessage(MailNotice, PreviewNoticeSurface.Island, brief: brief) : NoticeEmpty("No Mail banner")),
                    NoticeLabeled("Entry in the center", MailHistory())),
                conditions.Length > 0 ? conditions : "This exception allows the MayBi banner during quiet hours. Windows controls its original banner."),
            "merge" => NoticeMergePreview(),
            "permission" => IllustratedScene(id, "unlock", "Permission to read notifications",
                NoticeStack(NoticePlate(NoticeStack(NoticeIconText("windows", NoticeText("Windows settings")),
                        NoticeText("Privacy & security › Notifications", strong: true),
                        NoticePlate(NoticeIconText("unlock", NoticeText("Allow apps to access your notifications")), "#354558", radius: 5)), "#263342"),
                    NoticeTiles(NoticeOutcome("If access is allowed", "Import is possible when enabled"),
                        NoticeOutcome("If access is blocked", "Entries stay in Windows", false))),
                "The command in MayBi opens the Windows permission page."),
            _ => NoticeAppsPreview()
        };
    }

    private bool NoticeSampleAllowed(string fixture, PreviewNotice notice) => ExternalNotificationPolicy.Allowed(Draft, fixture)
        && ExternalNotificationPolicy.Allowed(Draft, notice.Source)
        && ExternalNotificationPolicy.Allowed(Draft, Localization.Text(notice.Source));

    private FrameworkElement NoticeMergePreview()
    {
        var times = new[] { "12:00", "12:03", "12:08" };
        PreviewNoticeEntry[] entries = ExternalRepeatPolicy.Minutes(Draft.ExternalNotificationMergeMinutes) switch
        {
            15 => [new(TeamNotice, times[0], 3)],
            5 => [new(TeamNotice, times[2]), new(TeamNotice, times[0], 2)],
            _ => [new(TeamNotice, times[2]), new(TeamNotice, times[1]), new(TeamNotice, times[0])]
        };
        var arrivals = new WrapPanel();
        foreach (string time in times)
        {
            var chip = NoticePlate(NoticeIconText("time", NoticeRaw(time, 11), iconSize: 12), padding: new(5, 4, 5, 4));
            chip.Margin = new(0, 0, 5, 4);
            arrivals.Children.Add(chip);
        }
        string label = Draft.ExternalNotifications && NoticeSampleAllowed("Sample team chat", TeamNotice)
            ? "Rows in MayBi center" : "Example with Team chat enabled";
        return IllustratedScene("merge", "merge", "Three identical messages about the build",
            NoticeColumns(NoticeLabeled("Arrival times", arrivals), NoticeLabeled(label, NoticeCenter(entries)), ratio: .86, flow: true),
            "To merge, the app, title and body must match. The window starts at the first entry.");
    }

    private FrameworkElement NoticeAppsPreview()
    {
        (string Key, PreviewNotice Notice)[] sources = [("Sample mail", MailNotice), ("Sample team chat", TeamNotice), ("Sample calendar", CalendarNotice)];
        var list = new StackPanel();
        var entries = new List<PreviewNoticeEntry>();
        foreach (var source in sources)
        {
            bool allowed = NoticeSampleAllowed(source.Key, source.Notice);
            list.Children.Add(NoticeSeparated(NoticePaired(NoticeIconText(source.Notice.Glyph, NoticeText(source.Notice.Source, strong: true)),
                NoticeText(allowed ? "Allowed" : "Excluded", 11, muted: true))));
            if (allowed && Draft.ExternalNotifications) entries.Add(new(source.Notice, "10:42"));
        }
        return IllustratedScene("apps", "rule", "Which apps appear in the center",
            NoticeColumns(NoticeLabeled("Example sources", list), NoticeLabeled("Import result", NoticeCenter(entries,
                empty: Draft.ExternalNotifications ? "All three examples are excluded" : "Windows import is off"))),
            "Exclusions apply to MayBi. Windows continues showing notifications from these apps.");
    }

    private FrameworkElement NoticeDownloadPreview(string id)
    {
        bool custom = !string.IsNullOrEmpty(Draft.DownloadsFolder);
        string folder = custom ? "Project materials" : "Downloads";
        if (id == "watch")
        {
            FrameworkElement Step(string title, string detail) => NoticeSeparated(NoticePaired(NoticeText(title, strong: true), NoticeText(detail, 11, muted: true)));
            return IllustratedScene(id, "download", "How MayBi detects a new file",
                NoticeColumns(NoticeFile("folder", folder, "Watched folder"), NoticeStack(
                        Step("File appears", "Trip plan.pdf"), Step("File is readable", "Size is stable for 2 s"),
                        Step(Draft.DownloadsEnabled ? "Arrival detected" : "Folder watching is off",
                            Draft.DownloadsEnabled && Draft.NotifyDownloads ? "MayBi can notify" : "No notification")), ratio: .55),
                "MayBi checks new files in the selected folder itself. A stable file size alone cannot tell whether the browser finished downloading.");
        }
        var files = NoticePlate(NoticeStack(
            NoticeSeparated(NoticePaired(NoticeIconText("folder", NoticeText(folder, strong: true)), NoticeText(custom ? "Selected folder · example" : "Windows system folder", 11, muted: true))),
            NoticeSeparated(NoticePaired(NoticeIconText("file", NoticeText("Trip plan.pdf")), NoticeText(Draft.DownloadsEnabled ? "In the folder · checked" : "Folder watching is off", 11, muted: true))),
            NoticePaired(NoticeIconText("folder", NoticeText("Archive")), NoticeText("Subfolder · outside watching", 11, muted: true))), "#26302F");
        return IllustratedScene(id, "folder", id == "defaultFolder" ? "Returning to the Windows folder" : "Where new files are checked", files,
            "MayBi follows the Windows system folder if it moves. Selecting a folder does not move files.");
    }

    private FrameworkElement NoticeDesktop(PreviewNotice sample, bool island, bool windows, string id, bool hidden = false,
        Action<FrameworkElement, Action>? getDetails = null)
    {
        var desktop = new Grid();
        desktop.RowDefinitions.Add(new() { Height = new GridLength(1, GridUnitType.Star) });
        desktop.RowDefinitions.Add(new() { Height = GridLength.Auto });
        var top = new StackPanel { Margin = new(7, 7, 7, 4) };
        if (!hidden) top.Children.Add(NoticeIslandIndicator(island));
        var location = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 5, 0, 0) };
        var position = NoticePlate(NoticeIconText("island", NoticeText(hidden ? "Island is hidden manually" : "Island · top of the screen", 11), iconSize: 12),
            "#142023", radius: 5, padding: new(6, 3, 6, 3));
        position.Margin = new(0, 0, 5, 3);
        location.Children.Add(position);
        top.Children.Add(location);
        if (island)
        {
            var details = NoticePlate(NoticeStack(NoticeIconText(sample.Glyph, NoticeText(sample.Source, 11, muted: true)),
                NoticeText(sample.Title, strong: true), NoticeText(sample.Body, 11, muted: true)), "#1B2523", radius: 13);
            details.HorizontalAlignment = HorizontalAlignment.Center;
            details.MaxWidth = 300;
            details.MinWidth = 148;
            details.Margin = new(0, 4, 0, 0);
            details.Visibility = Visibility.Collapsed;
            var disclose = NoticeSceneButton(id, "details", "Details", () => { });
            disclose.MinHeight = 23;
            disclose.Margin = new(0, 0, 0, 3);
            void SetDetails(bool show)
            {
                string label = Localization.Text(show ? "Collapse" : "Details");
                disclose.Content = label;
                AutomationProperties.SetName(disclose, label);
                AutomationProperties.SetItemStatus(disclose, Localization.Text(show ? "Expanded" : "Collapsed"));
                details.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            }
            disclose.Click += (_, _) => SetDetails(details.Visibility != Visibility.Visible);
            SetDetails(false);
            location.Children.Add(disclose);
            top.Children.Add(details);
            getDetails?.Invoke(details, () => SetDetails(true));
        }
        desktop.Children.Add(top);

        var windowsBanner = windows ? NoticeMessage(sample, PreviewNoticeSurface.Windows) :
            NoticePlate(NoticeText("No Windows banner", 11), "#142023", radius: 5, padding: new(6, 3, 6, 3));
        windowsBanner.Margin = new(7, 4, 7, 5);
        if (windows) windowsBanner = new NoticeWidth(280, HorizontalAlignment.Right) { Child = windowsBanner };
        else windowsBanner.HorizontalAlignment = HorizontalAlignment.Right;
        var taskbar = NoticePlate(NoticePaired(NoticeIconText("windows", NoticeText("Windows", 10), iconSize: 11), NoticeRaw("10:42", 10)),
            "#172420", radius: 0, padding: new(8, 3, 8, 3), border: false);
        var bottom = new StackPanel { Children = { windowsBanner, taskbar } };
        Grid.SetRow(bottom, 1);
        desktop.Children.Add(bottom);
        return NoticeBackdrop(desktop, 174, new Thickness(0));
    }

    private static FrameworkElement NoticeBackdrop(UIElement content, double minHeight, Thickness? insets = null)
    {
        var inset = new Border
        {
            Padding = insets ?? new Thickness(8), CornerRadius = new(8), Child = content,
            VerticalAlignment = VerticalAlignment.Stretch,
            Background = Accessibility.HighContrast ? SystemColors.WindowBrush : new LinearGradientBrush(
                UI.Brush("#B01B3835").Color, UI.Brush("#76192624").Color, 150)
        };
        return new Border
        {
            CornerRadius = new(9), BorderBrush = NoticeLine, BorderThickness = new(1), MinHeight = minHeight,
            Background = Accessibility.HighContrast ? SystemColors.WindowBrush : new ImageBrush(PreviewArtwork.Coast)
            { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Center },
            Child = inset
        };
    }

    private static FrameworkElement NoticeIslandIndicator(bool active)
    {
        var island = new Border
        {
            Width = 94, Height = 14, CornerRadius = new(7), Background = NoticeBrush("#111918"), BorderBrush = NoticeLine,
            BorderThickness = new(1), HorizontalAlignment = HorizontalAlignment.Center
        };
        if (active)
            island.Child = new Border
            {
                Width = 20, Height = 3, Background = HomeAccentInk(), CornerRadius = new(2), Margin = new(0, 0, 0, 1),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom
            };
        return island;
    }

    private FrameworkElement NoticeCenter(IReadOnlyList<PreviewNoticeEntry> entries, bool filters = false,
        string empty = "There are no notifications in this example yet")
    {
        var pane = new StackPanel();
        NoticeAppend(pane, NoticePlate(NoticeIconText("bell", NoticeText("Notifications", strong: true)), "#243A45", radius: 7,
            padding: new(7, 5, 7, 5), border: false));
        if (filters)
        {
            var refinement = new WrapPanel();
            foreach (string label in new[] { "Search", "All sources" })
            {
                var item = NoticePlate(NoticeText(label, 11), "#354C54", radius: 5, padding: new(5, 3, 5, 3));
                item.Margin = new(0, 0, 5, 0);
                refinement.Children.Add(item);
            }
            NoticeAppend(pane, refinement);
        }
        NoticeAppend(pane, NoticePaired(NoticeText("Today", 11), NoticeText(entries.Count > 0 ? "Clear" : "", 11)));
        if (entries.Count == 0) NoticeAppend(pane, NoticeEmpty(empty));
        foreach (var entry in entries)
            NoticeAppend(pane, NoticeMessage(entry.Notice, PreviewNoticeSurface.History, entry.Time, entry.Count));
        var center = NoticePlate(pane, "#3E5561", radius: 13, padding: new(8));
        if (!Accessibility.HighContrast && !MayFinderAppearance.Light)
            center.Background = new LinearGradientBrush(UI.Brush("#587276").Color, UI.Brush("#293D4C").Color, 145);
        return new NoticeWidth(360, HorizontalAlignment.Left) { Child = center };
    }

    private FrameworkElement NoticeMessage(PreviewNotice sample, PreviewNoticeSurface surface, string? time = null, int count = 1, bool brief = false)
    {
        string at = time ?? Localization.Text("now");
        if (count > 1) at = $"{at} · ×{count}";
        FrameworkElement avatar = new Border
        {
            Width = 27, Height = 27, CornerRadius = new(surface == PreviewNoticeSurface.Windows ? 6 : 14),
            Background = NoticeBrush(surface == PreviewNoticeSurface.Island ? "#476750" : surface == PreviewNoticeSurface.Windows ? "#405777" : "#395E77"),
            Child = IllustratedGlyph(sample.Glyph, 16, Accessibility.HighContrast ? SystemColors.WindowTextBrush
                : MayFinderAppearance.Light ? SettingsTheme.Bone : UI.Brush(surface == PreviewNoticeSurface.Island ? "#D9F4C8" : "#E4EEFB")),
            VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 8, 0)
        };
        if (sample.Source is "MayBi" or "Timer" or "Focus" or "Downloads")
        {
            avatar = NoticeAvatar.CreatePet(27, Draft);
            avatar.Margin = new(0, 0, 8, 0);
        }
        var caption = NoticeText(sample.Source, 11, muted: true);
        var timestamp = NoticeRaw(at, 10, muted: true);
        var copy = NoticeStack(2, NoticePaired(caption, timestamp), NoticeText(sample.Title, strong: true),
            NoticeText(brief ? "New notification" : sample.Body, 11, muted: true));
        var row = new DockPanel { Children = { avatar, copy } };
        var message = NoticePlate(row, surface == PreviewNoticeSurface.Island ? "#1B2523" : surface == PreviewNoticeSurface.Windows ? "#26303E" : "#172F3B",
            radius: surface == PreviewNoticeSurface.Island ? 15 : 8, padding: new(8, 7, 8, 7), border: surface != PreviewNoticeSurface.History);
        if (surface == PreviewNoticeSurface.Island && !Accessibility.HighContrast && !MayFinderAppearance.Light)
            message.Background = new LinearGradientBrush(UI.Brush("#2E3B38").Color, UI.Brush("#151D1D").Color, 140);
        return message;
    }

    private static FrameworkElement NoticeFile(string glyph, string name, string detail) => NoticePlate(
        NoticeIconText(glyph, NoticeStack(2, NoticeText(name, strong: true), NoticeText(detail, 11, muted: true)), iconSize: 23));

    private static FrameworkElement NoticeEmpty(string english) => NoticePlate(NoticeText(english, 11, muted: true), "#222B2A");

    private static FrameworkElement NoticeOutcome(string label, string value, bool active = true, bool valueLocalized = false) => NoticePlate(
        NoticeStack(2, NoticeText(label, 11, muted: true), NoticeRaw(valueLocalized ? value : Localization.Text(value), 12, muted: !active, strong: true)),
        "#202826", padding: new(9, 6, 9, 6));

    private static FrameworkElement NoticeTiles(params FrameworkElement[] tiles)
    {
        var grid = new GeneralPreviewGrid(tiles.Length) { MaxWidth = 1440 };
        foreach (var tile in tiles)
        {
            tile.Margin = new(0, 0, 6, 4);
            grid.Children.Add(tile);
        }
        return grid;
    }

    private static FrameworkElement NoticeSeparated(UIElement row) => new Border
    {
        Child = row, BorderBrush = NoticeLine, BorderThickness = new(0, 0, 0, 1), Padding = new(0, 4, 0, 4)
    };

    private static Border NoticePlate(UIElement child, string fill = "#212B29", double radius = 8, Thickness? padding = null, bool border = true) => new()
    {
        Child = child, Background = NoticeBrush(fill), BorderBrush = NoticeLine, BorderThickness = border ? new(1) : new(0),
        CornerRadius = new(radius), Padding = padding ?? new Thickness(9, 7, 9, 7)
    };

    private static Brush NoticeLine => Accessibility.HighContrast ? SystemColors.WindowTextBrush : MayFinderAppearance.Light ? SettingsTheme.Line : UI.Brush("#58706763");

    private static Brush NoticeBrush(string hex, bool selected = false)
    {
        if (Accessibility.HighContrast) return selected ? SystemColors.HighlightBrush : SystemColors.WindowBrush;
        var brush = UI.Brush(hex);
        if (!MayFinderAppearance.Light || selected) return brush;
        var color = brush.Color;
        return new SolidColorBrush(Color.FromRgb(Lighten(color.R), Lighten(color.G), Lighten(color.B)));

        static byte Lighten(byte channel) => (byte)(228 + channel * .1);
    }

    private static string NoticeFormat(string english, params object[] values) => string.Format(CultureInfo.CurrentCulture, Localization.Text(english), values);
    private static TextBlock NoticeText(string english, double size = 12, bool muted = false, bool strong = false) =>
        NoticeRaw(english == "Windows" ? english : Localization.Text(english), size, muted, strong);

    private static TextBlock NoticeRaw(string localized, double size = 12, bool muted = false, bool strong = false)
    {
        Brush ink = muted ? SettingsTheme.Quiet : SettingsTheme.Bone;
        if (!Accessibility.HighContrast && !MayFinderAppearance.Light) ink = UI.Brush(muted ? "#C4CFCD" : "#F2F5F2");
        var text = UI.Text(localized, size, ink);
        if (strong) text.FontWeight = FontWeights.SemiBold;
        return text;
    }

    private static TextBlock CenteredNoticeText(string english, double size, bool strong = false)
    {
        var text = NoticeText(english, size, muted: !strong, strong: strong);
        text.TextAlignment = TextAlignment.Center;
        return text;
    }

    private static FrameworkElement NoticeIconText(string glyph, FrameworkElement content, double iconSize = 15)
    {
        var icon = IllustratedGlyph(glyph, iconSize, HomeAccentInk());
        icon.Margin = new(0, 0, 7, 0);
        icon.VerticalAlignment = VerticalAlignment.Center;
        return new DockPanel { Children = { icon, content } };
    }

    private static FrameworkElement NoticePaired(FrameworkElement first, FrameworkElement second)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto, MaxWidth = 165 * Accessibility.TextScale });
        second.Margin = new(5, 0, 0, 0);
        if (second is TextBlock right) right.TextAlignment = TextAlignment.Right;
        Grid.SetColumn(second, 1);
        grid.Children.Add(first);
        grid.Children.Add(second);
        return grid;
    }

    private static FrameworkElement NoticeLabeled(string caption, FrameworkElement content) => NoticeLabeled(NoticeText(caption, 11, muted: true), content);
    private static FrameworkElement NoticeLabeled(TextBlock caption, FrameworkElement content) => NoticeStack(caption, content);
    private static StackPanel NoticeStack(params FrameworkElement[] elements) => NoticeStack(5, elements);

    private static StackPanel NoticeStack(double gap, params FrameworkElement[] elements)
    {
        var panel = new StackPanel();
        foreach (var element in elements) NoticeAppend(panel, element, gap);
        return panel;
    }

    private static void NoticeAppend(StackPanel panel, FrameworkElement child, double gap = 5)
    {
        if (panel.Children.Count > 0)
        {
            var margin = child.Margin;
            child.Margin = new(margin.Left, margin.Top + gap, margin.Right, margin.Bottom);
        }
        panel.Children.Add(child);
    }

    private static Button NoticeSceneButton(string id, string action, string caption, Action invoke)
    {
        var button = UI.CaptionButton(caption, invoke);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.MinHeight = 27;
        button.Padding = new(8, 3, 8, 3);
        AutomationProperties.SetAutomationId(button, $"notification-{action}:{id}");
        return button;
    }

    private static FrameworkElement NoticeColumns(FrameworkElement first, FrameworkElement second, double ratio = 1, int threshold = 475,
        double gap = 10, bool flow = false) => new NoticeResponsiveColumns(first, second, ratio, threshold, gap, flow);

    private sealed class NoticeWidth(double maxWidth, HorizontalAlignment anchor) : Decorator
    {
        protected override Size MeasureOverride(Size constraint)
        {
            double width = Math.Min(maxWidth, constraint.Width);
            Child?.Measure(new Size(width, constraint.Height));
            return new Size(width, Child?.DesiredSize.Height ?? 0);
        }

        protected override Size ArrangeOverride(Size arrangeSize)
        {
            double width = Math.Min(maxWidth, arrangeSize.Width);
            double left = anchor == HorizontalAlignment.Right ? arrangeSize.Width - width : 0;
            Child?.Arrange(new Rect(left, 0, width, arrangeSize.Height));
            return arrangeSize;
        }
    }

    private sealed class NoticeResponsiveColumns : Grid
    {
        private readonly FrameworkElement second;
        private readonly FrameworkElement? arrow;
        private readonly double threshold;
        private readonly double gap;
        private bool? wide;

        internal NoticeResponsiveColumns(FrameworkElement first, FrameworkElement second, double ratio, int threshold, double gap, bool flow)
        {
            this.second = second;
            this.threshold = threshold;
            this.gap = gap;
            ColumnDefinitions.Add(new() { Width = new GridLength(ratio, GridUnitType.Star) });
            ColumnDefinitions.Add(new() { Width = new GridLength(flow ? 34 : gap) });
            ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
            RowDefinitions.Add(new() { Height = GridLength.Auto });
            RowDefinitions.Add(new() { Height = GridLength.Auto });
            first.VerticalAlignment = second.VerticalAlignment = VerticalAlignment.Top;
            Children.Add(first);
            if (flow)
            {
                arrow = new Path
                {
                    Data = Geometry.Parse("M1,7 H19 M14,2 L19,7 14,12"), Stroke = SettingsTheme.Quiet, StrokeThickness = 1,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center, IsHitTestVisible = false
                };
                SetColumn(arrow, 1);
                Children.Add(arrow);
            }
            Children.Add(second);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            bool fits = availableSize.Width >= threshold * Accessibility.TextScale;
            if (wide != fits)
            {
                wide = fits;
                ColumnDefinitions[1].MaxWidth = fits ? double.PositiveInfinity : 0;
                ColumnDefinitions[2].MaxWidth = fits ? double.PositiveInfinity : 0;
                SetRow(second, fits ? 0 : 1);
                SetColumn(second, fits ? 2 : 0);
                RowDefinitions[1].Height = fits ? new GridLength(0) : GridLength.Auto;
                second.Margin = fits ? new Thickness(0) : new Thickness(0, gap, 0, 0);
                if (arrow != null) arrow.Visibility = fits ? Visibility.Visible : Visibility.Collapsed;
            }
            return base.MeasureOverride(availableSize);
        }
    }
}

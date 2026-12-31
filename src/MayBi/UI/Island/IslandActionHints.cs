using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// Spark's "!" badge and the capsule beside the island for things the person has to do (see ActionHints).
public sealed partial class OverlayWindow
{
    private Border? actionBadge;
    private TextBlock? actionBadgeText;
    private ActionHintWindow? hintWindow;
    private readonly DispatcherTimer hintTimer = new() { Interval = TimeSpan.FromSeconds(12) };
    private readonly DispatcherTimer hintWatch = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private readonly HashSet<string> hintAnnounced = new(StringComparer.Ordinal);
    private int hintIndex;
    private double hintSeconds = 12;
    private bool hintOpen, hintPointerInside, hintShown, hintReady;
    internal bool ActionHintOpen => hintShown;
    private bool HintCapsuleAllowed => IsVisible && !userHidden && !environmentHidden && !TuckRequested && !IsTucked && !expanded && !peeking
        && !noticeShowing && !assistantOpen && !assistantPeeking && !FeedbackVisible && !dockEditing && !app.WindowsSessionLocked;

    private void InitializeActionHints()
    {
        if (app.DiagnosticMode || DiagnosticRun) return;
        hintReady = true;
        actionBadgeText = new TextBlock { Text = "!", FontSize = 10, FontWeight = FontWeights.ExtraBold, Foreground = UI.Brush("#1A1204"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        actionBadge = new Border
        {
            MinWidth = 16, Height = 16, CornerRadius = new(8), Padding = new(3, 0, 3, 0), Background = UI.Brush("#FFB454"), BorderBrush = UI.Brush("#0E0E11"), BorderThickness = new(1.5),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed, Cursor = Cursors.Hand, Child = actionBadgeText
        };
        System.Windows.Automation.AutomationProperties.SetName(actionBadge, Localization.Text("Something needs your attention"));
        actionBadge.MouseLeftButtonUp += (_, e) => { e.Handled = true; ToggleActionHints(); };
        actionBadge.MouseEnter += (_, _) => assistantHover.Stop();
        actionBadge.MouseLeftButtonDown += (_, e) => e.Handled = true;
        assistantCharacterHost.Children.Add(actionBadge);
        hintTimer.Tick += (_, _) =>
        {
            hintTimer.Stop();
            if (hintPointerInside || PointerInside()) { hintTimer.Start(); return; }
            hintOpen = false; UpdateHintCapsule();
        };
        hintWatch.Tick += (_, _) => UpdateHintCapsule();
        app.ActionHints.Changed += RefreshActionHints;
        RefreshActionHints();
    }

    private void CleanupActionHints()
    {
        if (!hintReady) return;
        hintReady = false;
        app.ActionHints.Changed -= RefreshActionHints;
        hintTimer.Stop(); hintWatch.Stop();
        hintWindow?.Close(); hintWindow = null;
    }

    // A click on Spark's badge opens the capsule (or closes it when it is already open).
    private void ToggleActionHints()
    {
        if (!hintReady) return;
        if (hintShown) { hintOpen = false; hintTimer.Stop(); }
        else { hintOpen = true; hintSeconds = 60; hintTimer.Stop(); hintWatch.Start(); }
        UpdateHintCapsule();
    }

    // Pointing at Spark shows the pending hints every time and keeps them for a minute; a click opens May Ai as usual.
    private void SparkHoverHints()
    {
        if (!hintReady || app.ActionHints.Count == 0) return;
        assistantHover.Stop();
        hintOpen = true; hintSeconds = 60; hintTimer.Stop(); hintWatch.Start();
        UpdateHintCapsule();
        if (hintShown) RestartHintTimer();
    }

    private void RestartHintTimer() { hintTimer.Stop(); if (hintOpen) { hintTimer.Interval = TimeSpan.FromSeconds(hintSeconds); hintTimer.Start(); } }

    private void RefreshActionHints()
    {
        if (!hintReady || actionBadge == null || actionBadgeText == null) return;
        var hints = app.ActionHints.Visible;
        actionBadge.Visibility = hints.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        actionBadgeText.Text = hints.Count > 1 ? hints.Count.ToString() : "!";
        PositionActionBadge();
        actionBadge.ToolTip = hints.Count == 0 ? null : Localization.Text("Needs your attention:") + "\n" + string.Join("\n", System.Linq.Enumerable.Select(hints, h => "• " + h.Title));
        if (hints.Count == 0)
        {
            hintWatch.Stop(); hintTimer.Stop(); hintOpen = false; hintIndex = 0; UpdateHintCapsule(); return;
        }
        hintIndex = Math.Clamp(hintIndex, 0, hints.Count - 1);
        bool fresh = false;
        foreach (var hint in hints) if (hintAnnounced.Add(hint.Id)) fresh = true;
        // A new situation slides the capsule out by itself; later it is reachable through the badge.
        if (fresh) { hintOpen = true; hintSeconds = 12; }
        if (!hintWatch.IsEnabled) hintWatch.Start();
        UpdateHintCapsule();
    }

    // The badge sits on the corner of Spark in the closed island.
    private void PositionActionBadge()
    {
        if (actionBadge == null) return;
        double size = IslandPanelPresentation.CharacterSize(app.Settings.Height);
        double top = Math.Max(0, (app.Settings.Height - size) / 2 - 5);
        actionBadge.Margin = new(0, top, 4, 0);
    }

    private Rect? ActionHintIslandRect()
    {
        if (!IsVisible || !surface.IsLoaded || PresentationSource.FromVisual(surface) == null) return null;
        var contour = surface.Contour.Bounds;
        if (contour.IsEmpty || contour.Width <= 0 || contour.Height <= 0) return null;
        return new Rect(surface.PointToScreen(contour.TopLeft), surface.PointToScreen(contour.BottomRight));
    }

    private void UpdateHintCapsule()
    {
        var hints = app.ActionHints.Visible;
        if (!hintReady || !hintOpen || hints.Count == 0 || !HintCapsuleAllowed || ActionHintIslandRect() is not Rect island)
        {
            if (hintShown) { hintWindow?.Dismiss(); hintShown = false; hintPointerInside = false; }
            // A closed capsule has nothing to watch for; whatever opens it starts the watch again.
            if (!hintOpen) hintWatch.Stop();
            return;
        }
        if (hintWindow == null)
        {
            hintWindow = new ActionHintWindow();
            hintWindow.PointerChanged += inside => { hintPointerInside = inside; if (inside) hintTimer.Stop(); else RestartHintTimer(); };
            hintWindow.NextRequested += () => { hintIndex = (hintIndex + 1) % Math.Max(1, app.ActionHints.Count); RestartHintTimer(); UpdateHintCapsule(); };
            hintWindow.SnoozeRequested += id => app.ActionHints.Snooze(id, TimeSpan.FromHours(1));
            hintWindow.HideRequested += id => app.ActionHints.Hide(id);
            hintWindow.RunRequested += RunActionHint;
        }
        hintIndex = Math.Clamp(hintIndex, 0, hints.Count - 1);
        bool animate = !hintShown && !app.Settings.ReduceMotion;
        if (!hintShown) RestartHintTimer();
        try
        {
            var avoid = new List<Rect>();
            if (app.MayFinder is { } finder)
            {
                if (finder.RightCapsuleScreenBounds() is Rect right) avoid.Add(right);
                if (finder.LeftCapsuleScreenBounds() is Rect leftBounds) avoid.Add(leftBounds);
                avoid.AddRange(finder.ActivityScreenBounds());
            }
            // The slot beside the island belongs to the activity capsule and the power countdown, even while
            // they are hidden, so the hint never lands on them when they appear (or when the right capsule is off).
            if ((app.MayFinder != null || powerCountdown?.IsVisible == true) && ActionHintWindow.CompanionSlot(island) is Rect slot) avoid.Add(slot);
            hintWindow.Present(hints, hintIndex, app.ActionHints.IsBusy(hints[hintIndex].Id), island, app.Settings.DockEdge, surface.Fill, avoid, animate);
            hintShown = true;
        }
        catch (Exception error)
        {
            // Never let a broken capsule take the island down: log it once and stop trying.
            app.Store.Log(error); hintOpen = false; hintTimer.Stop();
            try { hintWindow.Close(); } catch (InvalidOperationException) { }
            hintWindow = null; hintShown = false;
        }
    }

    private void RunActionHint(string id)
    {
        try
        {
            bool keep = false;
            foreach (var hint in app.ActionHints.Visible) if (hint.Id == id) keep = hint.KeepOpen;
            app.ActionHints.Run(id);
            if (!keep) { hintOpen = false; hintTimer.Stop(); UpdateHintCapsule(); }
        }
        catch (Exception error) { app.Store.Log(error); app.Notify(Localization.Text("Could not do that"), error.Message); }
    }
}

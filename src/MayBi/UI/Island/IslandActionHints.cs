using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// Spark's "!" badge and the card that slides out of the island for things the person has to do (see ActionHints).
public sealed partial class OverlayWindow
{
    private Border? actionBadge;
    private TextBlock? actionBadgeText;
    private readonly DispatcherTimer hintTimer = new() { Interval = TimeSpan.FromSeconds(12) };
    private readonly DispatcherTimer hintWatch = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private readonly HashSet<string> hintAnnounced = new(StringComparer.Ordinal);
    private int hintIndex;
    private string hintState = "";
    private bool hintOpen, hintShown, hintChanging, hintReady;
    internal bool ActionHintOpen => hintShown;
    private bool HintCardAllowed => IsVisible && !userHidden && !environmentHidden && !TuckRequested && !IsTucked && !expanded && (hintShown || !peeking && !noticeShowing)
        && !assistantOpen && !assistantPeeking && !FeedbackVisible && !dockEditing && !app.WindowsSessionLocked;

    private void InitializeActionHints() { if (!app.DiagnosticMode && !DiagnosticRun) StartActionHints(); }

    internal void StartActionHints()
    {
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
            // The window of Windows may stay open for a while: "updating" waits for its end.
            if (PointerInside() || HintWorking) { hintTimer.Start(); return; }
            CloseHintCard();
        };
        hintWatch.Tick += (_, _) => UpdateHintCard();
        app.ActionHints.Changed += RefreshActionHints;
        RefreshActionHints();
    }

    private void CleanupActionHints()
    {
        if (!hintReady) return;
        hintReady = false;
        app.ActionHints.Changed -= RefreshActionHints;
        hintTimer.Stop(); hintWatch.Stop();
    }

    private bool HintWorking
    {
        get { foreach (var hint in app.ActionHints.Visible) if (app.ActionHints.IsBusy(hint.Id)) return true; return false; }
    }

    // A click on Spark's badge opens the card (or closes it when it is already open).
    private void ToggleActionHints()
    {
        if (!hintReady) return;
        if (hintShown) { CloseHintCard(); return; }
        hintOpen = true; hintWatch.Start(); UpdateHintCard();
    }

    // Resting on Spark shows what is pending instead of the greeting of May Ai; a click still opens May Ai.
    private bool SparkHoverHints()
    {
        if (!hintReady || app.ActionHints.Count == 0) return false;
        hintOpen = true; UpdateHintCard();
        if (hintShown) hintWatch.Start(); else hintOpen = false;
        return hintShown;
    }

    private void RestartHintTimer() { hintTimer.Stop(); if (hintOpen) { hintTimer.Start(); } }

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
            hintWatch.Stop(); hintTimer.Stop(); hintOpen = false; hintIndex = 0; UpdateHintCard(); return;
        }
        hintIndex = Math.Clamp(hintIndex, 0, hints.Count - 1);
        bool fresh = false;
        foreach (var hint in hints)
        {
            if (hintAnnounced.Add(hint.Id)) fresh = true;
            string failed = hint.Id + "|failed";
            if (app.ActionHints.Failure(hint.Id) == null) hintAnnounced.Remove(failed); else if (hintAnnounced.Add(failed)) fresh = true;
        }
        // A new situation or a failure slides the card out by itself; later it is reachable through the badge.
        if (fresh) hintOpen = true;
        if (hintOpen) hintWatch.Start();
        UpdateHintCard();
    }

    // The badge sits on the corner of Spark in the closed island.
    private void PositionActionBadge()
    {
        if (actionBadge == null) return;
        double size = IslandPanelPresentation.CharacterSize(app.Settings.Height);
        double top = Math.Max(0, (app.Settings.Height - size) / 2 - 5);
        actionBadge.Margin = new(0, top, 4, 0);
    }

    // The request hangs out of the island like an alert (approved mockup mk71-svc).
    private void UpdateHintCard()
    {
        var hints = app.ActionHints.Visible;
        if (!hintReady || !hintOpen || hints.Count == 0 || !HintCardAllowed)
        {
            if (hintShown)
            {
                // A card that only has to step aside comes back as soon as the island is free.
                bool again = hintReady && hintOpen && hints.Count > 0;
                Collapse(); hintOpen = again;
            }
            if (!hintOpen) hintWatch.Stop();
            return;
        }
        hintIndex = Math.Clamp(hintIndex, 0, hints.Count - 1);
        var hint = hints[hintIndex];
        bool busy = app.ActionHints.IsBusy(hint.Id);
        string? failure = app.ActionHints.Failure(hint.Id);
        string state = string.Join("|", hint.Id, hint.Title, hint.Detail, hint.Button, hints.Count, busy, failure, app.Settings.NoticeLook);
        if (hintShown && state == hintState) return;
        try { ShowHintCard(hint, hints.Count - 1, busy, failure); hintState = state; }
        catch (Exception error)
        {
            // Never let a broken card take the island down: log it once and stop trying.
            app.Store.Log(error); Collapse(); hintOpen = false; hintTimer.Stop(); hintWatch.Stop();
        }
    }

    private void ShowHintCard(ActionHint hint, int more, bool busy, string? failure)
    {
        string id = hint.Id;
        bool opening = !hintShown, asking = !busy && failure == null;
        hintChanging = true;
        try { HideNotice(); } finally { hintChanging = false; }
        StopHoverTimers(); SetTucked(false); peeking = true; noticeShowing = true; hintShown = true;
        peekPanel.Visibility = Visibility.Collapsed; SyncAssistantVisibility(); RefreshNoticeEdge();
        var notice = failure != null ? new InternalNotice("failure", hint.Failed, failure)
            : busy ? new InternalNotice("action", hint.Working, hint.WorkingDetail, Reason: hint.Icon)
            : new InternalNotice("action", hint.Title, hint.Detail, Reason: hint.Icon);
        NoticeButton[] buttons = asking ? [new("Later", () => app.ActionHints.Snooze(id, TimeSpan.FromHours(1)), false), new(hint.Button, () => RunActionHint(id), true)]
            : failure != null ? [new("Hide", () => { CloseHintCard(); app.ActionHints.ForgetFailure(id); }, false), new("Do it again", () => RunActionHint(id), true)]
            : [];
        var corner = new NoticeCorner(asking ? more : 0, asking, () =>
        {
            hintIndex = (hintIndex + 1) % Math.Max(1, app.ActionHints.Count); RestartHintTimer(); UpdateHintCard();
        });
        double side = surface.Notch ? IslandMockupStyle.Shoulder : 0;
        var card = new NoticeCard(notice, app.Settings.NoticeLook, false, buttons, side, () => app.ActionHints.Hide(id), corner);
        card.Root.MouseEnter += (_, _) => hintTimer.Stop();
        card.Root.MouseLeave += (_, _) => RestartHintTimer();
        PresentNoticeCard(card.Root, card.Width + 2 * side, 0);
        RefreshNoticeStack();
        if (opening || !asking) RestartHintTimer();
    }

    // Whatever takes the island over, or a click elsewhere, puts the request away; the badge on Spark stays.
    private void ForgetHintCard()
    {
        if (!hintShown || hintChanging) return;
        hintShown = false; hintOpen = false; hintState = ""; hintTimer.Stop();
    }

    private void CloseHintCard() { hintOpen = false; hintTimer.Stop(); UpdateHintCard(); }

    private void RunActionHint(string id)
    {
        try
        {
            bool keep = false;
            foreach (var hint in app.ActionHints.Visible) if (hint.Id == id) keep = hint.KeepOpen;
            if (!keep) CloseHintCard();
            app.ActionHints.Run(id);
        }
        catch (Exception error) { app.Store.Log(error); app.Notify(Localization.Text("Could not do that"), error.Message); }
    }
}

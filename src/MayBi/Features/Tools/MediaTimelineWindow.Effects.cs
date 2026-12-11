using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

internal sealed partial class MediaTimelineWindow
{
    private readonly StackPanel effectEditor = new(), transitionEditor = new(), standardClipFields = new();
    private readonly ComboBox effectColor = new(), effectAspect = new(), transitionKind = new();
    private readonly Slider effectBrightness = EffectSlider(-.5, .5), effectContrast = EffectSlider(.5, 2),
        effectSaturation = EffectSlider(0, 2), effectSpeed = EffectSlider(.25, 4),
        effectFadeIn = EffectSlider(0, 10), effectFadeOut = EffectSlider(0, 10);
    private readonly CheckBox effectSharpness = new();
    private readonly TextBox transitionLength = new();
    private Guid? effectsEditorId, transitionEditorId;

    private void BuildTrackEffectControls(Panel parent)
    {
        effectEditor.Margin = new Thickness(0, 8, 0, 10);
        effectEditor.Children.Add(InspectorHeading("Clip effects","effects"));
        AddChoices(effectEditor, "Color filter", effectColor, ("Original", "Original"), ("Monochrome", "Monochrome"), ("Warm", "Warm"), ("Cool", "Cool"));
        AddChoices(effectEditor, "Crop aspect", effectAspect, ("Original", "Original"), ("16:9", "16:9"), ("9:16", "9:16"), ("1:1", "1:1"));
        AddEffectSlider("Brightness", effectBrightness);
        AddEffectSlider("Contrast", effectContrast);
        AddEffectSlider("Saturation", effectSaturation);
        AddEffectSlider("Playback speed", effectSpeed);
        AddEffectSlider("Fade in (seconds)", effectFadeIn);
        AddEffectSlider("Fade out (seconds)", effectFadeOut);
        effectSharpness.Content = Localization.Text("Sharpen"); effectSharpness.Margin = new Thickness(0, 8, 0, 8);
        UI.LocalizedName(effectSharpness, "Sharpen"); effectEditor.Children.Add(effectSharpness);
        var actions = new WrapPanel();
        actions.Children.Add(TimelineIconButton("Reset effects", "undo", () =>
        {
            if (Selected is { } selected) RunEdit(() => project.SetEffects(selected.Id, null), "Clip effects reset.");
        }));
        effectEditor.Children.Add(actions);

        transitionEditor.Margin = new Thickness(0, 8, 0, 10);
        transitionEditor.Children.Add(InspectorHeading("Transition between clips","transition"));
        AddChoices(transitionEditor, "Transition", transitionKind,
            (MediaTimelineTransitionKind.Dissolve, "Dissolve"), (MediaTimelineTransitionKind.FadeThroughBlack, "Fade through black"),
            (MediaTimelineTransitionKind.WipeLeft, "Wipe left"));
        AddField(transitionEditor, "Transition seconds", transitionLength);
        var transitionActions = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        transitionActions.Children.Add(TimelineIconButton("Remove transition","remove",RemoveTrackTransition));
        transitionEditor.Children.Add(transitionActions);
        parent.Children.Add(effectEditor); parent.Children.Add(transitionEditor);
        effectEditor.Visibility = transitionEditor.Visibility = Visibility.Collapsed;
    }

    private static FrameworkElement InspectorHeading(string text,string glyph)
    {
        var label=Caption(text,13);
        label.FontWeight=FontWeights.SemiBold;
        label.VerticalAlignment=VerticalAlignment.Center;
        label.TextWrapping=TextWrapping.Wrap;
        var icon=TimelineToolIcon(glyph,Ink);
        icon.Margin=new(0,0,8,0);
        DockPanel.SetDock(icon,Dock.Left);
        var row=new DockPanel();
        row.Children.Add(icon);
        row.Children.Add(label);
        return new Border { Child=row, Padding=new(8), CornerRadius=new(8), Background=Surface, Margin=new(0,0,0,6) };
    }

    private static Slider EffectSlider(double minimum, double maximum) => new()
    { Minimum = minimum, Maximum = maximum, TickFrequency = .05, IsMoveToPointEnabled = true };

    private void AddEffectSlider(string label, Slider slider)
    {
        var row = new DockPanel { Margin = new Thickness(0, 8, 0, 4) };
        var value = Caption("", 11, true);
        value.MinWidth = 38; value.TextAlignment = TextAlignment.Right;
        DockPanel.SetDock(value, Dock.Right); row.Children.Add(value);
        row.Children.Add(Caption(label, 11, true)); effectEditor.Children.Add(row);
        slider.ValueChanged += (_, _) => value.Text = Number(slider.Value);
        UI.LocalizedName(slider, label); effectEditor.Children.Add(slider);
    }

    private static void AddChoices<T>(Panel parent, string label, ComboBox box, params (T Key, string Label)[] choices)
    {
        parent.Children.Add(new TextBlock { Text = Localization.Text(label), Margin = new Thickness(0, 8, 0, 4), Foreground = Muted, FontSize = 11 });
        UI.LocalizedName(box, label);
        foreach (var choice in choices) box.Items.Add(new ComboBoxItem { Tag = choice.Key, Content = Localization.Text(choice.Label) });
        box.SelectedIndex = 0; parent.Children.Add(box);
    }

    private static T Choice<T>(ComboBox box, T fallback) => (box.SelectedItem as ComboBoxItem)?.Tag is T selected ? selected : fallback;

    private static void ShowChoice<T>(ComboBox box, T value) =>
        box.SelectedItem = box.Items.OfType<ComboBoxItem>().FirstOrDefault(item => Equals(item.Tag, value)) ?? box.Items.OfType<ComboBoxItem>().First();

    private void OpenEffects()
    {
        if (Selected is not { Kind: MediaTimelineKind.Video } item) return;
        if (effectsEditorId == item.Id) { effectsEditorId = null; RenderTrackEffectControls(item); return; }
        StopPlayback(); EndCrop(false); WarmPreviewEncoder();
        if (playhead < item.OffsetSeconds || playhead >= item.OffsetSeconds + Length(item)) Seek(item.OffsetSeconds);
        effectsEditorId = item.Id; transitionEditorId = null;
        RenderTrackEffectControls(item);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(inspectorScroll.ScrollToTop));
    }

    private MediaTimelineItem? FollowingVideo(MediaTimelineItem item)
    {
        if (item.Kind != MediaTimelineKind.Video) return null;
        return project.Items.Where(value => value.Kind == MediaTimelineKind.Video)
            .SkipWhile(value => value.Id != item.Id).Skip(1).FirstOrDefault();
    }

    private void OpenTransition()
    {
        if (Selected is { } item) ShowTrackTransition(item.Id);
    }

    private void ShowTrackTransition(Guid leftId)
    {
        var first = project.Items.FirstOrDefault(value => value.Id == leftId);
        if (first == null || FollowingVideo(first) is not { } second) return;
        StopPlayback(); EndCrop(false); WarmPreviewEncoder();
        effectsEditorId = null; transitionEditorId = leftId;
        Select(leftId);
        Seek(first.Transition == null ? Math.Max(first.OffsetSeconds, second.OffsetSeconds - .04)
            : second.OffsetSeconds + first.Transition.DurationSeconds * .5);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(inspectorScroll.ScrollToTop));
    }

    private void RenderTrackEffectControls(MediaTimelineItem? item)
    {
        bool showEffects = item?.Kind == MediaTimelineKind.Video && item.Id == effectsEditorId;
        bool showTransition = item != null && item.Id == transitionEditorId && FollowingVideo(item) != null;
        effectsButton.Background=showEffects?Line:Brushes.Transparent;
        transitionButton.Background=showTransition?Line:Brushes.Transparent;
        effectEditor.Visibility = showEffects ? Visibility.Visible : Visibility.Collapsed;
        transitionEditor.Visibility = showTransition ? Visibility.Visible : Visibility.Collapsed;
        standardClipFields.Visibility = showEffects || showTransition ? Visibility.Collapsed : Visibility.Visible;
        string action = showEffects ? "Apply effects to clip" : showTransition ? "Apply transition" : "Apply clip settings";
        applyInspector.Content = Localization.Text(action);
        UI.LocalizedName(applyInspector, action);
        if (showEffects)
        {
            var options = item!.Effects ?? new MediaClipEffectOptions();
            ShowChoice(effectColor, options.Color); ShowChoice(effectAspect, options.Crop);
            effectBrightness.Value = options.Brightness; effectContrast.Value = options.Contrast;
            effectSaturation.Value = options.Saturation; effectSpeed.Value = options.Speed;
            effectFadeIn.Value = options.FadeIn; effectFadeOut.Value = options.FadeOut;
            effectSharpness.IsChecked = options.Sharpen;
        }
        if (showTransition)
        {
            ShowChoice(transitionKind, item!.Transition?.Kind ?? MediaTimelineTransitionKind.Dissolve);
            transitionLength.Text = Number(item.Transition?.DurationSeconds ?? Math.Min(.6, Math.Min(Length(item), Length(FollowingVideo(item)!)) / 2));
        }
    }

    private void ApplyActiveProperties()
    {
        if (effectEditor.IsVisible) ApplyTrackEffects();
        else if (transitionEditor.IsVisible) ApplyTrackTransition();
        else ApplySettings();
    }

    private void ApplyTrackEffects()
    {
        if (Selected is not { Kind: MediaTimelineKind.Video } item) return;
        var options = new MediaClipEffectOptions(Choice(effectAspect, "Original"), effectBrightness.Value, effectContrast.Value,
            effectSaturation.Value, Choice(effectColor, "Original"), effectSpeed.Value, effectFadeIn.Value, effectFadeOut.Value, effectSharpness.IsChecked == true);
        double before = Math.Clamp(playhead - item.OffsetSeconds, 0, Length(item));
        double sourceTime = before * (item.Effects?.Speed ?? 1);
        RunEdit(() => project.SetEffects(item.Id, options), "Clip effects applied.");
        if (Selected is { } updated)
            Seek(updated.OffsetSeconds + Math.Clamp(sourceTime / (updated.Effects?.Speed ?? 1), 0, Math.Max(0, Length(updated) - .015)));
    }

    private void ApplyTrackTransition()
    {
        if (Selected is not { } first || FollowingVideo(first) == null) return;
        if (!TryNumber(transitionLength, out double seconds) || seconds < MediaTimelineProject.MinimumDuration)
        { SetStatus("Enter a transition of at least 0.1 seconds.", true); return; }
        var kind = Choice(transitionKind, MediaTimelineTransitionKind.Dissolve);
        RunEdit(() => project.SetTransition(first.Id, kind, seconds), "Transition applied.");
        if (Selected is { Transition: { } transition } updated && FollowingVideo(updated) is { } second)
            Seek(second.OffsetSeconds + transition.DurationSeconds / 2);
    }

    private void RemoveTrackTransition()
    {
        if (Selected is { Transition: not null } first)
            RunEdit(() => project.SetTransition(first.Id, null, 0), "Transition removed.");
    }
}

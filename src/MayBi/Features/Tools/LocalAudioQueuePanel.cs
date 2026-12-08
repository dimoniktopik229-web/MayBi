using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace MayBi;

internal sealed class LocalAudioQueuePanel : Expander
{
    private readonly LocalAudioQueue queue;
    private readonly Action<string, bool> open;
    private readonly Func<bool> isPlaying;
    private readonly ComboBox tracks = new() { MinWidth = 160, Margin = new(4, 4, 4, 2) };
    private readonly Button play, remove, up, down, previous, next;

    internal LocalAudioQueuePanel(Window owner, string initial, Action<string, bool> open, Func<bool> isPlaying)
    {
        this.open = open;
        this.isPlaying = isPlaying;
        queue = new LocalAudioQueue(initial);
        Header = Localization.Text("Audio queue");
        Foreground = Brushes.White;
        Margin = new Thickness(3, 4, 0, 0);
        UI.LocalizedName(this, "Audio queue");
        var body = new StackPanel();
        Content = body;
        UI.LocalizedName(tracks, "Queued tracks");
        body.Children.Add(tracks);
        var actions = new WrapPanel();
        body.Children.Add(actions);
        actions.Children.Add(UI.CaptionButton("Add tracks…", () =>
        {
            var picker = new OpenFileDialog
            {
                Multiselect = true,
                Title = Localization.Text("Add tracks…"),
                Filter = Localization.Text("Audio files") + "|" + string.Join(";", LocalAudioQueue.Extensions.Select(extension => "*" + extension))
            };
            if (picker.ShowDialog(owner) == true) AppendFiles(picker.FileNames);
        }));
        play = UI.CaptionButton("Play selected track", () => OpenIndex(tracks.SelectedIndex));
        previous = UI.CaptionButton("Previous track", () => OpenIndex(queue.Index - 1));
        next = UI.CaptionButton("Next track", () => Advance());
        up = UI.CaptionButton("Move track up", () => Move(-1));
        down = UI.CaptionButton("Move track down", () => Move(1));
        remove = UI.CaptionButton("Remove track", RemoveSelected);
        foreach (var button in new[] { play, previous, next, up, down, remove }) actions.Children.Add(button);
        tracks.SelectionChanged += (_, _) => RefreshButtons();
        RefreshTracks(queue.Index);
    }

    internal void AppendFiles(IEnumerable<string> paths)
    {
        int firstNew = queue.Paths.Count;
        queue.Append(paths.Where(LocalMiniPlayerWindow.IsLocalFile));
        RefreshTracks(firstNew < queue.Paths.Count ? firstNew : queue.Index);
    }

    internal bool Advance() => OpenIndex(queue.Index + 1);

    private bool OpenIndex(int index)
    {
        if (!queue.Select(index)) return false;
        RefreshTracks(index);
        open(queue.Current, true);
        return true;
    }

    private void Move(int direction)
    {
        int selected = tracks.SelectedIndex;
        if (queue.Move(selected, direction)) RefreshTracks(selected + direction);
    }

    private void RemoveSelected()
    {
        int selected = tracks.SelectedIndex;
        bool current = selected == queue.Index;
        if (!queue.Remove(selected)) return;
        RefreshTracks(Math.Min(selected, queue.Paths.Count - 1));
        if (current) open(queue.Current, isPlaying());
    }

    private void RefreshTracks(int selected)
    {
        tracks.ItemsSource = queue.Paths.Select((path, index) => (index == queue.Index ? "▶ " : "") + Path.GetFileName(path)).ToArray();
        tracks.SelectedIndex = selected;
        RefreshButtons();
    }

    private void RefreshButtons()
    {
        int selected = tracks.SelectedIndex;
        play.IsEnabled = selected >= 0;
        remove.IsEnabled = selected >= 0 && queue.Paths.Count > 1;
        up.IsEnabled = selected > 0;
        down.IsEnabled = selected >= 0 && selected < queue.Paths.Count - 1;
        previous.IsEnabled = queue.Index > 0;
        next.IsEnabled = queue.Index < queue.Paths.Count - 1;
        tracks.ToolTip = selected >= 0 ? queue.Paths[selected] : null;
    }
}

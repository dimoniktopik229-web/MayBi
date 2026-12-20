using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void CaptureToolsSettings()
    {
        var s = Draft;
        var folder = UI.Text(string.IsNullOrWhiteSpace(s.CaptureRecordingFolder) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "MayBi") : s.CaptureRecordingFolder, 12);
        var choose = UI.CaptionButton("Choose recording folder…", () =>
        {
            var dialog = new OpenFolderDialog { Title = Localization.Text("Choose recording folder"), InitialDirectory = Directory.Exists(folder.Text) ? folder.Text : Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) };
            if (dialog.ShowDialog(this) != true) return; s.CaptureRecordingFolder = folder.Text = dialog.FolderName; Save();
        });
        FrameworkElement Choice(string name, string[] labels, int selected, Action<int> changed)
        {
            var box = new ComboBox { ItemsSource = labels.Select(Localization.Text).ToArray(), SelectedIndex = selected, MinHeight = 32, Margin = new(0, 4, 0, 10) }; UI.LocalizedName(box, name);
            box.SelectionChanged += (_, _) => { if (box.SelectedIndex >= 0) { changed(box.SelectedIndex); Save(); } }; return box;
        }
        var reserve=new StackPanel();
        AddSlider(reserve,"Recording space reserve",s.CaptureRecordingReserveMiB,128,4096,value=>s.CaptureRecordingReserveMiB=(int)value," MiB",128);
        AddSlider(reserve,"Warn before reaching recording reserve",s.CaptureRecordingWarningMinutes,1,15,value=>s.CaptureRecordingWarningMinutes=(int)value," min");
        reserve.Children.Add(UI.Caption("Remaining recording time is estimated from the measured growth of the current file.",11,UI.Muted));
        // Template v3: the folder is one row (its name, the current path, and the button on the right).
        // The format line already shows on the preview card above, so it is not repeated here.
        folder.FontSize = 12; folder.Foreground = SettingsTheme.Quiet; folder.TextWrapping = TextWrapping.NoWrap; folder.TextTrimming = TextTrimming.CharacterEllipsis; folder.Margin = new(0, 3, 0, 0);
        var folderHeading = RowHeading(RowBadge("Choose recording folder…"), RowTitle("Recording folder"), "");
        ((Panel)folderHeading.Children[1]).Children.Add(folder);
        var folderRow = RowFrame(RowLayout(folderHeading, choose));
        page.Children.Add(Section("Screen recording",
            Choice("Recording resolution", new[] { "Source resolution", "720p · smaller file" }, s.CaptureRecording720p ? 1 : 0, n => s.CaptureRecording720p = n == 1),
            Choice("Recording frame rate", new[] { "30 fps", "60 fps" }, s.CaptureRecordingFps == 60 ? 1 : 0, n => s.CaptureRecordingFps = n == 1 ? 60 : 30),
            Choice("Recording countdown", new[] { "3 second countdown", "No countdown" }, s.CaptureRecordingCountdown == 0 ? 1 : 0, n => s.CaptureRecordingCountdown = n == 1 ? 0 : 3),
            Check("Record system sound", s.CaptureRecordingSystemAudio, v => s.CaptureRecordingSystemAudio = v), Check("Record microphone", s.CaptureRecordingMicrophone, v => s.CaptureRecordingMicrophone = v),
            Check("Save recordings automatically", s.CaptureRecordingAutoSave, v => s.CaptureRecordingAutoSave = v), folderRow, reserve,
            UI.Caption("When automatic saving is off, choose a filename before each recording. Audio is captured only when its option is enabled.", 12, UI.Muted)));
        var languages = new ComboBox { MinHeight = 32 }; UI.LocalizedName(languages, "Recognition language"); languages.Items.Add(new CaptureOcrLanguage("auto", Localization.Text("Automatic · Windows languages")));
        try { foreach (var item in CaptureOcrService.Languages()) languages.Items.Add(item); } catch { }
        languages.SelectedItem = languages.Items.Cast<CaptureOcrLanguage>().FirstOrDefault(l => l.Tag == s.CaptureOcrLanguage) ?? languages.Items[0];
        languages.SelectionChanged += (_, _) => { if (languages.SelectedItem is CaptureOcrLanguage l) { s.CaptureOcrLanguage = l.Tag; Save(); } };
        page.Children.Add(Section("Text from screen", languages, UI.Caption("Installed Windows recognition languages are shown here. Add Russian or English in Windows language settings. The selected area is processed locally; text is copied only by the Copy text button.", 12, UI.Muted)));
    }
}

using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private readonly TextBlock brightnessState=UI.Text(Localization.Text(""),11,UI.Muted);
    private FrameworkElement StyleChoice(string label,string selected,Action<string> change)
    {
        var row=new Grid{Margin=new(0,4,0,10)};row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=new GridLength(152)});row.Children.Add(UI.Caption(label,12));
        var box=new ComboBox{ItemTemplate=Localization.OptionTemplate};bool navigation=!label.StartsWith("Launch");foreach(string title in navigation?new[]{"Icons + labels","Icons only","Text only","Dots"}:new[]{"Icons + labels","Icons only","Text only"})box.Items.Add(title);var values=navigation?new[]{"IconsLabels","Icons","Text","Dots"}:new[]{"IconsLabels","Icons","Text"};box.SelectedIndex=Math.Max(0,Array.IndexOf(values,selected));UI.Named(box,label);Grid.SetColumn(box,1);row.Children.Add(box);box.SelectionChanged+=(_,_)=>{if(box.SelectedIndex>=0){change(values[box.SelectedIndex]);previewMode="Panel";previewContent=label.StartsWith("Launch")?"Launch":"Navigation";Save();}};var group=new StackPanel();group.Children.Add(row);group.Children.Add(UI.Text(label.StartsWith("Launch")?Localization.Text("Choose how saved apps and shortcuts appear in Launch."):Localization.Text("Dots keep navigation minimal. Hover or focus a dot for its panel name; use Ctrl+Tab to switch. More panels scroll sideways."),11,UI.Muted));group.Margin=new(0,0,0,14);return group;
    }
    private void VisibilityControls()
    {
        var s=Draft;
        page.Children.Add(Section("Manual tuck shortcut",HideShortcutCard("Tuck to the edge¦card","Tuck","Enable tuck shortcut",s.TuckHotkeyEnabled,v=>s.TuckHotkeyEnabled=v,
            "Tuck hotkey key","Tuck keys","Click the keys, then press the new ones.",()=>s.TuckHotkeyModifiers+"+"+s.TuckHotkeyKey,
            (modifiers,key)=>{s.TuckHotkeyModifiers=modifiers;s.TuckHotkeyKey=key;Save();})));
        page.Children.Add(Section("Hide or show the island",HideShortcutCard("Show or hide¦card","Visibility","Enable visibility shortcut",s.VisibilityHotkeyEnabled,v=>s.VisibilityHotkeyEnabled=v,
            "Visibility hotkey key","Hide keys","Works over a full screen too.",()=>s.VisibilityHotkeyModifiers+"+"+s.VisibilityHotkeyKey,
            (modifiers,key)=>{s.VisibilityHotkeyModifiers=modifiers;s.VisibilityHotkeyKey=key;Save();})));
    }
    private void AudioFeedbackSettings()
    {
        var s=Draft;
        page.Children.Add(Section("Live feedback",
            Check("Live activity · audio, progress & focus breathing",s.LiveActivity,v=>s.LiveActivity=v),
            Check("Feedback for volume & audio device changes",s.ReactiveFeedback,v=>s.ReactiveFeedback=v),
            Check("Gentle waveform motion during quiet playback",s.WaveformIdleMotion,v=>s.WaveformIdleMotion=v),
            UI.Text(Localization.Text("Real audio levels drive the bars. Quiet playback can use decorative motion when no level is available."),11,UI.Muted),
            Check("Volume indicator above windows",s.VolumeFeedback,v=>s.VolumeFeedback=v),
            VolumeIndicatorChoices(),
            WindowsIntegrationLink("volumeKeys"),
            Check("Closed-island brightness indicator",s.BrightnessFeedback,v=>s.BrightnessFeedback=v),brightnessState,
            UI.Text(Localization.Text("Brightness indication requires Windows display-brightness events. Unsupported displays cannot report changes; no brightness is adjusted."),11,UI.Muted)));
    }

    private FrameworkElement VolumeIndicatorChoices()
    {
        var s=Draft;
        string[] ids=["Seam","Glass","Ring","Vertical","Wave"];
        string[] labels=["Light seam","Glass fill","Ring","Vertical","Wave"];
        var group=new StackPanel{Margin=new(0,8,0,10)};
        AutomationProperties.SetAutomationId(group,"volume-indicator-choices");
        group.Children.Add(UI.Caption("Volume indicator style",12));
        var box=new ComboBox{ItemTemplate=Localization.OptionTemplate,ItemsSource=labels,
            SelectedIndex=Math.Max(0,Array.IndexOf(ids,s.VolumeIndicatorStyle)),Margin=new(0,5,0,8)};
        UI.LocalizedName(box,"Volume indicator style");
        WireSettingPreview(box,"Volume indicator style");
        group.Children.Add(box);
        var choices=new WrapPanel();
        var buttons=new Button[ids.Length];
        var captions=new TextBlock[ids.Length];
        for(int i=0;i<ids.Length;i++)
        {
            int index=i;
            var content=new StackPanel();
            // Every thumbnail gets the same viewport; taller styles scale down within it.
            content.Children.Add(new Viewbox{Width=128,Height=84,Stretch=Stretch.Uniform,
                StretchDirection=StretchDirection.DownOnly,Child=new VolumeIndicatorVisual(ids[i],.54,false,VolumeIndicatorPalette.For(s)),
                IsHitTestVisible=false});
            captions[i]=UI.Text(Localization.Text(labels[i]),11);
            captions[i].HorizontalAlignment=HorizontalAlignment.Center;
            captions[i].Margin=new(0,6,0,0);
            content.Children.Add(captions[i]);
            var button=UI.CaptionButton(labels[i],()=>
            {
                box.SelectedIndex=index;
                box.Focus();
            });
            button.Content=content;button.Padding=new(8);button.Margin=new(0,0,8,8);
            button.Width=146;button.MinHeight=126;button.BorderThickness=new(1);button.Tag=new CornerRadius(10);
            AutomationProperties.SetAutomationId(button,"volume-style:"+ids[i]);
            buttons[i]=button;choices.Children.Add(button);
        }
        void RefreshChoices()
        {
            for(int i=0;i<ids.Length;i++)
            {
                bool selected=s.VolumeIndicatorStyle==ids[i];
                buttons[i].Background=selected?SettingsTheme.SelectionSurface:SettingsTheme.FloatingSurface;
                buttons[i].BorderBrush=selected?SettingsTheme.NeutralAccent:SettingsTheme.Line;
                captions[i].Text=Localization.Text(labels[i])+(selected?" · "+Localization.Text("Selected"):"");
                AutomationProperties.SetItemStatus(buttons[i],Localization.Text(selected?"Selected":"Not selected"));
            }
        }
        box.SelectionChanged+=(_,_)=>
        {
            if(box.SelectedIndex<0)return;
            s.VolumeIndicatorStyle=ids[box.SelectedIndex];RefreshChoices();
            ConfigurePreviewForSetting("Volume indicator style");Save();
        };
        RefreshChoices();group.Children.Add(choices);
        group.Children.Add(UI.Caption("Choose the same indicator shown above other windows. Changes take effect after Apply.",11,UI.Muted));
        return group;
    }
}

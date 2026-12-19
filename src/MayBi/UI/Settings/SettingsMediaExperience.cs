using System;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void MediaExperienceSettings()
    {
        page.Children.Add(Section("Media sources",MediaSourceBehavior()));
        var s=Draft;var mode=new ComboBox{ItemsSource=new[]{"Frequency spectrum","Amplitude history"},SelectedIndex=s.WaveformSource=="Spectrum"?0:1,ItemTemplate=Localization.OptionTemplate};UI.LocalizedName(mode,"Visualizer input");
        mode.SelectionChanged+=(_,_)=>{s.WaveformSource=mode.SelectedIndex==0?"Spectrum":"Envelope";Save();};
        var sensitivity=new StackPanel();AddSlider(sensitivity,"Visualizer sensitivity",s.WaveformSensitivity,.5,3,v=>s.WaveformSensitivity=v,"×",.05);
        page.Children.Add(Section("Visualizer",mode,sensitivity,UI.Text(Localization.Text("Spectrum separates real bass, midrange and treble from the selected media app's active output. If the app has no matching audio session, the visualizer follows the default Windows output, including other apps. Muting a matched app silences the display. Output samples stay in memory; microphone capture is never used. Amplitude history remains the fallback when spectrum capture is unavailable."),11,UI.Muted)));
        var presets=new ComboBox{ItemsSource=new[]{"Slide · flowing lines","Focus · soft emphasis","Karaoke · line sweep"},SelectedIndex=Array.IndexOf(new[]{"Slide","Focus","Karaoke"},s.LyricsAnimation),ItemTemplate=Localization.OptionTemplate};UI.LocalizedName(presets,"Lyrics animation preset");presets.SelectionChanged+=(_,_)=>{if(presets.SelectedIndex<0)return;s.LyricsAnimation=new[]{"Slide","Focus","Karaoke"}[presets.SelectedIndex];Save();};
        var timing=new StackPanel();AddSlider(timing,"Lyrics timing offset",s.LyricsOffset,-10,10,v=>s.LyricsOffset=v," s",.1);var local=UI.Text(Localization.Text("Local LRC files can supply timings when the service is unavailable. Imports last for this app session."),11,UI.Muted);timing.Children.Add(UI.CaptionButton("Load local timed lyrics…",()=>local.Text=LyricsFiles.Import(app,this)));timing.Children.Add(local);
        var textMode=new ComboBox{ItemsSource=new[]{"Original script","Japanese Romaji · Latin letters"},SelectedIndex=s.LyricsTextMode=="Romaji"?1:0,ItemTemplate=Localization.OptionTemplate};UI.LocalizedName(textMode,"Lyrics writing system");
        textMode.SelectionChanged+=(_,_)=>{s.LyricsTextMode=textMode.SelectedIndex==1?"Romaji":"Original";Save();};
        timing.Children.Insert(0,UI.Text(Localization.Text("Lyric text"),11,UI.Muted));timing.Children.Insert(1,textMode);
        page.Children.Add(Section("Lyrics",LyricsAnimationExample(),Check("Show synced lyrics in the media panel",s.LyricsEnabled,v=>s.LyricsEnabled=v),UI.Text(Localization.Text("Automatic finds timed lyrics across public catalogues using the current title, artist and duration. Choose a source from the Lyrics menu. Romaji is generated offline; availability varies by track."),11,UI.Muted),presets,timing,UI.Text(Localization.Text("The lyrics icon beside playback controls toggles this preference. Slide follows each new line; Focus softly emphasizes it; Karaoke sweeps across the line using line timing. Reduce Motion keeps the text static. Tab to the lyrics button and press Space to show or hide."),11,UI.Muted)));
    }
    private FrameworkElement LyricsAnimationExample()
    {
        var sample=new LyricResult(new[]{new LyricLine(0,Localization.Text("A little closer to the music")),new LyricLine(4,Localization.Text("One line, right on time")),new LyricLine(8,Localization.Text("Let the next moment arrive"))},Localization.Text("Animation preview · original sample text"));
        var view=new LyricsView(app,Draft){Height=118};view.SetFixture(sample,5.5,12);
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};var clock=System.Diagnostics.Stopwatch.StartNew();
        void Sync(){if(ElementVisibility.InViewport(view) && !Draft.ReduceMotion && Motion.Enabled)timer.Start();else timer.Stop();view.SetFixture(sample,5.5,12);}
        ScrollChangedEventHandler scrolled=(_,_)=>Sync();EventHandler state=(_,_)=>Sync();
        timer.Tick+=(_,_)=>{if(!ElementVisibility.InViewport(view)){timer.Stop();return;}view.SetFixture(sample,clock.Elapsed.TotalSeconds%12,12);};view.Loaded+=(_,_)=>{app.SettingsChanged+=Sync;settingsScroll.ScrollChanged+=scrolled;StateChanged+=state;Sync();};view.Unloaded+=(_,_)=>{app.SettingsChanged-=Sync;settingsScroll.ScrollChanged-=scrolled;StateChanged-=state;timer.Stop();};view.IsVisibleChanged+=(_,_)=>Sync();view.SizeChanged+=(_,_)=>Sync();
        // A small dark sample card where row names start, the way the island shows lyrics (mockup v3-1 keeps the page to rows).
        var card=new Border{Child=view,CornerRadius=new(16),Padding=new(18,10,18,8),Margin=new(RowTextInset+2,4,0,12),MaxWidth=560,HorizontalAlignment=HorizontalAlignment.Left,
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#F01A1A1C"),BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1)};
        MayFinderAppearance.Preserve(card);
        return card;
    }
    private void DockEditingSettings()
    {
        page.Children.Add(Section("Move & resize",new DockPositionEditor(app,Save,Draft),Check("Show island move and resize handles",Draft.DockUnlocked,value=>Draft.DockUnlocked=value),UI.Text(Localization.Text("Drag the top grip to reposition the island. Drag either lower corner to resize the current state: closed, hover or open panel. Position and each size are saved separately. Hold Alt while the island is focused to reveal handles temporarily; Esc cancels a drag. Dragging down detaches a notch into a pill; a drag that begins as a notch can snap back to the top edge."),11,UI.Muted)));
    }
}

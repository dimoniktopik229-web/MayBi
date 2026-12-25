using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MayBi;

internal static class LyricsViewDemand
{
    internal static bool NeedsClock(bool visible,bool fixture,bool playing,bool enabled,bool compatible,int timedLines)=>
        visible && !fixture && playing && enabled && compatible && timedLines>0;
}

internal sealed class LyricsView : Grid
{
    internal static string StatusText(string status)=>string.Join(" · ",status.Split(" · ").Select(Localization.Text));
    private readonly App app;
    private readonly Settings settings;
    private readonly TextBlock previous=UI.Text(Localization.Text(""),11,UI.Muted),current=UI.Text(Localization.Text(""),18),next=UI.Text(Localization.Text(""),12,UI.Muted),credit=UI.Text(Localization.Text(""),11,UI.Muted),highlight=UI.Text(Localization.Text(""),18);
    private readonly Grid line=new(){MinHeight=42,ClipToBounds=true};
    private readonly Run activeText=new();
    // Rows already sung stay lit in full while the sweep moves along the row being sung.
    private readonly RectangleGeometry sweep=new(),sungRows=new();
    private readonly DispatcherTimer tick=new(){Interval=TimeSpan.FromMilliseconds(100)};
    private readonly Button retry;
    private int index=int.MinValue;
    private LyricResult? last;
    private bool attached;
    private ScrollViewer? viewport;
    private Window? host;
    private string style="";
    private (LyricResult Result,double At,double Duration)? fixture;
    private Rect? sweepTarget;
    private bool sweepMotion;
    internal bool ClockRunning=>tick.IsEnabled;
    internal void SetFixture(LyricResult result,double seconds,double duration)
    {
        bool release=attached && fixture==null;
        fixture=(result,seconds,duration);tick.Stop();
        if(release){app.Lyrics.Changed-=LyricsChanged;app.Lyrics.Release(this);}
        Paint();
    }
    internal LyricsView(App app,Settings? previewSettings=null,bool sources=true)
    {
        this.app=app;settings=previewSettings??app.Settings;Height=158;Margin=new(0,6,0,12);ClipToBounds=true;
        for(int i=0;i<4;i++)RowDefinitions.Add(new(){Height=i==1?new GridLength(1,GridUnitType.Star):GridLength.Auto});
        previous.TextTrimming=next.TextTrimming=TextTrimming.CharacterEllipsis;previous.TextWrapping=next.TextWrapping=TextWrapping.NoWrap;previous.Opacity=.4;next.Opacity=.6;previous.Margin=new(0,0,0,5);next.Margin=new(0,5,0,8);
        foreach(var text in new[]{current,highlight}){text.FontWeight=FontWeights.SemiBold;text.VerticalAlignment=VerticalAlignment.Center;text.MaxHeight=52;text.TextTrimming=TextTrimming.CharacterEllipsis;}
        highlight.IsHitTestVisible=false;highlight.Inlines.Add(activeText);
        var mask=new GeometryGroup{FillRule=FillRule.Nonzero};mask.Children.Add(sungRows);mask.Children.Add(sweep);highlight.Clip=mask;line.Children.Add(current);line.Children.Add(highlight);
        Children.Add(previous);SetRow(line,1);var lineScroll=new ScrollViewer{Content=line,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};SetRow(lineScroll,1);Children.Add(lineScroll);SetRow(next,2);Children.Add(next);
        var footer=new StackPanel();
        retry=UI.CaptionButton("Retry lyrics",()=>{app.Lyrics.Retry();Refresh();});
        if(previewSettings==null && sources)footer.Children.Add(new LyricsSourcesControl(app,()=>{app.Lyrics.Retry();Refresh();},()=>{credit.Text=LyricsFiles.Import(app,Window.GetWindow(this));}));
        credit.FontSize=11;credit.TextWrapping=TextWrapping.Wrap;credit.Margin=new(0,7,0,0);footer.Children.Add(credit);retry.Visibility=Visibility.Collapsed;retry.Margin=new(0,6,0,0);retry.HorizontalAlignment=HorizontalAlignment.Left;footer.Children.Add(retry);SetRow(footer,3);Children.Add(footer);
        Loaded+=(_,_)=>Attach();Unloaded+=(_,_)=>Detach();IsVisibleChanged+=(_,_)=>{if(IsVisible)Attach();else Detach();};
        tick.Tick+=(_,_)=>Paint();
    }
    private void Attach()
    {
        if(attached || !IsLoaded || !IsVisible)return;attached=true;app.Updated+=Updated;
        if(fixture==null){app.Lyrics.Changed+=LyricsChanged;app.Lyrics.Acquire(this);}
        for(var parent=VisualTreeHelper.GetParent(this);parent!=null;parent=VisualTreeHelper.GetParent(parent))if(parent is ScrollViewer viewer){viewport=viewer;viewport.ScrollChanged+=ViewportChanged;break;}
        host=Window.GetWindow(this);if(host!=null)host.StateChanged+=HostChanged;Refresh();
    }
    private void Detach(){if(!attached)return;attached=false;app.Updated-=Updated;app.Lyrics.Changed-=LyricsChanged;if(viewport!=null)viewport.ScrollChanged-=ViewportChanged;if(host!=null)host.StateChanged-=HostChanged;viewport=null;host=null;tick.Stop();if(fixture==null)app.Lyrics.Release(this);}
    private void ViewportChanged(object sender,ScrollChangedEventArgs e)=>Refresh();
    private void HostChanged(object? sender,EventArgs e)=>Refresh();
    private void Updated(){if((app.CurrentUpdate&(RuntimeChange.Media|RuntimeChange.Settings))!=0)Refresh();}
    private void LyricsChanged()=>SyncClock(Paint());
    private void SyncClock(bool visible,bool? compatible=null)
    {
        // Plain lyrics and loading/error messages have no time-dependent pixels.
        // Changed wakes the clock immediately when timed lines become available.
        int lines=visible && fixture==null && last?.State==LyricState.Found?last.Lines.Length:0;
        bool timed=LyricsViewDemand.NeedsClock(visible,fixture!=null,app.Media.Playing,app.Settings.LyricsEnabled,
            lines>0 && (compatible??LyricTiming.CanUse(app.Media)),lines);
        if(timed)tick.Start();else tick.Stop();
    }
    private void Refresh()
    {
        if(!attached)return;if(!ElementVisibility.InViewport(this)){tick.Stop();if(fixture==null)app.Lyrics.Release(this);return;}
        if(fixture!=null){Paint();return;}
        bool compatible=LyricTiming.CanUse(app.Media);
        app.Lyrics.UseSavedSource(app.Settings.LyricsSource);app.Lyrics.SetTextMode(app.Settings.LyricsTextMode);app.Lyrics.Acquire(this);_=app.Lyrics.Load(app.Media.Title,app.Media.Artist,app.Media.Timeline().duration,app.Settings.LyricsEnabled,compatible,app.Media.Selected?.SourceAppUserModelId);
        SyncClock(Paint(),compatible);
    }
    private bool Paint()
    {
        if(!attached || !ElementVisibility.InViewport(this)){tick.Stop();return false;}
        var result=fixture?.Result??(app.Settings.LyricsEnabled?app.Lyrics.Current(app.Media):LyricResult.Off);
        var lines=result.State==LyricState.Found?result.Lines:Array.Empty<LyricLine>();
        (double elapsed,double duration) position=lines.Length==0?default:fixture is {} sample?(sample.At,sample.Duration):app.Media.Timeline();
        double at=position.elapsed+settings.LyricsOffset;
        int now=LyricTiming.Index(lines,at);bool change=now!=index || !ReferenceEquals(last,result) || style!=settings.LyricsAnimation;index=now;last=result;style=settings.LyricsAnimation;
        Motion.Text(credit,StatusText(result.Status));var retryVisibility=lines.Length==0 && result.State!=LyricState.Searching?Visibility.Visible:Visibility.Collapsed;
        if(retry.Visibility!=retryVisibility)retry.Visibility=retryVisibility;
        if(change)
        {
            // Focus leaves only the line that is sung now sharp.
            foreach(var beside in new[]{previous,next})beside.Effect=style=="Focus"?new System.Windows.Media.Effects.BlurEffect{Radius=3}:null;
            previous.Text=now>0?lines[now-1].Text:"";current.MaxHeight=lines.Length==0 && result.Plain.Length>0?double.PositiveInfinity:52;current.Text=activeText.Text=result.Plain.Length>0?result.Plain:now>=0?lines[now].Text:lines.Length>0?Localization.Text("♪"):Localization.Text("No lyrics yet");next.Text=now+1<lines.Length?lines[now+1].Text:"";
            current.Foreground=style=="Karaoke"?UI.Muted:Brushes.White;ThemeInk.Reapply(current);highlight.Visibility=style=="Karaoke" && now>=0?Visibility.Visible:Visibility.Collapsed;
            if(Motion.Enabled && !settings.ReduceMotion)
            {
                if(style=="Slide"){var move=new TranslateTransform(0,10);line.RenderTransform=move;Motion.To(move,TranslateTransform.YProperty,0,260);Motion.Fade(line,1,200);}
                else if(style=="Focus"){var scale=new ScaleTransform(.97,.97);line.RenderTransformOrigin=new(0,.5);line.RenderTransform=scale;Motion.To(scale,ScaleTransform.ScaleXProperty,1,300);Motion.To(scale,ScaleTransform.ScaleYProperty,1,300);line.Opacity=.5;Motion.Fade(line,1,260);}
                else{line.RenderTransform=Transform.Identity;line.Opacity=1;}
            }
            else{line.RenderTransform=Transform.Identity;line.Opacity=1;}
        }
        if(style=="Karaoke" && now>=0)
        {
            double end=now+1<lines.Length?lines[now+1].At:fixture?.Duration??position.duration;double progress=Math.Clamp((at-lines[now].At)/Math.Max(.1,end-lines[now].At),0,1);
            bool animate=Motion.Enabled && !settings.ReduceMotion;
            var target=new Rect(0,0,Math.Max(0,line.ActualWidth*(!animate?1:progress)),Math.Max(0,line.ActualHeight));var sung=Rect.Empty;
            // A source with word times fills word by word. Without them the line fills evenly; word times are never made up.
            if(animate && lines[now].Cues.Length>0 && highlight.IsVisible)
            {
                if(!highlight.IsArrangeValid)highlight.UpdateLayout();
                if(WordClip(highlight,activeText,LyricCue.CharacterAt(lines[now],at,end)) is {} word)(target,sung)=word;
            }
            sungRows.Rect=sung;
            if(!change && sweepTarget==target && sweepMotion==animate)return true;
            var before=sweep.Rect;sweepTarget=target;sweepMotion=animate;
            sweep.BeginAnimation(RectangleGeometry.RectProperty,null);sweep.Rect=target;
            if(!change && animate && target.Y==before.Y && target.Width>before.Width && target.Width-before.Width<line.ActualWidth*.2)
            {
                var animation=new RectAnimation(before,target,TimeSpan.FromMilliseconds(100)){FillBehavior=FillBehavior.Stop};Timeline.SetDesiredFrameRate(animation,Motion.FrameLimit);sweep.BeginAnimation(RectangleGeometry.RectProperty,animation);
            }
        }
        return true;
    }
    // The lit part of the row being sung and the rows above it, in the coordinates of the text block.
    // WPF measures the characters itself, so proportional letters, kerning and wrapping are right.
    internal static (Rect Row,Rect Sung)? WordClip(TextBlock block,Run run,double offset)
    {
        if(run.Text.Length==0)return null;
        int at=Math.Clamp((int)offset,0,run.Text.Length-1);
        var left=run.ContentStart.GetPositionAtOffset(at,LogicalDirection.Forward);var right=run.ContentStart.GetPositionAtOffset(at+1,LogicalDirection.Backward);
        if(left==null || right==null || !left.HasValidLayout || !right.HasValidLayout)return null;
        Rect start=left.GetCharacterRect(LogicalDirection.Forward),end=right.GetCharacterRect(LogicalDirection.Backward);
        if(start.IsEmpty || end.IsEmpty)return null;
        double width=block.ActualWidth,top=Math.Max(0,start.Top),x=Math.Clamp(start.Left+(end.Left-start.Left)*Math.Clamp(offset-at,0,1),0,width);
        // Right-to-left scripts fill from the right edge.
        return (end.Left<start.Left?new Rect(x,top,width-x,start.Height):new Rect(0,top,x,start.Height),new Rect(0,0,width,top));
    }
}

internal static class LyricsFiles
{
    internal static string Import(App app,Window? owner)
    {
        if(!LyricTiming.CanUse(app.Media))return "Select a music session with track details and a playback timeline first.";
        var dialog=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Timed lyrics for the current track"),Filter="Timed lyrics (*.lrc)|*.lrc"};if(dialog.ShowDialog(owner)!=true)return "No file chosen.";
        try
        {
            if(new System.IO.FileInfo(dialog.FileName).Length>512*1024)return "Choose an LRC file under 512 KB.";
            app.Lyrics.Import(app.Media.Title,app.Media.Artist,app.Media.Timeline().duration,System.IO.File.ReadAllText(dialog.FileName));app.Settings.LyricsEnabled=true;app.ChangeSettings();return "Local timed lyrics loaded for this session.";
        }
        catch(System.IO.InvalidDataException ex){return ex.Message;}
        catch(Exception ex) when(ex is System.IO.IOException or UnauthorizedAccessException or System.Text.RegularExpressions.RegexMatchTimeoutException){return "Could not load this timed lyric file.";}
    }
}

public sealed partial class OverlayWindow
{
    private LyricsView? mediaLyrics;
    private Button? lyricsButton;
    private void ToggleLyrics(){app.Settings.LyricsEnabled=!app.Settings.LyricsEnabled;app.ChangeSettings();}
    // Keep probing while the lyrics view itself is collapsed.
    private readonly object lyricsProbe=new();
    private bool lyricsProbing;
    private void ProbeLyrics(bool wanted,bool compatible)
    {
        if(!wanted){StopLyricsProbe();return;}
        if(!lyricsProbing){lyricsProbing=true;app.Lyrics.Acquire(lyricsProbe);app.Lyrics.Changed+=LyricsProbeChanged;}
        app.Lyrics.UseSavedSource(app.Settings.LyricsSource);app.Lyrics.SetTextMode(app.Settings.LyricsTextMode);_=app.Lyrics.Load(app.Media.Title,app.Media.Artist,app.Media.Timeline().duration,true,compatible,app.Media.Selected?.SourceAppUserModelId);
    }
    private void StopLyricsProbe(){if(!lyricsProbing)return;lyricsProbing=false;app.Lyrics.Changed-=LyricsProbeChanged;app.Lyrics.Release(lyricsProbe);}
    private void LyricsProbeChanged()
    {
        if(!Dispatcher.CheckAccess()){_=Dispatcher.BeginInvoke(new Action(LyricsProbeChanged));return;}
        if(lyricsProbing)SyncLyrics(false);
    }
    private void SyncLyrics()=>SyncLyrics(true);
    private void ShowLyricsEmpty(bool empty,bool compatible,LyricResult result)
    {
        if(lyricsEmpty==null || lyricsEmptyDetail==null || lyricsEmptyDots==null)return;
        lyricsEmpty.Visibility=empty?Visibility.Visible:Visibility.Collapsed;
        string status=result.Status;bool searching=app.Settings.LyricsEnabled && compatible && result.State is LyricState.Searching or LyricState.Off;
        lyricsEmptyDetail.Text=Localization.Text(!app.Settings.LyricsEnabled?"Lyrics search is off":!compatible?"This player doesn't share its position":searching?"Looking for timed lyrics…":result.State==LyricState.Failed?"Couldn't load lyrics. Check the connection and retry.":status=="Instrumental track"?status:"Couldn't find lyrics for this song. Try another source.");
        lyricsEmptyDots.Visibility=searching?Visibility.Visible:Visibility.Collapsed;
    }
    private void SyncLyrics(bool load)
    {
        bool compatible=LyricTiming.CanUse(app.Media);
        bool changed=false;
        bool wanted=mediaLyrics!=null && expanded && app.Settings.LyricsEnabled && compatible;
        if(load)ProbeLyrics(wanted,compatible);
        if(mediaLyrics!=null){var result=app.Lyrics.Current(app.Media);var visible=wanted && result.State==LyricState.Found?Visibility.Visible:Visibility.Collapsed;changed=mediaLyrics.Visibility!=visible;mediaLyrics.Visibility=visible;ShowLyricsEmpty(visible!=Visibility.Visible,compatible,result);}
        if(lyricsButton!=null){lyricsButton.Visibility=compatible?Visibility.Visible:Visibility.Collapsed;lyricsButton.Background=UI.Brush(app.Settings.LyricsEnabled?"#1FFFFFFF":"#0FFFFFFF");lyricsButton.ToolTip=app.Settings.LyricsEnabled?Localization.Text("Hide lyrics"):Localization.Text("Show synced lyrics · looks up track details with LRCLIB");System.Windows.Automation.AutomationProperties.SetItemStatus(lyricsButton,app.Settings.LyricsEnabled?"On":"Off");}
        if(changed && mediaLyricsLayout?.IsLoaded==true)ResizeToolPanel();
    }
}

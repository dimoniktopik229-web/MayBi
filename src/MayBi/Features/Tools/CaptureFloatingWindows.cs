using System;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MayBi;

internal static class ScreenSnapshot
{
    internal static BitmapSource Capture(System.Drawing.Rectangle area)
    {
        CaptureOcrService.ValidateArea(area);
        using var bitmap = new System.Drawing.Bitmap(area.Width, area.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var graphics = System.Drawing.Graphics.FromImage(bitmap)) graphics.CopyFromScreen(area.Location, System.Drawing.Point.Empty, area.Size, System.Drawing.CopyPixelOperation.SourceCopy);
        using var memory = new MemoryStream(); bitmap.Save(memory, ImageFormat.Png); memory.Position = 0;
        var image = new BitmapImage(); image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.StreamSource = memory; image.EndInit(); return DisplayThumbnail.Detach(image);
    }
}

internal sealed class PinnedSnapshotWindow : StableWindow
{
    internal static double FitZoom(int width,int height,double viewportWidth,double viewportHeight)
        => Math.Clamp(Math.Min(viewportWidth / Math.Max(1,width), viewportHeight / Math.Max(1,height)), .01, 1);
    internal PinnedSnapshotWindow(BitmapSource snapshot)
    {
        Title = Localization.Text("Pinned screen snapshot"); Width = Math.Clamp(snapshot.PixelWidth + 32, 320, 900); Height = Math.Clamp(snapshot.PixelHeight + 150, 250, 750);
        MinWidth = 280; MinHeight = 220; Topmost = true; ShowInTaskbar = true; Background = UI.Brush("#171A20");
        var root = new DockPanel { Margin = new(10) }; var controls = new StackPanel(); DockPanel.SetDock(controls, Dock.Bottom); root.Children.Add(controls);
        var buttons = new WrapPanel(); controls.Children.Add(buttons);
        var pin = new CheckBox { Content = Localization.Text("Keep on top"), IsChecked = true, Margin = new(4) }; pin.Click += (_, _) => Topmost = pin.IsChecked == true; buttons.Children.Add(pin);
        var status = UI.Text("", 11, UI.Muted);
        buttons.Children.Add(UI.CaptionButton("Copy snapshot", () => { try { Clipboard.SetImage(snapshot); status.Text = Localization.Text("Snapshot copied."); } catch (Exception) { status.Text = Localization.Text("Clipboard unavailable. Try again."); } }));
        buttons.Children.Add(UI.CaptionButton("Close snapshot", Close));
        var image = new System.Windows.Controls.Image { Source = snapshot, Width = snapshot.PixelWidth, Height = snapshot.PixelHeight, Stretch = Stretch.Uniform };
        controls.Children.Add(UI.Caption("Snapshot zoom", 11, UI.Muted));
        var zoom = new Slider { Minimum = .01, Maximum = 3, Value = FitZoom(snapshot.PixelWidth,snapshot.PixelHeight,Width-32,Height-150), Margin = new(4) }; UI.LocalizedName(zoom, "Snapshot zoom");
        void Zoom() { image.Width = snapshot.PixelWidth * zoom.Value; image.Height = snapshot.PixelHeight * zoom.Value; }
        zoom.ValueChanged += (_, _) => Zoom(); Zoom(); controls.Children.Add(zoom);
        controls.Children.Add(UI.Caption("Snapshot opacity", 11, UI.Muted));
        var opacity = new Slider { Minimum = .3, Maximum = 1, Value = 1, Margin = new(4) }; UI.LocalizedName(opacity, "Snapshot opacity"); opacity.ValueChanged += (_, _) => Opacity = opacity.Value; controls.Children.Add(opacity); controls.Children.Add(status);
        var scroll = new ScrollViewer { Content = image, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        void Fit() { if(scroll.ActualWidth>0&&scroll.ActualHeight>0)zoom.Value=FitZoom(snapshot.PixelWidth,snapshot.PixelHeight,Math.Max(1,scroll.ActualWidth-2),Math.Max(1,scroll.ActualHeight-2)); }
        buttons.Children.Add(UI.CaptionButton("Fit",Fit));
        root.Children.Add(scroll); Content = root;
        bool fitted=false; scroll.Loaded+=(_,_)=>{if(fitted)return;fitted=true;Fit();};
        Closed += (_, _) => { image.Source = null; Content = null; };
    }
}

internal sealed class LocalMiniPlayerWindow : StableWindow
{
    internal static bool IsLocalFile(string path) => Path.IsPathFullyQualified(path) && !path.StartsWith("\\\\", StringComparison.Ordinal) && !path.StartsWith("//", StringComparison.Ordinal) && File.Exists(path);
    internal static TimeSpan SeekPosition(double seconds, TimeSpan duration) => TimeSpan.FromSeconds(Math.Clamp(double.IsFinite(seconds)?seconds:0,0,Math.Max(0,duration.TotalSeconds)));
    internal static string PositionText(TimeSpan position) => $"{(long)position.TotalHours:00}:{position.Minutes:00}:{position.Seconds:00}";
    private static string MarkerText(TimeSpan position)=>PositionText(position)+Localization.DisplayCulture.NumberFormat.NumberDecimalSeparator+position.Milliseconds.ToString("000",Localization.DisplayCulture);
    internal static bool IsRepeatRange(TimeSpan a,TimeSpan b,TimeSpan duration)
        => a>=TimeSpan.Zero&&b<=duration&&b-a>=TimeSpan.FromMilliseconds(300);
    internal LocalMiniPlayerWindow(string path, Settings? preferences = null)
    {
        if (!IsLocalFile(path)) throw new ArgumentException(Localization.Text("Choose a local media file."));
        string fileName=Path.GetFileName(path);
        bool autoPlay = preferences?.LocalMediaAutoPlay ?? true;
        bool onTop = preferences?.LocalMediaKeepOnTop ?? false;
        Title = Localization.Text("MayBi media player") + " · " + fileName; Width = 650; Height = 460; MinWidth = 325; MinHeight = 290; Topmost = onTop; ShowInTaskbar = true; Background = UI.Brush("#101115");
        var root = new DockPanel();
        var controls=new StackPanel();
        var controlShell=new Border{Padding=new(12,9,12,10),Background=UI.Brush("#232322"),BorderBrush=UI.Brush("#41413d"),BorderThickness=new(0,1,0,0),Child=controls};
        DockPanel.SetDock(controlShell,Dock.Bottom);root.Children.Add(controlShell);
        var disclosure=new LocalMediaDisclosure(root,controlShell,preferences?.LocalMediaStartExpanded??false);
        var video = new MediaElement { Focusable=true, LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual, Stretch = Stretch.Uniform, ScrubbingEnabled = true };
        var title=UI.Text(fileName,15,Brushes.White);title.TextTrimming=TextTrimming.CharacterEllipsis;title.TextWrapping=TextWrapping.NoWrap;title.ToolTip=fileName;controls.Children.Add(title);
        var status = UI.Text(Localization.Text("Opening media…"), 11, UI.Brush("#C4CAD4")); controls.Children.Add(status);
        bool dragging = false, ended = false, updatingSlider = false, ready = false, closed = false, started = false, failed = false, playing = false;
        bool fullscreen = false;
        var windowedStyle = WindowStyle;
        var windowedResize = ResizeMode;
        var windowedState = WindowState;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        TimeSpan? repeatStart=null,repeatEnd=null;
        var seek = new Slider { Minimum = 0, Maximum = 1, IsEnabled = false, IsMoveToPointEnabled = true, Margin = new(2) }; UI.LocalizedName(seek, "Playback position"); controls.Children.Add(seek);
        void CommitSeek()
        {
            if (!ready || closed || !video.NaturalDuration.HasTimeSpan) return;
            var duration=video.NaturalDuration.TimeSpan; var next=SeekPosition(seek.Value,duration);
            video.Position=next; ended=next>=duration;
            status.Text=PositionText(next)+" / "+PositionText(duration);
        }
        // Thumb drag completion also fires for canceled drags (mouse capture loss).
        // Track clicks, keyboard navigation and accessibility changes use ValueChanged.
        seek.AddHandler(Thumb.DragStartedEvent,new DragStartedEventHandler((_,_)=>dragging=true));
        seek.AddHandler(Thumb.DragCompletedEvent,new DragCompletedEventHandler((_,e)=>{dragging=false;if(e.Canceled)UpdatePosition();else CommitSeek();}));
        seek.ValueChanged+=(_,_)=>{if(!updatingSlider&&!dragging)CommitSeek();};
        var buttons = new WrapPanel(); controls.Children.Add(buttons);
        void Play()
        {
            if(!ready||closed)return;
            if(ended){video.Position=repeatEnd.HasValue?repeatStart.GetValueOrDefault():TimeSpan.Zero;ended=false;}
            playing=true;video.Play();timer.Start();
        }
        void Pause(){if(ready&&!closed){playing=false;video.Pause();timer.Stop();UpdatePosition();}}
        void Stop()
        {
            if(!ready||closed)return;
            playing=false;ended=false;dragging=false;video.Stop();video.Position=TimeSpan.Zero;timer.Stop();
            // The decoder can report the old sample until its async stop is processed.
            UpdatePosition(reset:true);
        }
        void SeekBy(int seconds)
        {
            if(!seek.IsEnabled||closed)return;
            double next=SeekPosition(video.Position.TotalSeconds+seconds,video.NaturalDuration.TimeSpan).TotalSeconds;
            if(seek.Value==next)CommitSeek();else seek.Value=next;
        }
        var play = UI.CaptionButton("Play",Play);
        var pause = UI.CaptionButton("Pause",Pause);
        var stop = UI.CaptionButton("Stop",Stop);
        var back = UI.CaptionButton("Back 5 seconds",()=>SeekBy(-5));
        var forward = UI.CaptionButton("Forward 5 seconds",()=>SeekBy(5));
        back.Content="−5";back.ToolTip=Localization.Text("Back 5 seconds");
        forward.Content="+5";forward.ToolTip=Localization.Text("Forward 5 seconds");
        buttons.Children.Add(back);buttons.Children.Add(play);buttons.Children.Add(pause);buttons.Children.Add(stop);buttons.Children.Add(forward);
        var speed=new ComboBox{MinWidth=63,Margin=new(6,3,4,3)}; UI.LocalizedName(speed,"Playback speed");speed.ToolTip=Localization.Text("Playback speed");
        double[] speeds=[.5,.75,1,1.25,1.5,2];
        foreach(double rate in speeds)speed.Items.Add(rate.ToString("0.##",Localization.DisplayCulture)+"×");
        speed.SelectedIndex=2;speed.SelectionChanged+=(_,_)=>{if(speed.SelectedIndex>=0)video.SpeedRatio=speeds[speed.SelectedIndex];};buttons.Children.Add(speed);
        var mute=new CheckBox{Content=Localization.Text("Mute"),Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new(6)};
        mute.Click+=(_,_)=>video.IsMuted=mute.IsChecked==true;buttons.Children.Add(mute);
        var volume = new Slider { Minimum = 0, Maximum = 1, Value = .5, Width = 88, VerticalAlignment=VerticalAlignment.Center, Margin = new(6) }; UI.LocalizedName(volume, "Playback volume"); volume.ValueChanged += (_, _) => video.Volume = volume.Value; video.Volume = .5; buttons.Children.Add(volume);
        var loopRow=new WrapPanel{Margin=new(0,3,0,2)};controls.Children.Add(loopRow);
        var loopStatus=UI.Text(Localization.Text("Repeat off"),11,UI.Brush("#C4CAD4"));loopStatus.Margin=new(6,0,0,0);loopStatus.VerticalAlignment=VerticalAlignment.Center;
        var setA=UI.CaptionButton("Set A",()=>
        {
            if(!ready||!video.NaturalDuration.HasTimeSpan)return;
            repeatStart=SeekPosition(video.Position.TotalSeconds,video.NaturalDuration.TimeSpan);repeatEnd=null;
            loopStatus.Text=Localization.Format("From {0} · set B",MarkerText(repeatStart.Value));
        });
        var setB=UI.CaptionButton("Set B",()=>
        {
            if(!ready||repeatStart is not TimeSpan a||!video.NaturalDuration.HasTimeSpan){loopStatus.Text=Localization.Text("Set A first.");return;}
            TimeSpan duration=video.NaturalDuration.TimeSpan;
            TimeSpan b=SeekPosition(video.Position.TotalSeconds,duration);
            if(!IsRepeatRange(a,b,duration)){loopStatus.Text=Localization.Text("Set B at least 0.3 seconds after A.");return;}
            repeatEnd=b;video.Position=a;ended=false;
            loopStatus.Text=Localization.Format("Repeat {0} – {1}",MarkerText(a),MarkerText(b));
        });
        var clear=UI.CaptionButton("Clear A–B",()=>{repeatStart=repeatEnd=null;loopStatus.Text=Localization.Text("Repeat off");});
        loopRow.Children.Add(setA);loopRow.Children.Add(setB);loopRow.Children.Add(clear);loopRow.Children.Add(loopStatus);
        void SetControls(bool enabled)
        {
            play.IsEnabled=pause.IsEnabled=stop.IsEnabled=speed.IsEnabled=enabled;
            seek.IsEnabled=enabled&&video.NaturalDuration.HasTimeSpan&&video.NaturalDuration.TimeSpan>TimeSpan.Zero;
            back.IsEnabled=forward.IsEnabled=seek.IsEnabled;
            setA.IsEnabled=setB.IsEnabled=clear.IsEnabled=seek.IsEnabled;
        }
        SetControls(false);
        var bookmarks=RecordingBookmarks.Read(path);if(bookmarks.Length>0)
        {
            var markerList=new ComboBox{ItemsSource=Array.ConvertAll(bookmarks,mark=>PositionText(mark.Position)+" · "+mark.Label),SelectedIndex=-1};UI.LocalizedName(markerList,"Recording bookmarks");
            markerList.SelectionChanged+=(_,_)=>{if(ready&&markerList.SelectedIndex>=0){seek.Value=bookmarks[markerList.SelectedIndex].Position.TotalSeconds;CommitSeek();}};controls.Children.Add(markerList);
        }
        var options=new WrapPanel();controls.Children.Add(options);
        var pin = new CheckBox { Content = Localization.Text("Keep on top"), IsChecked = onTop, Foreground = Brushes.White, Margin = new(6) }; pin.Click += (_, _) => Topmost = pin.IsChecked == true; options.Children.Add(pin);
        var autoHide=new CheckBox{Content=Localization.Text("Auto-hide video controls"),Foreground=Brushes.White,Margin=new(6)};options.Children.Add(autoHide);
        bool keyboardNavigation=false;PreviewKeyDown+=(_,_)=>keyboardNavigation=true;PreviewMouseDown+=(_,_)=>keyboardNavigation=false;
        var hideTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
        void Reveal(){hideTimer.Stop();if(disclosure.Expanded)disclosure.SetToolsVisible(true);}
        void ScheduleHide(){hideTimer.Stop();if(disclosure.Expanded&&autoHide.IsChecked==true&&!controls.IsKeyboardFocusWithin)hideTimer.Start();}
        Button? screenButton=null;
        void ToggleFullscreen()
        {
            if(!fullscreen&&(!ready||video.NaturalVideoWidth==0))return;
            if(fullscreen)
            {
                WindowState=WindowState.Normal;
                WindowStyle=windowedStyle;
                ResizeMode=windowedResize;
                WindowState=windowedState;
            }
            else
            {
                windowedStyle=WindowStyle;windowedResize=ResizeMode;windowedState=WindowState;
                WindowState=WindowState.Normal;
                WindowStyle=WindowStyle.None;
                ResizeMode=ResizeMode.NoResize;
                WindowState=WindowState.Maximized;
            }
            fullscreen=!fullscreen;
            string label=fullscreen?"Exit fullscreen":"Fullscreen";
            if(screenButton!=null){screenButton.Content=Localization.Text(label);UI.LocalizedName(screenButton,label);}
            video.Focus();Reveal();ScheduleHide();
        }
        screenButton=UI.CaptionButton("Fullscreen",ToggleFullscreen);
        screenButton.IsEnabled=false;options.Children.Add(screenButton);
        hideTimer.Tick+=(_,_)=>{hideTimer.Stop();if(autoHide.IsChecked==true&&!controlShell.IsMouseOver&&!controls.IsKeyboardFocusWithin)disclosure.SetToolsVisible(false);};
        video.MouseDown+=(_,_)=>{video.Focus();Reveal();ScheduleHide();};
        video.MouseLeftButtonDown+=(_,e)=>{if(e.ClickCount==2){ToggleFullscreen();e.Handled=true;}};
        video.MouseMove+=(_,_)=>{Reveal();ScheduleHide();};controls.MouseEnter+=(_,_)=>Reveal();controls.MouseLeave+=(_,_)=>{if(!keyboardNavigation&&controls.IsKeyboardFocusWithin)video.Focus();ScheduleHide();};autoHide.Click+=(_,_)=>{Reveal();ScheduleHide();};MouseLeave+=(_,_)=>ScheduleHide();MouseEnter+=(_,_)=>Reveal();
        options.Children.Add(UI.CaptionButton("Close player",Close));
        var media=new Grid{Background=UI.Brush("#15161B")};media.Children.Add(video);
        var audio=new StackPanel{IsHitTestVisible=false,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Visibility=Visibility.Collapsed,Margin=new(16)};
        var audioIcon=Icons.Create("music",34,UI.Brush("#A9B8CC"));audioIcon.Margin=new(0,0,0,10);audio.Children.Add(audioIcon);
        var audioLabel=UI.Caption("Audio playback",13,UI.Brush("#D4D9E2"));audio.Children.Add(audioLabel);media.Children.Add(audio);
        video.IsVisibleChanged+=(_,_)=>{if(!video.IsVisible)hideTimer.Stop();};
        root.Children.Add(media);Content=root;
        PreviewKeyDown+=(_,e)=>
        {
            if(e.Key==Key.T&&Keyboard.Modifiers==ModifierKeys.Control)
            {disclosure.SetExpanded(!disclosure.Expanded);e.Handled=true;return;}
            if(Keyboard.Modifiers!=ModifierKeys.None)return;
            if((e.Key==Key.Escape&&fullscreen)||(e.Key==Key.F&&screenButton.IsEnabled))
            {ToggleFullscreen();e.Handled=true;}
        };
        video.PreviewKeyDown+=(_,e)=>
        {
            if(!ready||Keyboard.Modifiers!=ModifierKeys.None)return;
            Reveal();
            if(e.Key==Key.Space){if(playing)Pause();else Play();}
            else if(e.Key==Key.Left&&seek.IsEnabled)SeekBy(-5);
            else if(e.Key==Key.Right&&seek.IsEnabled)SeekBy(5);
            else return;
            e.Handled=true;
        };
        void UpdatePosition(bool reset=false)
        {
            if(!ready||closed||dragging||!video.NaturalDuration.HasTimeSpan)return;
            TimeSpan position=reset?TimeSpan.Zero:video.Position;
            if(playing&&repeatEnd is TimeSpan b&&position>=b){video.Position=repeatStart.GetValueOrDefault();position=video.Position;}
            updatingSlider=true;
            try
            {
                seek.Value=SeekPosition(position.TotalSeconds,video.NaturalDuration.TimeSpan).TotalSeconds;
                string text=PositionText(TimeSpan.FromSeconds(seek.Value))+"  /  "+PositionText(video.NaturalDuration.TimeSpan);
                if(status.Text!=text)status.Text=text;
            }
            finally{updatingSlider=false;}
        }
        timer.Tick += (_, _) =>
        {
            UpdatePosition();
            var interval=TimeSpan.FromMilliseconds(playing&&repeatEnd.HasValue?80:250);
            if(timer.Interval!=interval)timer.Interval=interval;
        };
        video.MediaOpened += (_, _) =>
        {
            if(closed||failed)return;ready=true;
            if (video.NaturalDuration.HasTimeSpan) { updatingSlider=true;seek.Maximum=Math.Max(0,video.NaturalDuration.TimeSpan.TotalSeconds);updatingSlider=false; }
            audio.Visibility=video.NaturalVideoWidth==0&&video.NaturalVideoHeight==0?Visibility.Visible:Visibility.Collapsed;
            screenButton.IsEnabled=video.NaturalVideoWidth>0;
            SetControls(true);status.Text=Localization.Text("Media ready.");
            if(autoPlay){playing=true;UpdatePosition();timer.Start();}
            else
            {
                video.Pause();video.Position=TimeSpan.Zero;video.IsMuted=mute.IsChecked==true;
                UpdatePosition(reset:true);
            }
        };
        video.MediaFailed += (_, _) => { if(closed||failed)return;failed=true;ready=playing=dragging=false;timer.Stop();SetControls(false);if(fullscreen)ToggleFullscreen();screenButton.IsEnabled=false;status.Text=Localization.Text("Windows could not play this media file. The file or codec may be unsupported.");video.Close();video.Source=null; };
        video.MediaEnded += (_, _) =>
        {
            if(!ready||closed)return;
            if(playing&&repeatEnd.HasValue){video.Position=repeatStart.GetValueOrDefault();video.Play();return;}
            Pause();ended=true;UpdatePosition();
        };
        Loaded += (_, _) => { if(started||closed)return;started=true;if(!autoPlay)video.IsMuted=true;video.Source = new Uri(Path.GetFullPath(path), UriKind.Absolute); video.Play(); };
        Closed += (_, _) => { closed=true;ready=false;hideTimer.Stop();timer.Stop();video.Close();video.Source=null;Content=null; };
    }
}

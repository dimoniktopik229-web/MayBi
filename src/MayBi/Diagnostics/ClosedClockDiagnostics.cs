using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Issue #3: renders the real closed dock for each clock position, idle and with music, at 400 and 600 px.
internal static class ClosedClockDiagnostics
{
    // The opened player and the mini player on black, on the colours of the cover and on the cover itself.
    private static async Task PlayerBackgrounds(App app,OverlayWindow island,Action<string> capture,Action<string,bool> check)
    {
        var s=app.Settings;s.CompactLayout=true;s.HoverPeek=true;foreach(var widget in s.Widgets)if(widget.Id=="media")widget.Enabled=true;
        var artwork=typeof(MediaService).GetProperty(nameof(MediaService.Artwork))!;var before=artwork.GetValue(app.Media);
        ImageSource Cover(string sky,string glow,string water)
        {
            var picture=new DrawingGroup();
            using(var draw=picture.Open())
            {
                draw.DrawRectangle(new LinearGradientBrush(((SolidColorBrush)UI.Brush(sky)).Color,((SolidColorBrush)UI.Brush(glow)).Color,90),null,new Rect(0,0,80,44));
                draw.DrawRectangle(new LinearGradientBrush(((SolidColorBrush)UI.Brush(glow)).Color,((SolidColorBrush)UI.Brush(water)).Color,90),null,new Rect(0,44,80,36));
                draw.DrawRectangle(UI.Brush("#101418"),null,new Rect(0,41,80,5));
            }
            picture.Freeze();var image=new DrawingImage(picture);image.Freeze();return image;
        }
        var surface=(IslandSurface)typeof(OverlayWindow).GetField("surface",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(island)!;
        foreach(var (name,cover) in new[]{("sunset",Cover("#0E86A8","#F0784A","#0B3E52")),("snow",Cover("#FFFFFF","#F4F6FA","#DCE6F0"))})
        foreach(string look in new[]{"black","colors","cover"})
        {
            artwork.SetValue(app.Media,cover);s.AlbumAccent=look=="colors";s.AlbumCoverBackdrop=look=="cover";app.ChangeSettings();
            island.Collapse();await Task.Delay(300);check("The closed island has no cover behind it: "+name+"/"+look,surface.AlbumCover==null);
            island.PreviewActivity();await Task.Delay(900);app.PublishUpdate(RuntimeChange.All);await Task.Delay(300);
            check("The mini player background follows the choice: "+name+"/"+look+" ("+island.PeekPage+")",island.PeekPage=="media"&&(surface.AlbumCover!=null)==(look=="cover"));
            capture($"player-mini-{name}-{look}");
            island.Reveal(false);island.SelectPage("media",false);await Task.Delay(900);app.PublishUpdate(RuntimeChange.All);await Task.Delay(300);
            check("The opened player background follows the choice: "+name+"/"+look,island.ActivePage=="media"&&(surface.AlbumCover!=null)==(look=="cover"));
            capture($"player-open-{name}-{look}");
            island.SelectPage("focus",false);await Task.Delay(400);check("Other pages keep their background: "+name+"/"+look,surface.AlbumCover==null);
        }
        s.AlbumAccent=s.AlbumCoverBackdrop=false;artwork.SetValue(app.Media,before);app.ChangeSettings();island.Collapse();await Task.Delay(300);
    }
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        T Field<T>(string name)=>(T)typeof(OverlayWindow).GetField(name,flags)!.GetValue(island)!;
        void Capture(string name)
        {
            island.UpdateLayout();var full=new RenderTargetBitmap((int)Math.Ceiling(island.ActualWidth),(int)Math.Ceiling(island.ActualHeight),96,96,PixelFormats.Pbgra32);full.Render(island);
            int width=(int)Math.Ceiling(island.PaintedWidth),height=(int)Math.Ceiling(island.PaintedHeight);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(new CroppedBitmap(full,new Int32Rect(Math.Max(0,(full.PixelWidth-width)/2),0,Math.Min(width,full.PixelWidth),Math.Min(height,full.PixelHeight)))));
            using var file=File.Create(Path.Combine(directory,name+".png"));png.Save(file);
        }
        app.Media.Dispose();app.Media.DiagnosticFixture=true;app.Media.DiagnosticPlayback(true);app.Audio.DiagnosticPeak=()=>0;
        var s=app.Settings;s.HideMaximized=s.HideFullscreen=s.AlwaysTucked=false;s.SmartActivities=false;s.Preset="Mac";s.Top=0;s.Height=36;s.ReduceMotion=true;s.LiveActivity=true;s.Clock24Hour=true;s.ShowDate=true;s.ClosedMediaIcon="Waveform";
        var clock=Field<TextBlock>("compactClock");var date=Field<TextBlock>("idleDate");var wave=Field<FrameworkElement>("closedTitleWave");var activity=Field<FrameworkElement>("activity");
        Rect Bounds(FrameworkElement element)=>element.TransformToAncestor(island).TransformBounds(new Rect(element.RenderSize));
        foreach(double width in new[]{400d,600d})
        foreach(string position in Settings.ClosedClockPositions)
        foreach(bool music in new[]{false,true})
        {
            s.Width=width;s.ClosedClockPosition=position;s.ClosedMediaContent=music?"Waveform":"None";app.ChangeSettings();island.Collapse();
            for(int i=0;i<3;i++){await Task.Delay(120);app.PublishUpdate(RuntimeChange.All);island.UpdateLayout();}
            string name=$"{position}/{(music?"music":"idle")}/{width}";var c=Bounds(clock);double dock=island.ActualWidth/2;
            check("Closed dock keeps its configured width "+name,Math.Abs(island.PaintedWidth-width)<1);
            check("Closed clock is visible "+name,clock.IsVisible && c.Width>10);
            var slot=ClosedClockLayout.Slot(position,!music);
            if(slot==ClosedClockSlot.Center)check($"Centered clock sits on the dock center {name} (clock {c.Left+c.Width/2:0.0}, dock {dock:0.0})",Math.Abs(c.Left+c.Width/2-dock)<1);
            else if(slot==ClosedClockSlot.Leading)check("Left clock sits left of center "+name,c.Right<dock-20);
            else check("Right clock sits right of center "+name,c.Left>dock+20);
            if(!music && date.IsVisible){var d=Bounds(date);check("Idle date never overlaps the clock "+name,d.Right<=c.Left+.5 || d.Left>=c.Right-.5);}
            if(music)
            {
                if(wave.IsVisible){var w=Bounds(wave);check("Waveform keeps clear of the clock "+name,w.Right<=c.Left+.5 || w.Left>=c.Right-.5);}
                if(activity.IsVisible && activity.ActualWidth>0){var a=Bounds(activity);check("Activity icon keeps clear of the clock "+name,a.Right<=c.Left+.5 || a.Left>=c.Right-.5);}
            }
            Capture($"closed-clock-{position.ToLowerInvariant()}-{(music?"music":"idle")}-{width:0}");
        }
        // The weather on the ordinary narrow island and on the wide one, for every clock position.
        s.ClosedMediaContent="None";s.WeatherOnClosed=true;s.WeatherLatitude=38.56;s.WeatherLongitude=68.78;
        typeof(WeatherService).GetProperty("Cached",flags)!.SetValue(app.Weather,new WeatherSnapshot{Key=WeatherService.Key(s),Updated=DateTimeOffset.UtcNow,Temperature=22,Code=2,Day=true});
        foreach(double width in new[]{228d,400d})
        foreach(string position in Settings.ClosedClockPositions)
        {
            s.Width=width;s.ClosedClockPosition=position;app.ChangeSettings();island.Collapse();
            for(int i=0;i<3;i++){await Task.Delay(120);app.PublishUpdate(RuntimeChange.All);island.UpdateLayout();}
            string name=position+"/"+width;var c=Bounds(clock);
            check("The weather is on the closed island "+name,date.IsVisible);
            if(date.IsVisible)
            {
                var d=Bounds(date);check("The weather keeps clear of the clock "+name,d.Right<=c.Left+.5 || d.Left>=c.Right-.5);
                date.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));check($"The weather is not cut {name} ({date.DesiredSize.Width-date.Margin.Right:0.0} of {d.Width:0.0})",date.DesiredSize.Width-date.Margin.Right<=d.Width+.5);
                var head=Field<Border>("assistantHeaderSpace");if(head.IsVisible)check("The weather keeps clear of the character "+name,d.Right<=Bounds(head).Left+.5);
            }
            Capture($"closed-weather-{position.ToLowerInvariant()}-{width:0}");
            var sample=new IslandProfilePreview(s,false).Closed(width,s.Height,s.PanelWidth,true,(w,h,on)=>throw new InvalidOperationException());
            sample.Measure(new(width,s.Height));sample.Arrange(new(0,0,width,s.Height));sample.UpdateLayout();
            var bmp=new RenderTargetBitmap((int)width,(int)Math.Ceiling(s.Height),96,96,PixelFormats.Pbgra32);bmp.Render(sample);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));using(var file=File.Create(Path.Combine(directory,$"closed-weather-settings-{position.ToLowerInvariant()}-{width:0}.png")))encoder.Save(file);
        }
        s.WeatherOnClosed=false;
        // Quiet hours: a moon and their end in the place of the clock, and the clock again when music plays or they are off.
        var quiet=Field<StackPanel>("quietMark");int hour=DateTime.Now.Hour,end=hour is >=1 and <14?20:10;string ends=end+":00";
        async Task Settle(){app.ChangeSettings();island.Collapse();for(int i=0;i<3;i++){await Task.Delay(120);app.PublishUpdate(RuntimeChange.All);island.UpdateLayout();}}
        s.QuietHours=true;s.QuietStart=hour;s.QuietEnd=end;
        foreach(double width in new[]{228d,400d})
        foreach(string position in Settings.ClosedClockPositions)
        {
            s.Width=width;s.ClosedClockPosition=position;await Settle();string name=position+"/"+width;
            check("Quiet hours stand in the place of the clock "+name,quiet.IsVisible&&!clock.IsVisible&&!date.IsVisible);
            check("Quiet hours name their end "+name,quiet.Children.Count==2&&((TextBlock)quiet.Children[1]).Text.EndsWith(ends,StringComparison.Ordinal));
            if(quiet.IsVisible)
            {
                var q=Bounds(quiet);double full=((FrameworkElement)quiet.Children[0]).ActualWidth+8+((TextBlock)quiet.Children[1]).ActualWidth;
                check($"Quiet hours are not cut {name} ({full:0.0} of {q.Width:0.0})",full<=q.Width+.5&&q.Left>=dockLeft(width)&&q.Right<=island.ActualWidth/2+width/2);
                var head=Field<Border>("assistantHeaderSpace");if(head.IsVisible)check("Quiet hours keep clear of the character "+name,q.Right<=Bounds(head).Left+.5);
            }
            Capture($"closed-quiet-{position.ToLowerInvariant()}-{width:0}");
        }
        double dockLeft(double width)=>island.ActualWidth/2-width/2;
        s.ClosedMediaContent="Waveform";await Settle();check("Music brings the clock back during quiet hours",clock.IsVisible&&!quiet.IsVisible);
        s.ClosedMediaContent="None";s.QuietHours=false;await Settle();check("The clock returns when quiet hours are off",clock.IsVisible&&!quiet.IsVisible);
        s.NotificationsSnoozedUntil=DateTimeOffset.Now.AddMinutes(15);await Settle();check("A pause also shows its end",quiet.IsVisible);
        s.NotificationsSnoozedUntil=null;await Settle();check("The clock returns after the pause",clock.IsVisible&&!quiet.IsVisible);
        await PlayerBackgrounds(app,island,Capture,check);
        // Exercise the shared glass theme separately from the placement matrix above.
        // RenderTargetBitmap captures WPF content, not the separate native backdrop.
        s.MayFinderStyle="Glass";s.CollapsedSameColor=null;s.Width=400;s.ClosedClockPosition="Left";s.ClosedMediaContent="None";
        foreach(bool eco in new[]{false,true})
        {
            s.EcoMode=eco;Motion.Configure(s);app.ChangeSettings();island.Collapse();
            for(int i=0;i<3;i++){await Task.Delay(120);app.PublishUpdate(RuntimeChange.All);island.UpdateLayout();}
            check("Closed glass clock and date have no text backing, eco="+eco,clock.Background==null && date.Background==null);
            check("Closed glass clock remains visible, eco="+eco,clock.IsVisible && Bounds(clock).Width>10);
            Capture("closed-clock-glass-"+(eco?"eco":"normal"));
        }
        check("Closed clock checks never connect voice or share a screen",!app.Assistant.VoiceConnected && !app.Assistant.Desktop.Sharing);
        File.WriteAllText(Path.Combine(directory,"closed-clock-notes.txt"),"Isolated profile, synthetic media playback, WPF renderings of the closed dock for Automatic/Left/Center/Right at 400 and 600 px, plus Glass in normal and eco modes. WPF renderings do not capture the separate native glass backdrop. No network, microphone or screen capture.");
    }
}

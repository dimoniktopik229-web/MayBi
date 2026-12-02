using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

internal static partial class SettingEffectPreview
{
    private static Border OutcomeCard(UIElement content,Brush? fill=null,Brush? outline=null)=>new()
    {
        Child=content,Background=fill??Card,BorderBrush=outline??Line,BorderThickness=new(1),
        CornerRadius=new(10),Padding=new(10),Margin=new(0,3,0,3)
    };

    private static FrameworkElement ControlColors(string key,Settings s)
    {
        Brush fill=Accessibility.HighContrast?Card:UI.Brush(s.ControlFill);
        Brush outline=Accessibility.HighContrast?Ink:UI.Brush(s.ControlBorder);
        Brush selection=Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush(s.SelectionFill);
        var row=new WrapPanel();
        row.Children.Add(OutcomeCard(UI.Caption("Example button",12,Accessibility.HighContrast?Ink:UI.ContrastText(s.ControlFill)),fill,key=="Control outlines"?outline:Line));
        row.Children.Add(OutcomeCard(UI.Caption("Selected tab",12,Accessibility.HighContrast?SystemColors.HighlightTextBrush:UI.ContrastText(s.SelectionFill)),selection,outline));
        return row;
    }

    private static FrameworkElement MediaSource(string key,Settings s)
    {
        var result=new StackPanel();
        if(key=="Exclude browser media sessions")
        {
            var sources=new WrapPanel();
            foreach(string name in s.ExcludeBrowserMedia?new[]{"Spotify","Telegram"}:new[]{"Spotify","Telegram","Browser"})
                sources.Children.Add(OutcomeCard(UI.Caption(name,12)));
            result.Children.Add(UI.Caption("Media source picker",11,Muted));
            result.Children.Add(sources);
        }
        else
        {
            result.Children.Add(UI.Caption("Spotify → Telegram starts playing",11,Muted));
            result.Children.Add(OutcomeCard(UI.Caption(s.MediaFollowsPlayback?"Now selected: Telegram":"Still selected: Spotify",13,Ink)));
        }
        return result;
    }

    private static FrameworkElement Lyrics(string key,Settings s)
    {
        var result=new StackPanel();
        if(!s.LyricsEnabled&&key=="Show synced lyrics in the media panel")
        {
            result.Children.Add(OutcomeCard(UI.Caption("Music",12,Ink)));
            return result;
        }
        string[] lines=key=="Lyrics writing system"
            ?s.LyricsTextMode=="Romaji"?["Yoru no michi","Hikari ga mieru","Ashita e"]:["夜の道","光が見える","明日へ"]
            :[Localization.Text("Night road"),Localization.Text("A light appears"),Localization.Text("On toward morning")];
        double lyricTime=5+s.LyricsOffset;
        int current=key=="Lyrics timing offset"?Math.Clamp((int)Math.Floor(lyricTime/4),0,2):1;
        for(int index=0;index<lines.Length;index++)
        {
            var line=UI.Text(lines[index],index==current&&s.LyricsAnimation=="Focus"?16:12,index==current?Accent:Muted);
            if(index==current)line.FontWeight=FontWeights.SemiBold;
            if(index==current&&s.LyricsAnimation=="Slide")line.Margin=new(8,0,0,0);
            result.Children.Add(line);
            if(index==current&&s.LyricsAnimation=="Karaoke")result.Children.Add(new ProgressBar{Height=2,Minimum=0,Maximum=4,Value=Math.Clamp(lyricTime-current*4,0,4),Foreground=Accent});
        }
        if(key=="Lyrics timing offset")result.Children.Add(UI.Caption(Localization.Format("Track 0:05 · lyric time {0:0.0} s",lyricTime),11,Muted));
        if(!s.LyricsEnabled)result.Children.Add(UI.Caption("Turn on synced lyrics to see this in the media panel.",11,Muted));
        return OutcomeCard(result);
    }

    private static FrameworkElement MonitoringTimeline(string key,FrameworkElement source,Settings s)
    {
        int selected=source is ComboBox {SelectedValue:int interval}?interval:s.MonitoringIntervalSeconds;
        int seconds=selected==0?s.MonitoringIntervalSeconds:selected;
        var flow=new Grid {Margin=new(0,4,0,0)};
        for(int index=0;index<4;index++)
        {
            flow.ColumnDefinitions.Add(new());
            var point=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
            point.Children.Add(new Border{Width=7,Height=7,CornerRadius=new(4),Background=Accent,HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,2,0,4)});
            point.Children.Add(UI.Text(Localization.Format("{0} s",index*seconds),11,Ink));
            Grid.SetColumn(point,index);
            flow.Children.Add(point);
        }
        var result=new StackPanel();
        result.Children.Add(UI.Caption(key,12,Ink));
        result.Children.Add(flow);
        result.Children.Add(UI.Caption("Sample reads while the widget is visible",11,Muted));
        return OutcomeCard(result);
    }

    private static FrameworkElement MonitorDetails(string key,FrameworkElement source)
    {
        bool enabled=source is ToggleButton {IsChecked:true};
        var result=new StackPanel();
        result.Children.Add(UI.Caption("Status",11,Muted));
        var tabs=new WrapPanel();
        tabs.Children.Add(OutcomeCard(UI.Caption("Overview",11)));
        var (tab,detail)=key switch
        {
            "Network transfer rates"=>("Network","↓ 24.8 MB/s    ↑ 6.2 MB/s"),
            "Storage capacity"=>("Storage","C:   384 GB / 1 TB"),
            _=>("Processes","Browser    640 MB")
        };
        if(enabled)
        {
            tabs.Children.Add(OutcomeCard(UI.Caption(tab,11,Accent),outline:Accent));
            result.Children.Add(tabs);
            result.Children.Add(UI.Caption(detail,13,Ink));
        }
        else result.Children.Add(tabs);
        return result;
    }

    private static FrameworkElement DisplayPlacement(string key,FrameworkElement source,Settings s)
    {
        var panel=new StackPanel();
        var screens=new Grid();
        screens.ColumnDefinitions.Add(new());
        screens.ColumnDefinitions.Add(new());
        bool follow=s.DisplayMode=="Follow";
        bool secondary=key=="Island display"?source is ComboBox {SelectedIndex:>1}:s.DisplayMode=="Selected"&&s.Monitor.Length>0;
        for(int index=0;index<2;index++)
        {
            var viewport=Desktop(54);
            var island=Capsule(s,true,53,13);
            island.VerticalAlignment=VerticalAlignment.Top;
            bool visible=follow?index==1:secondary== (index==1);
            if(visible)viewport.Children.Add(island);
            var caption=UI.Caption(index==0?"Primary display":"Second display",10,Ink);
            caption.HorizontalAlignment=HorizontalAlignment.Center;
            caption.VerticalAlignment=VerticalAlignment.Bottom;
            caption.Background=Card;
            viewport.Children.Add(caption);
            var border=OutcomeCard(viewport,outline:visible?Accent:Line);
            border.Margin=new(index==1?3:0,0,index==0?3:0,0);
            Grid.SetColumn(border,index);
            screens.Children.Add(border);
        }
        panel.Children.Add(screens);
        if(follow||key is "Slide smoothly between monitors" or "Monitor slide duration")
        {
            string behavior=s.FollowMonitorAnimation&&!s.ReduceMotion
                ?Localization.Format("{0:0} ms",s.FollowMonitorDuration):Localization.Text("Instant");
            panel.Children.Add(UI.Caption(Localization.Text("Follow cursor")+" · "+behavior,11,Muted));
        }
        return panel;
    }

    private static FrameworkElement MonitoringPlacement(string key,Settings s)
    {
        const double unit=.55;
        int spacing=s.MayFinderMonitoringGridSize;
        var stage=Desktop(82);
        var canvas=new Canvas();
        stage.Children.Add(canvas);
        if(s.MayFinderMonitoringSnapToGrid)
        {
            canvas.Loaded+=(_,_)=>DrawGrid();
            canvas.SizeChanged+=(_,_)=>DrawGrid();
        }
        var pin=Capsule(s,true,74,24,false);
        ((Grid)pin.Child).Children.Add(UI.Caption("CPU  27%",11,CapsuleInk(s,true)));
        double x=key=="Move monitoring pins"&&!s.MayFinderMonitoringMoveEnabled?14:78;
        double y=26;
        if(s.MayFinderMonitoringSnapToGrid)
        {
            double step=spacing*unit;
            x=Math.Round(x/step)*step;
            y=Math.Round(y/step)*step;
        }
        canvas.Children.Add(pin);
        Canvas.SetLeft(pin,x);
        Canvas.SetTop(pin,y);
        return stage;

        void DrawGrid()
        {
            var dots=new DrawingGroup();
            using(var dc=dots.Open())
            {
                double step=spacing*unit;
                for(double left=0;left<canvas.ActualWidth;left+=step)
                    for(double top=0;top<canvas.ActualHeight;top+=step)
                        dc.DrawEllipse(Accessibility.HighContrast?Ink:Brushes.White,null,new Point(left,top),.6,.6);
            }
            if(dots.CanFreeze)dots.Freeze();
            canvas.Background=new DrawingBrush(dots){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top,Opacity=.5};
        }
    }

    private static FrameworkElement AudioFeedback(string key,Settings s,FrameworkElement source)
    {
        if(key is "Live activity · audio, progress & focus breathing" or "Gentle waveform motion during quiet playback")
            return OutcomeCard(Signal(s,key=="Gentle waveform motion during quiet playback"));
        if((key is "Wheel action" or "Middle-click action")&&source is ComboBox gesture)
        {
            var flow=new StackPanel();
            flow.Children.Add(UI.Caption(key,11,Muted));
            flow.Children.Add(UI.Text(SelectedValue(gesture),14,Ink));
            return OutcomeCard(flow);
        }
        var result=new StackPanel();
        bool brightness=key=="Closed-island brightness indicator";
        bool show=key is "Volume step" or "Volume indicator style"||source is ToggleButton {IsChecked:true};
        if(show)
        {
            if(!brightness)
            {
                double level=key=="Volume step"?40+s.VolumeStep:54;
                result.Children.Add(new Viewbox{MaxHeight=180,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
                    Child=new VolumeIndicatorVisual(s.VolumeIndicatorStyle,level/100d,false,VolumeIndicatorPalette.For(s)),HorizontalAlignment=HorizontalAlignment.Left});
                if(key=="Volume step")result.Children.Add(UI.Text(Localization.Format("40% → {0:0}% after one turn",level),11,Muted));
                return OutcomeCard(result);
            }
            var label=UI.Caption(brightness?"Brightness":"Volume",12,Ink);
            result.Children.Add(label);
            double next=key=="Volume step"?40+s.VolumeStep:brightness?68:54;
            result.Children.Add(new ProgressBar{Height=6,Minimum=0,Maximum=100,Value=next,Foreground=Accent,Margin=new(0,5,0,5)});
            result.Children.Add(UI.Text(key=="Volume step"?Localization.Format("40% → {0:0}% after one turn",next):$"{next:0}%",11,Muted));
        }
        else result.Children.Add(UI.Caption("No level banner",12,Muted));
        return OutcomeCard(result);
    }

    private static FrameworkElement Completion(string key,Settings s)
    {
        var result=new DockPanel();
        result.Children.Add(UI.Caption("Timer · 00:00",12,Ink));
        var sample=new StackPanel{Margin=new(10,0,0,0)};
        sample.Children.Add(UI.Caption(s.CountdownSound,12,Accent));
        sample.Children.Add(new ProgressBar{Height=4,Minimum=0,Maximum=1,Value=s.CountdownSound=="Off"?0:s.CountdownSoundVolume,Foreground=Accent,Margin=new(0,4,0,0)});
        result.Children.Add(sample);
        return OutcomeCard(result);
    }

    private static FrameworkElement Reading(string key,Settings s,FrameworkElement source)
    {
        var text=new StackPanel();
        bool contrast=Accessibility.HighContrast||key=="High contrast"&&source is ToggleButton {IsChecked:true};
        var (heading,body)=s.UiLanguage switch
        {
            "ru"=>("Опции отображения","Настроить размер и положение"),
            "es"=>("Opciones de pantalla","Ajustar tamaño y posición"),
            "id"=>("Pengaturan tampilan","Sesuaikan ukuran dan posisi"),
            _=>("Display options","Adjust size and position")
        };
        var title=UI.Text(heading,15*s.AccessibilityTextScale,contrast?SystemColors.WindowTextBrush:Ink);
        title.FontWeight=FontWeights.SemiBold;
        text.Children.Add(title);
        text.Children.Add(UI.Text(body,12*s.AccessibilityTextScale,contrast?SystemColors.WindowTextBrush:Muted));
        return OutcomeCard(text,contrast?SystemColors.WindowBrush:Card,contrast?SystemColors.WindowTextBrush:Line);
    }

    private static FrameworkElement Cadence(Settings s)
    {
        var result=new StackPanel();
        foreach(bool interactive in new[]{false,true})
        {
            int cap=OverlayWindow.FrameLimitFor(s.Performance,120,interactive,false,15);
            var row=new DockPanel {Margin=new(0,4,0,4)};
            var caption=UI.Caption(interactive?"Transition":"Idle",12,Ink);
            caption.Width=86;
            row.Children.Add(caption);
            var rate=UI.Text(Localization.Format("{0} FPS",cap),11,Muted);
            rate.Margin=new(8,0,0,0);
            DockPanel.SetDock(rate,Dock.Right);
            row.Children.Add(rate);
            row.Children.Add(new ProgressBar{Height=4,Minimum=0,Maximum=120,Value=cap,Foreground=Accent,VerticalAlignment=VerticalAlignment.Center});
            result.Children.Add(row);
        }
        result.Children.Add(UI.Caption("Example display · 120 Hz",11,Muted));
        return OutcomeCard(result);
    }

    private static FrameworkElement Rendering(Settings s)
    {
        var result=new StackPanel();
        result.Children.Add(UI.Caption("MayBi interface",13,Ink));
        result.Children.Add(UI.Caption(s.InterfaceRenderMode=="SoftwareOnly"?"Compatibility (CPU)":"Automatic",12,Accent));
        result.Children.Add(UI.Caption("Applies after restarting MayBi.",11,Muted));
        return OutcomeCard(result);
    }

    private static FrameworkElement Theme(string setting,Settings s)
    {
        bool contrast=Accessibility.HighContrast;
        string effective=MayFinderAppearance.ResolveStyle(s.MayFinderStyle,ThemeInk.SystemLight);
        bool light=effective=="Light",glass=effective=="Glass"&&!contrast&&!MonitoringPolicy.SimplifyEffects(s);
        Brush shell=contrast?SystemColors.WindowBrush:light?SurfaceMaterial.Light:glass?GlassTransparency.Apply(SurfaceMaterial.GlassIsland,s):SurfaceMaterial.Dark;
        Brush rail=contrast?SystemColors.ControlBrush:light?UI.Brush("#F2F5F7"):glass?GlassTransparency.Apply(UI.Brush("#A10D1B23"),s):UI.Brush("#15191D");
        Brush edge=contrast?SystemColors.WindowTextBrush:light?UI.Brush("#B6C3CF"):UI.Brush("#567F8D98");
        Brush text=contrast?SystemColors.WindowTextBrush:light?UI.Brush("#202331"):Brushes.White;
        Brush selected=contrast?SystemColors.HighlightBrush:light?UI.Brush("#D6ECD1"):UI.Brush("#9A28422D");
        var back=new Grid{MinHeight=148};
        back.Background=contrast?SystemColors.WindowBrush:new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill};
        var sample=new Grid();
        var sidebar=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        sidebar.Children.Add(UI.Text("MayBi",13,text));
        var selectedLabel=UI.Caption("Look & colors",11,contrast?SystemColors.HighlightTextBrush:text);
        sidebar.Children.Add(new Border{Background=selected,Child=selectedLabel,CornerRadius=new(5),Margin=new(0,7,0,0),Padding=new(5,3,5,3)});
        sample.ColumnDefinitions.Add(new(){Width=new(112)});
        sample.ColumnDefinitions.Add(new());
        sample.Children.Add(new Border{Background=rail,Child=sidebar,Padding=new(10),BorderBrush=edge,BorderThickness=new(0,0,1,0)});
        var content=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(10,6,10,6)};
        var heading=UI.Caption("Settings",15,text);heading.FontWeight=FontWeights.SemiBold;
        content.Children.Add(heading);
        var tile=new WrapPanel {Margin=new(0,7,0,0)};
        foreach(string feature in new[]{"MayDock","MayStage"})
        {
            var tag=OutcomeCard(UI.Caption(feature,11,text),rail,edge);
            tag.Margin=new(0,0,5,3);
            tag.Padding=new(6,3,6,3);
            tile.Children.Add(tag);
        }
        content.Children.Add(tile);
        Grid.SetColumn(content,1);
        sample.Children.Add(content);
        var window=new Border{Child=sample,Background=shell,BorderBrush=edge,BorderThickness=new(1),CornerRadius=new(9),Margin=new(10,12,10,12),ClipToBounds=true};
        back.Children.Add(window);
        MayFinderAppearance.Preserve(back);
        ThemeInk.SetTone(back,Tone.Fixed);
        var result=new StackPanel();
        result.Children.Add(back);
        if(setting!="Theme"&&!glass)result.Children.Add(UI.Caption("Glass controls apply in the Liquid glass theme.",11,Muted));
        return result;
    }

}

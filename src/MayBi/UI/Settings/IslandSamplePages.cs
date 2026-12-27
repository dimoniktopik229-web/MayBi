using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// The pages of the open island with sample content for the settings previews. They are put together from the
// same parts as the real pages (IslandPages, MediaControls, the island's sliders), so both look alike.
internal static class IslandSamplePages
{
    private static readonly Action nothing=()=>{};
    private const double SideBySide=560;

    internal static FrameworkElement? Page(string id,Settings settings,DateTime now)=>id switch
    {
        "calendar"=>Inset(settings,Calendar(now)),"clips"=>Clipboard(settings,now),"files"=>Files(),"notes"=>Notes(),"tasks"=>Tasks(),_=>null
    };

    private static TextBlock Ink(TextBlock text){text.SetResourceReference(TextBlock.ForegroundProperty,"ControlText");return text;}
    private static TextBlock OneLine(string text,double size,Brush? brush=null)
    {
        var line=brush==null?Ink(UI.Text(text,size)):UI.Text(text,size,brush);
        line.TextWrapping=TextWrapping.NoWrap;line.TextTrimming=TextTrimming.CharacterEllipsis;
        return line;
    }
    private static FrameworkElement Inset(Settings settings,FrameworkElement page)
    {
        double side=IslandPageLayout.Inset(settings);
        page.Margin=new(side,0,side,0);
        return page;
    }

    // ---- Music: the big cover player with the lyrics card beside it

    internal static FrameworkElement Media(Settings settings,Brush cover,bool playing,double width,bool played=false)
    {
        double side=IslandPageLayout.Inset(settings);width=Math.Max(1,width-2*side);
        bool beside=width>=SideBySide;
        double player=beside?width-262-24-6:width;
        bool narrow=player<310;double size=narrow?64:112;

        var art=new Border{Width=size,Height=size,CornerRadius=new(narrow?12:22),Margin=new(0,0,narrow?14:18,0),Background=playing?cover:UI.Brush("#14FFFFFF"),
            Child=playing?null:Icons.Create("music",30,UI.Muted)};
        var title=OneLine(Localization.Text(playing?"Quiet road":"Nothing playing"),narrow?15:17,Brushes.White);title.FontWeight=FontWeights.Bold;
        var artist=OneLine(playing?Localization.Text("North wind"):"",narrow?12:13);artist.FontWeight=FontWeights.Medium;artist.Margin=new(0,6,0,0);
        artist.SetResourceReference(TextBlock.ForegroundProperty,"IslandArtist");
        LauncherPresentation.ApplyMediaTypography(title,null,settings.BoldMediaTitle);
        var track=IslandMediaPresentation.Track(art,title,artist);track.Margin=new(0,4,0,0);
        var words=(FrameworkElement)track.Children[1];words.VerticalAlignment=VerticalAlignment.Top;words.Margin=new(0,8,0,0);

        var (previous,play,next)=IslandMediaPresentation.Transport(playing?"pause":"play",true,nothing,nothing,nothing);
        foreach(var button in new[]{previous,next})button.Width=button.Height=narrow?30:40;
        previous.Margin=new(0,0,narrow?4:23,0);next.Margin=new(narrow?4:23,0,0,0);
        PlayStyle(play,narrow?40:50,playing);
        var transport=UI.Row(previous,play,next);transport.HorizontalAlignment=HorizontalAlignment.Center;
        var lyrics=Icons.Button("lyrics","Show or hide synced lyrics",nothing,false,34);lyrics.Tag=new CornerRadius(17);lyrics.Margin=new(0);
        lyrics.HorizontalAlignment=HorizontalAlignment.Right;lyrics.VerticalAlignment=VerticalAlignment.Center;
        var controls=new Grid{Margin=new(0,8,0,0),Children={transport,lyrics}};

        var panel=new StackPanel{Children={track}};
        if(playing)panel.Children.Add(Timeline(5,12,new(0,15,0,0),10));
        panel.Children.Add(controls);
        var footer=new MediaControls(panel,true,true,()=>[new(MediaSourceSelection.AutoId,Localization.Text("Auto"),nothing)],()=>MediaSourceSelection.AutoId,()=>new Grid());
        var mute=Quiet("volume","Mute or unmute",24);
        var mixer=Quiet("mixer","Open volume mixer",28);
        footer.Inline(mute,VolumeSlider(new(6,0,18,0)),mixer);
        footer.Refresh(56,false,true);
        footer.VerticalAlignment=VerticalAlignment.Top;

        var layout=new Grid{Margin=new(side,8,side,0)};
        layout.ColumnDefinitions.Add(new());layout.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        footer.Margin=new(beside?6:0,0,0,0);layout.Children.Add(footer);
        var card=Lyrics(settings.LyricsEnabled&&playing,settings.LyricsAnimation,played);
        card.Width=beside?262:double.NaN;card.Height=beside?276:220;card.Margin=beside?new(24,0,0,0):new(0,12,0,0);
        Grid.SetColumn(card,beside?1:0);Grid.SetRow(card,beside?0:1);layout.Children.Add(card);
        return layout;
    }

    // Three lines of a song the way LyricsView moves them; "played" shows the movement once from its start.
    internal static Grid LyricLines(string style,bool played,double scale=1)
    {
        var lines=new Grid();
        TextBlock Line(string text,double size,double opacity,VerticalAlignment place,FontWeight weight)
        {
            var line=UI.Caption(text,size*scale,Brushes.White);line.Opacity=opacity;line.VerticalAlignment=place;line.TextWrapping=TextWrapping.NoWrap;line.TextTrimming=TextTrimming.CharacterEllipsis;line.FontWeight=weight;
            if(style=="Focus"&&place!=VerticalAlignment.Center)line.Effect=new System.Windows.Media.Effects.BlurEffect{Radius=3};
            lines.Children.Add(line);return line;
        }
        const string now="Only the wind sings along¦sample lyrics";
        Line("The road is quiet tonight¦sample lyrics",12,.4,VerticalAlignment.Top,FontWeights.Medium);
        var current=Line(now,16,1,VerticalAlignment.Center,FontWeights.SemiBold);
        Line("And the hills are far behind¦sample lyrics",12,.6,VerticalAlignment.Bottom,FontWeights.Medium);
        bool moves=played&&Motion.Enabled;
        if(style=="Karaoke")
        {
            current.Opacity=.45;
            var sung=Line(now,16,1,VerticalAlignment.Center,FontWeights.SemiBold);
            var sweep=new RectangleGeometry();sung.Clip=sweep;sung.HorizontalAlignment=HorizontalAlignment.Left;
            sung.SetResourceReference(TextBlock.ForegroundProperty,"IslandSoft");
            sung.SizeChanged+=(_,_)=>
            {
                var part=new Rect(0,0,sung.ActualWidth*.58,sung.ActualHeight);sweep.Rect=part;
                if(moves)sweep.BeginAnimation(RectangleGeometry.RectProperty,new System.Windows.Media.Animation.RectAnimation(new Rect(0,0,0,sung.ActualHeight),new Rect(0,0,sung.ActualWidth,sung.ActualHeight),TimeSpan.FromSeconds(2.6)){FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop});
            };
        }
        else if(moves&&style=="Slide")
        {
            var rise=new TranslateTransform(0,22*scale);lines.RenderTransform=rise;
            Motion.To(rise,TranslateTransform.YProperty,0,520);
        }
        else if(moves)
        {
            current.Opacity=.35;Motion.Fade(current,1,520);
        }
        return lines;
    }

    private static Border Lyrics(bool known,string style,bool played)
    {
        var glyph=Icons.Create("lyrics",13,Brushes.White);glyph.Margin=new(0,0,7,0);
        var chevron=Icons.Create("chevron",8,UI.Muted);chevron.Margin=new(7,0,0,0);
        var caption=UI.Caption("Song lyrics",12);caption.FontWeight=FontWeights.Medium;caption.TextWrapping=TextWrapping.NoWrap;
        var row=UI.Row(glyph,caption,chevron);row.VerticalAlignment=VerticalAlignment.Center;
        var chip=new Border{Height=28,Padding=new(12,0,12,0),CornerRadius=new(14),Background=UI.Brush("#12FFFFFF"),HorizontalAlignment=HorizontalAlignment.Left,Child=row};
        var card=new DockPanel();DockPanel.SetDock(chip,Dock.Top);card.Children.Add(chip);
        if(known)
        {
            var lines=LyricLines(style,played);lines.Margin=new(0,8,0,8);
            card.Children.Add(lines);
        }
        else
        {
            var none=UI.Caption("No lyrics yet",16);none.FontWeight=FontWeights.SemiBold;none.HorizontalAlignment=HorizontalAlignment.Center;
            var dots=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,14,0,0)};
            foreach(double opacity in new[]{.35,.6,.9}){var dot=new Ellipse{Width=5,Height=5,Margin=new(2.5,0,2.5,0),Opacity=opacity};dot.SetResourceReference(Shape.FillProperty,"IslandSoft");dots.Children.Add(dot);}
            card.Children.Add(new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,0,20),Children={none,dots}});
        }
        return new Border{Child=card,Background=UI.Brush("#0BFFFFFF"),CornerRadius=new(22),Padding=new(14),VerticalAlignment=VerticalAlignment.Top};
    }

    // ---- Music under the pointer: the same places as in OverlayWindow.ArrangePeekMockup

    internal static FrameworkElement HoverMedia(Settings settings,Brush cover,bool playing,int pages,int current)
    {
        const double width=IslandMockupStyle.HoverBody,right=width-22,text=right-140;
        var board=new Canvas{Width=width,Height=IslandMockupStyle.HoverHeight-2};
        void Put(FrameworkElement part,double x,double y,double w,double h=double.NaN){part.Width=w;part.Height=h;Canvas.SetLeft(part,x);Canvas.SetTop(part,y);board.Children.Add(part);}
        Put(new Border{CornerRadius=new(20),Background=playing?cover:UI.Brush("#14FFFFFF"),Child=playing?null:Icons.Create("music",28,UI.Muted)},18,18,104,104);
        var title=OneLine(Localization.Text(playing?"Quiet road":"Nothing playing"),16,Brushes.White);title.FontWeight=FontWeights.Bold;
        LauncherPresentation.ApplyMediaTypography(title,null,settings.BoldMediaTitle);
        var artist=OneLine(playing?Localization.Text("North wind"):"",13);artist.FontWeight=FontWeights.Medium;artist.Margin=new(0,5,0,0);
        artist.SetResourceReference(TextBlock.ForegroundProperty,"IslandArtist");
        Put(new StackPanel{Children={title,artist}},140,22,text);
        if(playing)Put(Timeline(5,11,new(0),10.5),140,93,text);
        var (previous,play,next)=IslandMediaPresentation.Transport(playing?"pause":"play",true,nothing,nothing,nothing);
        PlayStyle(play,48,playing);
        previous.Margin=new(0,0,23,0);next.Margin=new(23,0,0,0);
        var transport=UI.Row(previous,play,next);transport.HorizontalAlignment=HorizontalAlignment.Center;
        Put(new Grid{Children={transport}},0,136,width,48);
        var volume=new Grid();
        foreach(var column in new[]{new GridLength(24),new GridLength(1,GridUnitType.Star),new GridLength(40),new GridLength(30)})volume.ColumnDefinitions.Add(new(){Width=column});
        var parts=new FrameworkElement[]{Quiet("volume","Mute or unmute",24),VolumeSlider(new(6,0,10,0)),Quiet("output","Output devices & microphone",26),Quiet("mixer","Open volume mixer",26)};
        for(int i=0;i<parts.Length;i++){Grid.SetColumn(parts[i],i);volume.Children.Add(parts[i]);}
        Put(volume,17,193,width-35,26);
        var dots=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        for(int i=0;i<pages;i++)dots.Children.Add(new Border{Width=i==current?17:5,Height=5,Margin=new(4,0,4,0),CornerRadius=new(2.5),Background=Brushes.White,Opacity=i==current?.95:.3});
        Put(new Grid{Children={dots}},0,224,width,18);
        return new Viewbox{Child=board,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Top};
    }

    private static Button Quiet(string icon,string name,double size)
    {
        var button=Icons.Button(icon,name,nothing,false,size);button.Background=Brushes.Transparent;button.Margin=new(0);return button;
    }
    private static void PlayStyle(Button play,double size,bool playing)
    {
        play.Width=play.Height=size;play.MinHeight=0;play.Tag=new CornerRadius(size/2);play.Margin=new(0);
        play.SetResourceReference(Control.BackgroundProperty,"IslandPlayFill");play.SetResourceReference(Control.BorderBrushProperty,"IslandPlayStroke");
        play.BorderThickness=new(1.4);play.Foreground=Brushes.White;play.Content=Icons.Create(playing?"pause":"play",18,Brushes.White);
    }
    private static Slider VolumeSlider(Thickness margin)=>
        new(){Minimum=0,Maximum=100,Value=56,Height=22,Margin=margin,VerticalAlignment=VerticalAlignment.Center,Template=IslandMockupStyle.Slider(4,10,"IslandSoft")};
    private static StackPanel Timeline(double thickness,double knob,Thickness margin,double size)
    {
        var progress=new Slider{Minimum=0,Maximum=1,Value=.42,Height=22,Margin=new(0),Template=IslandMockupStyle.Slider(thickness,knob,"IslandFill")};
        var end=UI.Text("3:04",size,UI.Muted);DockPanel.SetDock(end,Dock.Right);
        var times=new DockPanel{Margin=new(0,-2,0,0),LastChildFill=false,Children={end,UI.Text("1:18",size,UI.Muted)}};
        return new StackPanel{Margin=margin,Children={progress,times}};
    }

    // ---- Tools

    private static StackPanel Calendar(DateTime now)
    {
        Button Pill(string name,object content,bool round=false)
        {
            var button=UI.CaptionButton(name,nothing);button.Content=content;button.Tag=new CornerRadius(16);button.Height=button.MinHeight=32;button.FontSize=12;button.FontWeight=FontWeights.SemiBold;
            button.Padding=round?new(0):new(13,5,13,5);button.Margin=new(0,0,6,6);if(round)button.Width=32;
            return button;
        }
        FrameworkElement Arrow(bool forward)
        {
            var icon=Icons.Create("chevron-right",14,MayFinderAppearance.Ink);icon.RenderTransformOrigin=new(.5,.5);
            if(!forward)icon.RenderTransform=new RotateTransform(180);
            return Pill(forward?"Next calendar month":"Previous calendar month",icon,true);
        }
        var month=Ink(UI.Text(now.ToString("MMMM yyyy",Localization.DisplayCulture),12));month.FontWeight=FontWeights.SemiBold;
        var chevron=Icons.Create("chevron",9,UI.Muted);chevron.Margin=new(8,0,0,0);
        var add=Pill("Add local event",Icons.Create("plus",16,Brushes.Black),true);add.SetResourceReference(Control.BackgroundProperty,"Accent");
        var tools=new WrapPanel{Margin=new(0,2,-6,6),Children={Pill("Toggle calendar month",UI.Row(month,chevron)),Arrow(false),Arrow(true),Pill("Today",UI.Caption("Today",12)),add}};

        var week=new UniformGrid{Columns=7};
        foreach(var day in MinimalWidgets.Week(now))
        {
            bool active=day.Date==now.Date;
            var name=UI.Text(day.ToString("ddd",Localization.DisplayCulture),10.5);name.FontWeight=FontWeights.Medium;if(!active)name.Opacity=.72;
            var number=UI.Text(day.Day.ToString(Localization.DisplayCulture),17);number.FontWeight=FontWeights.SemiBold;number.Margin=new(0,3,0,5);
            foreach(var text in new[]{name,number}){text.TextAlignment=TextAlignment.Center;text.TextWrapping=TextWrapping.NoWrap;text.SetResourceReference(TextBlock.ForegroundProperty,active?"AccentText":"ControlText");}
            var dot=new Border{Width=4,Height=4,CornerRadius=new(2),Opacity=active||day.Date==now.Date.AddDays(2)?1:0,HorizontalAlignment=HorizontalAlignment.Center};
            dot.SetResourceReference(Border.BackgroundProperty,active?"AccentText":"ControlText");
            var cell=new Border{CornerRadius=new(17),Padding=new(0,9,0,7),Margin=new(1,0,1,0),Child=new StackPanel{Children={name,number,dot}}};
            if(active)cell.SetResourceReference(Border.BackgroundProperty,"Accent");
            week.Children.Add(cell);
        }
        var card=UI.Card(null,week);card.Padding=new(6);card.BorderThickness=new(0);

        var time=Ink(UI.Text("15:30",14));time.FontWeight=FontWeights.SemiBold;
        var rail=new Border{Child=time,BorderThickness=new(0,0,1,0),Padding=new(0,0,12,0),Margin=new(0,0,12,0)};rail.SetResourceReference(Border.BorderBrushProperty,"ControlBorder");
        var title=OneLine(Localization.Text("Team call"),14);title.FontWeight=FontWeights.SemiBold;
        var range=UI.Text("15:30 – 16:00",11.5,UI.Muted);range.Margin=new(0,4,0,0);
        DockPanel.SetDock(rail,Dock.Left);
        var meeting=IslandPages.Tile(new DockPanel{Children={rail,new StackPanel{Children={title,range}}}});meeting.Margin=new(0,10,0,0);
        return new StackPanel{Children={IslandPages.Header(Localization.Text("Calendar"),now.ToString("D",Localization.DisplayCulture)),tools,card,meeting}};
    }

    private static StackPanel Clipboard(Settings settings,DateTime now)
    {
        if(!settings.ClipboardHistory)
        {
            var enable=UI.CaptionButton("Enable history",nothing,true);enable.HorizontalAlignment=HorizontalAlignment.Center;
            return new StackPanel{Children={IslandPages.Header(Localization.Text("Smart clipboard"),null),
                IslandPages.Empty("clipboard",Localization.Text("History is off. Enable it to save the text and images you copy next, only on this device.")),enable}};
        }
        bool pictures=settings.ClipboardKeepImages;int saved=pictures?4:3;
        var pause=IslandPages.Chip(new CheckBox(),Localization.Text("Pause"));pause.Margin=new(0);
        var page=new StackPanel{Children={IslandPages.Header(Localization.Text("Smart clipboard"),Localization.Format("{0} saved",saved)+" · "+Localization.Format("Pinned: {0}",1),IslandPages.IconAction("clock","Start temporary clipboard",nothing),pause,MinimalWidgets.More("Clipboard actions"))}};
        var search=UI.Input("Search clipboard","");search.Focusable=false;
        var field=IslandPages.Field(search,"search",Localization.Text("Search text or categories"));field.Margin=new(0,0,0,7);page.Children.Add(field);
        var chips=new WrapPanel{Margin=new(0,0,0,3)};
        foreach(var (name,count) in new[]{("All",saved),("Pinned",1),("Text",1),("Links",1),("Images",pictures?1:0),("Colors",1)})
            if(count>0)chips.Children.Add(IslandPages.Chip(new RadioButton{IsChecked=name=="All"},Localization.Text(name)+"  "+count));
        page.Children.Add(chips);
        void Heading(string name,double top){var line=UI.Caption(name,10.5,UI.Muted);line.FontWeight=FontWeights.SemiBold;line.Margin=new(7,top,0,4);page.Children.Add(line);}
        void Row(FrameworkElement badge,TextBlock title,string meta,bool pinned)
        {
            badge.Margin=new(0,0,10,0);
            var copy=Icons.Create("copy",13);copy.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(copy,Dock.Right);
            var row=new DockPanel{Margin=new(7,5,12,5),Children={badge,copy}};
            if(pinned){var pin=Icons.Create("settings-pin",13);pin.VerticalAlignment=VerticalAlignment.Center;pin.Margin=new(0,0,12,0);DockPanel.SetDock(pin,Dock.Right);row.Children.Add(pin);}
            row.Children.Add(new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={title,UI.Text(meta,10,UI.Muted)}});
            page.Children.Add(row);
        }
        string At(int minutes)=>now.AddMinutes(-minutes).ToString("HH:mm");
        Heading("Pinned",5);
        var letter=UI.Text("M",15,Brushes.White);letter.FontWeight=FontWeights.SemiBold;letter.HorizontalAlignment=HorizontalAlignment.Center;letter.VerticalAlignment=VerticalAlignment.Center;
        Row(new Border{Width=36,Height=36,CornerRadius=new(18),Background=UI.Brush("#3E7B62"),Child=letter},OneLine("maybi.app/download",12),Localization.Text("Pinned item")+" · "+At(48),true);
        Heading("Today",9);
        var glyph=Icons.Create("file-text",15,UI.Muted);glyph.HorizontalAlignment=HorizontalAlignment.Center;glyph.VerticalAlignment=VerticalAlignment.Center;
        var plain=new Border{Width=36,Height=36,CornerRadius=new(9),Child=glyph};plain.SetResourceReference(Border.BackgroundProperty,"ControlFill");
        Row(plain,OneLine(Localization.Text("Meeting moved to 15:30"),12),At(3),false);
        Row(new Border{Width=36,Height=36,CornerRadius=new(9),Background=UI.Brush("#F2A07C"),BorderThickness=new(1),BorderBrush=UI.Brush("#33FFFFFF")},OneLine("#F2A07C  ·  242, 160, 124",12),At(12),false);
        if(pictures)
        {
            var bed=new Border{Height=84,CornerRadius=new(10),Margin=new(6,5,6,0),Child=new Image{Source=PreviewArtwork.Coast,Stretch=Stretch.Uniform,Margin=new(4)}};bed.SetResourceReference(Border.BackgroundProperty,"ControlFill");
            page.Children.Add(bed);
            var size=UI.Text("1280 × 720 · "+At(25),10,UI.Muted);size.Margin=new(8,5,0,5);page.Children.Add(size);
        }
        return page;
    }

    private static StackPanel Files()
    {
        var add=UI.CaptionButton("Add files…",nothing);add.MinHeight=30;add.Padding=new(10,5,10,5);add.Margin=new(0);
        var page=new StackPanel{Children={IslandPages.Header(Localization.Text("File shelf"),Localization.Format("{0} / 40",3),add,MinimalWidgets.More("File shelf actions"))}};
        var gallery=new UniformGrid{Columns=3,Margin=new(-6,0,-6,0)};
        foreach(var (name,kind,icon) in new[]{("Trip plan.pdf","PDF","file-text"),("Sunset.jpg","JPG",""),("Project","Folder","folder")})
        {
            FrameworkElement picture=icon.Length>0?Icons.Create(icon,34,UI.Muted):new Border{CornerRadius=new(9),Background=new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill}};
            if(icon.Length>0){picture.HorizontalAlignment=HorizontalAlignment.Center;picture.VerticalAlignment=VerticalAlignment.Center;}
            var kindLine=UI.Text(Localization.Text(kind),10,UI.Muted);kindLine.Margin=new(0,4,0,0);
            gallery.Children.Add(new StackPanel{Margin=new(6,0,6,8),Children={new Border{Height=92,Margin=new(0,0,0,10),Child=picture},OneLine(Localization.Text(name),12),kindLine}});
        }
        page.Children.Add(gallery);
        return page;
    }

    private static StackPanel Notes()
    {
        var text=Ink(UI.Text(Localization.Text("Call the dentist before Friday")+"\n"+Localization.Text("Shopping: milk, bread, coffee beans"),13));text.TextWrapping=TextWrapping.Wrap;
        var editor=IslandPages.Tile(text);editor.MinHeight=136;editor.Padding=new(14);
        return new StackPanel{Children={IslandPages.Header(Localization.Text("Notes"),Localization.Text("Saved on this device")),editor}};
    }

    private static StackPanel Tasks()
    {
        var page=new StackPanel{Children={IslandPages.Header(Localization.Text("Tasks"),Localization.Format("{0} open",2))}};
        foreach(var (name,done) in new[]{("Book train tickets",false),("Water the plants",false),("Send the report",true)})
        {
            var label=done?UI.Text(Localization.Text(name),12,UI.Muted):Ink(UI.Text(Localization.Text(name),12));if(done)label.TextDecorations=TextDecorations.Strikethrough;
            var check=new CheckBox{IsChecked=done,Content=label,Margin=new(4,9,0,9),Focusable=false};check.SetResourceReference(FrameworkElement.StyleProperty,"TaskToggle");
            AutomationProperties.SetName(check,label.Text);page.Children.Add(check);
        }
        var plus=Icons.Create("plus",15,UI.Muted);plus.Margin=new(0,0,10,0);DockPanel.SetDock(plus,Dock.Right);
        var composer=IslandPages.Tile(new DockPanel{Children={plus,UI.Caption("Add a task…",12,UI.Muted)}});composer.CornerRadius=new(10);composer.Padding=new(10,9,0,9);composer.Margin=new(0,10,0,0);
        page.Children.Add(composer);
        return page;
    }
}

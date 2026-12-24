using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace MayBi;

// What stands beside the clock right now. Empty text: there is nothing to show.
internal sealed record LiveLockReadings(DateTime Now,string WeatherIcon="",string Weather="",string Event="",LiveLockMusic? Music=null);
internal sealed record LiveLockMusic(string Title,string Artist,ImageSource? Artwork,bool Playing,double Progress);

// The clock of MayBi's own lock screen: four looks (approved mockup mk45-clock) that appear as in mk45-lock.
// "Classic" keeps the sizes it always had. The others are drawn on the mockup's 1200 x 675 units and grow with
// the display.
internal sealed class LiveLockFace:Grid
{
    internal const double UnitWidth=1200,UnitHeight=675;
    private readonly Settings settings;
    private readonly bool hintHere;
    private readonly Action<string>? command;
    private readonly string look;
    private double unit=1;
    private readonly Grid stage=new();
    private readonly ScaleTransform zoom=new(1,1);
    private readonly StackPanel digits=new(){Orientation=Orientation.Horizontal};
    private readonly TextBlock date=new(),classicTime=new();
    private readonly StackPanel line=new(){Orientation=Orientation.Horizontal};
    private readonly Grid clock=new(){IsHitTestVisible=false};
    private readonly StackPanel center=new();
    private FrameworkElement? hint;
    private Border? player;
    private readonly Border cover=new(){Width=66,Height=66,CornerRadius=new(17),VerticalAlignment=VerticalAlignment.Center};
    private readonly TextBlock title=new(),artist=new();
    private readonly Border progress=new(){Height=4,CornerRadius=new(2)};
    private readonly Grid track=new();
    private readonly Path toggle;
    private string shownTime="",shownLine="";
    private static readonly FontFamily Thin=new(new Uri("pack://application:,,,/"),"./Assets/Fonts/#MayBi Clock, Segoe UI Light");
    private static Brush Ink(byte alpha=255)=>UI.Brush($"#{alpha:X2}FFFFFF");

    internal LiveLockFace(Settings settings,bool hintHere,Action<string>? command=null)
    {
        this.settings=settings;this.hintHere=hintHere;this.command=command;look=settings.WallpaperLiveLockClock;
        toggle=Glyph("pause",26);
        stage.LayoutTransform=zoom;
        if(look=="Classic")BuildClassic();else BuildNew();
        Children.Add(stage);
        SizeChanged+=(_,e)=>
        {
            unit=Math.Max(.2,Math.Min(e.NewSize.Width/UnitWidth,e.NewSize.Height/UnitHeight));
            if(look!="Classic")zoom.ScaleX=zoom.ScaleY=unit;
        };
    }

    // Music is on the screen with buttons that can be pressed.
    internal bool PlayerShown=>player?.Visibility==Visibility.Visible;
    internal bool OverPlayer(Point point)=>PlayerShown&&player!.InputHitTest(TranslatePoint(point,player))!=null;
    internal FrameworkElement Clock=>clock;
    internal FrameworkElement? Hint=>hint;

    private static Path Glyph(string name,double size)=>new(){Data=Geometry.Parse(Glyphs[name]),Fill=Brushes.White,Width=size,Height=size,Stretch=Stretch.None,Tag=name,IsHitTestVisible=false};
    // The pictures keep the 20-unit box they were drawn in, so they line up like in the mockup.
    private static FrameworkElement Icon(Path glyph,double size)
    {
        glyph.Width=glyph.Height=20;
        return new Viewbox{Width=size,Height=size,Child=glyph,IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Center};
    }

    private static TextBlock Text(TextBlock text,double size,FontWeight weight,double opacity=1)
    {
        text.FontFamily=SettingsTheme.Display;text.FontSize=size;text.FontWeight=weight;text.Foreground=Brushes.White;System.Windows.Documents.Typography.SetNumeralAlignment(text,FontNumeralAlignment.Tabular);text.Opacity=opacity;
        text.TextTrimming=TextTrimming.CharacterEllipsis;return text;
    }

    private void BuildClassic()
    {
        // A soft top shade keeps white text readable on bright wallpapers.
        stage.Children.Add(new Border{IsHitTestVisible=false,Background=new LinearGradientBrush(Color.FromArgb(110,0,0,0),Color.FromArgb(0,0,0,0),90)});
        var shadow=new DropShadowEffect{BlurRadius=18,ShadowDepth=0,Opacity=.45,Color=Colors.Black};
        classicTime.FontSize=128;classicTime.FontWeight=FontWeights.SemiBold;classicTime.Foreground=Brushes.White;classicTime.HorizontalAlignment=HorizontalAlignment.Center;classicTime.Effect=shadow;
        classicTime.FontFamily=new FontFamily("Segoe UI Variable Display, Segoe UI");
        date.FontSize=24;date.FontWeight=FontWeights.Medium;date.Foreground=Brushes.White;date.HorizontalAlignment=HorizontalAlignment.Center;date.Effect=shadow;
        date.FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI");
        center.HorizontalAlignment=HorizontalAlignment.Center;center.VerticalAlignment=VerticalAlignment.Top;center.Margin=new(0,hintHere?96:120,0,0);
        center.Children.Add(date);center.Children.Add(classicTime);clock.Children.Add(center);stage.Children.Add(clock);
        if(!hintHere||settings.WallpaperLiveLockHint=="Hide")return;
        hint=new TextBlock{Text=Localization.Text("Press any key or click to unlock"),FontSize=14,Foreground=Ink(200),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,
            Margin=new(0,0,0,56),Effect=shadow,IsHitTestVisible=false};
        stage.Children.Add(hint);
    }

    private void BuildNew()
    {
        bool side=look=="Side";
        Brush shade=side?new RadialGradientBrush(new GradientStopCollection{new(Color.FromArgb(0xD9,10,12,20),0),new(Color.FromArgb(0,10,12,20),.58)}){Center=new(0,1),GradientOrigin=new(0,1),RadiusX=1.3,RadiusY=1.2}
            :new LinearGradientBrush(new GradientStopCollection{new(Color.FromArgb(0x94,10,12,20),0),new(Color.FromArgb(0,10,12,20),.62)},90);
        shade.Freeze();stage.Children.Add(new Border{IsHitTestVisible=false,Background=shade});
        var align=side?HorizontalAlignment.Left:HorizontalAlignment.Center;
        Text(date,23,FontWeights.Medium);date.HorizontalAlignment=align;
        // The digits stand in a row of their own height, a little closer together than the font sets them.
        digits.Height=176;digits.HorizontalAlignment=align;digits.Margin=side?new(-9,4,0,0):new(0,6,0,0);
        line.HorizontalAlignment=align;line.Margin=new(0,14,0,0);
        center.HorizontalAlignment=align;center.VerticalAlignment=side?VerticalAlignment.Bottom:VerticalAlignment.Top;
        center.Children.Add(date);center.Children.Add(digits);center.Children.Add(line);
        clock.Children.Add(center);stage.Children.Add(clock);
        if(look=="Capsule"&&hintHere){BuildPlayer();stage.Children.Add(player!);}
        if(!hintHere||settings.WallpaperLiveLockHint=="Hide")return;
        var words=Text(new TextBlock{Text=Localization.Text("Press any key"),Margin=new(10,0,0,0),VerticalAlignment=VerticalAlignment.Center},16,FontWeights.Medium);
        hint=new Border{Height=42,CornerRadius=new(21),Padding=new(12,0,18,0),Background=UI.Brush("#A61D1A19"),BorderBrush=Ink(0x26),BorderThickness=new(1),IsHitTestVisible=false,
            HorizontalAlignment=side?HorizontalAlignment.Right:HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=side?new(0,0,42,42):new(0,0,0,42),
            Child=new StackPanel{Orientation=Orientation.Horizontal,Children={Icon(Glyph("keyboard",21),21),words}}};
        stage.Children.Add(hint);
    }

    private void BuildPlayer()
    {
        Text(title,18,FontWeights.SemiBold);Text(artist,14.5,FontWeights.Medium,.75);artist.Margin=new(0,1,0,0);
        progress.Background=new SolidColorBrush(ThemePalette.Accent(ThemeSurface.Island,settings));
        track.Margin=new(0,9,0,0);track.ColumnDefinitions.Add(new());track.ColumnDefinitions.Add(new());
        var rest=new Border{Height=4,CornerRadius=new(2),Background=Ink(0x33)};SetColumnSpan(rest,2);track.Children.Add(rest);track.Children.Add(progress);
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(15,0,15,0),Children={title,artist,track}};
        var keys=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        Button Key(Path glyph,double size,string name,string action)
        {
            var button=new Button{Content=Icon(glyph,size),Background=Brushes.Transparent,BorderThickness=new(0),Margin=new(0),MinWidth=0,MinHeight=0,Padding=new(6.5,10,6.5,10),Focusable=false,Cursor=Cursors.Hand,
                Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'><ContentPresenter/></Border></ControlTemplate>")};
            AutomationProperties.SetName(button,Localization.Text(name));button.Click+=(_,_)=>command?.Invoke(action);return button;
        }
        keys.Children.Add(Key(Glyph("previous",20),20,"Previous track","previous"));keys.Children.Add(Key(toggle,26,"Play or pause","toggle"));keys.Children.Add(Key(Glyph("next",20),20,"Next track","next"));
        keys.Margin=new(-6.5,0,-6.5,0);
        var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        SetColumn(words,1);SetColumn(keys,2);grid.Children.Add(cover);grid.Children.Add(words);grid.Children.Add(keys);
        player=new Border{Width=430,Height=92,CornerRadius=new(28),Background=UI.Brush("#B81D1A19"),BorderBrush=Ink(0x2B),BorderThickness=new(1),Padding=new(13,0,20,0),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,Child=grid,Visibility=Visibility.Collapsed};
    }

    internal void Update(LiveLockReadings now)
    {
        var culture=Localization.DisplayCulture;
        string time=now.Now.ToString(settings.Clock24Hour?"HH:mm":"h:mm",culture),day=now.Now.ToString("dddd, d MMMM",culture);
        date.Visibility=settings.WallpaperLiveLockDate?Visibility.Visible:Visibility.Collapsed;
        if(look=="Classic"){classicTime.Text=time;date.Text=culture.TextInfo.ToTitleCase(day);return;}
        date.Text=day;
        if(time!=shownTime)
        {
            shownTime=time;digits.Children.Clear();
            // WPF sets a line on its bottom; the mockup centers the digits in it.
            var lower=new TranslateTransform(0,18);lower.Freeze();
            foreach(char letter in time)
            {
                // The one is narrow but takes a wide place, so what follows it moves closer.
                var one=new TextBlock{Text=letter.ToString(),FontFamily=Thin,FontSize=176,Foreground=Brushes.White,LineHeight=176,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,RenderTransform=lower,Margin=new(0,0,letter=='1'?-20:-4,0)};
                digits.Children.Add(one);
            }
            AutomationProperties.SetName(digits,time);
        }
        bool music=player!=null&&now.Music!=null;
        if(player!=null)player.Visibility=music?Visibility.Visible:Visibility.Collapsed;
        if(music)
        {
            var song=now.Music!;title.Text=song.Title;artist.Text=song.Artist;
            cover.Background=song.Artwork==null?Ink(0x22):new ImageBrush(song.Artwork){Stretch=Stretch.UniformToFill};
            string state=song.Playing?"pause":"play";if((string)toggle.Tag!=state){toggle.Tag=state;toggle.Data=Geometry.Parse(Glyphs[state]);}
            double played=Math.Clamp(song.Progress,0,1);
            track.ColumnDefinitions[0].Width=new(played,GridUnitType.Star);track.ColumnDefinitions[1].Width=new(1-played,GridUnitType.Star);
        }
        center.Margin=look=="Side"?new(56,0,0,50):new(0,music?62:74,0,0);
        if(player!=null)player.Margin=new(0,318,0,0);
        // Under the capsule the line starts at 432 units: 62 + 31.4 for the date + 6 + 176 for the clock, then this gap.
        date.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        line.Margin=new(0,music?432-62-date.DesiredSize.Height-6-176:14,0,0);
        var parts=new List<(string Icon,string Text)>();
        if(settings.WallpaperLiveLockWeather&&now.Weather.Length>0)parts.Add((now.WeatherIcon,now.Weather));
        if(settings.WallpaperLiveLockEvent&&now.Event.Length>0)parts.Add(("calendar",now.Event));
        if(settings.WallpaperLiveLockMusic&&!music&&now.Music is {} playing)parts.Add(("music",playing.Artist.Length>0?playing.Title+" · "+playing.Artist:playing.Title));
        string key=string.Join("|",parts);if(key==shownLine)return;shownLine=key;
        line.Children.Clear();line.Visibility=parts.Count>0?Visibility.Visible:Visibility.Collapsed;
        foreach(var (icon,text) in parts)
        {
            var words=Text(new TextBlock{Text=text,MaxWidth=380,Margin=new(8,0,0,0),VerticalAlignment=VerticalAlignment.Center},19,FontWeights.Medium);
            line.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Margin=new(line.Children.Count>0?30:0,0,0,0),Children={Icon(Glyph(icon,22),22),words}});
        }
    }

    // The approved entrance, seconds from the first moment: the clock comes at 0.2, the hint at 0.9 and leaves at 4.4.
    // Everything slows toward the end. With reduced motion the same things fade in without moving.
    internal void Appear()
    {
        bool still=settings.ReduceMotion;double grown=look=="Classic"?unit:1;
        Enter(clock,.2,.9,18*grown,still,null);
        if(player!=null)Enter(player,.2,.9,18*grown,still,null);
        if(hint!=null)Enter(hint,.9,.5,10*grown,still,settings.WallpaperLiveLockHint=="Fade"?4.4:null);
    }

    private static void Enter(FrameworkElement element,double start,double length,double rise,bool still,double? leave)
    {
        var ease=new CubicEase{EasingMode=EasingMode.EaseOut};ease.Freeze();
        var fade=new DoubleAnimationUsingKeyFrames();
        void Frame(DoubleAnimationUsingKeyFrames to,double value,double at,bool eased)=>to.KeyFrames.Add(eased?new EasingDoubleKeyFrame(value,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(at)),ease):new DiscreteDoubleKeyFrame(value,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(at))));
        Frame(fade,0,0,false);Frame(fade,0,start,false);Frame(fade,1,start+length,true);
        if(leave is {} away){Frame(fade,1,away,false);Frame(fade,0,away+.9,true);}
        fade.Freeze();element.BeginAnimation(OpacityProperty,fade);
        if(still)return;
        var place=new TranslateTransform(0,rise);element.RenderTransform=place;
        var move=new DoubleAnimationUsingKeyFrames();Frame(move,rise,0,false);Frame(move,rise,start,false);Frame(move,0,start+length,true);
        move.Freeze();place.BeginAnimation(TranslateTransform.YProperty,move);
    }

    // Microsoft Fluent UI System Icons, 20 units, filled (licenses/FLUENT-ICONS-LICENSE.txt).
    private static readonly Dictionary<string,string> Glyphs=new()
    {
        ["snow"]="F1 M10 2c.41 0 .75.34.75.75v2.19l1.47-1.47a.75.75 0 1 1 1.06 1.06l-2.53 2.53v2.19h2.19l2.53-2.53a.75.75 0 1 1 1.06 1.06l-1.47 1.47h2.19a.75.75 0 0 1 0 1.5h-2.19l1.47 1.47a.75.75 0 1 1-1.06 1.06l-2.53-2.53h-2.19v2.19l2.53 2.53a.75.75 0 1 1-1.06 1.06l-1.47-1.47v2.19a.75.75 0 0 1-1.5 0v-2.19l-1.47 1.47a.75.75 0 0 1-1.06-1.06l2.53-2.53v-2.19H7.06l-2.53 2.53a.75.75 0 0 1-1.06-1.06l1.47-1.47H2.75a.75.75 0 0 1 0-1.5h2.19L3.47 7.78a.75.75 0 0 1 1.06-1.06l2.53 2.53h2.19V7.06L6.72 4.53a.75.75 0 0 1 1.06-1.06l1.47 1.47V2.75c0-.41.34-.75.75-.75",
        ["sun"]="F1 M10 2c.28 0 .5.22.5.5v1a.5.5 0 0 1-1 0v-1c0-.28.22-.5.5-.5m4 8a4 4 0 1 1-8 0 4 4 0 0 1 8 0m3.5.5a.5.5 0 0 0 0-1h-1a.5.5 0 0 0 0 1zM10 16c.28 0 .5.22.5.5v1a.5.5 0 0 1-1 0v-1c0-.28.22-.5.5-.5m-6.5-5.5a.5.5 0 0 0 0-1H2.46a.5.5 0 0 0 0 1zm.65-6.35c.2-.2.5-.2.7 0l1 1a.5.5 0 1 1-.7.7l-1-1a.5.5 0 0 1 0-.7m.7 11.7a.5.5 0 0 1-.7-.7l1-1a.5.5 0 0 1 .7.7zm11-11.7a.5.5 0 0 0-.7 0l-1 1a.5.5 0 0 0 .7.7l1-1a.5.5 0 0 0 0-.7m-.7 11.7a.5.5 0 0 0 .7-.7l-1-1a.5.5 0 0 0-.7.7z",
        ["moon"]="F1 M16.36 14a7.98 7.98 0 0 1-13.48.54.6.6 0 0 1 .29-.9c3-1.08 4.61-2.33 5.55-4.11.98-1.88 1.24-3.94.55-6.76a.6.6 0 0 1 .61-.73A7.98 7.98 0 0 1 16.36 14",
        ["cloud"]="F1 M11 7c2.46 0 3.86 1.57 4.07 3.47h.06A2.8 2.8 0 0 1 18 13.24 2.8 2.8 0 0 1 15.13 16H6.87A2.8 2.8 0 0 1 4 13.24a2.8 2.8 0 0 1 2.87-2.77h.06C7.13 8.57 8.53 7 11 7M8.4 4c1.45 0 2.72.83 3.34 2.04A6 6 0 0 0 11 6C8.6 6 6.87 7.3 6.25 9.29l-.07.21-.04.19-.17.03a3.7 3.7 0 0 0-2.71 2.26 2.62 2.62 0 0 1 1.2-4.86h.22A3.8 3.8 0 0 1 8.39 4",
        ["rain"]="F1 M10.02 4.02c2.46 0 3.86 1.57 4.06 3.47h.06a2.8 2.8 0 0 1 2.88 2.76 2.8 2.8 0 0 1-2.88 2.77h-.71l-.01.02-1.49 2.7a.5.5 0 0 1-.91-.39l.04-.08 1.23-2.25h-1.85l-.01.02-1.49 2.7a.5.5 0 0 1-.9-.39l.03-.08 1.23-2.25H7.43l-1.48 2.73a.5.5 0 0 1-.6.23l-.08-.03a.5.5 0 0 1-.24-.6l.04-.08 1.22-2.25h-.4a2.8 2.8 0 0 1-2.87-2.77c0-1.46 1.19-2.67 2.7-2.75h.23c.2-1.92 1.6-3.48 4.07-3.48",
        ["storm"]="F1 M11.61 12.13c.2.18.22.5.04.7L10.62 14h1.88a.5.5 0 0 1 .4.81l-2.46 3a.5.5 0 0 1-.78-.62l1.8-2.19H9.5a.5.5 0 0 1-.37-.83l1.78-2a.5.5 0 0 1 .7-.04M11 6c2.46 0 3.86 1.57 4.07 3.47h.06A2.8 2.8 0 0 1 18 12.24 2.8 2.8 0 0 1 15.13 15h-1.21a1.5 1.5 0 0 0-1.15-1.97l-.13-.02a1.5 1.5 0 0 0-2.56-1.4l-1.7 1.89c-.4.45-.47 1.02-.3 1.5h-1.2A2.8 2.8 0 0 1 4 12.24a2.8 2.8 0 0 1 2.87-2.77h.06C7.13 7.57 8.53 6 11 6M8.4 3c1.45 0 2.72.83 3.34 2.04A6 6 0 0 0 11 5C8.6 5 6.87 6.3 6.25 8.29l-.07.21-.04.19-.17.03a3.7 3.7 0 0 0-2.71 2.26 2.62 2.62 0 0 1 1.2-4.86h.22A3.8 3.8 0 0 1 8.39 3",
        ["fog"]="F1 M6.5 15h7a.5.5 0 0 1 .09 1H6.5a.5.5 0 0 1-.09-1zm-2-2h11c.27 0 .5.22.5.5a.5.5 0 0 1-.41.5H4.5a.5.5 0 0 1-.5-.5.5.5 0 0 1 .41-.5zM10 3c2.46 0 3.86 1.57 4.07 3.47h.06A2.8 2.8 0 0 1 17 9.24 2.8 2.8 0 0 1 14.13 12H5.87A2.8 2.8 0 0 1 3 9.24c0-1.47 1.2-2.67 2.7-2.76h.23C6.13 4.55 7.53 3 10 3",
        ["keyboard"]="F1 M3.5 4C2.67 4 2 4.67 2 5.5v8c0 .83.67 1.5 1.5 1.5h13c.83 0 1.5-.67 1.5-1.5v-8c0-.83-.67-1.5-1.5-1.5zm2.75 3.25a.75.75 0 1 1-1.5 0 .75.75 0 0 1 1.5 0m6 0a.75.75 0 1 1-1.5 0 .75.75 0 0 1 1.5 0M5 12.5c0-.28.22-.5.5-.5h9a.5.5 0 0 1 0 1h-9a.5.5 0 0 1-.5-.5M14.5 8a.75.75 0 1 1 0-1.5.75.75 0 0 1 0 1.5M7 10.5A.75.75 0 1 1 7 9a.75.75 0 0 1 0 1.5m3.75-.75a.75.75 0 1 1-1.5 0 .75.75 0 0 1 1.5 0m2.26.75A.75.75 0 1 1 13 9a.75.75 0 0 1 0 1.5M9.25 7.25a.75.75 0 1 1-1.5 0 .75.75 0 0 1 1.5 0",
        ["calendar"]="F1 M5.5 3A2.5 2.5 0 0 0 3 5.5V6h14v-.5A2.5 2.5 0 0 0 14.5 3zM17 7H3v7.5A2.5 2.5 0 0 0 5.5 17h9a2.5 2.5 0 0 0 2.5-2.5zm-9 3a1 1 0 1 1-2 0 1 1 0 0 1 2 0m-1 4a1 1 0 1 1 0-2 1 1 0 0 1 0 2m4-4a1 1 0 1 1-2 0 1 1 0 0 1 2 0m-1 4a1 1 0 1 1 0-2 1 1 0 0 1 0 2m4-4a1 1 0 1 1-2 0 1 1 0 0 1 2 0",
        ["music"]="F1 M15.99 3.02a1 1 0 0 0-1.29-.8l-7 2.2a1 1 0 0 0-.7.95v8.13q-.64-.48-1.5-.5A2.5 2.5 0 1 0 8 15.5V8.37l7-2.19v5.32q-.64-.48-1.5-.5a2.5 2.5 0 1 0 2.5 2.5V3.18z",
        ["previous"]="F1 M17 4.25c0-1-1.12-1.6-1.95-1.04l-8.5 5.71c-.73.5-.73 1.57 0 2.07l8.5 5.8c.83.56 1.95-.03 1.95-1.04zM3 3.5a.5.5 0 0 1 1 0v13a.5.5 0 0 1-1 0z",
        ["next"]="F1 M3 4.25c0-1 1.12-1.6 1.95-1.04l8.5 5.71c.73.5.73 1.57 0 2.07l-8.5 5.8A1.25 1.25 0 0 1 3 15.75zm14-.75a.5.5 0 0 0-1 0v13a.5.5 0 1 0 1 0z",
        ["pause"]="F1 M5 2a2 2 0 0 0-2 2v12c0 1.1.9 2 2 2h2a2 2 0 0 0 2-2V4a2 2 0 0 0-2-2zm8 0a2 2 0 0 0-2 2v12c0 1.1.9 2 2 2h2a2 2 0 0 0 2-2V4a2 2 0 0 0-2-2z",
        ["play"]="F1 M17.22 8.68a1.5 1.5 0 0 1 0 2.63l-10 5.5A1.5 1.5 0 0 1 5 15.5v-11A1.5 1.5 0 0 1 7.22 3.2z",
    };
}

// Turns what MayBi already knows into the short lines beside the clock.
internal static class LiveLockText
{
    internal static (string Icon,string Text) Weather(WeatherSnapshot? data,DateTimeOffset now)
    {
        if(data==null||now-data.Updated>TimeSpan.FromHours(6))return("","");
        string degrees=data.Temperature.ToString("0",CultureInfo.InvariantCulture);
        if(degrees=="-0")degrees="0";
        string temperature=degrees.Replace('-','\u2212')+"°";
        string current=WeatherArtwork.ConditionAsset(data.Code);
        // Rain or snow that starts within twelve hours is worth more than what the window already shows.
        foreach(var hour in WeatherSchedule.Upcoming(data,now,12))
        {
            string next=WeatherArtwork.ConditionAsset(hour.Code);
            if(next==current||next is not ("snow" or "rain" or "storm")||WeatherSchedule.LocalStamp(hour.Stamp) is not {} at)continue;
            string when=at.Hour switch{>=5 and <12=>"{0} by morning",>=12 and <17=>"{0} in the afternoon",>=17 and <23=>"{0} by evening",_=>"{0} at night"};
            return(next,temperature+", "+Localization.Format(when,Lower(WeatherService.Condition(hour.Code))));
        }
        return(current switch{"sun"=>data.Day?"sun":"moon","snow" or "rain" or "storm" or "fog"=>current,_=>"cloud"},temperature+", "+Lower(WeatherService.Condition(data.Code)));
    }
    private static string Lower(string text)=>text.Length>0?char.ToLower(text[0],Localization.DisplayCulture)+text[1..]:text;

    // The next event that still starts today.
    internal static string Event(IEnumerable<CalendarEvent> events,DateTimeOffset now,bool day24)
    {
        var next=events.Where(item=>item.Start>now&&item.Start.ToLocalTime().Date==now.ToLocalTime().Date).OrderBy(item=>item.Start).FirstOrDefault();
        return next==null?"":next.Start.ToLocalTime().ToString(day24?"HH:mm":"h:mm tt",Localization.DisplayCulture)+" "+next.Title;
    }
}

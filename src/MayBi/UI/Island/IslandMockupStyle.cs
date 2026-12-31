using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// Sizes and colours of the approved island mockup (variant C2). Body sizes exclude the
// two 18 DIP shoulders that join the island to the screen edge.
internal static class IslandMockupStyle
{
    // The mockup typeface for everything the island shows.
    internal static readonly FontFamily Font=new(new System.Uri("pack://application:,,,/"),"./Assets/Fonts/#Inter, Segoe UI Variable Text, Segoe UI");
    internal const double Shoulder=18,CornerRadius=28,HoverBody=440,HoverHeight=248,PanelBody=700,PanelSide=36,PanelFrame=28;
    internal const double HoverWidth=HoverBody+2*Shoulder,PanelWidth=PanelBody+2*Shoulder;

    // Neutral by default; with "colours from the cover" the hue follows the artwork and
    // saturation and lightness stay at the mockup values.
    internal static Color ApplyColors(Color? cover)=>ApplyColors(cover,Set,App.Current?.Settings is {} s&&IslandPalette.OpenTone(s)==Tone.Light);
    // A preview keeps the colours to itself.
    internal static Color ApplyColors(ResourceDictionary scope,Color? cover)=>ApplyColors(cover,(key,color)=>{if(!Accessibility.HighContrast)scope[key]=new SolidColorBrush(color);},false);
    private static Color ApplyColors(Color? cover,Action<string,Color> Set,bool light)
    {
        double? hue=cover is {} c && c.A>0?System.Drawing.Color.FromArgb(c.R,c.G,c.B).GetHue():null;
        Color white=Colors.White,accent=hue is {} a?Hsl(a,.624,.573):white,soft=hue is {} b?Hsl(b,.73,.853):white;
        // A light island needs the same bars in ink: white and pale colours vanish on it.
        Color ink=Color.FromRgb(0x1B,0x1D,0x22);
        if(light&&hue==null)accent=soft=ink;else if(light)soft=accent;
        Set("IslandTrack",light?Color.FromArgb(38,0,0,0):Color.FromArgb(38,255,255,255));
        Set("IslandFill",accent);Set("IslandSoft",soft);Set("IslandKnob",light?ink:white);
        Set("IslandArtist",hue is {} d?Hsl(d,.34,.67):Color.FromRgb(150,154,162));
        Set("IslandPlayFill",hue==null?light?Color.FromArgb(28,0,0,0):Color.FromArgb(36,255,255,255):Color.FromArgb(77,accent.R,accent.G,accent.B));
        Set("IslandPlayStroke",hue==null?Colors.Transparent:accent);
        return hue is {} g?Color.FromArgb(235,Hsl(g,.625,.251).R,Hsl(g,.625,.251).G,Hsl(g,.625,.251).B):Colors.Transparent;
    }
    private static void Set(string key,Color color)
    {
        if(Application.Current is not {} app)return;
        if(Accessibility.HighContrast)color=key is "IslandTrack" or "IslandPlayFill"?SystemColors.WindowColor:SystemColors.HighlightColor;
        if(app.Resources[key] is SolidColorBrush old && old.Color==color)return;
        var brush=new SolidColorBrush(color);brush.Freeze();app.Resources[key]=brush;
    }
    private static Color Hsl(double h,double s,double l)
    {
        double chroma=(1-Math.Abs(2*l-1))*s,x=chroma*(1-Math.Abs(h/60%2-1)),m=l-chroma/2;
        var (r,g,b)=h<60?(chroma,x,0d):h<120?(x,chroma,0d):h<180?(0d,chroma,x):h<240?(0d,x,chroma):h<300?(x,0d,chroma):(chroma,0d,x);
        return Color.FromRgb((byte)Math.Round((r+m)*255),(byte)Math.Round((g+m)*255),(byte)Math.Round((b+m)*255));
    }

    private const string Ns="xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";
    private static string N(double value)=>value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    private static string Bar(double thickness,string fill)=>$"<Border Height=\"{N(thickness)}\" CornerRadius=\"{N(thickness/2)}\" Background=\"{{DynamicResource {fill}}}\"/>";

    internal static ControlTemplate Slider(double thickness,double knob,string fill)=>XamlTemplates.Control(
        $"<ControlTemplate {Ns} TargetType=\"Slider\"><Grid Height=\"22\" Background=\"Transparent\">{Bar(thickness,"IslandTrack")}"+
        "<Track x:Name=\"PART_Track\" Minimum=\"{TemplateBinding Minimum}\" Maximum=\"{TemplateBinding Maximum}\" Value=\"{TemplateBinding Value}\">"+
        $"<Track.DecreaseRepeatButton><RepeatButton Command=\"Slider.DecreaseLarge\" Focusable=\"False\"><RepeatButton.Template><ControlTemplate>{Bar(thickness,fill)}</ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>"+
        $"<Track.Thumb><Thumb Width=\"{N(knob)}\" Height=\"{N(knob)}\"><Thumb.Template><ControlTemplate TargetType=\"Thumb\"><Ellipse Fill=\"{{DynamicResource IslandKnob}}\"/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>"+
        "<Track.IncreaseRepeatButton><RepeatButton Command=\"Slider.IncreaseLarge\" Focusable=\"False\" Opacity=\"0\"/></Track.IncreaseRepeatButton></Track></Grid></ControlTemplate>");

    internal static ControlTemplate Progress(double thickness,double knob,string fill)=>XamlTemplates.Control(
        $"<ControlTemplate {Ns} TargetType=\"ProgressBar\"><Grid Background=\"Transparent\"><Border x:Name=\"PART_Track\" Height=\"{N(thickness)}\" CornerRadius=\"{N(thickness/2)}\" Background=\"{{DynamicResource IslandTrack}}\"/>"+
        $"<Grid x:Name=\"PART_Indicator\" HorizontalAlignment=\"Left\">{Bar(thickness,fill)}<Canvas Width=\"0\" Height=\"0\" HorizontalAlignment=\"Right\" VerticalAlignment=\"Center\">"+
        $"<Ellipse Width=\"{N(knob)}\" Height=\"{N(knob)}\" Fill=\"{{DynamicResource IslandKnob}}\" Canvas.Left=\"{N(-knob/2)}\" Canvas.Top=\"{N(-knob/2)}\"/></Canvas></Grid></Grid></ControlTemplate>");

    // A title that wraps to two lines, following the text of the single-line marquee title.
    internal static TextBlock TwoLineTitle(TextBlock source,double size,double line)
    {
        var text=new TextBlock{FontSize=size,FontWeight=FontWeights.Bold,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap,
            TextTrimming=TextTrimming.CharacterEllipsis,LineHeight=line,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,MaxHeight=2*line};
        text.SetBinding(TextBlock.TextProperty,new Binding(nameof(TextBlock.Text)){Source=source});
        text.SetBinding(FrameworkElement.ToolTipProperty,new Binding(nameof(TextBlock.Text)){Source=source});
        return text;
    }
}

public sealed partial class OverlayWindow
{
    private readonly record struct Placement(int Row,int Column,int RowSpan,int ColumnSpan,HorizontalAlignment Horizontal,VerticalAlignment Vertical,Thickness Margin,double Width,double Height);
    private Dictionary<FrameworkElement,Placement>? peekCompactPlaces;
    private Grid? peekTransport,peekVolumeRow;
    private StackPanel? peekInfo;
    private DockPanel? peekTimeRow;
    private TextBlock? peekTitleFull;
    private bool peekMockup;
    private bool PeekMediaMockup=>peekDetailed && peekId=="media" && !assistantPeeking;

    private void PlacePeek(FrameworkElement element,double x,double y,double width,double height=double.NaN)
    {
        Grid.SetRow(element,0);Grid.SetColumn(element,0);Grid.SetRowSpan(element,peekMedia.RowDefinitions.Count);Grid.SetColumnSpan(element,3);
        element.HorizontalAlignment=HorizontalAlignment.Left;element.VerticalAlignment=VerticalAlignment.Top;
        element.Margin=new(x,y,0,0);element.Width=width;element.Height=height;
    }

    private void ArrangePeekMockup(bool full,double width)
    {
        if(peekInfo==null || peekTransport==null || peekVolumeRow==null || peekTimeRow==null || peekPlay==null || peekCover==null)return;
        var moved=new FrameworkElement[]{peekCover,peekInfo,peekProgress,peekSeek,peekTimelineNotice,peekTimeRow,peekTransport,peekVolumeRow};
        if(peekCompactPlaces==null)
        {
            peekCompactPlaces=new();
            foreach(var e in moved)peekCompactPlaces[e]=new(Grid.GetRow(e),Grid.GetColumn(e),Grid.GetRowSpan(e),Grid.GetColumnSpan(e),e.HorizontalAlignment,e.VerticalAlignment,e.Margin,e.Width,e.Height);
        }
        bool changed=peekMockup!=full;peekMockup=full;
        if(!full)
        {
            if(!changed)return;
            foreach(var (e,p) in peekCompactPlaces)
            {Grid.SetRow(e,p.Row);Grid.SetColumn(e,p.Column);Grid.SetRowSpan(e,p.RowSpan);Grid.SetColumnSpan(e,p.ColumnSpan);e.HorizontalAlignment=p.Horizontal;e.VerticalAlignment=p.Vertical;e.Margin=p.Margin;e.Width=p.Width;e.Height=p.Height;}
        }
        else
        {
            double right=width-22,text=Math.Max(60,right-140);
            PlacePeek(peekCover,18,18,104,104);PlacePeek(peekInfo,140,22,text);
            PlacePeek(peekProgress,140,96,text,16);PlacePeek(peekSeek,140,94,text,20);PlacePeek(peekTimelineNotice,140,96,text);
            PlacePeek(peekTimeRow,140,113,text);PlacePeek(peekTransport,0,136,width,48);PlacePeek(peekVolumeRow,17,193,Math.Max(120,width-35),26);
        }
        peekWave.Opacity=full?0:1;
        peekTransport.ColumnDefinitions[2].Width=new(full?82:76);
        peekVolumeRow.ColumnDefinitions[2].Width=new(full?40:28);peekVolumeRow.ColumnDefinitions[3].Width=new(full?30:28);
        peekTitleFull!.Visibility=full?Visibility.Visible:Visibility.Collapsed;
        peekInfo.Children[1].Visibility=full?Visibility.Collapsed:Visibility.Visible;
        peekSubtitle.FontWeight=full?FontWeights.Medium:FontWeights.Normal;
        if(full)peekSubtitle.SetResourceReference(TextBlock.ForegroundProperty,"IslandArtist");else peekSubtitle.Foreground=UI.Brush("#F2F3F5");
        ((FrameworkElement)peekInfo.Children[2]).Margin=full?new Thickness(0,5,0,0):new Thickness(0);
        foreach(var time in new[]{peekElapsed,peekDuration}){time.FontSize=full?10.5:11;time.FontWeight=full?FontWeights.Medium:FontWeights.Normal;}
        if(full){peekProgress.Template=IslandMockupStyle.Progress(5,11,"IslandFill");peekVolume.Template=IslandMockupStyle.Slider(4,10,"IslandSoft");}
        else{peekProgress.ClearValue(Control.TemplateProperty);peekVolume.ClearValue(Control.TemplateProperty);}
        if(full)
        {
            peekPlay.SetResourceReference(Control.BackgroundProperty,"IslandPlayFill");peekPlay.SetResourceReference(Control.BorderBrushProperty,"IslandPlayStroke");
            peekPlay.BorderThickness=new(1.4);peekPlay.Foreground=Brushes.White;
        }
        else
        {
            peekPlay.SetResourceReference(Control.BackgroundProperty,"Accent");peekPlay.BorderThickness=new(0);peekPlay.Foreground=ThemeInk.OnAccent;
        }
        if(changed)Motion.Icon(peekPlay,app.Media.Playing?"pause":"play",18,full?Brushes.White:ThemeInk.OnAccent);
    }
}

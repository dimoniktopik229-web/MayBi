using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

internal static class MayFinderCapsuleVisual
{
    internal static (Grid Body,TextBlock Rates) Left(Size size,Brush ink,Brush? quiet=null)
    {
        var body=new LeftReading(ink,quiet){Background=Brushes.Transparent,Cursor=System.Windows.Input.Cursors.Hand};
        SizeLeft(body,body.Value,size);return(body,body.Value);
    }

    // "caption\nvalue" reads as an icon, a large value and a small caption; network speed stays two equal lines.
    // Give the trend its own space after the readings when both fit.
    internal static void Show(Grid body,string source,string reading,double? level=null,bool muted=false,System.Collections.Generic.IReadOnlyList<NetworkHistoryPoint>? history=null)=>
        ((LeftReading)body).Show(source,reading,level,muted,history);

    internal static void SizeLeft(Grid body,TextBlock rates,Size size)
    {
        if(body.Width!=size.Width)body.Width=size.Width;
        if(body.Height!=size.Height)body.Height=size.Height;
        ((LeftReading)body).Layout(size);
    }

    private sealed class LeftReading : Grid
    {
        internal readonly TextBlock Value=new(){Tag="CapsuleReading",TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis};
        private readonly TextBlock caption=new(){TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,Opacity=.6};
        private readonly Brush ink;
        private readonly Brush? quiet;
        private readonly StackPanel row=new(){Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        private readonly StackPanel text=new(){VerticalAlignment=VerticalAlignment.Center};
        private readonly Border icon=new(){Visibility=Visibility.Collapsed,Margin=new(0,0,7,0),VerticalAlignment=VerticalAlignment.Center};
        private readonly Border track=new(){Height=2,CornerRadius=new(1),VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Center,IsHitTestVisible=false,Visibility=Visibility.Collapsed};
        private readonly Border fill=new(){Height=2,CornerRadius=new(1),HorizontalAlignment=HorizontalAlignment.Left};
        private readonly MayFinderWidgets.NetworkChart trend=new()
        {
            IsHitTestVisible=false,ClipToBounds=true,Margin=new(7,0,0,0),
            VerticalAlignment=VerticalAlignment.Center,Visibility=Visibility.Collapsed
        };
        private System.Collections.Generic.IReadOnlyList<NetworkHistoryPoint>? history;
        private string? rates;
        private string glyph="",source="";
        private double scale=1,width=1,share;
        internal LeftReading(Brush ink,Brush? quiet)
        {
            this.ink=ink;this.quiet=quiet;Value.Foreground=caption.Foreground=ink;
            System.Windows.Documents.Typography.SetNumeralAlignment(Value,FontNumeralAlignment.Tabular);
            var faint=ink.CloneCurrentValue();faint.Opacity=.18;faint.Freeze();track.Background=faint;fill.Background=ink;track.Child=fill;
            text.Children.Add(Value);text.Children.Add(caption);row.Children.Add(icon);row.Children.Add(text);
            row.Children.Add(trend);Children.Add(row);Children.Add(track);
        }
        internal void Show(string nextSource,string reading,double? level,bool muted,System.Collections.Generic.IReadOnlyList<NetworkHistoryPoint>? nextHistory=null)
        {
            history=nextSource=="Network"?nextHistory:null;
            int cut=reading.IndexOf('\n');
            string first=cut<0?reading:reading[..cut],second=cut<0?"":reading[(cut+1)..];
            // Weather, reminders and the control center already lead with what matters.
            bool plain=nextSource=="Network",lead=nextSource is "Reminder" or "Weather" or "QuickActions";
            string value=plain?reading:lead||second.Length==0?first:second,note=plain?"":lead?second:second.Length==0?"":first;
            string nextGlyph=nextSource switch
            {
                "Volume"=>muted?"muted":"volume","Focus"=>"focus","Timer"=>"timer","Media"=>"music","Reminder"=>"calendar",
                "Clipboard"=>"clipboard","Quiet"=>"bell","Battery"=>"battery","Weather"=>"weather","QuickActions"=>"settings",_=>""
            };
            bool relayout=source!=nextSource;source=nextSource;
            if(plain){if(rates!=value){rates=value;Rates(value);}}else{rates=null;if(Value.Text!=value)Value.Text=value;}if(caption.Text!=note)caption.Text=note;
            caption.Visibility=note.Length>0?Visibility.Visible:Visibility.Collapsed;
            if(glyph!=nextGlyph){glyph=nextGlyph;icon.Child=glyph.Length==0?null:Icons.Create(glyph,16,ink);icon.Visibility=glyph.Length==0?Visibility.Collapsed:Visibility.Visible;relayout=true;}
            share=Math.Clamp(level??0,0,1);bool shown=track.Visibility==Visibility.Visible;track.Visibility=level.HasValue?Visibility.Visible:Visibility.Collapsed;relayout|=shown!=level.HasValue;fill.Width=track.Width*share;
            if(relayout)Apply();
            else UpdateTrend();
        }
        // Download reads first in the panel's teal and upload in its peach, so the capsule and the panel speak alike.
        private void Rates(string value)
        {
            Value.Inlines.Clear();var lines=value.Split('\n');
            for(int i=0;i<lines.Length;i++)
            {
                if(i>0)Value.Inlines.Add(new System.Windows.Documents.LineBreak());
                string line=lines[i];
                if(line.Length>1&&line[0] is '↓' or '↑')
                {
                    // Download is the bright first line, upload sits quieter under it.
                    bool down=line[0]=='↓';
                    var arrow=MayFinderWidgets.NetworkArrow(!down,down?"down":"up",10*scale);arrow.Margin=new(0,0,4*scale,0);
                    Value.Inlines.Add(new System.Windows.Documents.InlineUIContainer(arrow){BaselineAlignment=BaselineAlignment.Center});
                    var amount=new System.Windows.Documents.Run(line[1..].TrimStart()){FontWeight=down?FontWeights.SemiBold:FontWeights.Medium};
                    if(!down)amount.Foreground=quiet??MayFinderAppearance.Muted;
                    Value.Inlines.Add(amount);
                }
                else Value.Inlines.Add(new System.Windows.Documents.Run(line));
            }
        }
        private void UpdateTrend()
        {
            if(history is not {Count:>1})
            {
                trend.Visibility=Visibility.Collapsed;return;
            }
            Value.Measure(new Size(width,double.PositiveInfinity));
            double room=width-Math.Ceiling(Value.DesiredSize.Width)-trend.Margin.Left;
            if(room<18){trend.Visibility=Visibility.Collapsed;return;}
            trend.Width=Math.Min(room,30*scale);trend.Height=20*scale;
            // A small download sparkline only, as in the mockup.
            trend.Show(history,MayFinderWidgets.NetworkTone("down"),Brushes.Transparent,Brushes.Transparent);
            trend.Visibility=Visibility.Visible;
        }
        internal void Layout(Size size)
        {
            double nextScale=Math.Clamp(size.Height/36,.9,2),nextWidth=Math.Max(1,size.Width-12);
            if(nextScale==scale&&nextWidth==width&&Value.ReadLocalValue(TextBlock.FontSizeProperty)!=DependencyProperty.UnsetValue)return;
            scale=nextScale;width=nextWidth;Apply();
        }
        private void Apply()
        {
            bool plain=source is "Network" or "";
            Value.FontFamily=caption.FontFamily=MayFinderWidgets.NetworkFont;
            Value.FontSize=(plain?11:12)*scale;Value.LineHeight=(plain?14:15)*scale;Value.FontWeight=plain?FontWeights.Medium:FontWeights.SemiBold;
            if(rates!=null)Rates(rates);
            caption.FontSize=9*scale;caption.LineHeight=11*scale;
            Value.TextAlignment=TextAlignment.Left;
            Value.LineStackingStrategy=caption.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
            // The level line has its own strip under the caption.
            row.Margin=new(0,0,0,track.Visibility==Visibility.Visible?5*scale:0);
            Value.MaxWidth=caption.MaxWidth=Math.Max(1,width-(icon.Child==null?0:16+7));
            // Inset from the rounded bottom corners and lifted off the edge, so the level never draws along the outline.
            track.Width=Math.Max(1,width-28*scale);track.Margin=new(0,0,0,3*scale);fill.Width=track.Width*share;
            UpdateTrend();
        }
    }

    internal static (FrameworkElement Body,TextBlock Language,Button LanguageButton,Button Tray,Button Bell,Button Control) Right(
        Settings settings,Brush ink,Action<Button>? openLanguage=null,Action<Button>? openTray=null,
        Action<Button>? openNotices=null,Action<Button>? openControl=null)
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(7,3,7,3)};
        var language=new TextBlock{Foreground=ink};
        var lang=UI.CaptionButton("Keyboard language",()=>{});
        if(openLanguage!=null)lang.Click+=(_,_)=>openLanguage(lang);
        lang.Content=language;lang.MinHeight=30;lang.Padding=new(6,0,6,0);lang.Margin=new(0);lang.Background=Brushes.Transparent;
        row.Children.Add(lang);
        var tray=Add("chevron-up","System tray",openTray);
        tray.Content=new Path{Data=Geometry.Parse("M1,8 L6,3 L11,8"),Stroke=ink,StrokeThickness=1.5,Width=12,Height=10,Stretch=Stretch.Uniform};
        var bell=Add("bell","Notifications",openNotices);
        var control=Add("settings","Control center",openControl);
        // A small accent dot says there is something unread without opening anything.
        var face=new Grid();var glyph=(UIElement)bell.Content;bell.Content=null;face.Children.Add(glyph);
        face.Children.Add(new Ellipse{Width=6,Height=6,Fill=ThemePalette.AccentBrush(ThemeSurface.Capsules,settings),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new(0,-2,-2,0),Visibility=Visibility.Collapsed});
        bell.Content=face;
        foreach(var (button,id) in new[]{(lang,"Language"),(tray,"Tray"),(bell,"Notifications"),(control,"Control")})
            if(!MayFinderRightIcons.Shown(settings,id))button.Visibility=Visibility.Collapsed;
        if(settings.MayFinderRightCapsuleWidth<=0&&settings.MayFinderRightCapsuleHeight<=0)return(row,language,lang,tray,bell,control);

        // Uniform scaling preserves the real proportions of icons and hit targets.
        foreach(var button in row.Children.OfType<Button>()){button.MinWidth=Math.Max(32,button.MinWidth);button.Height=32;}
        var body=new Viewbox{Stretch=Stretch.Uniform,Child=row};SizeRight(body,settings,double.PositiveInfinity);
        return(body,language,lang,tray,bell,control);

        Button Add(string icon,string title,Action<Button>? action)
        {
            Button? button=null;
            button=Icons.Button(icon,title,()=>action?.Invoke(button!),false,30);
            button.Width=32;button.Height=30;button.MinHeight=0;button.Padding=new(7);button.Margin=new(0);
            button.Background=Brushes.Transparent;button.Foreground=ink;
            button.Content=Icons.Create(icon,icon=="settings"?14:16,ink);
            if(icon=="settings"){button.Tag=new CornerRadius(8);button.Padding=new(8);}
            row.Children.Add(button);return button;
        }
    }

    internal static void SizeRight(Viewbox body,Settings settings,double monitorWidth)
    {
        double maxWidth=Math.Max(1,monitorWidth-MayFinderCapsuleSizing.HorizontalInset);
        if(body.MaxWidth!=maxWidth)body.MaxWidth=maxWidth;
        double width=settings.MayFinderRightCapsuleWidth>0?Math.Min(settings.MayFinderRightCapsuleWidth-MayFinderCapsuleSizing.HorizontalInset,maxWidth):double.NaN;
        if(!body.Width.Equals(width))body.Width=width;
        double height=settings.MayFinderRightCapsuleHeight>0?settings.MayFinderRightCapsuleHeight-MayFinderCapsuleSizing.VerticalInset:36;
        if(body.Height!=height)body.Height=height;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

public sealed partial class Settings
{
    // Long names under the pinned apps of Start: "One" line, whole under the pointer, or "Two" lines.
    public string StartNameLines {get;set;}="One";
}

// The name under a pinned app (approved mockup mk48-names). A name that does not
// fit opens in its own place while its tile is under the pointer, with nothing
// painted behind it; the neighbours it would run into step back meanwhile.
internal sealed class StartPinnedName:Grid
{
    internal const double Line=17;
    internal static readonly string[] Lines=["One","Two"];
    internal static string Normalize(string? lines)=>lines=="Two"?"Two":"One";
    internal static bool Two(Settings settings)=>settings.StartNameLines=="Two";
    // Two lines make the row of pinned apps taller, and Start with it, so no card below is cut.
    internal static double Extra(Settings settings)=>Two(settings)&&settings.StartShowPinned?Line:0;

    private readonly TextBlock name,whole;
    private readonly bool two;
    internal bool Open {get;private set;}
    internal double Shown=>name.Opacity;
    internal StartPinnedName(string caption,Settings settings,Brush ink)
    {
        two=Two(settings);
        name=StartCards.Text(caption,13,ink,FontWeights.Normal);name.TextAlignment=TextAlignment.Center;name.LineHeight=Line;name.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
        if(two){name.TextWrapping=TextWrapping.WrapWithOverflow;name.MaxHeight=2*Line;MinHeight=2*Line;name.VerticalAlignment=VerticalAlignment.Top;}
        whole=StartCards.Text(caption,13,ink,FontWeights.Normal);whole.LineHeight=Line;whole.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;whole.Opacity=0;
        // A canvas asks for no room, so the whole name can be wider than its tile.
        var free=new Canvas{IsHitTestVisible=false};free.Children.Add(whole);
        Children.Add(name);Children.Add(free);
    }
    internal void Attach(Button button)
    {
        void Update()=>Show(button,button.IsMouseOver||button.IsKeyboardFocused);
        button.MouseEnter+=(_,_)=>Update();button.MouseLeave+=(_,_)=>Update();button.GotKeyboardFocus+=(_,_)=>Update();button.LostKeyboardFocus+=(_,_)=>Update();
    }
    internal bool Cut
    {
        get
        {
            if(ActualWidth<=0)return false;
            whole.Measure(new(double.PositiveInfinity,double.PositiveInfinity));
            return Fold(name.Text,Words,ActualWidth)>(two?2:1);
        }
    }
    private double Words(string text)
    {
        var probe=new FormattedText(text,System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,new Typeface(name.FontFamily,name.FontStyle,name.FontWeight,name.FontStretch),name.FontSize,name.Foreground,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        return probe.WidthIncludingTrailingWhitespace;
    }
    // How many lines the name needs; a single word wider than the tile never fits.
    internal static int Fold(string text,Func<string,double> width,double room)
    {
        int lines=1;string line="";
        foreach(string word in text.Split(' ',StringSplitOptions.RemoveEmptyEntries))
        {
            if(width(word)>room+.5)return int.MaxValue;
            string next=line.Length==0?word:line+" "+word;
            if(width(next)<=room+.5){line=next;continue;}
            lines++;line=word;
        }
        return lines;
    }
    // The left edge of the whole name inside the row: over its icon, but never past the ends of the row.
    internal static double Place(double center,double width,double row)=>Math.Max(0,Math.Min(center-width/2,row-width));

    internal void Show(Button button,bool on)
    {
        on&=Cut;if(on==Open||button.Parent is not Panel row)return;Open=on;
        // Raised above its neighbours, or their tiles would take the pointer over the open name.
        Panel.SetZIndex(button,on?1:0);
        var others=row.Children.OfType<Button>().Where(b=>b!=button).Select(b=>(b.Content as Panel)?.Children.OfType<StartPinnedName>().FirstOrDefault()).OfType<StartPinnedName>().ToArray();
        if(on)
        {
            var place=TranslatePoint(new Point(),row);
            whole.MaxWidth=row.ActualWidth;whole.Measure(new(row.ActualWidth,double.PositiveInfinity));
            double width=whole.DesiredSize.Width,left=Place(place.X+ActualWidth/2,width,row.ActualWidth);
            Canvas.SetLeft(whole,left-place.X);
            foreach(var other in others)
            {
                var at=other.TranslatePoint(new Point(),row);double half=Math.Min(other.ActualWidth,other.name.ActualWidth>0?other.Words(other.name.Text):0)/2,middle=at.X+other.ActualWidth/2;
                if(Math.Abs(at.Y-place.Y)<2&&middle+half+6>left&&middle-half-6<left+width)Motion.Fade(other.name,0,120);
            }
        }
        else foreach(var other in others)if(!other.Open)Motion.Fade(other.name,1,160);
        Motion.Fade(name,on?0:1,on?90:140);Motion.Fade(whole,on?1:0,on?140:90);
    }
}

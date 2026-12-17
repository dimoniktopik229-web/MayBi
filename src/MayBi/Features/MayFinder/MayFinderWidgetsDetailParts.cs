using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// Reusable pieces of the monitoring detail cards (mockup A). Each keeps its controls between
// samples and only changes text, bar widths and the ring arc when a new reading arrives.
internal sealed partial class MayFinderWidgets
{
    private sealed class RingParts
    {
        private const double Diameter=96,Stroke=9;
        internal readonly Border Root;
        private readonly Path arc;
        private readonly TextBlock percent,used,total,free,detail;
        internal RingParts(string tone)
        {
            var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=new GridLength(Diameter)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(20)});grid.ColumnDefinitions.Add(new());
            var ring=new Grid{Width=Diameter,Height=Diameter,VerticalAlignment=VerticalAlignment.Center};
            ring.Children.Add(new Ellipse{Stroke=Faded(MayFinderAppearance.Ink,.1),StrokeThickness=Stroke});
            arc=new Path{Stroke=NetworkTone(tone),StrokeThickness=Stroke,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};ring.Children.Add(arc);
            var center=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            percent=NetworkText("",20,true);percent.FontWeight=FontWeights.SemiBold;percent.HorizontalAlignment=HorizontalAlignment.Center;center.Children.Add(percent);
            var caption=NetworkText("занято",10);caption.Foreground=MayFinderAppearance.Muted;caption.HorizontalAlignment=HorizontalAlignment.Center;center.Children.Add(caption);
            ring.Children.Add(center);grid.Children.Add(ring);
            var side=new StackPanel{VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(side,2);
            used=NetworkText("",22,true);used.FontWeight=FontWeights.SemiBold;side.Children.Add(used);
            total=NetworkText("",12);total.Foreground=MayFinderAppearance.Muted;side.Children.Add(total);
            free=NetworkText("",11.5,true);free.Margin=new(0,12,0,0);side.Children.Add(free);
            detail=NetworkText("",11);detail.Foreground=MayFinderAppearance.Muted;detail.TextWrapping=TextWrapping.Wrap;side.Children.Add(detail);
            grid.Children.Add(side);
            Root=new Border{Tag=this,Child=grid,Padding=new(0,4,0,4)};
        }
        internal void Set(double share,string usedText,string totalText,string freeText,string? detailText)
        {
            Motion.Text(percent,$"{share:0}%");Motion.Text(used,usedText);Motion.Text(total,totalText);Motion.Text(free,freeText);
            Motion.Text(detail,detailText??"");detail.Visibility=string.IsNullOrEmpty(detailText)?Visibility.Collapsed:Visibility.Visible;
            arc.Data=Arc(share/100);
            UI.Named(Root,$"{share:0}% · {usedText} {totalText}");
        }
        // The arc starts at the top and runs clockwise; a full ring is drawn as a circle.
        internal static Geometry Arc(double fraction)
        {
            double radius=(Diameter-Stroke)/2,c=Diameter/2;
            if(!(fraction>0))return Geometry.Empty;
            if(fraction>=.9999){var circle=new EllipseGeometry(new Point(c,c),radius,radius);circle.Freeze();return circle;}
            double angle=fraction*2*Math.PI;
            var geometry=new StreamGeometry();
            using(var context=geometry.Open())
            {
                context.BeginFigure(new Point(c,c-radius),false,false);
                context.ArcTo(new Point(c+radius*Math.Sin(angle),c-radius*Math.Cos(angle)),new Size(radius,radius),0,fraction>.5,SweepDirection.Clockwise,true,false);
            }
            geometry.Freeze();return geometry;
        }
    }

    private sealed class ProcessParts
    {
        private static readonly string[] Hues=["cpu","up","good","ram","disk","down"];
        internal readonly Border Root;
        private readonly MayFinderNetworkIcon icon;
        private readonly Border tile;
        private readonly TextBlock letter,name,amount;
        private readonly ColumnDefinition share=new(){Width=new GridLength(0,GridUnitType.Star)},rest=new(){Width=new GridLength(1,GridUnitType.Star)};
        private readonly Border fill;
        private int pid;
        internal ProcessParts(int pid,string label,string tone,bool diagnostics)
        {
            this.pid=pid;
            var grid=new Grid{Height=36};grid.ColumnDefinitions.Add(new(){Width=new GridLength(24)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(10)});grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new(){Width=new GridLength(14)});grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto,MinWidth=56});
            // Until Windows hands over the app's own icon, a tinted tile with its first letter stands in.
            letter=NetworkText("",11);letter.FontWeight=FontWeights.Bold;letter.HorizontalAlignment=HorizontalAlignment.Center;letter.VerticalAlignment=VerticalAlignment.Center;letter.TextWrapping=TextWrapping.NoWrap;
            tile=new Border{Width=24,Height=24,CornerRadius=new(7),Child=letter};MayFinderAppearance.Preserve(tile);
            icon=new MayFinderNetworkIcon(pid,diagnostics,24,tile);grid.Children.Add(icon);
            var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            name=NetworkText("",12);name.FontWeight=FontWeights.Medium;name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;text.Children.Add(name);
            var bar=new Grid{Height=4,Margin=new(0,4,0,0)};bar.ColumnDefinitions.Add(share);bar.ColumnDefinitions.Add(rest);
            var track=new Border{CornerRadius=new(2),Background=Faded(MayFinderAppearance.Ink,.08)};Grid.SetColumnSpan(track,2);bar.Children.Add(track);
            fill=new Border{CornerRadius=new(2),Background=NetworkTone(tone)};bar.Children.Add(fill);text.Children.Add(bar);
            Grid.SetColumn(text,2);grid.Children.Add(text);
            amount=NetworkText("",11.5,true);amount.FontWeight=FontWeights.SemiBold;amount.HorizontalAlignment=HorizontalAlignment.Right;amount.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(amount,4);grid.Children.Add(amount);
            Root=new Border{Tag=this,Child=grid};
            Label(label);
        }
        private void Label(string label)
        {
            Motion.Text(name,label);
            string initial=label.Trim().Length>0?label.Trim()[..1].ToUpperInvariant():"•";
            Motion.Text(letter,initial);
            int hash=0;foreach(char ch in label)hash=unchecked(hash*31+ch);
            var hue=NetworkTone(Hues[(int)((uint)hash%(uint)Hues.Length)]);
            tile.Background=Faded(hue,.22);letter.Foreground=hue;
            UI.Named(Root,label);
        }
        internal void Set(int processId,string label,string value,double fraction)
        {
            if(name.Text!=label)Label(label);
            if(processId!=pid){pid=processId;icon.Refresh(processId);}
            Motion.Text(amount,value);
            share.Width=new GridLength(fraction,GridUnitType.Star);rest.Width=new GridLength(1-fraction,GridUnitType.Star);
        }
    }

    private sealed class RatesParts
    {
        internal readonly Border Root;
        internal readonly TextBlock Left,Right;
        internal RatesParts(string leftCaption,string leftTone,string rightCaption,string rightTone)
        {
            var grid=new Grid{Margin=new(0,6,0,2)};grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new());
            (var left,Left)=Column(leftCaption,leftTone);(var right,Right)=Column(rightCaption,rightTone);Grid.SetColumn(right,1);
            grid.Children.Add(left);grid.Children.Add(right);Root=new Border{Tag=this,Child=grid};
        }
        private static (StackPanel,TextBlock) Column(string caption,string tone)
        {
            var column=new StackPanel();
            var label=NetworkText("",11);label.TextWrapping=TextWrapping.NoWrap;
            string arrow=tone=="up"?"↑":"↓";
            label.Inlines.Add(new Run(arrow+" "){Foreground=NetworkTone(tone),FontWeight=FontWeights.SemiBold});label.Inlines.Add(new Run(caption){Foreground=MayFinderAppearance.Muted});
            column.Children.Add(label);
            var value=NetworkText("",15,true);value.FontWeight=FontWeights.SemiBold;value.Margin=new(0,2,0,0);column.Children.Add(value);
            return(column,value);
        }
    }
}

using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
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
        private readonly ProcessIcon icon;
        private readonly Border tile;
        private readonly TextBlock letter,name,amount;
        private readonly ColumnDefinition share=new(){Width=new GridLength(0,GridUnitType.Star)},rest=new(){Width=new GridLength(1,GridUnitType.Star)};
        private readonly Border fill;
        private int pid;
        private string label="";
        internal ProcessParts(int pid,string label,string tone,bool diagnostics)
        {
            this.pid=pid;
            var grid=new Grid{Height=36};grid.ColumnDefinitions.Add(new(){Width=new GridLength(24)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(10)});grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new(){Width=new GridLength(14)});grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto,MinWidth=56});
            // Until Windows hands over the app's own icon, a tinted tile with its first letter stands in.
            letter=NetworkText("",11);letter.FontWeight=FontWeights.Bold;letter.HorizontalAlignment=HorizontalAlignment.Center;letter.VerticalAlignment=VerticalAlignment.Center;letter.TextWrapping=TextWrapping.NoWrap;
            tile=new Border{Width=24,Height=24,CornerRadius=new(7),Child=letter};MayFinderAppearance.Preserve(tile);
            icon=new ProcessIcon(tile,diagnostics,Named);grid.Children.Add(icon);
            var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            name=NetworkText("",12);name.FontWeight=FontWeights.Medium;name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;text.Children.Add(name);
            var bar=new Grid{Height=4,Margin=new(0,4,0,0)};bar.ColumnDefinitions.Add(share);bar.ColumnDefinitions.Add(rest);
            var track=new Border{CornerRadius=new(2),Background=Faded(MayFinderAppearance.Ink,.08)};Grid.SetColumnSpan(track,2);bar.Children.Add(track);
            fill=new Border{CornerRadius=new(2),Background=NetworkTone(tone)};bar.Children.Add(fill);text.Children.Add(bar);
            Grid.SetColumn(text,2);grid.Children.Add(text);
            amount=NetworkText("",11.5,true);amount.FontWeight=FontWeights.SemiBold;amount.HorizontalAlignment=HorizontalAlignment.Right;amount.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(amount,4);grid.Children.Add(amount);
            Root=new Border{Tag=this,Child=grid};
            Label(label);icon.Show(pid);
        }
        // Windows names a process by its file ("firefox"); the app's own description reads better ("Firefox").
        private void Named(int processId,string description){if(processId==pid&&description.Length>0)Motion.Text(name,description);}
        private void Label(string label)
        {
            this.label=label;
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
            if(processId!=pid){pid=processId;Label(label);icon.Show(processId);}
            else if(this.label!=label)Label(label);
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

    // The app's own icon, read from its executable once per process; the tinted letter tile stays
    // when Windows does not let us open the process or the file has no icon.
    internal sealed class ProcessIcon:Grid
    {
        internal static bool PreviewIcons;
        private readonly FrameworkElement placeholder;
        private readonly bool diagnostics;
        private readonly Action<int,string> named;
        private int pid=-1,generation;
        internal ProcessIcon(FrameworkElement placeholder,bool diagnostics,Action<int,string> named)
        {
            this.placeholder=placeholder;this.diagnostics=diagnostics;this.named=named;
            Width=Height=24;IsHitTestVisible=false;VerticalAlignment=VerticalAlignment.Center;Children.Add(placeholder);
            Loaded+=(_,_)=>{int wanted=pid;pid=-1;Show(wanted);};Unloaded+=(_,_)=>++generation;
        }
        internal async void Show(int processId)
        {
            if(processId==pid)return;pid=processId;int request=++generation;
            if(Children.Count!=1||!ReferenceEquals(Children[0],placeholder)){Children.Clear();Children.Add(placeholder);}
            if(diagnostics&&!PreviewIcons||!IsLoaded||processId<=0)return;
            try
            {
                var found=await Task.Run(()=>Read(processId));
                if(found==null||request!=generation)return;
                if(found.Value.Description.Length>0)named(processId,found.Value.Description);
                var image=await AppIconCache.GetAsync(new Shortcut{Name="",Target=found.Value.Path},48);
                if(image==null||request!=generation)return;
                Children.Clear();Children.Add(new Image{Source=image,Width=24,Height=24,Stretch=Stretch.Uniform,IsHitTestVisible=false});
            }
            catch{}
        }
        private static (string Path,string Description)? Read(int processId)
        {
            var handle=OpenProcess(0x1000,false,(uint)processId);if(handle==IntPtr.Zero)return null;
            try
            {
                var buffer=new StringBuilder(32768);int size=buffer.Capacity;if(!QueryFullProcessImageName(handle,0,buffer,ref size))return null;
                string path=buffer.ToString(),description="";
                try{description=System.Diagnostics.FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim()??"";}catch{}
                // Some files describe themselves at length; a short product name is kept, a sentence is not.
                if(description.Length>28)description="";
                return(path,description);
            }
            finally{CloseHandle(handle);}
        }
        [DllImport("kernel32.dll")]private static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]private static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder path,ref int size);
        [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
    }
}

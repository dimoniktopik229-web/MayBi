using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace MayBi;

// Where the strip stands right now: everything its drawing depends on besides the items.
internal readonly record struct StripPlace(string Layout,double Span,double Height,StripIsland Island,bool Joined,bool Grown)
{
    internal double WindowHeight=>Math.Ceiling(Math.Max(Island.Height,Height+MayFinderStripShape.PlateTop))+4;
    // The line of the item centres.
    internal double Centre(bool joined)=>Layout==MayFinderLayout.Wings?Island.Height/2-.5:Height/2+(Layout==MayFinderLayout.Plates&&!joined?MayFinderStripShape.PlateTop:0);
}

// One item of the strip. The whole height answers the pointer, so an item can be hit at the very screen edge.
internal sealed class StripChip:Button
{
    private readonly Border plate=new(){CornerRadius=new(8),Height=24,Margin=new(2,0,2,0),VerticalAlignment=VerticalAlignment.Center,Opacity=0,IsHitTestVisible=false};
    internal readonly string Id;
    internal readonly TranslateTransform Place=new();
    internal double From,To;
    internal bool Placed;
    // Nothing to show right now: the item gives its place away.
    internal bool Absent {get=>Visibility!=Visibility.Visible;set=>Visibility=value?Visibility.Collapsed:Visibility.Visible;}
    // Shown only where there is room: the name of the program, the unit of the speed.
    internal FrameworkElement? Extra;
    internal double Least;
    private bool open;
    internal StripChip(string id,string name,FrameworkElement body,double least,Brush hover)
    {
        Id=id;Least=least;plate.Background=hover;
        body.HorizontalAlignment=HorizontalAlignment.Center;body.VerticalAlignment=VerticalAlignment.Center;
        Template=Bare();Content=new Grid{Children={plate,body}};Focusable=false;Cursor=System.Windows.Input.Cursors.Hand;RenderTransform=Place;
        UI.LocalizedName(this,name);ToolTip=Localization.Text(name);
        MouseEnter+=(_,_)=>Mark();MouseLeave+=(_,_)=>Mark();MayFinderAppearance.Preserve(this);
    }
    internal static ControlTemplate Bare()
    {
        var face=new FrameworkElementFactory(typeof(Border));face.SetValue(Border.BackgroundProperty,Brushes.Transparent);
        face.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));return new(typeof(Button)){VisualTree=face};
    }
    internal bool Open {get=>open;set{if(open==value)return;open=value;Mark();}}
    private void Mark()=>Motion.Fade(plate,open||IsMouseOver?1:0,120);
    // A new name or icon marks only itself for measuring, and an element above it that looks unchanged answers with its old size.
    private static void Fresh(UIElement element)
    {
        element.InvalidateMeasure();
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(element);i++)if(VisualTreeHelper.GetChild(element,i) is UIElement child)Fresh(child);
    }
    internal double Wanted(bool roomy)
    {
        if(Absent)return 0;
        if(Extra!=null)Extra.Visibility=roomy?Visibility.Visible:Visibility.Collapsed;
        var body=(FrameworkElement)((Grid)Content).Children[1];Fresh(body);body.Measure(new(double.PositiveInfinity,double.PositiveInfinity));
        return Math.Ceiling(Math.Max(Least,body.DesiredSize.Width+14));
    }
}

// One side of the strip styles: the surface, the items on it and the way both move. The settings page draws the same class.
internal sealed class MayFinderStrip
{
    private static readonly DependencyProperty ProgressProperty=DependencyProperty.RegisterAttached("StripProgress",typeof(double),typeof(MayFinderStrip),
        new PropertyMetadata(1d,(sender,e)=>{if(((FrameworkElement)sender).Tag is MayFinderStrip strip)strip.Paint((double)e.NewValue);}));
    internal const double PadLine=10,PadPlate=6;
    private readonly bool left;
    private readonly Canvas row=new();
    private readonly List<StripChip> chips=[];
    private StripPlace place;
    private StripBox from,to;
    private double fromCentre,toCentre;
    private bool arranged;
    internal SurfaceBorder Surface {get;}
    internal StripInk Ink {get;}=new();
    internal event Action? Shaped;
    internal IReadOnlyList<StripChip> Chips=>chips;
    internal StripChip? Chip(string id)=>chips.Find(c=>c.Id==id);
    internal StripBox Box=>to;
    // The room the items take beside the island, for whatever else wants to stand there.
    internal double Reach=>to.Empty?0:Math.Max(0,place.Span-to.X);

    internal MayFinderStrip(bool left,Brush fill,Brush line,bool? glass=null)
    {
        this.left=left;
        Surface=new SurfaceBorder{GlassOverride=glass,Liquid="Capsules",Background=fill,BorderBrush=line,BorderThickness=new(0),Child=row,Tag=this,SnapsToDevicePixels=true};
        MayFinderAppearance.Preserve(Surface);
        System.Windows.Documents.TextElement.SetFontFamily(Surface,MayFinderWidgets.NetworkFont);
    }

    internal void Show(IEnumerable<StripChip> next)
    {
        chips.Clear();row.Children.Clear();arranged=false;
        foreach(var chip in next){chips.Add(chip);row.Children.Add(chip);}
    }
    internal void Reorder(IReadOnlyList<string> ids)
    {
        var sorted=ids.Select(Chip).OfType<StripChip>().ToArray();
        chips.Clear();chips.AddRange(sorted);
    }

    // Items are measured here and nowhere else: the same widths decide the shape and the places.
    internal void Arrange(StripPlace next,bool animate)
    {
        if(next.Span<1)return;
        bool wings=next.Layout==MayFinderLayout.Wings,plates=next.Layout==MayFinderLayout.Plates,roomy=!wings||next.Grown;
        double room=next.Span-next.Island.Width/2-2*PadLine;
        double[] widths=chips.Select(c=>c.Wanted(roomy)).ToArray();
        if(widths.Sum()>room)widths=chips.Select(c=>c.Wanted(false)).ToArray();
        double items=widths.Sum(),inner=roomy&&wings?16:10;
        double taken=items<=0?0:items+(wings?inner+6:2*PadPlate);
        var box=MayFinderStripShape.Box(next.Layout,next.Span,next.Height,next.Island,taken,next.Joined);
        double centre=next.Centre(next.Joined);
        // Positions are counted from the outer edge on the left side and mirrored on the right.
        double x=wings?next.Span-next.Island.Half-inner-items:plates?(next.Joined?PadLine:MayFinderStripShape.PlateEdge+PadPlate):PadLine;
        if(!left)x=next.Span-x-items;
        for(int i=0;i<chips.Count;i++)
        {
            var chip=chips[i];chip.Width=widths[i];chip.Height=Math.Max(next.Height,24);
            chip.From=chip.Placed&&animate?chip.Place.X:x;chip.To=x;
            if(!chip.Placed&&arranged&&animate)Motion.Fade(chip,1,160);
            chip.Placed=true;x+=widths[i];
        }
        Surface.Width=next.Span;Surface.Height=next.WindowHeight;
        bool moves=animate&&arranged&&Motion.Enabled&&place.Span==next.Span;
        double done=(double)Surface.GetValue(ProgressProperty);
        from=moves?StripBox.Mix(from,to,done):box;fromCentre=moves?fromCentre+(toCentre-fromCentre)*done:centre;
        to=box;toCentre=centre;place=next;arranged=true;
        Surface.BeginAnimation(ProgressProperty,null);
        if(!moves||from==to&&fromCentre==toCentre&&chips.All(c=>Math.Abs(c.From-c.To)<.1)){Surface.SetValue(ProgressProperty,1d);Paint(1);return;}
        Surface.SetValue(ProgressProperty,1d);
        Surface.BeginAnimation(ProgressProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(340)){EasingFunction=new QuarticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
        Paint(0);
    }
    private void Paint(double progress)
    {
        if(!arranged)return;
        var box=progress>=1?to:StripBox.Mix(from,to,progress);
        var (fill,outline)=MayFinderStripShape.Create(box,place.Span,place.Island,left);
        Surface.SetShape(fill,outline);
        double centre=fromCentre+(toCentre-fromCentre)*progress;
        foreach(var chip in chips){chip.Place.X=chip.From+(chip.To-chip.From)*progress;chip.Place.Y=centre-chip.Height/2;}
        Shaped?.Invoke();
    }

    // How clear the strip is and what lies behind it.
    internal void Clear(double clear,StripBackdrop? behind,string style)
    {
        clear=Accessibility.HighContrast?0:Math.Clamp(clear,0,1);
        Ink.Update(behind,clear,style);Surface.Material=1-clear;Surface.Shade=place.Layout==MayFinderLayout.Line&&clear>=1?0:Ink.Shade;
        double motley=behind?.Spread??0;
        // A narrow halo keeps the words apart from the wallpaper; over glass there is nothing to keep apart.
        row.Effect=clear<.05?null:new DropShadowEffect{ShadowDepth=0,BlurRadius=3+7*Math.Min(1,motley*3),Opacity=clear*(.4+Math.Min(.5,motley*1.6)),Color=Ink.Dark?Colors.White:Colors.Black,RenderingBias=RenderingBias.Performance};
    }

    // ---- The items

    internal sealed class NetworkFace
    {
        internal readonly TextBlock Value=new(){MinWidth=27,FontSize=12,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center},Unit=new(){Margin=new(4,0,0,0),MinWidth=26,FontSize=11.5,FontWeight=FontWeights.Medium,VerticalAlignment=VerticalAlignment.Center};
        internal bool Show(string rate)
        {
            int cut=rate.LastIndexOf(' ');string value=cut<0?rate:rate[..cut],unit=cut<0?"":rate[(cut+1)..];
            bool wider=value.Length!=Value.Text.Length;if(Value.Text!=value)Value.Text=value;if(Unit.Text!=unit)Unit.Text=unit;return wider;
        }
    }
    internal sealed class ProgramFace
    {
        internal readonly Border Icon=new(){Width=16,Height=16,VerticalAlignment=VerticalAlignment.Center};
        internal readonly TextBlock Name=new(){Margin=new(7,0,0,0),MaxWidth=170,FontSize=12.5,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    }

    private static Path Line(string data,Brush ink,double size=16)=>new(){Data=Geometry.Parse(data),Stroke=ink,StrokeThickness=1.7,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,
        LayoutTransform=new ScaleTransform(size/24,size/24),Width=24,Height=24};
    private const string BellLine="M6 9A6 6 0 0 1 18 9C18 15 20.5 17 20.5 17H3.5C3.5 17 6 15 6 9ZM10 20.5A2.2 2.2 0 0 0 14 20.5",
        SlidersLine="M14 17H5M19 7h-9M20 17a3 3 0 1 1-6 0 3 3 0 1 1 6 0M10 7a3 3 0 1 1-6 0 3 3 0 1 1 6 0",FindLine="M10.5 4A6.5 6.5 0 1 1 10.49 4M15.4 15.4L20 20",DownLine="M6 9l6 6 6-6",UpLine="M6 15l6-6 6 6";
    internal static string Caption(string id)=>id switch
    {
        MayFinderLayout.Start=>"MayBi Start",MayFinderLayout.Find=>"Search",MayFinderLayout.App=>"Active program¦strip","Network"=>"Network speed¦strip","Language"=>"Keyboard language","Tray"=>"System tray",
        "Control"=>"Control center","Notifications"=>"Notifications",_=>id
    };

    // Faces hold what the window keeps up to date: the language code, the speed, the program and the unread dot.
    internal sealed class Faces
    {
        internal readonly TextBlock Language=new(){FontSize=12,FontWeight=FontWeights.SemiBold,Text="RU"};
        internal readonly NetworkFace Network=new();
        internal readonly ProgramFace Program=new();
        internal readonly Ellipse Unread=new(){Width=6,Height=6,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Visibility=Visibility.Collapsed};
        internal Path? Tray;
        internal readonly StackPanel Buttons=new(){Orientation=Orientation.Horizontal,Margin=new(4,0,-4,0),Visibility=Visibility.Collapsed};
        internal Action<string>? Pressed;
    }
    internal StripChip Make(string id,Settings settings,Faces faces)
    {
        void Words(TextBlock text,Brush ink)=>text.Foreground=ink;
        switch(id)
        {
            case MayFinderLayout.Start:return new(id,Caption(id),StartIcon(settings),34,Ink.Hover);
            case MayFinderLayout.Find:return new(id,Caption(id),Line(FindLine,Ink.Main),30,Ink.Hover);
            case MayFinderLayout.App:
                Words(faces.Program.Name,Ink.Main);
                foreach(var (button,name,line) in new[]{("minimize","Minimize window","M0 5H9"),("restore","Restore the size of the window","M.5 1H8.5V9H.5Z"),("close","Close window","M.5 1L8.5 9M8.5 1L.5 9")})faces.Buttons.Children.Add(WindowButton(faces,button,name,line));
                return new(id,Caption(id),new StackPanel{Orientation=Orientation.Horizontal,Children={faces.Program.Icon,faces.Program.Name,faces.Buttons}},30,Ink.Hover){Extra=faces.Program.Name};
            case "Network":
                Words(faces.Network.Value,Ink.Main);Words(faces.Network.Unit,Ink.Quiet);
                var arrow=new Path{Data=Geometry.Parse("M0,0 V9 M-3.5,5.5 L0,9 L3.5,5.5"),Stroke=Ink.Down,StrokeThickness=1.7,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,Margin=new(4,0,4,0),VerticalAlignment=VerticalAlignment.Center};
                System.Windows.Documents.Typography.SetNumeralAlignment(faces.Network.Value,FontNumeralAlignment.Tabular);
                return new(id,Caption(id),new StackPanel{Orientation=Orientation.Horizontal,Children={arrow,faces.Network.Value,faces.Network.Unit}},44,Ink.Hover){Extra=faces.Network.Unit};
            case "Language":Words(faces.Language,Ink.Main);return new(id,Caption(id),faces.Language,30,Ink.Hover);
            case "Tray":faces.Tray=Line(DownLine,Ink.Main,15);return new(id,Caption(id),faces.Tray,28,Ink.Hover);
            case "Control":return new(id,Caption(id),Line(SlidersLine,Ink.Main),30,Ink.Hover);
            default:
                faces.Unread.Fill=ThemePalette.AccentBrush(ThemeSurface.Capsules,settings);
                return new(id,Caption(id),new Grid{Children={Line(BellLine,Ink.Main),faces.Unread}},30,Ink.Hover);
        }
    }
    private Button WindowButton(Faces faces,string id,string name,string line)
    {
        var plate=new Border{Width=21,Height=22,CornerRadius=new(7),Background=Brushes.Transparent,Margin=new(1,0,1,0),
            Child=new Path{Data=Geometry.Parse(line),Stroke=Ink.Main,StrokeThickness=1.3,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
        var button=new Button{Template=StripChip.Bare(),Content=plate,Focusable=false,MinWidth=0,MinHeight=0,Margin=new(0),Padding=new(0),VerticalAlignment=VerticalAlignment.Center,Cursor=System.Windows.Input.Cursors.Hand,ToolTip=Localization.Text(name)};
        UI.LocalizedName(button,name);AutomationProperties.SetAutomationId(button,"strip-window-"+id);MayFinderAppearance.Preserve(button);
        button.MouseEnter+=(_,_)=>plate.Background=Ink.Hover;button.MouseLeave+=(_,_)=>plate.Background=Brushes.Transparent;
        // The press is for the button alone: the program item under it would open its panel.
        button.Click+=(_,e)=>{e.Handled=true;faces.Pressed?.Invoke(id);};return button;
    }
    internal static void TurnFind(StripChip chip,bool open,StripInk ink)
    {
        if(((Grid)chip.Content).Children[1] is Path glass)glass.Stroke=open?StartCards.AccentInk(MayFinderAppearance.Live):ink.Main;
    }
    internal static void TurnTray(Faces faces,bool open){if(faces.Tray!=null)faces.Tray.Data=Geometry.Parse(open?UpLine:DownLine);}
    private FrameworkElement StartIcon(Settings settings)
    {
        var icon=CornerStartIcon.Create(settings,CornerStartIcon.Normalize(settings.StartMenuIconStyle)==CornerStartIcon.SparkStyle?26:18,Ink.Main);
        return icon;
    }
}

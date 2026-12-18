using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace MayBi;

// A round dial for the few big numbers on a page, such as the dock's icon size and spacing. It is a real
// Slider underneath, so keyboard keys, the mouse wheel, automation and the checks all treat it as one.
internal sealed class ArcDial:Slider
{
    private const double StartAngle=135,Sweep=270;
    internal static readonly DependencyProperty ShownValueProperty=DependencyProperty.Register(nameof(ShownValue),typeof(double),typeof(ArcDial),
        new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
    internal static readonly DependencyProperty KnobScaleProperty=DependencyProperty.Register(nameof(KnobScale),typeof(double),typeof(ArcDial),
        new FrameworkPropertyMetadata(1d,FrameworkPropertyMetadataOptions.AffectsRender));
    internal static readonly DependencyProperty EdgeFlashProperty=DependencyProperty.Register(nameof(EdgeFlash),typeof(double),typeof(ArcDial),
        new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
    // While dragging, sparks run along the arc to the knob and the number rolls from the last value.
    internal static readonly DependencyProperty SparkProperty=DependencyProperty.Register(nameof(Spark),typeof(double),typeof(ArcDial),
        new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
    internal static readonly DependencyProperty RollProperty=DependencyProperty.Register(nameof(Roll),typeof(double),typeof(ArcDial),
        new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
    private double Spark=>(double)GetValue(SparkProperty);
    private double Roll=>(double)GetValue(RollProperty);
    private double rolledFrom;
    private double ShownValue{get=>(double)GetValue(ShownValueProperty);set=>SetValue(ShownValueProperty,value);}
    private double KnobScale=>(double)GetValue(KnobScaleProperty);
    private double EdgeFlash=>(double)GetValue(EdgeFlashProperty);
    private bool dragging;
    internal string Unit{get;set;}="";
    internal bool Dragging=>dragging;
    internal event Action<bool>? DraggingChanged;

    internal ArcDial()
    {
        Template=null;
        Focusable=true;
        Width=118;Height=108;
        Cursor=Cursors.Hand;
        FocusVisualStyle=null;
        SnapsToDevicePixels=true;
        Loaded+=(_,_)=>ShownValue=Value;
    }

    private static bool Calm=>!Motion.Enabled||Motion.Interaction=="Off";

    protected override void OnValueChanged(double oldValue,double newValue)
    {
        base.OnValueChanged(oldValue,newValue);
        if(!IsLoaded||Calm){ShownValue=newValue;}
        else BeginAnimation(ShownValueProperty,new DoubleAnimation(newValue,TimeSpan.FromMilliseconds(140)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
        if((newValue<=Minimum||newValue>=Maximum)&&oldValue!=newValue&&!Calm)
            BeginAnimation(EdgeFlashProperty,new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(420)));
        if(dragging&&!Calm&&oldValue!=newValue)
        {
            rolledFrom=oldValue;
            BeginAnimation(RollProperty,new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(180)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
        }
        InvalidateVisual();
    }

    protected override void OnMouseEnter(MouseEventArgs e){base.OnMouseEnter(e);Swell(dragging?1.25:1.12);}
    protected override void OnMouseLeave(MouseEventArgs e){base.OnMouseLeave(e);if(!dragging)Swell(1);}
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e){base.OnGotKeyboardFocus(e);InvalidateVisual();}
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e){base.OnLostKeyboardFocus(e);InvalidateVisual();}

    private void Swell(double to)
    {
        if(Calm){SetValue(KnobScaleProperty,to);return;}
        BeginAnimation(KnobScaleProperty,new DoubleAnimation(to,TimeSpan.FromMilliseconds(220)){EasingFunction=new BackEase{EasingMode=EasingMode.EaseOut,Amplitude=.55}});
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if(!IsEnabled)return;
        Focus();
        if(!CaptureMouse())return;
        dragging=true;DraggingChanged?.Invoke(true);
        if(!Calm)BeginAnimation(SparkProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(900)){RepeatBehavior=RepeatBehavior.Forever});
        Swell(1.25);
        MoveTo(e.GetPosition(this),true);
        e.Handled=true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if(dragging&&IsMouseCaptured)MoveTo(e.GetPosition(this),false);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if(!dragging)return;
        ReleaseMouseCapture();
        e.Handled=true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if(!dragging)return;
        dragging=false;DraggingChanged?.Invoke(false);
        BeginAnimation(SparkProperty,null);BeginAnimation(RollProperty,null);
        Swell(IsMouseOver?1.12:1);
    }

    private (Point Center,double Radius) Geometry()
    {
        double r=Math.Min(ActualWidth,ActualHeight+12)/2-9;
        return (new Point(ActualWidth/2,ActualHeight/2+5),Math.Max(10,r));
    }

    private double Fraction(double value)=>Maximum>Minimum?Math.Clamp((value-Minimum)/(Maximum-Minimum),0,1):0;

    private void MoveTo(Point point,bool jump)
    {
        var (center,_)=Geometry();
        double angle=Math.Atan2(point.Y-center.Y,point.X-center.X)*180/Math.PI;
        double along=((angle-StartAngle)%360+360)%360;
        // Inside the gap at the bottom the nearer end wins; a drag never jumps across the gap.
        if(along>Sweep)along=along>Sweep+(360-Sweep)/2?0:Sweep;
        double fraction=along/Sweep,now=Fraction(Value);
        if(!jump&&Math.Abs(fraction-now)>.5)fraction=now>.5?1:0;
        double next=Minimum+fraction*(Maximum-Minimum);
        if(IsSnapToTickEnabled&&TickFrequency>0)next=Minimum+Math.Round((next-Minimum)/TickFrequency)*TickFrequency;
        Value=Math.Clamp(next,Minimum,Maximum);
    }

    private static Point On(Point c,double r,double degrees)
    {
        double a=degrees*Math.PI/180;
        return new(c.X+r*Math.Cos(a),c.Y+r*Math.Sin(a));
    }

    private static StreamGeometry Arc(Point c,double r,double from,double sweep)
    {
        var g=new StreamGeometry();
        using(var ctx=g.Open())
        {
            ctx.BeginFigure(On(c,r,from),false,false);
            ctx.ArcTo(On(c,r,from+sweep),new Size(r,r),0,sweep>180,SweepDirection.Clockwise,true,true);
        }
        g.Freeze();
        return g;
    }

    private Brush Resource(string key,Brush fallback)=>TryFindResource(key) as Brush??fallback;

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
        var (c,r)=Geometry();
        var accent=Resource("Accent",SettingsTheme.Bone);
        var accentColor=accent is SolidColorBrush solid?solid.Color:Colors.White;
        var ink=Foreground??Brushes.White;
        // TrackFill matches the card in the dark theme, so the unfilled arc vanished; a tint of the text colour stays visible in both themes.
        Brush track=Accessibility.HighContrast?SystemColors.GrayTextBrush:new SolidColorBrush(ink is SolidColorBrush text?text.Color:Colors.White){Opacity=.18};
        const double thickness=10;
        dc.DrawGeometry(null,new Pen(track,thickness){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},Arc(c,r,StartAngle,Sweep));
        double fraction=Fraction(ShownValue);
        double fillSweep=Math.Max(.5,fraction*Sweep);
        var fill=new LinearGradientBrush(Color.FromArgb(0xFF,accentColor.R,accentColor.G,accentColor.B),
            Color.FromArgb(0xFF,(byte)Math.Min(255,accentColor.R+40),(byte)Math.Min(255,accentColor.G+40),(byte)Math.Min(255,accentColor.B+40)),new Point(0,1),new Point(1,0));
        fill.Freeze();
        if(IsEnabled)dc.DrawGeometry(null,new Pen(fill,thickness){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},Arc(c,r,StartAngle,fillSweep));
        // At either end of the scale the end of the arc lights up for a moment.
        if(EdgeFlash>0)
        {
            var glow=new SolidColorBrush(Color.FromArgb((byte)(EdgeFlash*150),accentColor.R,accentColor.G,accentColor.B));
            var end=On(c,r,fraction>=.5?StartAngle+Sweep:StartAngle);
            dc.DrawEllipse(glow,null,end,thickness*(1+EdgeFlash),thickness*(1+EdgeFlash));
        }
        if(dragging&&!Calm&&IsEnabled)
            for(int spark=0;spark<7;spark++)
            {
                double along=(spark/7d+Spark)%1;
                var glint=new SolidColorBrush(Color.FromArgb((byte)(40+200*along),255,255,255));
                dc.DrawEllipse(glint,null,On(c,r+(spark%3-1)*2.5,StartAngle+along*fraction*Sweep),1.2,1.2);
            }
        var knob=On(c,r,StartAngle+fraction*Sweep);
        double k=8*KnobScale;
        if(KnobScale>1.01)dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(0x40,accentColor.R,accentColor.G,accentColor.B)),null,knob,k+6,k+6);
        dc.DrawEllipse(Brushes.White,new Pen(new SolidColorBrush(Color.FromArgb(0x50,0,0,0)),1),knob,k,k);
        if(IsKeyboardFocused)dc.DrawEllipse(null,new Pen(accent,1.5){DashStyle=DashStyles.Dot},c,r+thickness,r+thickness);
        double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var number=new FormattedText(Math.Round(ShownValue).ToString(CultureInfo.CurrentCulture),CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
            new Typeface(SettingsTheme.Display,FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal),26,dragging?accent:ink,dpi);
        double roll=dragging?Roll:0,rise=Value>=rolledFrom?1:-1;
        dc.DrawText(number,new Point(c.X-number.Width/2,c.Y-number.Height/2-6+rise*14*roll));
        if(roll>0)
        {
            var before=new FormattedText(Math.Round(rolledFrom).ToString(CultureInfo.CurrentCulture),CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                new Typeface(SettingsTheme.Display,FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal),18,SettingsTheme.Quiet,dpi);
            dc.PushOpacity(roll);
            dc.DrawText(before,new Point(c.X-before.Width/2,c.Y-before.Height/2-6-rise*18*(1.4-roll)));
            dc.Pop();
        }
        if(Unit.Length>0)
        {
            var unit=new FormattedText(Unit,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(FontFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),10.5,SettingsTheme.Quiet,dpi);
            dc.DrawText(unit,new Point(c.X-unit.Width/2,c.Y+number.Height/2-8));
        }
    }
}

public sealed partial class SettingsWindow
{
    // Big numbers that are tuned by eye get a dial in a card of their own, side by side when there is room.
    private void AddArcDials(StackPanel target,params (string Label,double Value,double Min,double Max,Action<double> Change,string Unit,double Step)[] dials)
    {
        var grid=new Grid{Margin=new(0,6,0,8)};
        var cards=new System.Collections.Generic.List<Border>();
        foreach(var d in dials)cards.Add(ArcDialCard(d.Label,d.Value,d.Min,d.Max,d.Change,d.Unit,d.Step));
        bool? wide=null;
        void Arrange()
        {
            bool fits=grid.ActualWidth<=0||grid.ActualWidth>=560*Accessibility.TextScale;
            if(wide==fits)return;
            wide=fits;
            grid.ColumnDefinitions.Clear();grid.RowDefinitions.Clear();
            for(int i=0;i<cards.Count;i++)
            {
                if(fits)grid.ColumnDefinitions.Add(new());else grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
                Grid.SetColumn(cards[i],fits?i:0);Grid.SetRow(cards[i],fits?0:i);
                cards[i].Margin=fits?new(i==0?0:6,0,i==cards.Count-1?0:6,0):new(0,i==0?0:6,0,i==cards.Count-1?0:6);
            }
        }
        foreach(var card in cards)grid.Children.Add(card);
        Arrange();grid.SizeChanged+=(_,_)=>Arrange();
        target.Children.Add(grid);
    }

    private Border ArcDialCard(string label,double value,double min,double max,Action<double> change,string unit,double step)
    {
        var dial=new ArcDial{Minimum=min,Maximum=max,Value=value,TickFrequency=step,IsSnapToTickEnabled=true,SmallChange=step,LargeChange=step*5,
            Unit=Localization.Text(unit.Trim()),Foreground=MayFinderAppearance.Ink,VerticalAlignment=VerticalAlignment.Center};
        UI.LocalizedName(dial,label);
        AutomationProperties.SetHelpText(dial,Localization.Format("{0:0.##} to {1:0.##} {2}",min,max,unit.Trim()));
        Button Step(string glyph,int direction)
        {
            var button=UI.CaptionButton(direction<0?"Decrease":"Increase",()=>dial.Value=Math.Clamp(dial.Value+direction*step,min,max));
            button.Content=new TextBlock{Text=glyph,FontSize=16,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,-2,0,0)};
            button.Width=30;button.Height=30;button.MinHeight=30;button.Padding=new(0);button.Tag=new CornerRadius(15);
            button.BorderThickness=new(.7);button.BorderBrush=SettingsTheme.Line;button.Background=UI.Brush(MayFinderAppearance.Light?"#0A000000":"#12FFFFFF");
            button.VerticalAlignment=VerticalAlignment.Center;button.Focusable=false;button.Cursor=Cursors.Hand;
            UI.Named(button,Localization.Format(direction<0?"Decrease {0}":"Increase {0}",Localization.Text(label)));
            return button;
        }
        var controls=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        var minus=Step("−",-1);var plus=Step("+",1);
        // The wheel turns the dial only after the pointer rested on it or clicked it, so scrolling the
        // page across a dial never changes a value. Shift turns five steps at a time.
        long rested=long.MaxValue;
        controls.Background=System.Windows.Media.Brushes.Transparent;
        controls.MouseEnter+=(_,_)=>rested=Environment.TickCount64+300;
        controls.MouseLeave+=(_,_)=>rested=long.MaxValue;
        controls.PreviewMouseLeftButtonDown+=(_,_)=>rested=0;
        controls.PreviewMouseWheel+=(_,e)=>
        {
            if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)||e.Delta==0)return;
            if(Environment.TickCount64<rested){rested=long.MaxValue;return;}
            e.Handled=true;
            int turn=Math.Sign(e.Delta)*(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?5:1);
            dial.Value=Math.Clamp(dial.Value+turn*step,min,max);
        };
        dial.Margin=new(4,0,4,0);
        controls.Children.Add(minus);controls.Children.Add(dial);controls.Children.Add(plus);
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,10,0)};
        var title=UI.Text(Localization.Text(label),14,MayFinderAppearance.Ink);title.FontWeight=FontWeights.SemiBold;title.TextWrapping=TextWrapping.Wrap;
        if(SettingsRowIcons.Badge(label) is {} badge)
        {
            var named=new DockPanel();badge.Margin=new(0,0,10,0);DockPanel.SetDock(badge,Dock.Left);named.Children.Add(badge);
            title.VerticalAlignment=VerticalAlignment.Center;named.Children.Add(title);text.Children.Add(named);
        }
        else text.Children.Add(title);
        string help=SettingDescription(label);
        if(help.Length>0){var hint=UI.Caption(help,12,UI.Muted);hint.Margin=new(0,4,0,0);hint.TextWrapping=TextWrapping.Wrap;text.Children.Add(hint);}
        // The name and its hint sit above, so a long name never breaks inside a word; − dial + sit centred below.
        // A wide card puts the name beside the dial, as in the mockups, which keeps it low enough
        // to sit whole under the preview; a narrow one stacks them.
        var layout=new Grid();
        layout.ColumnDefinitions.Add(new());layout.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        layout.Children.Add(text);layout.Children.Add(controls);
        bool? beside=null;
        void Place()
        {
            bool fits=layout.ActualWidth>=360*Accessibility.TextScale;
            if(beside==fits)return;
            beside=fits;
            Grid.SetColumnSpan(text,fits?1:2);
            Grid.SetRow(controls,fits?0:1);Grid.SetColumn(controls,fits?1:0);Grid.SetColumnSpan(controls,fits?1:2);
            text.VerticalAlignment=fits?VerticalAlignment.Center:VerticalAlignment.Top;text.Margin=new(0,0,fits?12:0,0);
            controls.HorizontalAlignment=HorizontalAlignment.Center;controls.Margin=new(0,fits?0:6,0,0);
        }
        Place();layout.SizeChanged+=(_,_)=>Place();
        // The card already drives the live preview; the per-row preview scanner must not rebuild its parts.
        foreach(var part in new FrameworkElement[]{dial,minus,plus})part.SetValue(PrecisePreviewAttachedProperty,true);
        var card=new Border{Child=layout,Padding=new(14,10,12,10),CornerRadius=new(14),BorderThickness=new(1),
            BorderBrush=SettingsTheme.Line,Background=UI.Brush(MayFinderAppearance.Light?"#08000000":"#0AFFFFFF")};
        void Outline()=>card.BorderBrush=dial.Dragging||dial.IsKeyboardFocused||card.IsMouseOver?(TryFindResource("Accent") as Brush??SettingsTheme.Bone):SettingsTheme.Line;
        card.MouseEnter+=(_,_)=>Outline();card.MouseLeave+=(_,_)=>Outline();
        dial.GotKeyboardFocus+=(_,_)=>Outline();dial.LostKeyboardFocus+=(_,_)=>Outline();dial.DraggingChanged+=_=>Outline();
        dial.ValueChanged+=(_,_)=>
        {
            change(dial.Value);
            ConfigurePreviewForSetting(label);
            Save();
        };
        WireSettingPreview(card,label);WireSettingPreview(dial,label);
        return card;
    }
}

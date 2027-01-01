using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MayBi;

internal sealed class ActivityCapsuleSurface:IDisposable
{
    internal const double CapsuleWidth=96,CapsuleHeight=36,Step=42;
    // Beside the island at the top edge the capsule takes its contour and height; four points of the two
    // shoulders overlap, so together they read as one shape. A capsule the person moved away stays round.
    // "Joined" is that contour; every other form of CapsuleForm wears the same paint on its own geometry.
    private CapsuleForm? form;
    private bool joined=>form is {Contour:true};
    private (Rect Island,Rect Work,bool Visible)? lastPlace;
    internal bool Joined=>joined;
    private readonly App app;
    private readonly MayBiTools hub;
    private readonly Action<bool> reelState;
    private readonly Func<bool> ownerVisible;
    private readonly StableWindow front,reel;
    private readonly CapsuleDrag drag;
    private readonly Button frontButton;
    private readonly Border frontCard;
    private readonly TimerActivityButtons frontActions;
    private readonly CapsuleContent frontContent=new();
    private readonly List<CarouselCard> cards=new();
    private double reelWidth=CapsuleWidth;
    // Beside the island the open list hangs under the capsule, which stays in its place.
    private bool hangs;
    private int hanging=>hangs?1:0;
    private readonly StackPanel reelTrack=new(){Width=96,VerticalAlignment=VerticalAlignment.Top};
    private readonly Canvas viewport=new(){Width=96,Height=120,ClipToBounds=true,Background=Brushes.Transparent};
    private readonly TranslateTransform slide=new();
    private readonly Geometry frontContour=Frozen(new RectangleGeometry(new Rect(0,0,96,36),13,13));
    private Geometry reelContour=Geometry.Empty;
    private (int Cards,double Slide,double Height,double Width)? contourKey;
    private OutsideClick? outside;
    // Windows allows half a second between the two clicks. Most hands need half of that, and a single click felt stuck.
    internal const int DoubleClickWaitMs=280;
    private readonly DispatcherTimer frontClickDelay=new(){Interval=TimeSpan.FromMilliseconds(Math.Min(DoubleClickWaitMs,System.Windows.Forms.SystemInformation.DoubleClickTime))};
    private Rect monitor=Rect.Empty;
    private bool? observedVisibility;
    private bool disposed,allowed,opening,positioned,animating,suppressFrontClick;
    private int revision,wheelRemainder;
    private int selectedReelRow;
    private double reelRest;
    private string[] renderedOrder=[];
    private string renderedFrontId="";
    private string frontId="",frontCaption="",frontTitle="",frontValue="",frontDetail="";
    private MayBiActivity[]? publishedSnapshot;
    private string publishedSelection="";
    private (bool HighContrast,Brush Ink,Brush Muted) publishedAppearance;
    internal int DiagnosticContentUpdates {get;private set;}
    internal int DiagnosticRefreshCount {get;private set;}
    internal bool ReelOpen=>reel.IsVisible;
    internal Window FrontWindow=>front;
    internal Window ReelWindow=>reel;
    internal bool SlideActive=>animating;
    internal Rect[] VisibleCardBounds=>cards.Select((_,index)=>new Rect(0,index*Step+slide.Y,reelWidth,36)).Where(bounds=>new Rect(0,0,reelWidth,viewport.Height).Contains(bounds)).ToArray();
    private static readonly ControlTemplate captionTemplate=ButtonTemplate();
    private static T Frozen<T>(T value) where T:Freezable{value.Freeze();return value;}
    private static StableWindow Shell(Window owner,string title,double width,double height)=>new(){Owner=owner,Title=title,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,Topmost=true,Width=width,Height=height};
    internal ActivityCapsuleSurface(App app,Window owner,MayBiTools hub,Action<bool> reelState,Func<bool>? ownerVisible=null)
    {
        this.app=app;this.hub=hub;this.reelState=reelState;this.ownerVisible=ownerVisible??(()=>owner.IsVisible&&owner.IsLoaded);
        front=Shell(owner,"MayBi activity capsule",96,36);reel=Shell(owner,"MayBi activity carousel",96,120);
        drag=new(app,front,"activity",Moved){Whole=true};drag.Attach();
        MayFinderGlass.Attach(front,13,()=>form!=null&&frontCard is SurfaceBorder hanging?hanging.Contour:frontContour);MayFinderGlass.Attach(reel,13,ReelContour);
        frontButton=UI.CaptionButton("Activity capsule",FrontClick);ConfigureButton(frontButton);frontButton.Content=frontContent.Body;
        frontActions=new(frontButton,frontContent.ProgressLine,frontContent.Water){Compact=frontContent.Compact};frontCard=RoundedCard(frontActions.Body);front.Content=frontCard;((SurfaceBorder)frontCard).Beside=()=>form!=null?app.Island?.CapsulePaint:null;frontContent.Water.Shape=()=>((SurfaceBorder)frontCard).Contour;reelTrack.RenderTransform=slide;viewport.Children.Add(reelTrack);reel.Content=viewport;
        slide.Changed+=(_,_)=>{contourKey=null;if(reel.IsVisible)MayFinderGlass.QueueShape(reel);};
        foreach(var window in new[]{front,reel})
        {
            window.SourceInitialized+=(_,_)=>{var handle=new WindowInteropHelper(window).Handle;Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)|0x08000080);};
            window.PreviewMouseWheel+=(_,e)=>{if(app.Settings.CapsuleWheel)Wheel(e.Delta);e.Handled=true;};
            window.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){CloseReel();e.Handled=true;}else if(e.Key is Key.Up or Key.Down){Cycle(e.Key==Key.Up?-1:1);e.Handled=true;}};
        }
        front.MouseRightButtonUp+=(_,e)=>
        {
            if(e.Handled||QuickSettingsMenu.OwnedByControl(e.OriginalSource,front))return;
            CloseReel();QuickSettingsMenu.Show(MayFinderWindow.BuildCapsuleQuickMenu(app,"activity"),frontCard);e.Handled=true;
        };
        frontClickDelay.Tick+=(_,_)=>{frontClickDelay.Stop();if(CanShow)ToggleReel();};
        frontButton.PreviewMouseLeftButtonDown+=(_,e)=>
        {
            if(e.ClickCount!=2){suppressFrontClick=false;return;}if(app.Settings.ActivityDoubleClick=="None")return;
            suppressFrontClick=true;e.Handled=true;DoubleClick();
        };
        frontButton.PreviewMouseLeftButtonUp+=(_,_)=>{if(suppressFrontClick)front.Dispatcher.BeginInvoke(DispatcherPriority.Input,()=>suppressFrontClick=false);};
        hub.Changed+=Refresh;app.SettingsChanged+=RefreshAppearance;RefreshAppearance();
    }
    private void Moved()
    {
        if(drag.Active)
        {
            CloseReel();
            if(form!=null)Wear(CapsuleForm.Free(app.Settings.CapsuleShape,form.IslandHeight));
        }
        else
        {
            // Brought back near its own place, the capsule returns to the island.
            if(app.Settings.CapsuleSnap&&drag.Placed&&home is {} rest&&Math.Abs(front.Left-rest.X)<CapsuleForm.SnapDistance&&Math.Abs(front.Top-rest.Y)<CapsuleForm.SnapDistance)drag.Return();
            // So does a cancelled drag, or one that ended where it began.
            if(lastPlace is {} last)Place(last.Island,last.Work,last.Visible);
        }
        if(reel.IsVisible)PositionReel();
    }
    private Point? home;
    private void Wear(CapsuleForm? next)
    {
        bool changed=form!=next;form=next;
        frontContent.Wear(next);frontActions.Wear(next);
        double width=next==null?CapsuleWidth:frontContent.Need(),height=next?.Height??CapsuleHeight;
        var card=(SurfaceBorder)frontCard;
        if(!changed&&front.Width==width&&front.Height==height)return;
        card.CornerRadius=next==null?new(13):next.Corners(app.Settings.Radius);
        front.Width=width;front.Height=height;card.Capsule=joined;
        // The paint and the ink follow the island only while the capsule wears them.
        if(watchedIsland==null&&next!=null&&app.Island?.CapsulePaint is {} island){watchedIsland=island;island.PaintChanged+=IslandPaintChanged;}
        RefreshIslandInk();
        card.InvalidateVisual();MayFinderGlass.QueueShape(front);
    }
    // One width for every kind; only a longer text, such as a line of a song, stretches the capsule.
    private void FitForm()
    {
        if(form==null)return;
        double width=frontContent.Need();if(front.Width==width)return;
        front.Width=width;frontCard.InvalidateVisual();MayFinderGlass.QueueShape(front);
        // On the left of the island the far edge moves, not the near one.
        if(lastPlace is {} last)Place(last.Island,last.Work,last.Visible);
    }
    private IslandSurface? watchedIsland;
    private void IslandPaintChanged(){if(disposed||form==null)return;RefreshIslandInk();frontCard.InvalidateVisual();}
    private void RefreshIslandInk()
    {
        frontCard.Opacity=form!=null&&!Accessibility.HighContrast?app.Island?.CapsulePaintOpacity??1:1;
        var ink=form!=null&&!Accessibility.HighContrast?app.Island?.CapsuleInk:null;
        if(ReferenceEquals(ink,frontContent.IslandInk))return;
        frontContent.IslandInk=ink;publishedSnapshot=null;
        if(hub.ActivityRegistry.Front(app.Settings) is {} current)frontContent.Update(current);
    }
    // The timer actions are siblings of the main button. They never invoke its click or close the reel.
    private sealed class TimerActivityButtons
    {
        internal Grid Body {get;}=new();
        private readonly StackPanel actions=new(){Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,4,0),Visibility=Visibility.Collapsed};
        private readonly Button anchor,toggle,cancel;
        private ActivityTimerControls? timer;
        private Action? cancelAction;
        private bool interactive;

        internal TimerActivityButtons(Button anchor,UIElement progressLine,UIElement water)
        {
            this.anchor=anchor;
            Body.Children.Add(water);Body.Children.Add(anchor);Body.Children.Add(progressLine);
            toggle=Icons.Button("pause",Localization.Text("Pause"),()=>timer?.Toggle(),false,20);
            cancel=Icons.Button("x",Localization.Text("Cancel"),()=>cancelAction?.Invoke(),false,20);
            foreach(var button in new[]{toggle,cancel})
            {
                button.Width=button.Height=20;button.MinWidth=button.MinHeight=0;
                button.Padding=new(3);button.Margin=new(2,0,0,0);
                actions.Children.Add(button);
            }
            Body.Children.Add(actions);
            Body.MouseEnter+=(_,_)=>ApplyVisibility();Body.MouseLeave+=(_,_)=>ApplyVisibility();
            Body.IsKeyboardFocusWithinChanged+=(_,_)=>ApplyVisibility();
        }

        internal Action<bool>? Compact;
        private CapsuleForm? form;
        private double Edge=>form==null?4:Math.Max(4,form.Side-10);
        internal void Wear(CapsuleForm? next){if(form==next)return;form=next;actions.Margin=new(0,0,Edge,0);ApplyVisibility();Compact?.Invoke(next!=null&&actions.Visibility==Visibility.Visible);Clear();}
        private void Clear()=>anchor.Margin=actions.Visibility==Visibility.Visible?new Thickness(0,0,Edge+(form==null?40:42),0):new Thickness(0);
        internal void Update(MayBiActivity activity,bool enabled,string suffix="")
        {
            string previousTitle=toggle.ToolTip?.ToString()??"";
            timer=activity.Timer;cancelAction=activity.Cancel;interactive=enabled&&timer!=null;
            if(timer!=null)
            {
                string name=Localization.Text(timer.Running?"Pause":"Resume")+" · "+activity.Title;
                if(!string.Equals(name,previousTitle,StringComparison.Ordinal))
                {
                    UI.Named(toggle,name);toggle.ToolTip=name;Motion.Icon(toggle,timer.Running?"pause":"play",11);
                    UI.Named(cancel,Localization.Text("Cancel")+" · "+activity.Title);cancel.ToolTip=AutomationProperties.GetName(cancel);
                }
                AutomationProperties.SetAutomationId(toggle,"ActivityTimerToggle:"+activity.Id+suffix);
                AutomationProperties.SetAutomationId(cancel,"ActivityTimerCancel:"+activity.Id+suffix);
            }
            ApplyVisibility();
        }

        private void ApplyVisibility()
        {
            // A circle has room for its picture only.
            bool show=interactive&&form is not {PictureOnly:true}&&(Body.IsMouseOver||Body.IsKeyboardFocusWithin);
            var visible=show?Visibility.Visible:Visibility.Collapsed;
            if(actions.Visibility==visible)return;
            actions.Visibility=visible;
            Clear();Compact?.Invoke(show&&form!=null);
        }
    }
    private static ControlTemplate ButtonTemplate()
    {
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty,HorizontalAlignment.Stretch);presenter.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Stretch);
        return new ControlTemplate(typeof(Button)){VisualTree=presenter};
    }
    private static void ConfigureButton(Button button)
    {button.Margin=new(0);button.Padding=new(0);button.MinHeight=0;button.Background=Brushes.Transparent;button.Tag=new CornerRadius(13);button.Template=captionTemplate;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;}
    private static Border RoundedCard(UIElement child){var card=MayFinderAppearance.Card(child,13,false);card.Background=MayFinderAppearance.Capsule;card.Tag="MayFinderPreserve";if(card is SurfaceBorder glass)glass.Liquid="Capsules";return card;}
    // One capsule as it looks on the desktop, for the settings previews.
    internal static Border Sample(MayBiActivity activity)
    {
        var content=new CapsuleContent();content.Update(activity);
        var card=RoundedCard(content.Body);card.Width=CapsuleWidth;card.Height=CapsuleHeight;card.IsHitTestVisible=false;card.BorderBrush=MayFinderAppearance.Line;
        return card;
    }
    private Geometry ReelContour()
    {
        var key=(cards.Count,slide.Y,viewport.Height,reelWidth);if(contourKey==key)return reelContour;double round=form!=null?CapsuleHeight/2:13;
        var group=new GeometryGroup();for(int i=0;i<cards.Count;i++)group.Children.Add(new RectangleGeometry(new Rect(0,i*Step+slide.Y,reelWidth,36),round,round));
        contourKey=key;return reelContour=Frozen(group);
    }
    internal bool ContainsScreenPoint(Point physical)
    {
        foreach(var window in new[]{front,reel})if(window.IsVisible){try{var point=window.PointFromScreen(physical);if(new Rect(0,0,window.ActualWidth,window.ActualHeight).Contains(point)&&MayFinderGlass.Contains(window,point))return true;}catch(InvalidOperationException){}}
        return false;
    }
    private sealed class CapsuleContent
    {
        private static readonly Brush trackInk=UI.Brush("#24FFFFFF"),pausedInk=UI.Brush("#E8C468");
        internal readonly Grid Body=new(){Margin=new(7,2,7,2)};
        internal readonly Grid ProgressLine=new(){Width=CapsuleWidth-20,Height=2,Margin=new(0,0,0,2),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,IsHitTestVisible=false,Visibility=Visibility.Collapsed};
        private readonly Rectangle progressTrack=new(){RadiusX=1,RadiusY=1},progressFill=new(){RadiusX=1,RadiusY=1};
        private readonly ScaleTransform progressScale=new(0,1);
        private readonly TranslateTransform textOffset=new();
        private readonly TextBlock value=UI.Text("",13,MayFinderAppearance.Ink),detail=UI.Text("",9,MayFinderAppearance.Muted);
        private string icon="";
        private Brush? iconInk;
        private bool highContrast;
        private CapsuleForm? form;
        private bool worn=>form!=null;
        private bool pictureOnly=>form is {PictureOnly:true};
        // How a running timer is drawn; other kinds keep their icon and line.
        private string look="";
        internal readonly CapsuleWater Water=new(){Visibility=Visibility.Collapsed};
        internal Brush? IslandInk;
        private readonly ActivityVisual wave=new(){WaveOnly=true,Width=48,Height=16,HorizontalAlignment=HorizontalAlignment.Right,Visibility=Visibility.Collapsed};
        private DispatcherTimer? waveTick;
        // The capsules are equally wide; only a longer text, such as a line of a song, stretches one.
        internal double Need()
        {
            if(form==null){ProgressLine.Width=CapsuleWidth-20;return CapsuleWidth;}
            if(form.PictureOnly)return form.Height;
            if(!compact)
            {
                // A new text marks only itself; without this the row would answer with the size of the previous one.
                row.InvalidateMeasure();Body.InvalidateMeasure();
                Body.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));Body.InvalidateMeasure();
                // Two points of room: a rounded size a hair below the real one would cut the last letters.
                need=Math.Clamp(Math.Ceiling((Body.DesiredSize.Width+2)/4)*4,form.Minimum,form.Maximum);
            }
            ProgressLine.Width=Math.Max(0,need-2*form.LineInset);
            return need;
        }
        private readonly StackPanel row=new(){VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right};
        private double need;
        private bool compact;
        private string kind="";
        // While the pointer shows the timer buttons, the time alone stays beside them.
        internal void Compact(bool value)
        {
            if(compact==value)return;compact=value;Arrange();
        }
        private void Arrange()
        {
            Body.Margin=form==null?new(7,2,7,2):pictureOnly?new(0):compact?new(Math.Max(8,form.Side-10),0,0,0):new(form.Side,0,form.Side,0);
            Body.HorizontalAlignment=!worn?HorizontalAlignment.Stretch:compact?HorizontalAlignment.Left:HorizontalAlignment.Center;
            bool held=worn&&!pictureOnly&&ContentSymbol.HoldsValue(icon);
            // A line of a song needs the whole capsule, so it goes without an icon.
            var width=pictureOnly?GridLength.Auto:kind=="lyrics"&&!pictureOnly||look is "Drop" or "Line" or "Time"||worn&&compact?new GridLength(0):held?GridLength.Auto:new GridLength(worn?25:16);
            if(Body.ColumnDefinitions[0].Width!=width)Body.ColumnDefinitions[0].Width=width;
            ShowWave(kind=="music",held);
        }
        private void ShowWave(bool shown,bool held)
        {
            row.Visibility=pictureOnly?Visibility.Collapsed:Visibility.Visible;
            wave.Width=worn?36:48;wave.Visibility=shown?Visibility.Visible:Visibility.Collapsed;value.Visibility=shown||held?Visibility.Collapsed:Visibility.Visible;
        }
        private void RunWave()
        {
            waveTick?.Stop();waveTick=null;if(!wave.IsVisible)return;
            // The real level of what is playing; it stops with the capsule and while animations are off.
            var clock=System.Diagnostics.Stopwatch.StartNew();
            waveTick=new DispatcherTimer(TimeSpan.FromMilliseconds(33),DispatcherPriority.Render,(_,_)=>
            {
                if(App.Current is not {} app)return;
                double dt=clock.Elapsed.TotalSeconds;clock.Restart();
                bool move=app.Media.Playing&&Motion.Enabled&&!app.GameForegroundPaused;
                double peak=move?app.Audio.MediaPeak(app.Media.Selected?.SourceAppUserModelId):0;
                wave.Sample(peak,dt,0,false,false,move&&!app.Audio.MediaMeterMuted,Environment.TickCount64/1000d,spectrum:app.Audio.MediaSpectrum,sensitivity:app.Settings.WaveformSensitivity);
            },wave.Dispatcher);
            waveTick.Start();
        }
        // Like the closed island: the icon and the value side by side in the middle, the line near the bottom.
        internal void Wear(CapsuleForm? next)
        {
            if(form==next)return;form=next;
            ProgressLine.Margin=new(0,0,0,next!=null?3:2);
            detail.Visibility=next!=null?Visibility.Collapsed:Visibility.Visible;value.MaxWidth=TextRoom;
            value.FontWeight=next!=null?FontWeights.SemiBold:FontWeights.Medium;
            textOffset.Y=next==null&&ProgressLine.Visibility==Visibility.Visible?-3:0;icon="";Arrange();
        }
        private double TextRoom=>form==null?66:form.Maximum-2*form.Side-(kind=="lyrics"?0:25);
        internal CapsuleContent()
        {
            wave.IsVisibleChanged+=(_,_)=>RunWave();
            // The same letters as on the island, also after the capsule was moved away.
            TextElement.SetFontFamily(Body,IslandMockupStyle.Font);
            progressFill.RenderTransform=progressScale;ProgressLine.Children.Add(progressTrack);ProgressLine.Children.Add(progressFill);
            Body.ColumnDefinitions.Add(new(){Width=new GridLength(16)});Body.ColumnDefinitions.Add(new());Body.Children.Add(new Grid());
            row.RenderTransform=textOffset;value.HorizontalAlignment=HorizontalAlignment.Right;value.FontWeight=FontWeights.Medium;value.TextTrimming=TextTrimming.CharacterEllipsis;value.MaxWidth=66;
            value.TextWrapping=TextWrapping.NoWrap;Typography.SetNumeralAlignment(value,FontNumeralAlignment.Tabular);
            detail.TextTrimming=TextTrimming.CharacterEllipsis;detail.TextWrapping=TextWrapping.NoWrap;detail.MaxWidth=66;row.Children.Add(wave);row.Children.Add(value);row.Children.Add(detail);Grid.SetColumn(row,1);Body.Children.Add(row);
        }
        internal void Update(MayBiActivity activity,bool neighbor=false)
        {
            var currentInk=IslandInk??MayFinderAppearance.Ink;var currentMuted=MayFinderAppearance.Muted;
            var settings=App.Current?.Settings;
            bool contrast=Accessibility.HighContrast,paused=activity.Timer is {Running:false};
            // A paused timer is amber; otherwise the capsules keep their own theme accent when one is set.
            var accent=contrast?currentInk:paused?pausedInk:
                settings!=null&&IslandInk==null&&!ThemePalette.UsesDefault(ThemeSurface.Capsules,settings)?ThemePalette.AccentBrush(ThemeSurface.Capsules,settings):currentInk;
            kind=MayBiActivityRegistry.Kind(activity.Id);
            look=worn&&activity.Progress.HasValue&&(activity.Timer!=null||kind is "timer" or "event" or "power")?settings?.TimerLook??"Ring":"";
            if(ReferenceEquals(accent,currentInk))accent=ContentSymbol.Tint(kind,currentInk);
            var glyph=ContentSymbol.Glyph(settings,activity);
            // The round capsule is too narrow for two rings.
            if((!worn||pictureOnly)&&ContentSymbol.HoldsValue(glyph))glyph="settings-cpu";
            // A circle keeps the ring for every look: without it nothing would show how much is left.
            if(look=="Ring"||look.Length>0&&pictureOnly)glyph=CapsuleRing.Glyph;
            if(icon!=glyph||iconInk!=accent||highContrast!=contrast){icon=glyph;iconInk=accent;highContrast=contrast;Body.Children.RemoveAt(0);var symbol=ContentSymbol.Create(icon,worn?15:13,accent);symbol.VerticalAlignment=VerticalAlignment.Center;if(worn)symbol.HorizontalAlignment=HorizontalAlignment.Left;Body.Children.Insert(0,symbol);}
            Arrange();if(worn)value.MaxWidth=TextRoom;
            if(value.Text!=activity.Value)value.Text=activity.Value;if(detail.Text!=activity.Detail)detail.Text=activity.Detail;
            double opacity=neighbor?.8:1;if(Body.Opacity!=opacity)Body.Opacity=ProgressLine.Opacity=opacity;
            if(value.Foreground!=currentInk)value.Foreground=currentInk;if(detail.Foreground!=currentMuted)detail.Foreground=currentMuted;
            double valueOpacity=paused?.85:1;if(value.Opacity!=valueOpacity)value.Opacity=valueOpacity;
            var visibility=activity.Progress.HasValue&&!pictureOnly&&(look.Length==0||look=="Line")?Visibility.Visible:Visibility.Collapsed;
            if(ProgressLine.Visibility!=visibility){ProgressLine.Visibility=visibility;textOffset.Y=!worn&&visibility==Visibility.Visible?-3:0;}
            var track=contrast?currentMuted:trackInk;if(progressTrack.Fill!=track)progressTrack.Fill=track;
            // The same line as on the island, unless the timer is paused.
            Brush line=contrast||paused||settings==null?accent:ThemePalette.ProgressBrush(settings);
            if(progressFill.Fill!=line)progressFill.Fill=line;
            double progress=activity.Progress.GetValueOrDefault();if(look!="Line"&&progressScale.ScaleX!=progress)progressScale.ScaleX=progress;
            ShowTimer(1-progress,contrast||paused?accent:line,paused||contrast);
        }
        // The approved looks of a running timer: a ring, water, a line that brightens to its end, or the time alone.
        private void ShowTimer(double left,Brush paint,bool plain)
        {
            if(Body.Children[0] is CapsuleRing ring){ring.Paint=paint;ring.Share=left;}
            var water=look=="Drop"&&!pictureOnly?Visibility.Visible:Visibility.Collapsed;if(Water.Visibility!=water)Water.Visibility=water;
            if(water==Visibility.Visible){Water.Paint=paint;Water.Share=left;}
            bool line=look=="Line";if(line&&progressScale.ScaleX!=left)progressScale.ScaleX=left;double height=line?3:2;
            if(ProgressLine.Height!=height){ProgressLine.Height=height;progressTrack.RadiusX=progressTrack.RadiusY=progressFill.RadiusX=progressFill.RadiusY=height/2;}
            if(line&&!plain&&paint is SolidColorBrush solid)progressFill.Fill=CapsuleTimerPaint.Line(solid.Color);
            var glow=line&&!plain&&!Motion.SimplifyEffects?CapsuleTimerPaint.Glow:null;if(!ReferenceEquals(ProgressLine.Effect,glow))ProgressLine.Effect=glow;
            double size=look=="Time"?15:13;if(value.FontSize!=size*Accessibility.TextScale)Accessibility.SetFontSize(value,size);
        }
    }
    private sealed class CarouselCard
    {
        internal readonly CapsuleContent Content=new();
        internal readonly Button Button;
        internal readonly Border Border;
        internal readonly TimerActivityButtons TimerActions;
        internal string Id="",Caption="",Title="",Value="",Detail="";
        internal int Offset=int.MaxValue;
        internal CarouselCard(Action<string> select)
        {
            Button=UI.CaptionButton("Activity capsule",()=>select(Id));ConfigureButton(Button);Button.Height=36;Button.Content=Content.Body;
            TimerActions=new(Button,Content.ProgressLine,Content.Water);Border=RoundedCard(TimerActions.Body);Content.Water.Shape=()=>((SurfaceBorder)Border).Contour;Border.Width=96;Border.Height=36;Border.Margin=new(0,0,0,6);
        }
    }
    private void RefreshAppearance()
    {
        if(disposed)return;
        if(animating&&(!Motion.Enabled||Motion.SimplifyEffects))StopSlide(reelRest);
        MayFinderGlass.Apply(front);MayFinderGlass.Apply(reel);frontCard.Background=MayFinderAppearance.Capsule;frontCard.BorderBrush=MayFinderAppearance.Line;
        foreach(var card in cards){card.Border.Background=MayFinderAppearance.Capsule;card.Border.BorderBrush=MayFinderAppearance.Line;}
        ((SurfaceBorder)frontCard).SetCapsuleLight(app,false);RefreshIslandInk();
        foreach(var card in cards)((SurfaceBorder)card.Border).SetCapsuleLight(app,false);
        RefreshCore(true);
    }
    private void Refresh()=>RefreshCore(false);
    private void RefreshCore(bool force)
    {
        if(disposed)return;if(app.DiagnosticMode)DiagnosticRefreshCount++;
        observedVisibility=CanShow;if(observedVisibility!=true){HideWindows();return;}
        var list=hub.ActivityRegistry.OrderedSnapshot(app.Settings);if(list.Length==0){Leave();return;}
        var activity=list[hub.ActivityRegistry.FrontIndex(list)];
        // Other tool producers may raise Changed without changing any activity.
        // Readiness, appearance and selection changes still repaint immediately.
        var appearance=(Accessibility.HighContrast,MayFinderAppearance.Ink,MayFinderAppearance.Muted);
        if(!force&&ReferenceEquals(publishedSnapshot,list)&&publishedSelection==activity.Id&&publishedAppearance==appearance&&(front.IsVisible||reel.IsVisible))return;
        publishedSnapshot=list;publishedSelection=activity.Id;publishedAppearance=appearance;if(app.DiagnosticMode)DiagnosticContentUpdates++;
        frontContent.Update(activity);FitForm();
        frontActions.Update(activity,true);
        string frontDescription=activity.Tooltip??activity.Detail;
        if(frontTitle!=activity.Title||frontValue!=activity.Value||frontCaption.Length==0||frontDetail!=frontDescription)
        {
            frontTitle=activity.Title;frontValue=activity.Value;frontDetail=frontDescription;frontCaption=activity.Title+" · "+activity.Value;
            frontButton.ToolTip=frontCaption+(frontDetail.Length>0?"\n"+frontDetail:"")+"\n"+Localization.Text("Click: carousel. Scroll up or down: another activity.");
            UI.Named(frontButton,frontCaption);AutomationProperties.SetHelpText(frontButton,frontDetail);
        }
        if(frontId!=activity.Id){frontId=activity.Id;AutomationProperties.SetAutomationId(frontButton,"ActivityCapsule:"+activity.Id);}
        if(reel.IsVisible){if(!opening)RenderReel(0,list);}else if(!front.IsVisible&&!opening){bool first=!present;present=true;if(first&&MotionWanted&&Beside)Veil(0);front.Show();if(first)Appear();}
    }
    // The capsule moves only when the first activity starts and the last one ends. Opening the island or a game hides it at once.
    private CapsuleStage? stage;
    private bool present;
    internal bool MotionActive=>stage?.Active==true;
    private bool MotionWanted=>app.Settings.CapsuleAppear!="None"&&Motion.Enabled&&!Motion.SimplifyEffects&&!app.Settings.ReduceMotion&&!app.GameForegroundPaused&&!Accessibility.HighContrast;
    private void Veil(double opacity){if(front.Opacity!=opacity){front.Opacity=opacity;MayFinderGlass.Opacity(front,opacity);}}
    private void EndMotion(){stage?.Stop();front.BeginAnimation(UIElement.OpacityProperty,null);Veil(1);}
    // Away from the island nothing can stretch or fall, so a moved capsule only fades.
    private bool Beside=>form!=null&&!drag.Placed&&lastPlace is {} last&&Math.Abs(last.Island.Top-last.Work.Top)<3&&app.Settings.DockEdge=="Top";
    private void Appear()
    {
        double from=stage is {Leaving:true}?CapsuleMotion.Turn(stage.View.Time):0;
        if(!MotionWanted){EndMotion();return;}
        if(!Beside)
        {
            EndMotion();
            front.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(app.Settings.CapsuleAppearMs)){FillBehavior=FillBehavior.Stop});return;
        }
        front.UpdateLayout();var picture=CapsuleStage.Picture(((SurfaceBorder)frontCard).Child as FrameworkElement,front.Width,front.Height);
        Play(false,from,picture,()=>Veil(1));
    }
    private void Leave()
    {
        if(stage is {Leaving:true})return;
        bool was=present&&front.IsVisible&&!reel.IsVisible&&MotionWanted&&Beside;present=false;
        if(!was){HideWindows();return;}
        double from=stage is {Active:true} running?CapsuleMotion.Turn(running.View.Time):0;
        var picture=CapsuleStage.Picture(((SurfaceBorder)frontCard).Child as FrameworkElement,front.Width,front.Height);
        HideWindows();Play(true,from,picture,()=>{});
    }
    private void Play(bool leaving,double from,ImageSource? picture,Action done)
    {
        stage??=new(front.Owner);
        var view=stage.View;view.Content=picture;view.Paint=app.Island?.CapsulePaint;view.PaintOpacity=frontCard.Opacity;view.Radius=view.Paint?.Radius??app.Settings.Radius;view.Light=((SurfaceBorder)frontCard).CapsuleLight;
        FollowStage();stage.Play(app.Settings.CapsuleAppear,leaving,from,app.Settings.CapsuleAppearMs,done);
    }
    private void FollowStage()
    {
        if(stage!=null&&form!=null&&lastPlace is {} last)stage.Follow(last.Island,new Rect(front.Left,front.Top,front.Width,front.Height),form);
    }
    internal void SetVisible(bool visible){if(allowed==visible)return;allowed=visible;Refresh();}
    private bool CanShow=>allowed&&positioned&&ownerVisible();
    internal void Place(Rect island,Rect work,bool visible)
    {
        if(disposed)return;
        lastPlace=(island,work,visible);monitor=work;allowed=visible;
        if(!drag.Active)
        {
            bool beside=app.Settings.Preset=="Mac"&&app.Settings.DockEdge=="Top"&&!drag.Placed&&Math.Abs(island.Top-work.Top)<3;
            if(hangs!=beside){CloseReel();hangs=beside;}
            Wear(app.Settings.Preset!="Mac"?null:beside?CapsuleForm.Beside(app.Settings.CapsuleShape,island.Height):CapsuleForm.Free(app.Settings.CapsuleShape,island.Height));
        }
        var placement=PowerDropPlacement.Place(island,work,1);positioned=placement!=null;if(placement==null){observedVisibility=false;HideWindows();return;}
        var bounds=placement.Value.Bounds;double top=bounds.Y+(bounds.Height-36)/2;
        var rest=new Point(bounds.X,top);
        if(app.Settings.Preset=="Mac"&&app.Settings.DockEdge=="Top"&&Math.Abs(island.Top-work.Top)<3)
        {
            var place=CapsuleForm.Beside(app.Settings.CapsuleShape,island.Height);double gap=place.Gap(app.Settings.CapsuleGap);
            rest=new(placement.Value.Left?island.Left-gap-front.Width:island.Right+gap,island.Top+place.Top);
        }
        home=rest;
        var target=drag.Place(rest,work);
        if(front.Left!=target.X)front.Left=target.X;if(front.Top!=target.Y)front.Top=target.Y;
        if(MotionActive){if(Beside)FollowStage();else EndMotion();}
        // Island motion moves the owned window without republishing its content.
        // Still re-evaluate readiness for a just-loaded or newly revealed owner.
        if(observedVisibility!=CanShow)Refresh();if(reel.IsVisible)PositionReel();
    }
    private void PositionReel()
    {
        if(monitor.IsEmpty)return;double left=Math.Clamp(front.Left+(front.Width-reelWidth)/2,monitor.Left,Math.Max(monitor.Left,monitor.Right-reelWidth));if(reel.Left!=left)reel.Left=left;
        // Unfold at the front capsule rather than drawing the selected activity twice.
        double top=Math.Clamp(hanging>0?front.Top+front.Height+Step-CapsuleHeight:front.Top+(front.Height-36)/2-selectedReelRow*Step,monitor.Top,Math.Max(monitor.Top,monitor.Bottom-reel.Height));if(reel.Top!=top)reel.Top=top;
    }
    internal void ToggleReel(){if(reel.IsVisible)CloseReel();else OpenReel();}
    private void FrontClick()
    {
        if(disposed||!CanShow)return;
        if(suppressFrontClick){suppressFrontClick=false;return;}if(app.Settings.ActivityDoubleClick=="None"){ToggleReel();return;}
        frontClickDelay.Stop();frontClickDelay.Start();
    }
    internal void DoubleClick()
    {
        if(disposed||!CanShow)return;
        frontClickDelay.Stop();CloseReel();if(app.Settings.ActivityDoubleClick=="Next")Cycle(1);else if(app.Settings.ActivityDoubleClick=="Open")hub.ActivityRegistry.Front(app.Settings)?.Open();
    }
    internal void OpenReel()
    {
        if(disposed||reel.IsVisible||!CanShow)return;var list=hub.ActivityRegistry.OrderedSnapshot(app.Settings);if(list.Length<=hanging)return;
        frontClickDelay.Stop();
        opening=true;reelState(true);RenderReel(0,list);PositionReel();reel.Show();if(hanging==0)front.Hide();MayFinderGlass.Apply(reel);
        outside=app.DiagnosticMode?null:new OutsideClick(reel,CloseReel,point=>MayFinderGlass.Contains(reel,point),additionalScreenArea:ContainsScreenPoint);opening=false;
        // Both windows are WS_EX_NOACTIVATE so opening the carousel never steals focus; only assistive technology (which needs a focus target) activates it.
        if(!app.DiagnosticMode&&System.Windows.Automation.Peers.AutomationPeer.ListenerExists(System.Windows.Automation.Peers.AutomationEvents.AutomationFocusChanged)){reel.Activate();cards.FirstOrDefault(card=>AutomationProperties.GetItemStatus(card.Button)==Localization.Text("Selected"))?.Button.Focus();}
    }
    internal void CloseReel()=>CloseReel(true);
    private void CloseReel(bool restoreFront)
    {
        if(disposed)return;frontClickDelay.Stop();wheelRemainder=0;
        if(!reel.IsVisible&&!opening)return;
        StopSlide(reelRest);outside?.Dispose();outside=null;
        reel.Hide();reelState(false);if(restoreFront&&CanShow&&hub.ActivityRegistry.Front(app.Settings)!=null&&!front.IsVisible)front.Show();
    }
    internal void Wheel(int delta)
    {
        int steps=WheelSteps(delta,ref wheelRemainder);if(steps!=0)Cycle(steps);
    }
    internal static int WheelSteps(int delta,ref int remainder)
    {
        if(delta==0)return 0;
        if(Math.Sign(delta)!=Math.Sign(remainder))remainder=0;
        long total=(long)remainder+delta;remainder=(int)(total%120);
        return -(int)(total/120);
    }
    private void StopSlide(double rest)
    {
        revision++;animating=false;slide.BeginAnimation(TranslateTransform.YProperty,null);slide.Y=rest;
    }
    internal void Cycle(int direction)
    {
        if(disposed||!CanShow||direction==0||hub.ActivityRegistry.OrderedSnapshot(app.Settings).Length<2)return;
        frontClickDelay.Stop();
        // Apply every notch immediately. A burst snaps to the latest selection
        // rather than replaying missed intermediate slides or leaving stale input.
        bool animate=!animating&&Math.Abs((long)direction)==1;
        if(animating)StopSlide(reelRest);
        hub.ActivityRegistry.Cycle(app.Settings,direction);opening=true;try{hub.RaiseChanged();}finally{opening=false;}if(reel.IsVisible)RenderReel(animate?direction:0);
    }
    private void RenderReel(int direction,MayBiActivity[]? snapshot=null)
    {
        var list=snapshot??hub.ActivityRegistry.OrderedSnapshot(app.Settings);if(list.Length<=hanging){CloseReel();return;}
        int skip=hanging,current=hub.ActivityRegistry.FrontIndex(list);
        bool namedTimers=list.Any(activity=>activity.Timer!=null);
        int maximum=namedTimers?Math.Clamp(app.Session.NamedTimerVisibleRows,1,3):3;
        int availableRows=monitor.IsEmpty?maximum:Math.Max(1,(int)Math.Floor((monitor.Height+6)/Step));
        int visible=Math.Max(1,Math.Min(Math.Min(maximum,availableRows),list.Length)-skip);
        bool circular=list.Length>=3||namedTimers&&list.Length>1;
        int count=circular?5:list.Length;
        bool structural=cards.Count!=count;
        int row=skip==0&&visible==3?1:0;
        double rest=(circular?(row-2)*Step:0)-skip*Step;
        bool changedRest=rest!=reelRest;
        reelRest=rest;selectedReelRow=row;
        bool orderChanged=renderedOrder.Length!=list.Length;
        for(int i=0;!orderChanged&&i<list.Length;i++)orderChanged=renderedOrder[i]!=list[i].Id;
        if(orderChanged)renderedOrder=list.Select(activity=>activity.Id).ToArray();
        bool selectionChanged=renderedFrontId!=list[current].Id;renderedFrontId=list[current].Id;
        // Producer ticks update retained text only. They must not cancel a user's slide or focus.
        // A changed activity order or external selection invalidates the slide's old neighbors.
        bool restoreFocus=structural&&reel.IsKeyboardFocusWithin;
        if(structural||changedRest||(animating&&(orderChanged||selectionChanged)))StopSlide(rest);
        if(structural){reelTrack.Children.Clear();cards.Clear();for(int i=0;i<count;i++){var card=new CarouselCard(id=>{hub.ActivityRegistry.Select(id);hub.RaiseChanged();CloseReel();});((SurfaceBorder)card.Border).SetCapsuleLight(app,false);cards.Add(card);reelTrack.Children.Add(card.Border);}contourKey=null;}
        double height=visible*Step-6;if(viewport.Height!=height){viewport.Height=height;reel.Height=height;contourKey=null;if(reel.IsVisible)PositionReel();}
        for(int i=0;i<count;i++)
        {
            int offset=circular?i-2:i;var activity=list[(current+offset+list.Length*4)%list.Length];var card=cards[i];bool center=offset==0;
            card.Content.Wear(form==null?null:CapsuleForm.Row);card.Content.IslandInk=frontContent.IslandInk;card.Content.Update(activity,!center);
            bool shown=circular?offset>=skip-row&&offset<visible+skip-row:i>=skip&&i<visible+skip;
            card.TimerActions.Update(activity,shown,":"+offset);
            bool changedCaption=card.Title!=activity.Title||card.Value!=activity.Value||card.Caption.Length==0;
            if(changedCaption){card.Title=activity.Title;card.Value=activity.Value;card.Caption=activity.Title+" · "+activity.Value;UI.Named(card.Button,card.Caption);}
            string description=activity.Tooltip??activity.Detail;
            if(changedCaption||card.Detail!=description){card.Detail=description;card.Button.ToolTip=card.Caption+"\n"+description;AutomationProperties.SetHelpText(card.Button,description);}
            if(card.Id!=activity.Id||card.Offset!=offset)AutomationProperties.SetAutomationId(card.Button,"ActivityChoice:"+activity.Id+":"+offset);
            card.Id=activity.Id;
            card.Button.Focusable=shown;
            if(card.Offset!=offset){card.Offset=offset;AutomationProperties.SetItemStatus(card.Button,Localization.Text(center?"Selected":"Not selected"));}
        }
        FitReel();
        if(restoreFocus)cards.FirstOrDefault(card=>card.Offset==0)?.Button.Focus();
        if(direction!=0&&!orderChanged&&circular&&Motion.Enabled&&!Motion.SimplifyEffects)
        {
            int generation=++revision;animating=true;var animation=new DoubleAnimation(rest+Math.Sign(direction)*Step,rest,TimeSpan.FromMilliseconds(220)){EasingFunction=new ExponentialEase{Exponent=6,EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
            animation.Completed+=(_,_)=>{if(generation!=revision)return;StopSlide(rest);};
            slide.Y=rest;slide.BeginAnimation(TranslateTransform.YProperty,animation);
        }
        if(structural||direction!=0)MayFinderGlass.QueueShape(reel);
    }
    // Every row is as wide as the widest one, and wears the island like the capsule above.
    private void FitReel()
    {
        double width=form==null?CapsuleWidth:Math.Max(CapsuleWidth,cards.Max(card=>card.Content.Need()));
        foreach(var card in cards)
        {
            var surface=(SurfaceBorder)card.Border;surface.Beside??=()=>form!=null?app.Island?.CapsulePaint:null;
            var corners=new CornerRadius(form==null?13:CapsuleHeight/2);if(surface.CornerRadius!=corners){surface.CornerRadius=corners;surface.InvalidateVisual();}
            if(surface.Width!=width)surface.Width=width;
        }
        if(reelWidth==width)return;
        reelWidth=width;reel.Width=viewport.Width=reelTrack.Width=width;contourKey=null;if(reel.IsVisible){PositionReel();MayFinderGlass.QueueShape(reel);}
    }
    private void HideWindows(){publishedSnapshot=null;EndMotion();CloseReel(false);if(front.IsVisible)front.Hide();}
    internal void Hide(){observedVisibility=null;HideWindows();}
    public void Dispose(){if(disposed)return;CloseReel(false);disposed=true;stage?.Dispose();hub.Changed-=Refresh;app.SettingsChanged-=RefreshAppearance;if(watchedIsland!=null)watchedIsland.PaintChanged-=IslandPaintChanged;front.Close();reel.Close();}
}

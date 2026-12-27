using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MayBi;

// A synthetic desktop only. No App, audio service, screen discovery, profile writes,
// or HWNDs are involved; positioning shares the production island policy.
internal sealed class GeometrySettingsPreview : Grid
{
    private const double ScreenWidth=960,ScreenHeight=540;
    private readonly string category;
    private readonly Canvas camera=new(){Width=ScreenWidth,Height=ScreenHeight,ClipToBounds=true};
    private readonly Canvas desktop=new(){Width=ScreenWidth,Height=ScreenHeight,ClipToBounds=true};
    private readonly Canvas backdrop=new(){Width=ScreenWidth,Height=ScreenHeight,IsHitTestVisible=false};
    private readonly Grid island=new(){HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
    private readonly IslandSurface surface=new(){IsHitTestVisible=false,SharedMaterial=true};
    private readonly Canvas content=new(){ClipToBounds=true};
    private readonly Canvas handles=new(){IsHitTestVisible=false};
    private readonly Border viewport;
    private readonly Viewbox view;
    private readonly Border ambient;
    // Whole screens stand on the wallpaper stepped back evenly, edge to edge of the card.
    private readonly Border shade=new(){Background=UI.Brush("#A60B121D"),IsHitTestVisible=false,Visibility=Visibility.Collapsed};
    private bool overlayCard;
    private readonly Grid previewComposition=new();
    private readonly UniformGrid phaseButtons=new(){Columns=3};
    private readonly WrapPanel extraActions=new(){Margin=new(0,4,0,0)};
    private readonly StackPanel previewControls;
    private readonly Border controlsPill;
    private readonly Button islandButton=new(){Background=Brushes.Transparent,BorderThickness=new(0),Padding=new(0)};
    private readonly TextBlock metrics=Label("",11),status=Label("",11),note=Label("",11);
    private readonly Button activity,zoom;
    private readonly List<ToggleButton> phases=new();
    private readonly List<ActivityVisual> waves=new();
    private readonly DispatcherTimer timer=new(DispatcherPriority.Render);
    private readonly Stopwatch clock=new();
    private readonly ScaleTransform response=new(1,1);
    private readonly ScaleTransform monitorScale=new(1,1);
    private readonly TranslateTransform responseLift=new();
    private Settings? draft;
    private Window? owner;
    private ScrollViewer? scrolling;
    private ScrollViewer? sceneScroll;
    private string selection="",phase="closed",monitorKey="";
    private string? hoverPage,panelPage;
    private bool sampleActivity,suspended,dragging,monitorSecond,syncingPhases;
    private bool assistantEnabled=true,islandCharacter=true;
    private Point dragStart;
    private Rect dragOrigin;
    private int resizeSide;
    private Point? demoPosition;
    private Size? demoSize;
    private Rect currentRect=new(366,0,228,32),fromRect,targetRect;
    private double transitionStart=-1,transitionMs,feedbackStart=-1,hoverAmount;
    private double monitorPosition=24,fromMonitor=24,targetMonitor=24;
    private bool pointerOver;
    private double viewportLimit=double.PositiveInfinity;
    private bool? magnified;
    private Size closeUpExtent;

    internal string Selection=>selection;
    internal string PreviewState=>phase;
    internal bool IsRunning=>timer.IsEnabled;
    internal Rect IslandBounds=>targetRect;
    internal string? IslandPage=>phase=="open"?panelPage:phase=="hover"?hoverPage:null;

    internal GeometrySettingsPreview(string category)
    {
        this.category=category;
        Id(this,"GeometrySettingsScene");
        AutomationProperties.SetName(this,L("Synthetic island geometry preview"));
        var body=new StackPanel();Children.Add(body);
        UI.LocalizedName(content,"Island preview content");
        desktop.Background=Wallpaper;
        camera.Children.Add(desktop);
        view=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.Both,Child=camera};
        // A soft copy of the wallpaper fills the letterbox around the 16:9 desktop.
        ambient=new Border{Background=Wallpaper,IsHitTestVisible=false,Opacity=.75,
            Effect=Accessibility.HighContrast?null:new System.Windows.Media.Effects.BlurEffect{Radius=34}};
        viewport=new Border{CornerRadius=new(12),BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1),ClipToBounds=true,
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#101215"),Child=new Grid{Children={ambient,shade,view}}};
        viewport.SizeChanged+=(_,_)=>viewport.Clip=new RectangleGeometry(new Rect(0,0,Math.Max(1,viewport.ActualWidth),Math.Max(1,viewport.ActualHeight)),12,12);
        desktop.Children.Add(backdrop);
        desktop.Children.Add(edgeSlots);
        desktop.Children.Add(island);
        previewControls=new StackPanel{Children={phaseButtons,extraActions}};
        previewComposition.ColumnDefinitions.Add(new());
        previewComposition.ColumnDefinitions.Add(new(){Width=new GridLength(0)});
        previewComposition.RowDefinitions.Add(new(){Height=GridLength.Auto});
        previewComposition.RowDefinitions.Add(new(){Height=GridLength.Auto});
        previewComposition.Children.Add(viewport);
        controlsPill=new Border{Child=previewControls,CornerRadius=new(14),Padding=new(4,4,4,0),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(10)};
        previewComposition.Children.Add(controlsPill);
        Grid.SetRow(controlsPill,1);
        previewComposition.SizeChanged+=(_,args)=>{if(args.WidthChanged)ArrangePreview();};
        previewComposition.MouseEnter+=(_,_)=>RevealControls();
        previewComposition.MouseLeave+=(_,_)=>RevealControls();
        controlsPill.IsKeyboardFocusWithinChanged+=(_,_)=>RevealControls();
        body.Children.Add(previewComposition);
        island.Children.Add(surface);island.Children.Add(islandButton);island.Children.Add(content);island.Children.Add(handles);
        island.RenderTransformOrigin=new(.5,.5);
        island.RenderTransform=new TransformGroup{Children={response,responseLift,monitorScale}};
        // Local template keeps the synthetic island transparent in every app theme.
        var presenter=new FrameworkElementFactory(typeof(Border));presenter.SetValue(Border.BackgroundProperty,Brushes.Transparent);
        islandButton.Template=new ControlTemplate(typeof(Button)){VisualTree=presenter};
        Id(islandButton,"GeometryPreviewIsland");AutomationProperties.SetName(islandButton,L("Try the island feedback"));
        islandButton.Click+=(_,_)=>{feedbackStart=clock.Elapsed.TotalMilliseconds;SyncTimer();PaintFeedback();};
        islandButton.MouseEnter+=(_,_)=>{pointerOver=true;SyncTimer();};
        islandButton.MouseLeave+=(_,_)=>{pointerOver=false;SyncTimer();};
        islandButton.PreviewMouseLeftButtonDown+=BeginDrag;
        islandButton.PreviewMouseMove+=Drag;
        islandButton.PreviewMouseLeftButtonUp+=EndDrag;
        islandButton.PreviewMouseWheel+=(_,args)=>
        {
            if(sceneScroll is not {} scroll||scroll.ScrollableHeight<=0)return;
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset-args.Delta/3d);
            args.Handled=true;
        };
        islandButton.LostMouseCapture+=(_,_)=>dragging=false;
        islandButton.KeyDown+=MoveSample;
        surface.ContourChanged+=()=>content.Clip=surface.Contour;
        AddPhase(phaseButtons,"Closed view","closed","GeometryPreviewClosed");
        AddPhase(phaseButtons,"Hover view","hover","GeometryPreviewHover");
        AddPhase(phaseButtons,"Open view","open","GeometryPreviewOpen");
        extraActions.Children.Add(Action("Repeat the transition","GeometryPreviewReplay",Replay));
        activity=Action("Show activity example","GeometryPreviewActivity",()=>{sampleActivity=!sampleActivity;Render(false);});extraActions.Children.Add(activity);
        zoom=Action("Show desktop around the island","GeometryPreviewZoom",()=>
        {
            magnified=!CloseUp;
            closeUpExtent=default;
            FrameIsland();
        });
        extraActions.Children.Add(zoom);
        Id(status,"GeometryPreviewStatus");Id(metrics,"GeometryPreviewMetrics");Id(note,"GeometryPreviewNote");
        AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);
        metrics.FontFamily=SettingsTheme.Mono;metrics.FontSize=10;metrics.Margin=new(0,10,0,0);
        status.Margin=new(0,7,0,0);note.Margin=new(0,6,0,0);
        body.Children.Add(metrics);body.Children.Add(status);body.Children.Add(note);
        timer.Interval=TimeSpan.FromSeconds(1d/30);timer.Tick+=Tick;
        Loaded+=(_,_)=>
        {
            suspended=false;owner=Window.GetWindow(this);
            if(owner!=null)owner.StateChanged+=OwnerStateChanged;
            for(DependencyObject? parent=VisualTreeHelper.GetParent(this);parent!=null;parent=VisualTreeHelper.GetParent(parent))
                if(parent is ScrollViewer viewer){scrolling=viewer;viewer.ScrollChanged+=Scrolled;break;}
            clock.Start();Render(false);
        };
        Unloaded+=(_,_)=>
        {
            Stop();if(owner!=null)owner.StateChanged-=OwnerStateChanged;owner=null;
            if(scrolling!=null)scrolling.ScrollChanged-=Scrolled;scrolling=null;
        };
        IsVisibleChanged+=(_,_)=>SyncTimer();
    }

    internal void Update(Settings draft,string selection,bool activateRow,bool secondaryDisplay,bool assistantEnabled=true,bool islandCharacter=true)
    {
        bool changed=this.selection!=selection;
        if(changed){magnified=null;closeUpExtent=default;}
        this.draft=draft;this.selection=selection??"";suspended=false;
        this.assistantEnabled=assistantEnabled;
        this.islandCharacter=islandCharacter;
        bool layoutContext=category=="Layout"&&(changed||activateRow);
        if(layoutContext)
        {
            demoPosition=null;
            demoSize=null;
            phase=this.selection switch
            {
                "hoverWidth" or "hoverHeight"=>"hover",
                "panelWidth" or "panelHeight" or "padding" or "scale" or "gap" or "compact" or "auto"=>"open",
                _=>"closed"
            };
            // The open and hovered island show the sample song, the closed one the clock (mockup v3 page 1).
            sampleActivity=phase!="closed";
        }
        else if(changed&&category=="Motion"&&selection=="activity"){phase="open";sampleActivity=true;panelPage="media";}

        string nextMonitorKey=draft.DisplayMode+"|"+secondaryDisplay;
        if(monitorKey!=nextMonitorKey)
        {
            monitorKey=nextMonitorKey;
            monitorSecond=secondaryDisplay;
        }
        bool showFollow=layoutContext&&(selection is "slide" or "slideDuration" || selection=="display"&&draft.DisplayMode=="Follow");
        if(showFollow)
        {
            if(changed||transitionStart<0)monitorPosition=24;
            monitorSecond=true;
        }
        else if(layoutContext&&MonitorScene)monitorSecond=secondaryDisplay;
        if(changed)ArrangePreview();
        Render(showFollow||changed&&category=="Motion",showFollow?MonitorFollowPolicy.PointerDwellMs:0);
    }

    internal void SetViewportLimit(double height)
    {
        viewportLimit=height;
        ArrangePreview();
    }

    private void ArrangePreview()
    {
        bool compact=double.IsFinite(viewportLimit);
        // In the preview card the scene takes the full width and the view switches
        // float on it as one small pill; elsewhere they sit under the scene.
        bool overlay=compact&&viewportLimit>=104&&previewComposition.ActualWidth>=560*Accessibility.TextScale;
        previewComposition.ColumnDefinitions[1].Width=new GridLength(0);
        Grid.SetColumn(controlsPill,0);
        Grid.SetRow(controlsPill,overlay?0:1);
        controlsPill.Margin=overlay?new(10):new(0,10,0,0);
        controlsPill.HorizontalAlignment=overlay?HorizontalAlignment.Center:HorizontalAlignment.Stretch;
        controlsPill.Background=overlay&&!Accessibility.HighContrast?UI.Brush("#99101215"):Brushes.Transparent;
        controlsPill.BorderBrush=overlay&&!Accessibility.HighContrast?UI.Brush("#2EFFFFFF"):Brushes.Transparent;
        controlsPill.BorderThickness=new(overlay?1:0);
        previewControls.Orientation=overlay?Orientation.Horizontal:Orientation.Vertical;
        phaseButtons.Columns=3;
        extraActions.Margin=overlay?new(4,0,0,0):new(0,4,0,0);
        extraActions.Orientation=Orientation.Horizontal;
        viewport.MaxHeight=!compact?double.PositiveInfinity:overlay?viewportLimit+10:Math.Max(58,viewportLimit-24);
        viewport.VerticalAlignment=VerticalAlignment.Top;
        viewport.HorizontalAlignment=HorizontalAlignment.Stretch;
        // The card's caption already names the value; the pixel readout and note stay for the full page.
        metrics.Visibility=note.Visibility=status.Visibility=overlay?Visibility.Collapsed:Visibility.Visible;
        // In the card the scene runs edge to edge with no inner frame; the view switches appear only on pointing.
        overlayCard=overlay;
        viewport.BorderThickness=new(overlay?0:1);
        // The island floats over one sharp wallpaper filling the card, instead of a framed close-up.
        ambient.Visibility=overlay?Visibility.Collapsed:Visibility.Visible;
        // The island hangs from the very top of the card, exactly as on a screen; whole screens keep a little air.
        view.Margin=overlay&&(EdgeScene||MonitorScene)?new(0,12,0,12):new(0);
        shade.Visibility=overlay&&(EdgeScene||MonitorScene)&&!Accessibility.HighContrast?Visibility.Visible:Visibility.Collapsed;
        viewport.Background=overlay?Wallpaper:Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#101215");
        desktop.Background=DesktopFill;
        RevealControls();
    }

    private void RevealControls()
    {
        double target=!overlayCard||previewComposition.IsMouseOver||controlsPill.IsKeyboardFocusWithin?1:0;
        controlsPill.BeginAnimation(OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(target,TimeSpan.FromMilliseconds(160)));
    }

    internal void Stop()
    {
        suspended=true;timer.Stop();clock.Stop();transitionStart=feedbackStart=-1;pointerOver=false;
        if(dragging){dragging=false;islandButton.ReleaseMouseCapture();}
        response.ScaleX=response.ScaleY=1;responseLift.Y=0;hoverAmount=0;
        if(draft!=null){currentRect=targetRect;monitorPosition=targetMonitor;PaintGeometry();PaintWave(0);}
    }

    private Brush Wallpaper=>Accessibility.HighContrast?SystemColors.WindowBrush:lightWallpaper?Washed():new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill};

    // "Dark / Light" on the preview (mockup v3 page 1): the same picture washed almost white, to check how
    // the island reads on a light wallpaper. No setting changes.
    private bool lightWallpaper;
    internal bool LightWallpaper{get=>lightWallpaper;set{if(lightWallpaper==value)return;lightWallpaper=value;viewport.Background=overlayCard?Wallpaper:viewport.Background;desktop.Background=DesktopFill;}}
    internal bool TakesWallpaper=>!MonitorScene&&!EdgeScene;
    private static Brush Washed()
    {
        var picture=PreviewArtwork.Coast;var frame=new Rect(0,0,picture.Width,picture.Height);
        return new DrawingBrush(new DrawingGroup{Children={new ImageDrawing(picture,frame),
            new GeometryDrawing(new SolidColorBrush(Color.FromArgb(150,255,255,255)),null,new RectangleGeometry(frame))}}){Stretch=Stretch.UniformToFill};
    }
    private static Brush Ink=>Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White;
    private static string L(string value)=>Localization.Text(value);
    private static void Id(DependencyObject element,string id)=>AutomationProperties.SetAutomationId(element,id);
    private static TextBlock Label(string text,double size)=>new(){Text=L(text),FontSize=size,Foreground=SettingsTheme.Quiet,TextWrapping=TextWrapping.Wrap,FontFamily=SettingsTheme.Body};
    private static TextBlock SceneText(string text,double size,Brush? ink=null)=>new(){Text=L(text),FontSize=size,Foreground=ink??Ink,FontFamily=SettingsTheme.Body,TextTrimming=TextTrimming.CharacterEllipsis};
    private static void At(Canvas canvas,FrameworkElement element,double x,double y){Canvas.SetLeft(element,x);Canvas.SetTop(element,y);canvas.Children.Add(element);}
    private static Button Action(string text,string id,Action clicked)
    {
        var button=UI.Button(L(text),clicked);button.Content=UI.Caption(text,11);button.Padding=new(10,6,10,6);button.FontSize=11;button.Margin=new(0,0,7,5);button.MinHeight=30;
        button.Background=SettingsTheme.Card;button.Foreground=SettingsTheme.Bone;button.BorderBrush=SettingsTheme.Line;
        button.Template=PreviewButtonTemplate(typeof(Button));
        Id(button,id);return button;
    }
    private static ControlTemplate PreviewButtonTemplate(Type type)
    {
        var outline=new FrameworkElementFactory(typeof(Border),"Outline");
        outline.SetValue(Border.CornerRadiusProperty,new CornerRadius(8));
        outline.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        outline.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Control.BorderBrushProperty));
        outline.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
        outline.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));
        var label=new FrameworkElementFactory(typeof(ContentPresenter));
        label.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
        label.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
        outline.AppendChild(label);
        var template=new ControlTemplate(type){VisualTree=outline};
        foreach(var property in new[]{IsMouseOverProperty,IsKeyboardFocusedProperty})
        {
            var highlight=new Trigger{Property=property,Value=true};
            highlight.Setters.Add(new Setter(Border.BorderBrushProperty,SettingsTheme.Bone,"Outline"));
            template.Triggers.Add(highlight);
        }
        return template;
    }
    private void AddPhase(Panel toolbar,string caption,string state,string id)
    {
        var button=new ToggleButton{Content=L(caption),MinHeight=32,Padding=new(3,6,3,6),Margin=new(0,0,6,4),FontSize=11,Tag=state,
            Template=PreviewButtonTemplate(typeof(ToggleButton))};
        Id(button,id);AutomationProperties.SetName(button,L(caption));
        button.Checked+=(_,_)=>{if(syncingPhases)return;phase=state;demoPosition=null;demoSize=null;closeUpExtent=default;Render(true);};
        button.Unchecked+=(_,_)=>
        {
            if(syncingPhases||phase!=state)return;
            syncingPhases=true;button.IsChecked=true;syncingPhases=false;
        };
        phases.Add(button);toolbar.Children.Add(button);
    }

    // In the card an island or a pair of screens stands on the card's own wallpaper; only the edge scene is a screen itself.
    private Brush? DesktopFill=>overlayCard&&!EdgeScene&&!Accessibility.HighContrast?null:MonitorScene?SettingsTheme.Card:Wallpaper;
    // Two screens side by side fill the card, so the floating caption steps aside.
    internal static bool OwnsCaption(string? id)=>id is "display" or "monitor" or "slide" or "slideDuration";
    internal static bool Tall(string? id)=>id is "edge" or "vertical" or "inset" or "floatingTop";
    private bool MonitorScene=>selection is "display" or "monitor" or "slide" or "slideDuration";
    private bool ManualPanelExample=>selection is "panelWidth" or "panelHeight";
    private bool CloseUp=>!MonitorScene&&!CanMove&&!EdgeScene&&(magnified??true);
    // "At the edge": the whole screen is shown and its edges are the buttons that move the island.
    private bool EdgeScene=>category=="Layout"&&selection is "edge" or "vertical" or "inset" or "floatingTop";
    internal Action<string>? PickEdge {get;init;}
    private readonly Canvas edgeSlots=new(){Width=ScreenWidth,Height=ScreenHeight};
    private void DrawEdgeSlots(Settings s)
    {
        edgeSlots.Children.Clear();
        if(!EdgeScene)return;
        foreach(var (edge,x,y,width,height) in new[]{("Top",330d,8d,300d,52d),("Bottom",330d,480d,300d,52d),("Left",8d,140d,56d,260d),("Right",896d,140d,56d,260d),("Floating",330d,244d,300d,52d)})
        {
            string name=edge=="Floating"?"Apart from the edge":edge;
            bool chosen=s.DockEdge==edge,side=edge is "Left" or "Right";
            // At the top the outline follows the island itself.
            double slotX=x,slotY=y,slotWidth=width,slotHeight=height;
            if(chosen&&edge=="Top"){slotWidth=s.Width+18;slotX=480-slotWidth/2;slotY=-20;slotHeight=s.Height+30;}
            var word=SceneText(name+(edge=="Floating"?"":"¦edge"),29);word.TextAlignment=edge switch{"Left"=>TextAlignment.Left,"Right"=>TextAlignment.Right,_=>TextAlignment.Center};word.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=8,ShadowDepth=0,Opacity=.8};
            var slot=UI.Button(L(name),()=>PickEdge?.Invoke(edge));
            slot.Template=EdgeSlotTemplate(chosen);slot.Width=slotWidth;slot.Height=slotHeight;slot.Cursor=Cursors.Hand;slot.Content=null;
            Id(slot,"layout-control:edge-"+edge);AutomationProperties.SetName(slot,L(name));AutomationProperties.SetItemStatus(slot,chosen?L("Selected"):"");
            At(edgeSlots,slot,slotX,slotY);
            word.Width=side?150:width;word.IsHitTestVisible=false;
            if(chosen&&!side)continue;
            At(edgeSlots,word,edge switch{"Left"=>78,"Right"=>732,_=>x},edge switch{"Top"=>62,"Bottom"=>436,_=>250});
        }
    }
    private static ControlTemplate EdgeSlotTemplate(bool chosen)
    {
        var line=new FrameworkElementFactory(typeof(System.Windows.Shapes.Rectangle),"Line");
        line.SetValue(System.Windows.Shapes.Rectangle.RadiusXProperty,16d);line.SetValue(System.Windows.Shapes.Rectangle.RadiusYProperty,16d);
        line.SetValue(System.Windows.Shapes.Shape.StrokeProperty,chosen?SettingsTheme.NeutralAccent:Ink);
        line.SetValue(System.Windows.Shapes.Shape.StrokeThicknessProperty,2.4);
        if(!chosen)line.SetValue(System.Windows.Shapes.Shape.StrokeDashArrayProperty,new DoubleCollection([4,3]));
        line.SetValue(System.Windows.Shapes.Shape.FillProperty,UI.Brush(chosen?"#00FFFFFF":"#2EFFFFFF"));
        var template=new ControlTemplate(typeof(Button)){VisualTree=line};
        foreach(var property in new[]{IsMouseOverProperty,IsKeyboardFocusedProperty})
        {
            var over=new Trigger{Property=property,Value=true};
            over.Setters.Add(new Setter(System.Windows.Shapes.Shape.FillProperty,UI.Brush("#66FFFFFF"),"Line"));
            template.Triggers.Add(over);
        }
        return template;
    }
    private double DesktopScale=>selection switch{"panelWidth"=>.75,"panelHeight" or "top" or "floatingTop"=>.45,_=>1};
    private int DesktopWidth=>(int)Math.Round(ScreenWidth/DesktopScale);
    private int DesktopHeight=>(int)Math.Round(ScreenHeight/DesktopScale);
    private string ExampleEdge(Settings s)=>selection switch
    {
        "horizontal" when s.DockEdge is "Left" or "Right"=>"Top",
        "vertical" when s.DockEdge is not ("Left" or "Right")=>"Left",
        "inset" when s.DockEdge is not ("Left" or "Right" or "Bottom")=>"Bottom",
        "top" when s.DockEdge is not ("Top" or "Floating")=>"Top",
        _=>s.DockEdge
    };
    private bool CanMove=>selection=="unlocked"&&draft?.DockUnlocked==true;
    private bool OnScreen
    {
        get
        {
            if(suspended||!IsLoaded||!IsVisible||owner?.WindowState==WindowState.Minimized)return false;
            if(scrolling==null)return true;
            try{return viewport.TransformToAncestor(scrolling).TransformBounds(new Rect(viewport.RenderSize)).IntersectsWith(new Rect(0,0,scrolling.ViewportWidth,scrolling.ViewportHeight));}
            catch(InvalidOperationException){return false;}
        }
    }
    // Draft values govern this scene even while the committed global Motion configuration differs.
    private bool Animate=>draft is {} s&&!s.ReduceMotion&&!MonitoringPolicy.SimplifyEffects(s)&&s.AnimationMs>0&&SystemParameters.ClientAreaAnimation;
    private bool WaveMotion=>Animate&&draft!.LiveActivity&&sampleActivity&&waves.Count>0;
    private void OwnerStateChanged(object? sender,EventArgs e)=>SyncTimer();
    private void Scrolled(object sender,ScrollChangedEventArgs e)=>SyncTimer();
    private void SyncTimer()
    {
        if(!OnScreen)
        {
            timer.Stop();transitionStart=feedbackStart=-1;hoverAmount=0;response.ScaleX=response.ScaleY=1;responseLift.Y=0;
            if(dragging){dragging=false;islandButton.ReleaseMouseCapture();}
            if(draft!=null){currentRect=targetRect;monitorPosition=targetMonitor;PaintGeometry();PaintWave(0);}return;
        }
        clock.Start();
        bool work=Animate&&(transitionStart>=0||feedbackStart>=0||WaveMotion||Math.Abs(hoverAmount-(pointerOver?1:0))>.002);
        if(work){timer.Interval=TimeSpan.FromSeconds(1d/(draft!.Performance=="Hemat"?15:30));if(!timer.IsEnabled)timer.Start();}
        else {timer.Stop();if(!Animate){currentRect=targetRect;monitorPosition=targetMonitor;transitionStart=feedbackStart=-1;hoverAmount=0;PaintGeometry();PaintFeedback();PaintWave(0);}}
    }

    private void Render(bool animate,double delay=0)
    {
        if(draft is not {} s)return;
        backdrop.Children.Clear();waves.Clear();content.Children.Clear();handles.Children.Clear();sceneScroll=null;
        desktop.Background=DesktopFill;
        if(MonitorScene)DrawMonitors();else
        {
            // In the preview card the island sits on the card's own wallpaper: a tinted desktop there shows as a seam.
            if(EdgeScene)At(backdrop,new Border{Width=960,Height=540,BorderBrush=UI.Brush("#0B0C0E"),BorderThickness=new(8),CornerRadius=new(18),IsHitTestVisible=false},0,0);
            desktop.Clip=EdgeScene?new RectangleGeometry(new Rect(0,0,960,540),18,18):null;
            if(!overlayCard)At(backdrop,new Border{Width=960,Height=540,Background=Accessibility.HighContrast?Brushes.Transparent:UI.Brush("#3014212C"),IsHitTestVisible=false},0,0);
            var caption=SceneText(Localization.Format("Example desktop · {0} × {1} px",DesktopWidth,DesktopHeight),21);
            caption.Opacity=.9;if(!EdgeScene)At(backdrop,caption,26,ScreenHeight-42);
            if(selection=="profile")DrawProfileContents();
        }
        DrawEdgeSlots(s);
        bool closed=phase=="closed";
        var presentation=new IslandProfilePreview(s,sampleActivity,assistantEnabled,islandCharacter);
        panelPage=SelectAvailable(presentation.PanelPages,panelPage);
        hoverPage=SelectAvailable(presentation.HoverPages,hoverPage);
        IslandProfilePreview.ApplySurface(surface,s,closed,ExampleEdge(s));
        surface.GlassLift=closed?0:1;
        island.Opacity=Accessibility.HighContrast?1:s.Opacity;
        content.IsHitTestVisible=!CanMove;
        islandButton.Cursor=CanMove?Cursors.SizeAll:Cursors.Hand;
        AutomationProperties.SetName(islandButton,L(CanMove?"Move the synthetic island only":"Try the island feedback"));
        fromRect=currentRect;targetRect=CalculateRect(s,presentation,out var panel);fromMonitor=monitorPosition;targetMonitor=monitorSecond?504:24;
        transitionMs=MonitorScene?(s.FollowMonitorAnimation||selection=="slideDuration"?s.FollowMonitorDuration:0):s.AnimationMs;
        if(animate&&Animate&&OnScreen&&(transitionMs>0||delay>0)){transitionStart=clock.Elapsed.TotalMilliseconds+delay;}
        else {transitionStart=-1;currentRect=targetRect;monitorPosition=targetMonitor;}
        DrawIsland(s,presentation,panel,targetRect.Width,targetRect.Height);
        FrameIsland();
        syncingPhases=true;
        foreach(var button in phases)
        {
            button.IsChecked=(string)button.Tag==phase;
            button.Background=button.IsChecked==true?(Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.SelectionSurface):SettingsTheme.Card;
            button.Foreground=button.IsChecked==true?(Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.NeutralAccent):SettingsTheme.Bone;
            button.BorderBrush=button.IsChecked==true?(Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.NeutralAccent):SettingsTheme.Line;
        }
        syncingPhases=false;
        activity.Content=L(sampleActivity?"Show idle example":"Show activity example");
        AutomationProperties.SetName(activity,L(sampleActivity?"Show idle example":"Show activity example"));
        UpdateCaptions(s);PaintGeometry();PaintWave(clock.Elapsed.TotalSeconds);SyncTimer();
    }

    private static string? SelectAvailable(string[] pages,string? selected)=>
        selected!=null&&pages.Contains(selected)?selected:pages.FirstOrDefault();

    private Rect CalculateRect(Settings s,IslandProfilePreview presentation,out StackPanel? panel)
    {
        double availableWidth=Math.Max(1,DesktopWidth-24),availableHeight=Math.Max(1,DesktopHeight-16);
        bool auto=s.PanelAutoHeight&&!ManualPanelExample;
        double panelWidth=presentation.PanelWidth(panelPage,availableWidth,auto);
        double width=phase switch{"closed"=>s.Width,"hover"=>Math.Min(s.HoverWidth,availableWidth),_=>panelWidth};
        if(demoSize is {} resized)width=resized.Width;
        width=Math.Clamp(width,1,DesktopWidth);
        panel=phase=="open"?presentation.Panel(width,panelPage,ChoosePanel,NewWave):null;
        if(panel!=null)panel.Measure(new(panel.Width,double.PositiveInfinity));
        double height=phase switch
        {
            "closed"=>s.Height,
            "hover"=>s.HoverHeight,
            _ when auto=>AdaptiveIslandLayout.Height(panel!.DesiredSize.Height,IslandPanelPresentation.Frame(s.CompactLayout),s.PanelScale,availableHeight,s.Height),
            _=>Math.Min(availableHeight,Math.Max(s.Height,s.PanelMaxHeight))
        };
        if(demoSize is {} size)height=size.Height;
        height=Math.Clamp(height,1,DesktopHeight);
        var point=MonitorFollowPolicy.Place(s,new System.Drawing.Rectangle(0,0,DesktopWidth,DesktopHeight),1,(int)Math.Ceiling(width),(int)Math.Ceiling(height),false,(int)Math.Ceiling(width),ExampleEdge(s));
        if(demoPosition is {} demo)point=new((int)Math.Clamp(demo.X,0,ScreenWidth-width),(int)Math.Clamp(demo.Y,0,ScreenHeight-height));
        return new(point.X,point.Y,width,height);
    }

    private void ChoosePanel(string page)
    {
        if(panelPage==page)return;
        panelPage=page;
        Render(true);
        RestoreKeyboardFocus("IslandProfilePanel:"+page);
    }

    private void ChooseHover(string page)
    {
        if(hoverPage==page)return;
        hoverPage=page;
        Render(false);
        RestoreKeyboardFocus("IslandProfileHover:"+page);
    }

    private void RestoreKeyboardFocus(string id)
    {
        _=Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>
        {
            if(!OnScreen)return;
            foreach(var button in ElementTree(content).OfType<Button>())
                if(AutomationProperties.GetAutomationId(button)==id){button.Focus();break;}
        });
    }

    private static IEnumerable<DependencyObject> ElementTree(DependencyObject node)
    {
        foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())
        {
            yield return child;
            foreach(var descendant in ElementTree(child))yield return descendant;
        }
    }

    private void DrawIsland(Settings s,IslandProfilePreview presentation,StackPanel? panel,double width,double height)
    {
        if(phase=="closed")
        {
            double expanded=presentation.PanelWidth(panelPage,DesktopWidth-24,s.PanelAutoHeight);
            At(content,presentation.Closed(width,height,expanded,surface.Notch,NewWave),0,0);
        }
        else if(phase=="hover")
        {
            var hover=presentation.Hover(width,height,surface.Notch,true,hoverPage,ChooseHover,NewWave);
            At(content,hover,Math.Max(0,(width-hover.Width)/2),0);
        }
        else if(panel!=null)
        {
            panel.LayoutTransform=new ScaleTransform(s.PanelScale,s.PanelScale);
            double frame=IslandPanelPresentation.Frame(s.CompactLayout);
            sceneScroll=UI.Scroll(panel);
            sceneScroll.Width=Math.Max(1,width-2*s.PanelPadding);
            sceneScroll.Height=Math.Max(1,height-frame);
            sceneScroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
            sceneScroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            At(content,sceneScroll,s.PanelPadding,IslandPanelPresentation.Top(s.CompactLayout));
        }
        if(selection=="unlocked")DrawHandles(width,height);
        else if(category=="Layout"&&phase=="closed"&&selection is "width" or "height")
        {
            // Changing the size shows the island's frame and its size under it (mockup v3 page 1).
            DrawHandles(width,height,false,s.Radius);
            // The scene is drawn at the desktop's scale and shown larger, so the size chip is drawn smaller to match the other chips.
            var words=UI.Text(Localization.Format("{0} × {1} px",Math.Round(width),Math.Round(height)),9.5,Brushes.White);words.FontWeight=FontWeights.SemiBold;
            var chip=new Border{Child=words,Background=UI.Brush("#E6202226"),CornerRadius=new(7),Padding=new(9,4,9,4)};
            chip.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            At(handles,chip,(width-chip.DesiredSize.Width)/2,height+12);
        }
        if(CanMove)
        {
            At(content,DockEditGrip.Create(true),width/2-21,1);
            At(content,DockEditGrip.Create(false),2,Math.Max(0,height-18));
            At(content,DockEditGrip.Create(false),width-18,Math.Max(0,height-18));
        }
    }

    // What the switch brings to the real island: a frame with a grip on top and one at each lower corner.
    private void DrawHandles(double width,double height,bool guide=true,double radius=0)
    {
        // For a size change the frame follows the island: flat at the screen edge, rounded below (mockup mk11-01).
        FrameworkElement frame=radius>0
            ?new Border{Width=width,Height=height,BorderBrush=SettingsTheme.NeutralAccent,BorderThickness=new(1.4),IsHitTestVisible=false,
                CornerRadius=new(0,0,Math.Min(radius,height/2),Math.Min(radius,height/2))}
            :new System.Windows.Shapes.Rectangle{Width=width,Height=height,Stroke=SettingsTheme.NeutralAccent,StrokeThickness=1.4,IsHitTestVisible=false};
        var middle=new System.Windows.Shapes.Line{X1=width/2,X2=width/2,Y1=height,Y2=height+420,Stroke=SettingsTheme.NeutralAccent,StrokeThickness=1.2,StrokeDashArray=new([4,3]),IsHitTestVisible=false};
        if(guide)At(handles,middle,0,0);At(handles,frame,0,0);
        if(guide){Grip(24,8,width/2-12,-1);Grip(9,9,-4.5,height-4.5);Grip(9,9,width-4.5,height-4.5);}
        // For a size change the grips stand on the edges that move: both sides and the bottom.
        else{Grip(8,24,-4,height/2-12);Grip(8,24,width-4,height/2-12);Grip(28,8,width/2-14,height-4);}
        void Grip(double w,double h,double x,double y)=>At(handles,new Border{Width=w,Height=h,CornerRadius=new(3),Background=Brushes.White,BorderBrush=SettingsTheme.NeutralAccent,BorderThickness=new(1.4),IsHitTestVisible=false},x,y);
    }

    private ActivityVisual NewWave(double width,double height,bool slender=false)
    {
        var wave=new ActivityVisual{Width=width,Height=height,WaveOnly=true,Slender=slender};
        waves.Add(wave);
        return wave;
    }

    private void DrawMonitors()
    {
        foreach(int index in new[]{0,1})
        {
            double x=index==0?24:504;
            // A dark bezel around the wallpaper; the island itself is drawn over whichever screen hosts it.
            At(backdrop,new Border{Width=448,Height=286,CornerRadius=new(16),Background=UI.Brush("#0B0C0E"),BorderBrush=UI.Brush("#33FFFFFF"),BorderThickness=new(1)},x-8,84);
            At(backdrop,new System.Windows.Shapes.Rectangle{Width=432,Height=270,RadiusX=9,RadiusY=9,Fill=Wallpaper},x,92);
            var name=SceneText(index==0?"Display 1 · primary":"Display 2¦screen",20);name.Width=448;name.TextAlignment=TextAlignment.Center;At(backdrop,name,x-8,378);
            // Where the island would stand if the pointer moved to this screen.
            if(index==(monitorSecond?0:1)&&draft is {} s&&ExampleEdge(s)=="Top")
                At(backdrop,new System.Windows.Shapes.Rectangle{Width=Math.Min(420,s.Width*.45),Height=Math.Max(12,s.Height*.45),RadiusX=6,RadiusY=6,Fill=UI.Brush("#26FFFFFF"),
                    Stroke=UI.Brush("#C8FFFFFF"),StrokeThickness=1.6,StrokeDashArray=new([3,2.4])},x+216-Math.Min(420,s.Width*.45)/2,94);
        }
    }

    private void DrawProfileContents()
    {
        var card=new StackPanel{Width=370};
        card.Children.Add(SceneText("Layout profile",26,SettingsTheme.NeutralAccent));
        foreach(string title in new[]{"Look & colors","Position & size","Enabled widgets & order","Mouse actions"})
        {
            var row=SceneText(title,21,SettingsTheme.Bone);
            row.Margin=new(0,8,0,0);
            card.Children.Add(row);
        }
        var file=new Border{Child=card,CornerRadius=new(18),Padding=new(24),Background=SettingsTheme.FloatingSurface,BorderBrush=SettingsTheme.Line,BorderThickness=new(1)};
        At(backdrop,file,270,172);
    }

    private void PaintGeometry()
    {
        surface.BeginUpdate();surface.Width=surface.SurfaceWidth=currentRect.Width;surface.Height=surface.SurfaceHeight=currentRect.Height;surface.EndUpdate();surface.Refresh();
        island.Width=currentRect.Width;island.Height=currentRect.Height;content.Width=currentRect.Width;content.Height=currentRect.Height;
        content.Clip=surface.Contour;
        if(MonitorScene)
        {
            monitorScale.ScaleX=monitorScale.ScaleY=.45;
            // Scale about the same origin as feedback while keeping the simulated screen coordinate exact.
            Canvas.SetLeft(island,monitorPosition+currentRect.X*.45-currentRect.Width*.275);
            Canvas.SetTop(island,92+currentRect.Y*.45-currentRect.Height*.275);
        }
        else
        {
            double scale=DesktopScale;
            monitorScale.ScaleX=monitorScale.ScaleY=scale;
            Canvas.SetLeft(island,currentRect.X*scale-currentRect.Width*(1-scale)/2);
            Canvas.SetTop(island,currentRect.Y*scale-currentRect.Height*(1-scale)/2);
        }
    }

    private void FrameIsland()
    {
        bool close=CloseUp;
        zoom.Visibility=MonitorScene||CanMove||EdgeScene?Visibility.Collapsed:Visibility.Visible;
        string label=close?"Show desktop around the island":"Enlarge the island";
        zoom.Content=UI.Caption(label,11);
        AutomationProperties.SetName(zoom,L(label));
        if(!close)
        {
            // Two screens side by side need only the band they stand in.
            bool band=MonitorScene&&overlayCard;
            camera.Width=ScreenWidth;
            camera.Height=band?350:ScreenHeight;
            Canvas.SetLeft(desktop,0);
            Canvas.SetTop(desktop,band?-72:0);
            return;
        }
        double scale=DesktopScale;
        double islandWidth=targetRect.Width*scale,islandHeight=targetRect.Height*scale;
        // Keep the initial crop while editing, so shrinking a dimension visibly
        // shrinks the island rather than automatically zooming the camera in.
        if(closeUpExtent.Width<islandWidth+16||closeUpExtent.Height<islandHeight+16)
            closeUpExtent=new(
                Math.Min(ScreenWidth,Math.Max(Math.Max(closeUpExtent.Width,islandWidth+44),320)),
                Math.Min(ScreenHeight,Math.Max(Math.Max(closeUpExtent.Height,islandHeight+42),140)));
        camera.Width=closeUpExtent.Width;
        camera.Height=closeUpExtent.Height;
        double left=Math.Clamp(targetRect.X*scale+(islandWidth-camera.Width)/2,0,ScreenWidth-camera.Width);
        double top=Math.Clamp(targetRect.Y*scale+(islandHeight-camera.Height)/2,0,ScreenHeight-camera.Height);
        Canvas.SetLeft(desktop,-left);
        Canvas.SetTop(desktop,-top);
    }

    private void UpdateCaptions(Settings s)
    {
        string state=L(phase=="closed"?"Closed view":phase=="hover"?"Hover view":"Open view");
        metrics.Text=MonitorScene
            ?Localization.Format("Synthetic display {0} · {1} × {2} px · position {3}, {4} px",monitorSecond?2:1,Math.Round(targetRect.Width),Math.Round(targetRect.Height),Math.Round(targetRect.X),Math.Round(targetRect.Y))
            :Localization.Format("Example {0} × {1} px · {2} × {3} px · position {4}, {5} px",DesktopWidth,DesktopHeight,Math.Round(targetRect.Width),Math.Round(targetRect.Height),Math.Round(targetRect.X),Math.Round(targetRect.Y));
        status.Text=state+" · "+L(sampleActivity?"Synthetic activity":"Synthetic idle")+" · "+Localization.Format("Transition: {0} ms",Animate?Math.Round(transitionMs):0);
        string message=selection switch
        {
            "duration"=>"Switch between the three states or repeat the transition to compare the selected duration.",
            "feedback"=>"Hover over or click the island. Feedback uses the selected intensity; the example never controls playback.",
            "activity"=>"The waveform is generated inside this example. No audio is captured or played.",
            "reduce"=>"Reduced motion stops the waveform and changes states immediately. The system animation preference is respected too.",
            "performance"=>"Synthetic animation is capped at 15 frames/s in Economy and 30 frames/s otherwise. This is an example, not a performance measurement.",
            "stats"=>"Example only: 60 frames/s means 16.7 ms per frame. Real performance depends on the display and GPU load; this scene does not measure them.",
            "clock"=>"The clock uses the actual closed-island slot rules. A centered clock moves to the trailing edge during activity; switch to the idle example to compare.",
            "panelWidth" or "panelHeight" when s.PanelAutoHeight=>"The example shows the manual dimensions. On the real island they take effect when automatic sizing is off.",
            "auto" or "panelWidth" or "panelHeight"=>"Automatic sizing uses the actual page-width and height policies with the widgets enabled in the draft. Manual panel dimensions take effect when automatic sizing is off.",
            "compact"=>"Compact layout shows one page with navigation; the full layout keeps several sections visible.",
            "padding"=>"Padding changes the space from the panel contour to its content. Open the panel to inspect it.",
            "scale"=>"Content scale changes text and controls. Automatic sizing also adjusts the panel frame.",
            "gap"=>"Section spacing changes the gap below the panel navigation.",
            "slideDuration" when !s.FollowMonitorAnimation=>"The example plays the selected duration. Enable smooth movement to use it when the island follows the pointer.",
            "slide" or "slideDuration" or "display" when s.DisplayMode=="Follow" || selection!="display"=>"The example follows the pointer between two displays. The real island waits 250 ms and can defer movement during interaction.",
            "display" or "monitor"=>"The example shows which display hosts the island. If the selected display is unavailable, the island uses the primary display.",
            "unlocked"=>s.DockUnlocked?"Drag the sample by its top grip, or drag either lower corner to resize the current state.":"Movement handles are locked. Enable the setting to move the synthetic sample; actual position controls remain separate.",
            "placement"=>"Use the native map and numeric fields to change the draft. This proportional scene shows the result on a synthetic screen.",
            "profile"=>"A layout profile includes appearance, position, widget order and gestures. Personal notes and shortcuts are excluded. This preview does not open or save files.",
            "edge" or "vertical" or "inset" or "horizontal" or "top" or "floatingTop"=>"The example keeps the island in the work area and shows its offset from the screen edges.",
            "radius"=>"The contour uses the same native island geometry. The notch stays attached to the top edge; other placements keep an upright rounded panel.",
            _=>"A proportional synthetic desktop. Try Closed, Hover and Open to compare the selected geometry without changing your real desktop."
        };
        string edge=ExampleEdge(s);
        note.Text=edge==s.DockEdge?L(message):L(message)+" "+Localization.Format("To show this setting, the example uses placement: {0}.",L(edge));
    }

    private void Replay()
    {
        if(draft==null)return;
        if(MonitorScene)
        {
            // A finite synthetic cross-screen transition; no native monitor selection.
            monitorSecond=!monitorSecond;Render(true,MonitorFollowPolicy.PointerDwellMs);return;
        }
        string target=phase=="closed"?"open":phase;
        phase="closed";Render(false);phase=target;Render(true);
        feedbackStart=clock.Elapsed.TotalMilliseconds;SyncTimer();
    }

    private void Tick(object? sender,EventArgs e)
    {
        if(!OnScreen){SyncTimer();return;}
        double now=clock.Elapsed.TotalMilliseconds;
        if(transitionStart>=0)
        {
            double t=Math.Clamp((now-transitionStart)/Math.Max(1,transitionMs),0,1),ease=1-Math.Pow(1-t,3);
            currentRect=new(fromRect.X+(targetRect.X-fromRect.X)*ease,fromRect.Y+(targetRect.Y-fromRect.Y)*ease,
                fromRect.Width+(targetRect.Width-fromRect.Width)*ease,fromRect.Height+(targetRect.Height-fromRect.Height)*ease);
            monitorPosition=fromMonitor+(targetMonitor-fromMonitor)*ease;
            if(t>=1)transitionStart=-1;
            PaintGeometry();
        }
        hoverAmount+=(pointerOver?1-hoverAmount:-hoverAmount)*.3;
        if(feedbackStart>=0&&now-feedbackStart>=360)feedbackStart=-1;
        PaintFeedback();PaintWave(now/1000);SyncTimer();
    }

    private void PaintFeedback()
    {
        bool enabled=Animate&&draft!.InteractionMotion!="Off";
        double intensity=draft?.InteractionMotion=="Expressive"?1:.45;
        double pulse=enabled&&feedbackStart>=0?Math.Sin(Math.Clamp((clock.Elapsed.TotalMilliseconds-feedbackStart)/360,0,1)*Math.PI):0;
        double scale=enabled?1+hoverAmount*.025*intensity-pulse*.06*intensity:1;
        response.ScaleX=response.ScaleY=scale;responseLift.Y=enabled?-hoverAmount*2.5*intensity:0;
    }

    private void PaintWave(double seconds)
    {
        bool moving=WaveMotion&&OnScreen;
        double peak=moving?.28+.6*Math.Abs(Math.Sin(seconds*3.2)*Math.Cos(seconds*1.3)):0;
        double dt=draft?.Performance=="Hemat"?1d/15:1d/30;
        foreach(var wave in waves)wave.Sample(peak,dt,0,false,false,moving,seconds,sensitivity:draft?.WaveformSensitivity??1);
    }

    private void BeginDrag(object sender,MouseButtonEventArgs e)
    {
        if(!CanMove||e.ChangedButton!=MouseButton.Left)return;
        var point=e.GetPosition(islandButton);
        resizeSide=point.Y<currentRect.Height-19?0:point.X<=20?-1:point.X>=currentRect.Width-20?1:0;
        dragging=true;dragStart=e.GetPosition(desktop);dragOrigin=currentRect;
        islandButton.CaptureMouse();e.Handled=true;
    }
    private void Drag(object sender,MouseEventArgs e)
    {
        if(!dragging||!CanMove)return;
        var delta=e.GetPosition(desktop)-dragStart;
        if(resizeSide==0)
            demoPosition=new(Math.Clamp(dragOrigin.X+delta.X,0,ScreenWidth-currentRect.Width),Math.Clamp(dragOrigin.Y+delta.Y,0,ScreenHeight-currentRect.Height));
        else
        {
            double width=dragOrigin.Width+delta.X*resizeSide*2,height=dragOrigin.Height+delta.Y;
            demoSize=phase switch
            {
                "closed"=>new(Math.Clamp(width,Settings.ClosedWidthMin,Settings.ClosedWidthMax),Math.Clamp(height,28,72)),
                "hover"=>new(Math.Clamp(width,300,760),Math.Clamp(height,184,440)),
                _=>new(Math.Clamp(width,300,960),Math.Clamp(height,240,1100))
            };
            demoPosition=new(dragOrigin.X+(dragOrigin.Width-demoSize.Value.Width)/2,dragOrigin.Y);
        }
        PaintMove();e.Handled=true;
    }
    private void PaintMove()
    {
        if(draft==null||demoPosition is not {} position)return;
        double width=Math.Min(DesktopWidth,demoSize?.Width??targetRect.Width);
        double height=Math.Min(DesktopHeight,demoSize?.Height??targetRect.Height);
        targetRect=currentRect=new(Math.Clamp(position.X,0,DesktopWidth-width),Math.Clamp(position.Y,0,DesktopHeight-height),width,height);
        transitionStart=-1;
        PaintGeometry();
        UpdateCaptions(draft);
    }

    private void EndDrag(object sender,MouseButtonEventArgs e)
    {
        if(!dragging)return;dragging=false;islandButton.ReleaseMouseCapture();if(resizeSide!=0)Render(false);e.Handled=true;
    }
    private void MoveSample(object sender,KeyEventArgs e)
    {
        if(!CanMove||e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down))return;
        double step=(Keyboard.Modifiers&ModifierKeys.Shift)!=0?10:1;
        demoPosition=new(Math.Clamp(currentRect.X+(e.Key==Key.Left?-step:e.Key==Key.Right?step:0),0,ScreenWidth-currentRect.Width),
            Math.Clamp(currentRect.Y+(e.Key==Key.Up?-step:e.Key==Key.Down?step:0),0,ScreenHeight-currentRect.Height));
        PaintMove();e.Handled=true;
    }
}

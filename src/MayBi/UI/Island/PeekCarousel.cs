using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

public sealed partial class OverlayWindow
{
    private double PeekExpandedHeight=>app.Settings.HoverHeight;
    // A lone transfers page is as tall as its content, not as the whole hover card.
    private double PeekTargetHeight=>PeekPages() is [ProgressPeekId]?ProgressDeckHeight():peekId==ProgressPeekId&&peekDetailed?ProgressDeckHeight()+24:peekDetailed&&peekId=="media"?Math.Max(PeekExpandedHeight,MediaPeekHeight):peekDetailed?PeekExpandedHeight:100;
    // The music page opens straight into the full mini player: cover, track, timeline, transport and volume.
    private const double MediaCoverFull=72,MediaTransportRow=48,MediaVolumeRow=30;
    private const double MediaPeekContent=MediaCoverFull+18+18+MediaTransportRow+MediaVolumeRow;
    private const double MediaPeekHeight=IslandMockupStyle.HoverHeight;
    private double PeekSurfaceWidth=>Math.Min(Math.Max(app.Settings.HoverWidth,IslandMockupStyle.HoverWidth),IslandScreen.WorkingArea.Width/Native.Scale(IslandScreen)-24);
    private double WindowHostWidth {get{double scale=Native.Scale(IslandScreen);return Math.Ceiling(Math.Max(Math.Max(expandedWidth,app.Settings.Width),PeekSurfaceWidth)*scale)/scale;}}
    private double PeekWidth=>PeekSurfaceWidth-64;
    private readonly Grid peekMedia=new(),peekViewport=new(){ClipToBounds=true,Height=124,Background=Brushes.Transparent};
    private readonly Dictionary<string,FrameworkElement> peekViews=new();
    private readonly Dictionary<string,TranslateTransform> peekMoves=new();
    private readonly Dictionary<string,Button> peekDots=new();
    private readonly TextBlock peekPageName=UI.Text(Localization.Text("Music"),10,UI.Muted);
    private readonly Dictionary<string,(TextBlock time,TextBlock detail,Button toggle,ProgressBar progress)> peekClocks=new();
    private readonly TextBlock peekEventTitle=UI.Text(Localization.Text(""),16),peekEventTime=UI.Text(Localization.Text(""),11,UI.Muted),peekShelfName=UI.Text(Localization.Text(""),14),peekShelfCount=UI.Text(Localization.Text(""),11,UI.Muted);
    private TextBox peekNote=null!;
    private Button peekPrevious=null!,peekNext=null!,peekJoin=null!,peekShelfFile=null!,peekMute=null!,peekTrackPrevious=null!,peekTrackNext=null!,peekOutput=null!;
    private Slider peekVolume=null!;
    private string peekId="media";
    private StackPanel peekDotStrip=null!;
    private string[]? arrangedPeekDots;
    private string? highlightedPeekPage;
    private Point? peekDown;
    private bool peekDragging,peekTouching,peekTouchBlocked;
    private double peekOffset,peekDragOrigin;
    private readonly PeekWheelAccumulator peekWheel=new();
    private Grid peekFooter=null!;
    private bool peekSuppressClick;
    internal bool PeekDetailed=>peekDetailed;
    internal Rect PeekContentBounds=>new((ActualWidth-PeekWidth)/2,peekPanel.Margin.Top,PeekWidth,peekPanel.Height);
    private CalendarEvent? peekEvent;
    private string? peekFilePath;
    private string? peekShelfArtPath;
    private readonly Image peekShelfArt=new(){Width=44,Height=44,Stretch=Stretch.Uniform,Margin=new(0,0,12,0),Visibility=Visibility.Collapsed};
    private bool PeekInteractionActive=>peekSeeking || OwnedPopupOpen || dockEditing || peekDragging || peekTouching || peekNote?.IsKeyboardFocusWithin==true;
    internal string PeekPage=>peekId;
    internal int PeekNavigationUpdates {get;private set;}
    internal string[] HoverDeckIds=>PeekPages();
    internal bool PeekTabSafe=>peekViews.Where(pair=>pair.Key!=peekId).All(pair=>KeyboardNavigation.GetTabNavigation(pair.Value)==KeyboardNavigationMode.None);
    internal bool PeekMoving=>peekMoves.Values.Any(move=>move.HasAnimatedProperties);
    private string[]? hoverDeckCache;
    private void InvalidateHoverDeck(){hoverDeckCache=null;if(peekInitialized && peeking && !assistantPeeking && !noticeShowing){PreparePeekDeck();UpdatePeek();}}
    private static readonly string[] progressOnlyDeck={ProgressPeekId};
    private string[] PeekPages()
    {
        if(ProgressPeekOnly)return progressOnlyDeck;
        var ids=hoverDeckCache??=HoverPagePolicy.Pages(app.Settings);

        if((fileDragActive || shelfDropBrowsing) && !ids.Contains("files"))ids=ids.Append("files").ToArray();
        // Running transfers lead the deck while they last.
        if(ProgressPeekWanted && !ids.Contains(ProgressPeekId))ids=ids.Prepend(ProgressPeekId).ToArray();
        return ids;
    }
    private static string PeekName(string id)=>id==ProgressPeekId?Localization.Text("Transfers"):IslandPanelPresentation.HoverName(id);
    private bool peekInitialized;
    private void EnsurePeekDeck(){if(peekInitialized)return;peekInitialized=true;InitializePeekDeck();}
    private void InitializePeekDeck()
    {
        app.SettingsChanged+=InvalidateHoverDeck;
        peekPanel.HorizontalAlignment=HorizontalAlignment.Center;peekPanel.VerticalAlignment=VerticalAlignment.Top;peekPanel.Width=PeekWidth;peekPanel.Height=148;peekPanel.Margin=new(0,20,0,0);peekPanel.Visibility=Visibility.Collapsed;
        peekPanel.RowDefinitions.Add(new(){Height=new GridLength(124)});peekPanel.RowDefinitions.Add(new(){Height=new GridLength(24)});peekPanel.Children.Add(peekViewport);
        peekMedia.Height=124;peekMedia.Width=PeekWidth;peekMedia.Visibility=Visibility.Visible;
        // Full mini player rows: centred transport (play sits between previous and next), then a quiet volume row.
        peekMedia.RowDefinitions.Add(new(){Height=new GridLength(MediaTransportRow)});peekMedia.RowDefinitions.Add(new(){Height=new GridLength(MediaVolumeRow)});
        var previous=PeekIcon("previous","Previous track in preview",()=>_=app.Media.Command("previous"));var next=PeekIcon("next","Next track in preview",()=>_=app.Media.Command("next"));var mute=PeekIcon("volume","Mute preview audio",()=>{app.Audio.ToggleMute();app.Audio.Read();Update();});var output=PeekIcon("output","Choose preview audio output",OpenAudioMenu);
        previous.Width=previous.Height=next.Width=next.Height=36;previous.Content=Icons.Create("previous",17);next.Content=Icons.Create("next",17);
        peekTrackPrevious=previous;peekTrackNext=next;peekMute=mute;peekOutput=output;
        var transport=new Grid{Tag="peek-transport",VerticalAlignment=VerticalAlignment.Center};transport.ColumnDefinitions.Add(new());transport.ColumnDefinitions.Add(new(){Width=new GridLength(40)});transport.ColumnDefinitions.Add(new(){Width=new GridLength(76)});transport.ColumnDefinitions.Add(new(){Width=new GridLength(40)});transport.ColumnDefinitions.Add(new());
        Grid.SetColumn(previous,1);transport.Children.Add(previous);Grid.SetColumn(next,3);transport.Children.Add(next);Grid.SetRow(transport,3);Grid.SetColumnSpan(transport,3);peekMedia.Children.Add(transport);
        var controls=new Grid{Tag="peek-volume",Margin=new(0,2,0,0)};controls.ColumnDefinitions.Add(new(){Width=new GridLength(30)});controls.ColumnDefinitions.Add(new());controls.ColumnDefinitions.Add(new(){Width=new GridLength(28)});controls.ColumnDefinitions.Add(new(){Width=new GridLength(28)});
        controls.Children.Add(mute);
        peekVolume=new Slider{Minimum=0,Maximum=100,Height=26,Margin=new(6,0,8,0),VerticalAlignment=VerticalAlignment.Center};UI.LocalizedName(peekVolume,"Preview volume");peekVolume.ValueChanged+=(_,_)=>{if(!updating){app.Audio.SetVolume(peekVolume.Value/100);}};peekTransport=transport;peekVolumeRow=controls;Grid.SetColumn(peekVolume,1);controls.Children.Add(peekVolume);Grid.SetColumn(output,2);controls.Children.Add(output);var mixerButton=PeekIcon("mixer","Open mixer from preview",OpenMixer);Grid.SetColumn(mixerButton,3);controls.Children.Add(mixerButton);Grid.SetRow(controls,4);Grid.SetColumnSpan(controls,3);peekMedia.Children.Add(controls);AddPeekView("media",peekMedia);
        var footer=new Grid{Margin=new(0,2,0,0)};peekFooter=footer;footer.ColumnDefinitions.Add(new(){Width=new GridLength(50)});footer.ColumnDefinitions.Add(new());footer.ColumnDefinitions.Add(new(){Width=new GridLength(48)});footer.ColumnDefinitions.Add(new(){Width=new GridLength(74)});footer.Children.Add(peekPageName);
        var dots=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};peekDotStrip=dots;Grid.SetColumn(dots,1);footer.Children.Add(dots);
        foreach(var id in HoverPagePolicy.Ids.Append(ProgressPeekId))
        {
            var dot=PlainPeekButton("Show "+PeekName(id)+" preview",()=>SelectPeek(id));dot.Width=13;dot.Height=22;dot.Padding=new(0);dot.Content=new Border{Width=5,Height=5,CornerRadius=new(2.5),Background=Brushes.White,Opacity=.3};peekDots[id]=dot;dots.Children.Add(dot);
        }
        var arrows=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};peekPrevious=PeekArrow(false,()=>NavigatePeek(-1));peekNext=PeekArrow(true,()=>NavigatePeek(1));arrows.Children.Add(peekPrevious);arrows.Children.Add(peekNext);Grid.SetColumn(arrows,2);footer.Children.Add(arrows);var detachTools=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        var handle=new Thumb{Width=18,Height=22,Cursor=Cursors.SizeAll,Background=Brushes.Transparent,ToolTip=Localization.Text("Drag to detach this preview")};var grip=new FrameworkElementFactory(typeof(Border));grip.SetValue(WidthProperty,12d);grip.SetValue(HeightProperty,3d);grip.SetValue(Border.CornerRadiusProperty,new CornerRadius(1.5));grip.SetValue(Border.BackgroundProperty,UI.Brush("#8B8D94"));handle.Template=new ControlTemplate(typeof(Thumb)){VisualTree=grip};UI.LocalizedName(handle,"Drag preview out");Point detachStart=default;bool detached=false;handle.DragStarted+=(_,_)=>{detachStart=Mouse.GetPosition(this);detached=false;};handle.DragDelta+=(_,_)=>{if(!detached && (Mouse.GetPosition(this)-detachStart).Length>10){detached=true;var location=PointToScreen(Mouse.GetPosition(this));var kind=peekId;handle.CancelDrag();Collapse();app.Previews?.OpenAt(kind,location,true);}};detachTools.Children.Add(handle);
        var detach=PlainPeekButton("Detach preview",()=>{var location=PointToScreen(new Point((ActualWidth-PeekWidth)/2+24,app.Settings.Height+24));var kind=peekId;Collapse();app.Previews?.OpenAt(kind,location,false);});detach.Content=Icons.Create("detach",14,UI.Brush("#BFC2CA"));detach.ToolTip=Localization.Text("Detach");detach.Width=28;detachTools.Children.Add(detach);Grid.SetColumn(detachTools,3);footer.Children.Add(detachTools);detachTools.Tag="detach";
        Grid.SetRow(footer,1);peekPanel.Children.Add(footer);visuals.Children.Add(peekPanel);
        peekPanel.Focusable=true;peekPanel.PreviewMouseLeftButtonDown+=(_,e)=>{if(peeking){Activate();if(!PeekGestureBlocked(e.OriginalSource as DependencyObject))peekPanel.Focus();}};
        peekViewport.PreviewTouchDown+=(_,e)=>peekTouchBlocked=PeekGestureBlocked(e.OriginalSource as DependencyObject);
        peekViewport.PreviewMouseLeftButtonDown+=(_,e)=>{if(PeekGestureBlocked(e.OriginalSource as DependencyObject))return;peekSuppressClick=false;peekDown=e.GetPosition(peekViewport);peekDragOrigin=peekMoves[peekId].X;};
        peekViewport.PreviewMouseMove+=(_,e)=>
        {
            if(!peekDown.HasValue || e.LeftButton!=MouseButtonState.Pressed)return;var delta=e.GetPosition(peekViewport)-peekDown.Value;
            if(!peekDragging){if(Math.Abs(delta.Y)>10 && Math.Abs(delta.Y)>Math.Abs(delta.X)){peekDown=null;return;}if(Math.Abs(delta.X)<8)return;peekDragging=true;peekSuppressClick=true;peekViewport.CaptureMouse();PromotePeek();}
            DragPeek(delta.X+peekDragOrigin);e.Handled=true;
        };
        peekViewport.PreviewMouseLeftButtonUp+=(_,e)=>{if(!peekDragging){peekDown=null;return;}double offset=peekOffset;peekDragging=false;peekDown=null;peekViewport.ReleaseMouseCapture();FinishPeekSwipe(offset);e.Handled=true;};
        peekViewport.LostMouseCapture+=(_,_)=>{if(peekDragging){peekDragging=false;peekDown=null;LayoutPeek(0,true);}};
        peekViewport.IsManipulationEnabled=true;
        peekViewport.ManipulationStarting+=(_,e)=>{if(peekTouchBlocked || PeekGestureBlocked(e.OriginalSource as DependencyObject)){e.Cancel();return;}peekTouching=true;peekSuppressClick=true;peekOffset=0;e.ManipulationContainer=peekViewport;e.Mode=ManipulationModes.TranslateX;PromotePeek();e.Handled=true;};
        peekViewport.ManipulationDelta+=(_,e)=>{if(peekTouching){DragPeek(e.CumulativeManipulation.Translation.X);e.Handled=true;}};
        peekViewport.ManipulationCompleted+=(_,e)=>{if(peekTouching){peekTouching=false;FinishPeekSwipe(peekOffset);e.Handled=true;}};
        peekViewport.MouseLeftButtonUp+=(_,e)=>{if(peekSuppressClick){peekSuppressClick=false;e.Handled=true;return;}if(!PeekGestureBlocked(e.OriginalSource as DependencyObject)){OpenPeekPage();e.Handled=true;}};
        PreviewKeyDown+=(_,e)=>{if(!peeking || assistantPeeking || Keyboard.Modifiers!=ModifierKeys.None || NativePopupOpen || IslandInputPolicy.BlocksCarouselArrow(Keyboard.FocusedElement as DependencyObject))return;if(e.Key is Key.Left or Key.Right){NavigatePeek(e.Key==Key.Right?1:-1);e.Handled=true;}};
    }
    internal static bool PeekGestureBlocked(DependencyObject? source)=>IslandInputPolicy.BlocksPointerGesture(source);
    private Button PlainPeekButton(string name,Action action)
    {var button=UI.Button(name,action);button.Template=(ControlTemplate)FindResource("ToolRowTemplate");button.Background=Brushes.Transparent;button.BorderThickness=new(0);button.Padding=new(3);button.Margin=new(0);button.MinHeight=22;button.HorizontalContentAlignment=HorizontalAlignment.Center;button.MouseEnter+=(_,_)=>PeekButtonLight(button,.075);button.MouseLeave+=(_,_)=>PeekButtonLight(button,button.IsKeyboardFocusWithin?.075:0);button.GotKeyboardFocus+=(_,_)=>PeekButtonLight(button,.075);button.LostKeyboardFocus+=(_,_)=>PeekButtonLight(button,button.IsMouseOver?.075:0);return button;}
    private static void PeekButtonLight(Button button,double opacity){if(button.Template.FindName("RowLight",button) is Border light)Motion.Fade(light,opacity);}
    private Button PeekIcon(string icon,string name,Action action)
    {var button=PlainPeekButton(name,action);button.Content=Icons.Create(icon,14);button.Width=28;button.Height=28;button.ToolTip=name;return button;}
    private Button PeekArrow(bool right,Action action)
    {var button=PlainPeekButton(right?"Next preview":"Previous preview",action);button.Width=24;button.Height=22;button.Content=new System.Windows.Shapes.Path{Data=Geometry.Parse(right?"M1,1 L5,5 1,9":"M5,1 L1,5 5,9"),Stroke=UI.Brush("#BFC2CA"),StrokeThickness=1.3,Width=5,Height=9};button.ToolTip=right?Localization.Text("Next · drag left"):Localization.Text("Previous · drag right");return button;}
    private void AddPeekView(string id,FrameworkElement view)
    {view.Width=PeekWidth;view.Height=124;view.Visibility=Visibility.Collapsed;view.IsHitTestVisible=false;KeyboardNavigation.SetTabNavigation(view,KeyboardNavigationMode.None);var move=new TranslateTransform();view.RenderTransform=move;peekMoves[id]=move;peekViews[id]=view;peekViewport.Children.Add(view);}
    private void EnsurePeekView(string id)
    {
        if(peekViews.ContainsKey(id))return;
        if(id is "timer" or "focus")AddPeekClock(id);
        else
        {
            var view=id switch
            {
                "stopwatch"=>(FrameworkElement)new StopwatchView(app),ProgressPeekId=>BuildProgressPeek(),"calendar"=>BuildPeekCalendar(),"notes"=>BuildPeekNote(),"files"=>BuildPeekShelf(),"system"=>BuildPeekSystem(),"clips" or "tasks"=>BuildToolPeek(id),_=>BuildExtraPeek(id)
            };
            AddPeekView(id,view);
        }
        // A newly visited page must receive the current safe bounds immediately,
        // including compact first-stage height, before its first layout/transition.
        ApplyPeekGeometry();
    }
    private void PreparePeekDeck()
    {
        if(noticeShowing)return;
        EnsurePeekDeck();
        if(assistantPeeking){ApplyPeekGeometry();return;}
        EndPeekGesture();var ids=PeekPages();if(ids.Length==0){Collapse();return;}
        if(automaticPreview && ids.Contains(previewKind))peekId=previewKind;
        else if(!ids.Contains(peekId))peekId=ids[0];
        ApplyPeekGeometry();hoverDelay.Interval=TimeSpan.FromMilliseconds(app.Settings.HoverDelayMs);detailDelay.Interval=TimeSpan.FromMilliseconds(app.Settings.HoverDetailDelayMs);
        LayoutPeek(0,false);UpdatePeekDeck();
        outside?.Dispose();outside=DiagnosticRun?null:new OutsideClick(this,Collapse,p=>surface.Contour.FillContains(p) || audioMenu?.IsOpen==true);
    }
    private void PromotePeek()
    {if(!peeking || assistantPeeking)return;detailDelay.Stop();bool alreadyDetailed=peekDetailed;peekDetailed=true;automaticPreview=false;activityDismiss.Stop();if(alreadyDetailed)return;ApplyPeekGeometry();UpdateToolPeeks();motion.Go(surface,IslandSurface.SurfaceHeightProperty,PeekTargetHeight,app.Settings.AnimationMs);}
    internal void SelectPeek(string id)
    {if(noticeShowing || !peeking || assistantPeeking || !PeekPages().Contains(id))return;PromotePeek();var ids=PeekPages();int old=Array.IndexOf(ids,peekId),next=Array.IndexOf(ids,id);double start=(next-old)*peekViewport.Width;if(Math.Abs(next-old)>1){SelectPeekPage(id);LayoutPeek(0,false);peekViews[id].Opacity=.65;Motion.Fade(peekViews[id],1,160);UpdatePeekDeck();return;}if(next==old){LayoutPeek(0,true);return;}SelectPeekPage(id);LayoutPeek(start,false);UpdatePeekDeck();LayoutPeek(0,true);WakeLiveRendering();}
    internal void NavigatePeek(int direction)
    {var ids=PeekPages();int index=Array.IndexOf(ids,peekId);if(ids.Length>0)SelectPeek(ids[Math.Clamp(index+Math.Sign(direction),0,ids.Length-1)]);}
    private void LayoutPeek(double offset,bool animate)
    {
        var ids=PeekPages();int index=Array.IndexOf(ids,peekId);
        if(index<0)return;
        EnsurePeekView(peekId);
        int neighbor=index+(offset>0?-1:1);if(Math.Abs(offset)>.01 && neighbor>=0 && neighbor<ids.Length)EnsurePeekView(ids[neighbor]);
        // Both page size and horizontal motion use the safe viewport width.
        // Do not discover the monitor / DPI for every page on every drag event.
        double width=peekViewport.Width;
        foreach(var pair in peekViews)
        {
            int i=Array.IndexOf(ids,pair.Key);double x=(i-index)*width+offset;var move=peekMoves[pair.Key];pair.Value.Visibility=i>=0 && (Math.Abs(x)<width-.1 || (animate && Math.Abs(move.X)<width-.1))?Visibility.Visible:Visibility.Collapsed;
            if(animate && pair.Value.Visibility==Visibility.Visible)Motion.To(move,TranslateTransform.XProperty,x,300,0,()=>{if(pair.Key!=peekId)pair.Value.Visibility=Visibility.Collapsed;});else{if(move.HasAnimatedProperties)move.BeginAnimation(TranslateTransform.XProperty,null);if(move.X!=x)move.X=x;}
        }
        UpdatePeekNavigation(ids,index);
    }
    private void UpdatePeekNavigation(string[] ids,int index)
    {
        bool orderChanged=!ReferenceEquals(arrangedPeekDots,ids) && (arrangedPeekDots==null || !arrangedPeekDots.SequenceEqual(ids));
        if(orderChanged){peekDotStrip.Children.Clear();foreach(var id in ids)if(peekDots.TryGetValue(id,out var dot))peekDotStrip.Children.Add(dot);arrangedPeekDots=ids;}
        // Swipe geometry can change dozens of times per second, while selection
        // does not. Let the original dot fade finish rather than restarting it.
        if(!orderChanged && highlightedPeekPage==peekId)return;
        highlightedPeekPage=peekId;PeekNavigationUpdates++;
        foreach(var pair in peekViews){bool selected=pair.Key==peekId;pair.Value.IsHitTestVisible=selected;KeyboardNavigation.SetTabNavigation(pair.Value,selected?KeyboardNavigationMode.Continue:KeyboardNavigationMode.None);if(!selected && pair.Value.IsKeyboardFocusWithin)peekPanel.Focus();}
        foreach(var pair in peekDots){pair.Value.Visibility=ids.Contains(pair.Key)?Visibility.Visible:Visibility.Collapsed;if(pair.Value.Content is Border dot){dot.Width=pair.Key==peekId?18:5;pair.Value.Width=dot.Width+(pair.Key==peekId?6:8);if(pair.Key==peekId)dot.SetResourceReference(Border.BackgroundProperty,"IslandSoft");else dot.Background=Brushes.White;Motion.Fade(dot,pair.Key==peekId?.9:.25,180);}}
        peekPageName.Text=Localization.Text(PeekName(peekId));peekPrevious.IsEnabled=index>0;peekNext.IsEnabled=index<ids.Length-1;peekPrevious.Opacity=peekPrevious.IsEnabled?1:.25;peekNext.Opacity=peekNext.IsEnabled?1:.25;
        UpdatePeekFooterVisibility();
    }
    internal void DragPeek(double distance)
    {var ids=PeekPages();int index=Array.IndexOf(ids,peekId);if(index<0)return;double width=peekViewport.Width;peekOffset=Math.Clamp(distance,-width,width);if((index==0 && distance>0)||(index==ids.Length-1 && distance<0))peekOffset*=.22;LayoutPeek(Motion.Enabled?peekOffset:0,false);}
    internal void FinishPeekSwipe(double offset)
    {var ids=PeekPages();int index=Array.IndexOf(ids,peekId);if(index<0)return;int next=Math.Clamp(index+(offset < -app.Settings.SwipeDistance?1:offset>app.Settings.SwipeDistance?-1:0),0,ids.Length-1);SelectPeekPage(ids[next]);LayoutPeek(offset+(next-index)*peekViewport.Width,false);UpdatePeekDeck();LayoutPeek(0,true);peekOffset=0;WakeLiveRendering();if(!DiagnosticRun && !PointerInside() && !PeekInteractionActive)leaveDelay.Start();}
    private void EndPeekGesture(){peekDown=null;peekDragging=peekTouching=false;peekOffset=0;peekWheel.Reset();if(peekViewport.IsMouseCaptured)peekViewport.ReleaseMouseCapture();}
    internal bool RoutePeekWheel(int delta,bool horizontal,DependencyObject? source)
    {
        if(!peeking || noticeShowing || assistantPeeking || NativePopupOpen || IslandInputPolicy.SelectorOwnsInput(source))return false;
        // Only the focused multiline editor keeps its native vertical scrolling.
        if(!VisibilityPolicy.CarouselOwnsWheel(peeking,horizontal,peekNote?.IsKeyboardFocusWithin==true,IsPeekNoteSource(source)))return false;
        if(PeekPages() is [ProgressPeekId])return false; // The transfer list scrolls by itself.
        int direction=peekWheel.Push(horizontal?delta:-delta,Environment.TickCount64);
        if(direction!=0)NavigatePeek(direction);
        return true;
    }
    private bool IsPeekNoteSource(DependencyObject? source)
    {for(var node=source;node!=null;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node))if(node==peekNote)return true;return false;}
    private void SelectPeekPage(string id)
    {
        double before=PeekTargetHeight;bool media=peekId=="media"||id=="media";
        peekId=id;
        if(!peekDetailed||(!media && Math.Abs(PeekTargetHeight-before)<.5))return;
        ApplyPeekGeometry();
        motion.Go(surface,IslandSurface.SurfaceHeightProperty,PeekTargetHeight,app.Settings.AnimationMs);
    }
    private void ApplyPeekGeometry()
    {
        if(assistantPeeking){LayoutAssistantPeek();return;}
        double height=PeekTargetHeight;
        var safe=PeekLayout.SafeBounds(PeekSurfaceWidth,height,app.Settings.Radius,surface.Notch);
        // The music player spans the whole body, as drawn in the mockup.
        if(PeekMediaMockup){double side=surface.Notch?IslandMockupStyle.Shoulder:0;safe=new Rect(side,0,Math.Max(1,PeekSurfaceWidth-2*side),height-2);}
        peekPanel.Width=peekViewport.Width=safe.Width;peekPanel.Height=safe.Height;
        peekPanel.Margin=new(0,safe.Top,0,0);
        // A lone transfers page has no footer and takes its space.
        bool lone=PeekPages() is [ProgressPeekId];
        double contentHeight=lone?safe.Height:peekDetailed&&peekId==ProgressPeekId?Math.Max(1,safe.Height-24):PeekMediaMockup?Math.Max(124,safe.Height-24):peekDetailed&&peekId=="media"?Math.Min(MediaPeekContent,Math.Max(124,safe.Height-24)):peekDetailed?124:Math.Min(64,safe.Height);
        ArrangePeekMedia(peekDetailed);ArrangePeekMockup(PeekMediaMockup,safe.Width);
        bool titled=safe.Width>=270 && !PeekMediaMockup;peekFooter.ColumnDefinitions[0].Width=new(peekDetailed && titled?50:0);peekPageName.Visibility=titled?Visibility.Visible:Visibility.Collapsed;
        ((FrameworkElement)peekPrevious.Parent).Visibility=PeekMediaMockup?Visibility.Collapsed:Visibility.Visible;
        peekFooter.ColumnDefinitions[2].Width=new(PeekMediaMockup?0:48);
        UpdatePeekFooterVisibility();
        peekViewport.Height=contentHeight;peekPanel.RowDefinitions[0].Height=new(contentHeight);
        peekPanel.RowDefinitions[1].Height=new(peekDetailed&&!lone?24:0);peekFooter.Visibility=peekDetailed&&!lone?Visibility.Visible:Visibility.Collapsed;
        foreach(var pair in peekViews)
        {
            pair.Value.Width=safe.Width;pair.Value.Height=contentHeight;
            if(pair.Key is "timer" or "focus" && pair.Value is Grid clock){clock.RowDefinitions[0].Height=new(peekDetailed?24:18);clock.RowDefinitions[1].Height=new(peekDetailed?48:46);}
            if(pair.Value is Panel page)foreach(FrameworkElement child in page.Children)
            {
                bool primary=pair.Key=="media"?Grid.GetRow(child)==0:pair.Key is "timer" or "focus"?Grid.GetRow(child)<2:page.Children.IndexOf(child)<(pair.Key=="notes"?1:2);
                if(!primary){if(!peekDetailed)child.Visibility=Visibility.Hidden;else if(child.Visibility==Visibility.Hidden)child.Visibility=Visibility.Visible;}
            }
        }
        // Media metadata keeps a flexible title column even for very long tracks.
        peekTrackPrevious.Visibility=peekTrackNext.Visibility=Visibility.Visible;
    }
    private void ArrangePeekMedia(bool full)
    {
        if(peekCover==null || peekPlay==null || peekMedia.RowDefinitions.Count<5)return;
        bool mockup=PeekMediaMockup;
        double size=mockup?104:full?MediaCoverFull:56,corner=mockup?22:full?18:14;
        peekMedia.RowDefinitions[0].Height=new(size);
        peekCover.Width=peekCover.Height=peekArt.Width=peekArt.Height=size;
        if(previousArtwork.TryGetValue(peekArt,out var outgoing))outgoing.Width=outgoing.Height=size;
        peekCover.CornerRadius=new(corner);peekCover.Clip=new RectangleGeometry(new Rect(0,0,size,size),corner,corner);
        peekTitle.FontSize=full?17:15;peekSubtitle.FontSize=mockup?12.5:full?13:12;
        if(previousText.TryGetValue(peekTitle,out var oldTitle))oldTitle.FontSize=peekTitle.FontSize;
        if(previousText.TryGetValue(peekSubtitle,out var oldSubtitle))oldSubtitle.FontSize=peekSubtitle.FontSize;
        // Play stays beside the track in the brief peek and moves to the middle of the transport row in the full player.
        Grid.SetRow(peekPlay,full?3:0);Grid.SetColumn(peekPlay,full?0:2);Grid.SetColumnSpan(peekPlay,full?3:1);
        peekPlay.HorizontalAlignment=HorizontalAlignment.Center;peekPlay.VerticalAlignment=VerticalAlignment.Center;
        peekPlay.Margin=full?new Thickness(0):new Thickness(16,0,0,0);
        double playSize=mockup?46:full?44:38;peekPlay.Width=peekPlay.Height=peekPlay.MinHeight=playSize;peekPlay.Tag=new CornerRadius(playSize/2);
    }
    private void UpdatePeekFooterVisibility()
    {
        bool detachable=app.Settings.DetachablePreviews && peekId is "media" or "timer" or "focus" or "stopwatch" or "calendar" or "notes" or "files" or "system";
        peekFooter.ColumnDefinitions[3].Width=new(detachable?74:0);
        foreach(FrameworkElement child in peekFooter.Children)if(child.Tag as string=="detach")child.Visibility=detachable?Visibility.Visible:Visibility.Collapsed;
    }
    internal void OpenPeekPage()
    {
        if(assistantPeeking){OpenAssistant();return;}
        if(!HoverPagePolicy.Available(app.Settings,peekId))return;
        if(HoverPagePolicy.IsTool(peekId)){ShowTools(peekId);return;}
        OpenHoverPanel(peekId);
    }
    private void AddPeekClock(string id)
    {
        var(page,time,detail,bar)=IslandPanelPresentation.HoverCountdown(id,true);
        var actions=new DockPanel{Margin=new(0,4,0,0)};var open=PlainPeekButton(id=="timer"?"Edit timer":"Edit focus",OpenPeekPage);open.Content=Localization.Text("Edit");open.FontSize=11;open.Foreground=UI.Muted;DockPanel.SetDock(open,Dock.Right);actions.Children.Add(open);
        var toggle=PeekIcon("play",id=="timer"?"Start or pause preview timer":"Start or pause preview focus",()=>TogglePeekClock(id));toggle.Background=Brushes.Transparent;actions.Children.Add(toggle);
        var more=PlainPeekButton(id=="timer"?"Add five minutes to preview timer":"Add five minutes to preview focus",()=>ExtendPeekClock(id));more.Content=Localization.Text("+5 min");more.FontSize=11;more.Margin=new(8,0,0,0);actions.Children.Add(more);var reset=PlainPeekButton(id=="timer"?"Reset preview timer":"Reset preview focus",()=>{app.ChangePetCountdown(PeekClock(id),PeekClock(id).Reset);app.SaveSession();});reset.Content=Localization.Text("Reset");reset.FontSize=11;reset.Foreground=UI.Muted;reset.Margin=new(10,0,0,0);actions.Children.Add(reset);Grid.SetRow(actions,3);page.Children.Add(actions);peekClocks[id]=(time,detail,toggle,bar);AddPeekView(id,page);
    }
    private Countdown PeekClock(string id)=>id=="timer"?app.Session.Timer:app.Session.Focus;
    private void TogglePeekClock(string id)
    {var clock=PeekClock(id);var now=DateTimeOffset.UtcNow;app.ChangePetCountdown(clock,()=>{if(clock.Running)clock.Pause(now);else if(clock.Remaining(now)>0)clock.Resume(now);else clock.Start((id=="timer"?5:app.Settings.FocusMinutes)*60,now,id=="focus"?"work":"");});app.SaveSession();}
    private void ExtendPeekClock(string id)
    {var clock=PeekClock(id);var now=DateTimeOffset.UtcNow;double remaining=clock.Remaining(now);app.ChangePetCountdown(clock,()=>{if(remaining<=0)clock.Start(300,now,id=="focus"?"work":"");else{clock.DurationSeconds+=300;clock.RemainingSeconds=remaining+300;if(clock.Running)clock.Deadline=now.AddSeconds(remaining+300);}});app.SaveSession();}
    private FrameworkElement BuildPeekSystem()
    {var page=new StackPanel();page.Children.Add(UI.Text(Localization.Text("System"),11,UI.Muted));peekSystem.Margin=new(0,9,0,0);page.Children.Add(peekSystem);return page;}
    private FrameworkElement BuildPeekCalendar()
    {
        var page=new StackPanel();peekEventTime.Margin=new(0,3,0,9);page.Children.Add(peekEventTime);peekEventTitle.MaxHeight=43;peekEventTitle.TextWrapping=TextWrapping.NoWrap;peekEventTime.TextWrapping=TextWrapping.NoWrap;peekEventTime.TextTrimming=TextTrimming.CharacterEllipsis;peekShelfCount.TextWrapping=TextWrapping.NoWrap;peekShelfCount.TextTrimming=TextTrimming.CharacterEllipsis;peekEventTitle.TextTrimming=TextTrimming.CharacterEllipsis;page.Children.Add(peekEventTitle);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,15,0,0)};peekJoin=PlainPeekButton("Join preview meeting",()=>{if(peekEvent?.MeetingUrl.Length>0)try{ShortcutService.Open(new(){Target=peekEvent.MeetingUrl});}catch(Exception ex){app.Notify(Localization.Text("Could not open meeting"),ex.Message);}});peekJoin.Content=Localization.Text("Join meeting");peekJoin.FontSize=12;peekJoin.Margin=new(0,0,18,0);actions.Children.Add(peekJoin);var open=PlainPeekButton("Open local calendar",()=>ShowTools("calendar"));open.Content=Localization.Text("Calendar");open.FontSize=12;open.Foreground=UI.Muted;actions.Children.Add(open);page.Children.Add(actions);return page;
    }
    private FrameworkElement BuildPeekNote()
    {
        var page=new StackPanel();var label=UI.Text(Localization.Text("Quick note"),11,UI.Muted);label.Margin=new(0,3,0,10);page.Children.Add(label);
        peekNote=UI.Input("Preview note draft",app.Productivity.Note);peekNote.TextChanged+=(_,_)=>{if(syncingNote)return;app.Productivity.Note=peekNote.Text;noteSave.Stop();noteSave.Start();};peekNote.Height=53;peekNote.MaxLength=50000;peekNote.Padding=new(9,7,9,7);peekNote.Margin=new(0);peekNote.AcceptsReturn=true;peekNote.TextWrapping=TextWrapping.Wrap;peekNote.VerticalContentAlignment=VerticalAlignment.Top;peekNote.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;peekNote.PreviewMouseLeftButtonDown+=(_,_)=>{Activate();PromotePeek();};page.Children.Add(peekNote);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,9,0,0)};var save=PlainPeekButton("Save preview note",SavePeekNote);save.Content=Localization.Text("Save note");save.FontSize=12;actions.Children.Add(save);var open=PlainPeekButton("Open all notes",()=>{ShowTools("notes");});open.Content=Localization.Text("All notes");open.Foreground=UI.Muted;open.FontSize=12;open.Margin=new(20,0,0,0);actions.Children.Add(open);page.Children.Add(actions);return page;
    }
    private void SavePeekNote()
    {
        FlushNotes();
    }

    private FrameworkElement BuildPeekShelf()
    {
        var page=new StackPanel();peekShelfCount.Margin=new(0,3,0,9);page.Children.Add(peekShelfCount);
        peekShelfFile=PlainPeekButton("Open or drag preview shelf file",()=>{if(peekFilePath!=null)try{ShortcutService.Open(new(){Target=peekFilePath});}catch(Exception ex){app.Notify(Localization.Text("Could not open file"),ex.Message);}});peekShelfName.TextTrimming=TextTrimming.CharacterEllipsis;peekShelfName.TextWrapping=TextWrapping.NoWrap;var fileRow=new DockPanel();fileRow.Children.Add(peekShelfArt);fileRow.Children.Add(peekShelfName);peekShelfFile.Content=fileRow;peekShelfFile.HorizontalContentAlignment=HorizontalAlignment.Left;peekShelfFile.Padding=new(0);peekShelfFile.Height=48;page.Children.Add(peekShelfFile);Point start=default;
        peekShelfFile.PreviewMouseLeftButtonDown+=(_,e)=>start=e.GetPosition(peekShelfFile);peekShelfFile.PreviewMouseMove+=(_,e)=>{var delta=e.GetPosition(peekShelfFile)-start;if(e.LeftButton==MouseButtonState.Pressed && peekFilePath!=null && (System.IO.File.Exists(peekFilePath) || System.IO.Directory.Exists(peekFilePath)) && (Math.Abs(delta.X)>SystemParameters.MinimumHorizontalDragDistance || Math.Abs(delta.Y)>SystemParameters.MinimumVerticalDragDistance))DragDrop.DoDragDrop(peekShelfFile,new DataObject(DataFormats.FileDrop,new[]{peekFilePath}),DragDropEffects.Copy|DragDropEffects.Link);};
        var open=PlainPeekButton("Open full file shelf",()=>ShowTools("files"));open.Content=Localization.Text("Open shelf");open.Foreground=UI.Muted;open.FontSize=12;open.HorizontalAlignment=HorizontalAlignment.Left;open.Margin=new(0,8,0,0);page.Children.Add(open);return page;
    }
    private async System.Threading.Tasks.Task LoadPeekShelfArtwork(string path)
    {var target=new Image();await LoadShelfThumbnail(path,target);if(peekShelfArtPath==path)peekShelfArt.Source=target.Source;}
    private void UpdatePeekDeck(bool refreshAmbient=true)
    {
        if(refreshAmbient)UpdateAmbientMotion();
        if(peekVolume!=null && !peekVolume.IsMouseCaptureWithin && !peekVolume.IsKeyboardFocusWithin){bool previous=updating;updating=true;try{peekVolume.Value=app.Audio.Volume*100;}finally{updating=previous;}}
        peekMute.IsEnabled=peekOutput.IsEnabled=peekVolume!.IsEnabled=app.Audio.Available;Motion.Icon(peekMute,app.Audio.Muted?"muted":"volume",14);peekTrackPrevious.IsEnabled=app.Media.CanPrevious;peekTrackNext.IsEnabled=app.Media.CanNext;peekTrackPrevious.Opacity=peekTrackPrevious.IsEnabled?1:.3;peekTrackNext.Opacity=peekTrackNext.IsEnabled?1:.3;
        UpdateExtraPeek();UpdateToolPeeks();if(peekId==ProgressPeekId)UpdateProgressPeek();var now=DateTimeOffset.UtcNow;
        if(peekId=="system")Motion.Text(peekSystem,Localization.Format("CPU  {0:0}%\nRAM  {1:0.0} / {2:0.0} GB", app.Usage.cpu, app.Usage.used, app.Usage.total));
        foreach(var pair in peekClocks.Where(pair=>pair.Key==peekId)){var c=PeekClock(pair.Key);var fields=pair.Value;double remaining=c.Remaining(now);fields.time.Text=remaining>0?c.Display(now):Countdown.FormatSeconds((pair.Key=="timer"?5:app.Settings.FocusMinutes)*60);fields.detail.Text=IslandCountdownPolicy.PreviewLabel(c,pair.Key=="focus",now);if(automaticPreview && previewKind==pair.Key && activityTitle.Length>0){fields.detail.Text=activityDetail=="Ending soon"?IslandCountdownPolicy.Name(c,pair.Key=="focus")+" · "+Localization.Text("Ending soon"):activityTitle;fields.time.Text=remaining>0?c.Display(now):Localization.Text("00:00");}fields.progress.Value=remaining>0?c.Progress(now):0;Motion.Icon(fields.toggle,c.Running?"pause":"play",14);}
        if(peekViews.ContainsKey("calendar") && peekId=="calendar"){peekEvent=app.Calendar.Events.Where(e=>e.End>now).OrderBy(e=>e.Start).FirstOrDefault();peekEventTitle.Text=peekEvent?.Title??Localization.Text("No upcoming events");peekEventTime.Text=peekEvent==null?DateTime.Now.ToString("ddd, d MMM",Localization.DisplayCulture):peekEvent.Start<=now?Localization.Text("Now · until ")+peekEvent.End.ToLocalTime().ToString("HH:mm"):peekEvent.Start.ToLocalTime().ToString("ddd, d MMM · HH:mm",Localization.DisplayCulture);peekJoin.Visibility=peekEvent?.MeetingUrl.Length>0?Visibility.Visible:Visibility.Collapsed;}
        if(peekViews.ContainsKey("files") && peekId=="files"){var file=app.Productivity.Shelf.LastOrDefault();peekFilePath=file?.Exists==true?file.Path:null;if(peekShelfArtPath!=peekFilePath){peekShelfArtPath=peekFilePath;peekShelfArt.Source=null;peekShelfArt.Visibility=peekFilePath==null?Visibility.Collapsed:Visibility.Visible;if(peekFilePath!=null)_=LoadPeekShelfArtwork(peekFilePath);}peekShelfName.Text=file?.Name??Localization.Text("Drop files onto the notch");peekShelfCount.Text=app.Productivity.Shelf.Count==0?Localization.Text("File shelf"):Localization.Format("{0} staged · drag a file out", app.Productivity.Shelf.Count);peekShelfFile.IsEnabled=peekFilePath!=null;}
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MayBi;

internal enum NoteExpiryResult { None, Hide, Delete }
internal static class FloatingNoteExpiry
{
    internal static NoteExpiryResult Apply(FloatingNoteData note,DateTimeOffset now)
    {
        if(note.ExpiresAt is not {} due||due>now)return NoteExpiryResult.None;
        note.ExpiresAt=null;if(note.DeleteOnExpiry)return NoteExpiryResult.Delete;
        note.ExpiredHidden=true;return NoteExpiryResult.Hide;
    }
}
public sealed class FloatingNoteDocument {public List<FloatingNoteData> Items {get;set;}=[];}
public sealed class FloatingNoteData
{
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string Text {get;set;}="";
    public bool Pinned {get;set;}
    public DateTimeOffset? ExpiresAt {get;set;}
    public bool DeleteOnExpiry {get;set;}
    public bool ExpiredHidden {get;set;}
    public MonitoringPinPosition Position {get;set;}=new();
}

internal sealed class FloatingNotesService:IDisposable
{
    private readonly App app;private readonly Store store;private readonly bool diagnostics;
    private readonly VisibilityCoordinator visibility;
    private readonly Dictionary<string,FloatingNoteWindow> windows=[];
    private readonly DispatcherTimer save;
    private readonly DispatcherTimer expiry;
    private bool observing,disposed;private long pendingPointer;private int pointerQueued;
    internal const int MaxNotes=100;
    internal FloatingNoteDocument Document {get;}
    internal event Action? Changed;
    internal FloatingNotesService(App app,bool diagnostics)
    {
        this.app=app;this.diagnostics=diagnostics;store=app.Store;Document=store.Load<FloatingNoteDocument>("floating-notes");Document.Items??=[];
        Document.Items=Document.Items.Where(n=>n!=null).DistinctBy(n=>n.Id).Take(MaxNotes).ToList();
        save=new(DispatcherPriority.Background,app.Dispatcher){Interval=TimeSpan.FromMilliseconds(450)};save.Tick+=SaveTick;
        expiry=new(DispatcherPriority.Background,app.Dispatcher);expiry.Tick+=(_,_)=>ProcessExpiries(DateTimeOffset.UtcNow);
        visibility=VisibilityCoordinator.For(app);visibility.Changed+=VisibilityChanged;app.SettingsChanged+=Configure;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplayChanged;
        ProcessExpiries(DateTimeOffset.UtcNow);Configure();
    }
    internal FloatingNoteData Create(double x=.5,double y=.3)
        =>CreateInCurrentZone(x,y).Note??throw new InvalidOperationException("The configured floating note zone cannot fit a note.");
    internal (FloatingNoteData? Note,FloatingNoteZoneStatus Status) CreateInCurrentZone(double x=.5,double y=.3)
    {
        // The cap used to be applied only at load, silently dropping extra notes on the next start.
        if(Document.Items.Count>=MaxNotes)return(null,FloatingNoteZoneStatus.LimitReached);
        var screens=WorkspaceService.Screens();var zone=FloatingNoteZonePlacement.Normalize(app.Settings.FloatingNoteZone);
        var screen=FloatingNoteZonePlacement.Display(zone.Enabled?zone:new(),screens);
        if(screen==null)return(null,FloatingNoteZoneStatus.Disconnected);
        var note=new FloatingNoteData{Position=new(){Monitor=screen.Id,X=x,Y=y}};
        if(zone.Enabled)
        {
            var occupied=FloatingNoteZonePlacement.NotesOn(screen,screens,Document.Items).Select(item=>FloatingNoteZonePlacement.Position(screen,item));
            var target=FloatingNoteZonePlacement.FindSlot(FloatingNoteZonePlacement.Bounds(screen,zone),screen.Scale,zone.Gap,occupied);
            if(target.IsEmpty)return(null,FloatingNoteZoneStatus.Full);
            note.Position=FloatingNoteZonePlacement.Save(screen,target);
        }
        Document.Items.Add(note);RequestSave();
        // Notes are off on a new install; whoever adds one wants to see it.
        if(!app.Settings.FloatingNoteEnabled){app.Settings.FloatingNoteEnabled=true;app.ChangeSettings();}
        Configure();Changed?.Invoke();return(note,FloatingNoteZoneStatus.Ready);
    }
    internal FloatingNoteZonePlan PlanZoneArrangement()
        =>FloatingNoteZonePlacement.Plan(app.Settings.FloatingNoteZone,WorkspaceService.Screens(),Document.Items);
    internal FloatingNoteZoneStatus ApplyZoneArrangement(FloatingNoteZonePlan plan)
    {
        if(plan.Status!=FloatingNoteZoneStatus.Ready||disposed)return FloatingNoteZoneStatus.Changed;
        var current=PlanZoneArrangement();
        if(current.Status!=FloatingNoteZoneStatus.Ready||current.Display is not {} display||current.Display!=plan.Display||
            current.Preferences!=plan.Preferences||!current.Items.SequenceEqual(plan.Items))return FloatingNoteZoneStatus.Changed;
        var originals=current.Items.Select(item=>item.Note.Position).ToArray();
        for(int index=0;index<current.Items.Length;index++)
            current.Items[index].Note.Position=FloatingNoteZonePlacement.Save(display,current.Items[index].Bounds);
        try{store.Save("floating-notes",Document);save.Stop();}
        catch(Exception error)
        {
            for(int index=0;index<current.Items.Length;index++)current.Items[index].Note.Position=originals[index];
            store.Log(error);return FloatingNoteZoneStatus.SaveFailed;
        }
        foreach(var item in current.Items)
            if(windows.TryGetValue(item.Note.Id,out var window)&&window.IsVisible){window.Place();window.Evaluate(visibility.Current);}
        Changed?.Invoke();
        return FloatingNoteZoneStatus.Ready;
    }
    internal void Delete(FloatingNoteData note)
    {Document.Items.Remove(note);if(windows.Remove(note.Id,out var window))window.Close();RequestSave();ScheduleExpiry();UpdateObserver();Changed?.Invoke();}
    internal void Update(FloatingNoteData note,string text)
    {if(note.Text==text)return;note.Text=text;if(windows.TryGetValue(note.Id,out var window))window.UpdateText();RequestSave();Changed?.Invoke();}
    internal void Pin(FloatingNoteData note,bool value)
    {note.Pinned=value;RequestSave();Configure();Changed?.Invoke();}
    internal void Focus(FloatingNoteData note){if(note.ExpiredHidden){note.ExpiredHidden=false;RequestSave();Configure();Changed?.Invoke();}if(windows.TryGetValue(note.Id,out var window)&&window.IsVisible){window.Reveal();window.Activate();window.FocusEditor();}}
    internal void SetExpiry(FloatingNoteData note,TimeSpan? duration,bool delete)
    {
        if(!Document.Items.Contains(note))return;
        note.ExpiresAt=duration.HasValue?DateTimeOffset.UtcNow.Add(duration.Value):null;note.DeleteOnExpiry=delete;note.ExpiredHidden=false;
        RequestSave();Configure();ScheduleExpiry();Changed?.Invoke();
    }
    internal void ProcessExpiries(DateTimeOffset now)
    {
        if(disposed)return;bool changed=false;
        foreach(var note in Document.Items.Where(n=>n.ExpiresAt is {} due&&due<=now).ToArray())
        {
            var result=FloatingNoteExpiry.Apply(note,now);if(result==NoteExpiryResult.None)continue;changed=true;
            if(result==NoteExpiryResult.Delete){Document.Items.Remove(note);if(windows.Remove(note.Id,out var window))window.Close();}
            else if(windows.TryGetValue(note.Id,out var window))window.Hide();
        }
        if(changed){RequestSave();UpdateObserver();Changed?.Invoke();}ScheduleExpiry();
    }
    private void ScheduleExpiry()
    {
        expiry.Stop();if(disposed)return;
        var next=Document.Items.Where(n=>n.ExpiresAt.HasValue).Select(n=>n.ExpiresAt!.Value).Order().FirstOrDefault();
        if(next==default)return;expiry.Interval=TimeSpan.FromSeconds(Math.Clamp((next-DateTimeOffset.UtcNow).TotalSeconds,.1,60));expiry.Start();
    }
    internal void RequestSave(){save.Stop();save.Start();}
    private void SaveTick(object? sender,EventArgs args){save.Stop();try{store.Save("floating-notes",Document);}catch(Exception ex){store.Log(ex);}}
    private void DisplayChanged(object? sender,EventArgs args)=>app.Dispatcher.BeginInvoke(Configure);
    private void Configure()
    {
        if(disposed)return;
        foreach(var note in Document.Items)
        {
            if(!windows.TryGetValue(note.Id,out var window)){window=new(app,this,note);windows[note.Id]=window;}
            if(app.Settings.FloatingNoteEnabled&&!note.ExpiredHidden){window.Place();if(!window.IsVisible)window.Show();window.Evaluate(visibility.Current);}else window.Hide();
        }
        UpdateObserver();visibility.Request();
    }
    private void VisibilityChanged(VisibilitySnapshot snapshot)
    {foreach(var window in windows.Values)if(window.IsVisible)window.Evaluate(snapshot);UpdateObserver();}
    internal void Reevaluate(){VisibilityChanged(visibility.Current);}
    // Runs on the shared mouse thread: remember the latest place and leave the rest to the UI.
    private void Observe(int message,Native.Point position)
    {
        if(message!=0x200)return;
        Volatile.Write(ref pendingPointer,Pack(position));
        if(Interlocked.Exchange(ref pointerQueued,1)==0)app.Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(ProcessPointer));
    }
    // Both coordinates in one value, so the UI never reads half of an old position.
    internal static long Pack(Native.Point position)=>(long)position.X<<32|(uint)position.Y;
    internal static Point Unpack(long packed)=>new((int)(packed>>32),(int)packed);
    private void ProcessPointer()
    {
        Interlocked.Exchange(ref pointerQueued,0);if(disposed)return;
        try
        {
            bool changed=false;var pointer=Unpack(Volatile.Read(ref pendingPointer));
            foreach(var window in windows.Values)if(window.IsVisible)changed|=window.TrackPointer(pointer);
            if(changed)Reevaluate();
        }
        catch(Exception ex){store.Log(ex);}
    }
    private void UpdateObserver()
    {
        bool needed=!diagnostics&&!disposed&&windows.Values.Any(w=>w.IsVisible&&w.NeedsPointer);
        if(needed==observing)return;observing=needed;
        if(needed)OutsideClick.MouseInput.Shared.Add(Observe);else OutsideClick.MouseInput.Shared.Remove(Observe);
    }
    internal IReadOnlyList<FloatingNoteWindow> Windows=>windows.Values.ToArray();
    public void Dispose()
    {
        if(disposed)return;disposed=true;if(save.IsEnabled)SaveTick(null,EventArgs.Empty);save.Stop();expiry.Stop();
        UpdateObserver();
        visibility.Changed-=VisibilityChanged;app.SettingsChanged-=Configure;Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplayChanged;
        foreach(var window in windows.Values)window.Close();windows.Clear();
    }
}

internal sealed class FloatingNoteWindow:StableWindow
{
    private sealed class NoteFade:Animatable
    {
        internal static readonly DependencyProperty ValueProperty=DependencyProperty.Register("Value",typeof(double),typeof(NoteFade),new PropertyMetadata(1d));
        internal double Value {get=>(double)GetValue(ValueProperty);set=>SetValue(ValueProperty,value);}
        protected override Freezable CreateInstanceCore()=>new NoteFade();
    }
    internal static readonly Size NoteSize=new(280,210);
    private readonly App app;private readonly FloatingNotesService service;private readonly FloatingNoteData data;
    private readonly TextBox editor;private readonly SurfaceBorder surface;
    // The looks from WidgetLook.Notes show finished text with a bold first line; a click turns it into the editor.
    private readonly TextBlock display=new(){FontSize=14,TextWrapping=TextWrapping.Wrap,TextTrimming=TextTrimming.CharacterEllipsis,IsHitTestVisible=false};
    private readonly Grid header;private readonly TextBlock caption;private readonly Button close;private string look="";private readonly TranslateTransform translation=new();
    private readonly Grid body=new();private readonly Button pin;
    private readonly DispatcherTimer hideDelay;
    private HwndSource? source;private Rect rest=Rect.Empty;private DesktopScreen? screen;private IReadOnlyList<DesktopScreen>? dragScreens;
    private MonitoringPinHidePlan plan;private bool hidden,nearby,dragging,updating;private Point dragCursor,dragOrigin;
    private bool suppressHide;
    private readonly NoteFade fade=new();
    internal bool NeedsPointer=>app.Settings.FloatingNoteAutoHide&&!data.Pinned&&(hidden||nearby);
    internal Rect RestBounds=>rest;
    internal string NoteId=>data.Id;
    internal string Look=>look;
    internal double RevealOpacity=>surface.Opacity;
    internal void DiagnosticTuck(bool value)
    {if(!app.DiagnosticMode)throw new InvalidOperationException("Note fixtures require isolated diagnostics.");SetHidden(value);}
    internal FloatingNoteWindow(App app,FloatingNotesService service,FloatingNoteData data)
    {
        this.app=app;this.service=service;this.data=data;Title=Localization.Text("Floating note");Width=NoteSize.Width;Height=NoteSize.Height;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;Topmost=true;ShowActivated=false;
        var content=new Grid{Margin=new(14)};content.RowDefinitions.Add(new(){Height=GridLength.Auto});content.RowDefinitions.Add(new());
        header=new Grid{Margin=new(0,0,0,9),Focusable=true,Cursor=Cursors.SizeAll};header.ColumnDefinitions.Add(new());header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        caption=UI.Caption("Note",12,MayFinderAppearance.Muted);header.Children.Add(caption);
        pin=UI.CaptionButton("Keep note visible",()=>service.Pin(data,!data.Pinned));pin.Content=data.Pinned?"●":"○";pin.MinWidth=26;pin.MinHeight=24;pin.Padding=new(2);pin.Margin=new(0);Grid.SetColumn(pin,1);header.Children.Add(pin);
        close=UI.CaptionButton("Delete note",()=>service.Delete(data));close.Content=Icons.Create("x",11,MayFinderAppearance.Muted);close.MinWidth=26;close.MinHeight=24;close.Padding=new(2);close.Margin=new(0);Grid.SetColumn(close,2);header.Children.Add(close);
        header.MouseLeftButtonDown+=StartDrag;header.MouseMove+=MoveDrag;header.MouseLeftButtonUp+=EndDrag;header.LostMouseCapture+=(_,_)=>FinishDrag();header.PreviewKeyDown+=MoveKey;
        Panel.SetZIndex(header,1);content.Children.Add(header);
        editor=UI.Input("Note text",data.Text);editor.AcceptsReturn=true;editor.TextWrapping=TextWrapping.Wrap;editor.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;editor.BorderThickness=new(0);editor.Background=Brushes.Transparent;editor.Foreground=MayFinderAppearance.Ink;editor.FontSize=14;editor.Padding=new(0);editor.Margin=new(0);editor.TextChanged+=(_,_)=>{if(!updating)service.Update(data,editor.Text);ShowText();};content.Children.Add(editor);content.Children.Add(display);
        editor.IsKeyboardFocusWithinChanged+=(_,_)=>ShowText();
        surface=(SurfaceBorder)MayFinderAppearance.Card(content,18);surface.RenderTransform=translation;surface.HorizontalAlignment=HorizontalAlignment.Left;surface.VerticalAlignment=VerticalAlignment.Top;body.Children.Add(surface);Content=body;
        MayFinderGlass.Attach(this,18,Contour);
        translation.Changed+=(_,_)=>MayFinderGlass.Shape(this);fade.Changed+=(_,_)=>{surface.Opacity=fade.Value;MayFinderGlass.Opacity(this,fade.Value);MayFinderGlass.Shape(this);};
        hideDelay=new(DispatcherPriority.Background,Dispatcher){Interval=TimeSpan.FromMilliseconds(650)};hideDelay.Tick+=(_,_)=>{hideDelay.Stop();suppressHide=false;service.Reevaluate();};
        MouseEnter+=(_,_)=>{nearby=true;Reveal();ShowText();};MouseLeave+=(_,_)=>{nearby=false;service.Reevaluate();ShowText();};GotKeyboardFocus+=(_,_)=>Reveal();LostKeyboardFocus+=(_,_)=>Dispatcher.BeginInvoke(()=>service.Reevaluate());
        SourceInitialized+=(_,_)=>{var handle=new WindowInteropHelper(this).Handle;Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)|0x80);source=HwndSource.FromHwnd(handle);source?.AddHook(Message);};
        Closed+=(_,_)=>{hideDelay.Stop();source?.RemoveHook(Message);VisibilityTransition.Cancel(fade,NoteFade.ValueProperty);VisibilityTransition.Cancel(translation,TranslateTransform.XProperty);VisibilityTransition.Cancel(translation,TranslateTransform.YProperty);};
    }
    private Geometry Contour()=>surface.Opacity<=.00001?Geometry.Empty:new RectangleGeometry(new Rect(surface.Margin.Left+translation.X,surface.Margin.Top+translation.Y,surface.Width,surface.Height),18,18);
    private IntPtr Message(IntPtr hwnd,int message,IntPtr wparam,IntPtr lparam,ref bool handled)
    {if(message==0x84&&hidden&&plan.Mode==MonitoringPinHideMode.Fade){handled=true;return new IntPtr(-1);}return IntPtr.Zero;}
    internal void Place()
    {
        var screens=dragScreens??WorkspaceService.Screens();var previousScreen=screen;screen=WorkspaceLayout.Target(data.Position?.Monitor??"",screens);
        // While dragging on the same display, the glass/appearance are already applied; only geometry changes.
        bool moving=dragging&&previousScreen!=null&&previousScreen.Id==screen.Id;
        data.Position??=new();rest=MayFinderMonitoringPlacement.Restore(screen.Work,screen.Scale,NoteSize,data.Position);
        if(rest.IsEmpty)return;surface.Width=rest.Width/screen.Scale;surface.Height=rest.Height/screen.Scale;
        plan=MayFinderMonitoringHide.Plan(screen.Bounds,rest,screen.Scale,new(surface.Width,surface.Height));
        var presentation=MayFinderMonitoringHide.Presentation(rest,screen.Bounds,screen.Scale,plan);
        surface.Margin=new((rest.X-presentation.X)/screen.Scale,(rest.Y-presentation.Y)/screen.Scale,0,0);
        Width=presentation.Width/screen.Scale;Height=presentation.Height/screen.Scale;
        var handle=new WindowInteropHelper(this).EnsureHandle();Native.SetWindowPos(handle,new IntPtr(-1),(int)Math.Round(presentation.X),(int)Math.Round(presentation.Y),(int)Math.Round(presentation.Width),(int)Math.Round(presentation.Height),0x10);
        pin.Content=PinMark();if(!moving){ApplyLook();MayFinderGlass.Apply(this);}MayFinderGlass.Shape(this);KeepPanelsAbove();
    }
    internal void UpdateText()
    {if(editor.Text==data.Text)return;updating=true;int caret=editor.CaretIndex;editor.Text=data.Text;editor.CaretIndex=Math.Min(caret,editor.Text.Length);updating=false;ShowText();}
    private object PinMark()
    {
        string mark=data.Pinned?"●":"○";if(app.Settings.NoteLook=="Classic")return mark;
        // The button style keeps its own letters light, so a dark mark on a colored sheet carries its ink itself.
        var text=UI.Text(mark,12,WidgetLook.NoteInk(app.Settings.NoteLook));text.Margin=new(0);return text;
    }
    private bool OwnLook=>look!="Classic";
    private void ApplyLook()
    {
        look=app.Settings.NoteLook;bool own=OwnLook;
        Grid.SetRow(editor,own?0:1);Grid.SetRow(display,0);Grid.SetRowSpan(editor,own?2:1);Grid.SetRowSpan(display,2);
        header.VerticalAlignment=own?VerticalAlignment.Top:VerticalAlignment.Stretch;caption.Visibility=own?Visibility.Hidden:Visibility.Visible;
        MayFinderGlass.Style(this,own?WidgetLook.Backdrop(WidgetLook.NoteBackground(look)):null);
        if(!own)
        {
            WidgetLook.PaintTheme(surface,18);editor.Opacity=1;display.Visibility=Visibility.Collapsed;pin.Opacity=close.Opacity=1;header.Background=null;
            editor.CaretBrush=null;editor.ClearValue(Control.FontFamilyProperty);editor.ClearValue(Control.VerticalContentAlignmentProperty);MayFinderAppearance.Apply(body);return;
        }
        WidgetLook.Paint(surface,WidgetLook.NoteBackground(look));
        var ink=WidgetLook.NoteInk(look);editor.Foreground=editor.CaretBrush=ink;editor.Background=Brushes.Transparent;
        // The text keeps its place and letters when a click turns it into the editor.
        editor.FontFamily=IslandMockupStyle.Font;editor.VerticalContentAlignment=VerticalAlignment.Top;
        foreach(var button in new[]{pin,close}){button.Foreground=ink;button.Background=button.BorderBrush=Brushes.Transparent;}
        close.Content=Icons.Create("x",11,ink);display.Effect=WidgetLook.Halo(WidgetLook.NoteBackground(look));
        ShowText();
    }
    private void ShowText()
    {
        if(look.Length==0||!OwnLook)return;
        bool editing=editor.IsKeyboardFocusWithin,controls=IsMouseOver||editing||header.IsKeyboardFocusWithin;
        editor.Opacity=editing?1:0;display.Visibility=editing?Visibility.Collapsed:Visibility.Visible;
        close.Opacity=controls?1:0;pin.Opacity=controls||data.Pinned?1:0;
        // The top line moves the note until the text is being edited; then it belongs to the text.
        header.Background=editing?null:Brushes.Transparent;
        if(!editing)WidgetLook.NoteText(display,data.Text.Length>0?data.Text:Localization.Text("Note"),look);
    }
    internal void FocusEditor()=>editor.Focus();
    internal bool TrackPointer(Point point)
    {
        Rect wake=plan.Mode==MonitoringPinHideMode.Fade?rest:MayFinderMonitoringHide.Presentation(rest,screen!.Bounds,screen.Scale,plan);
        bool value=wake.Contains(point);if(value==nearby)return false;nearby=value;return true;
    }
    internal void Evaluate(VisibilitySnapshot snapshot)
    {
        if(screen==null||!app.Settings.FloatingNoteEnabled)return;
        bool cover=snapshot.Covers(screen.Device,screen.Bounds,screen.Work,app.Settings.HideFullscreen,app.Settings.HideMaximized);
        bool engaged=snapshot.FullscreenRevealed&&snapshot.Monitor==screen.Device||IsMouseOver||nearby||IsKeyboardFocusWithin||dragging||data.Pinned||suppressHide;
        bool tuck=!engaged&&(cover||app.Settings.FloatingNoteAutoHide);
        SetHidden(tuck);KeepPanelsAbove();
    }
    internal void Reveal(){suppressHide=true;hideDelay.Stop();hideDelay.Start();SetHidden(false);}
    private void SetHidden(bool value)
    {
        if(hidden==value)return;hidden=value;
        var offset=value?plan.Offset:new Vector();double opacity=value&&plan.Mode==MonitoringPinHideMode.Fade?0:1;
        // The native window stays note-sized. Transparent regions never become
        // fullscreen interception windows; the pointer hook only observes rest bounds.
        VisibilityTransition.Go(translation,TranslateTransform.XProperty,offset.X,app.Settings,()=>MayFinderGlass.Shape(this));
        VisibilityTransition.Go(translation,TranslateTransform.YProperty,offset.Y,app.Settings,()=>MayFinderGlass.Shape(this));
        VisibilityTransition.Go(fade,NoteFade.ValueProperty,opacity,app.Settings,()=>{MayFinderGlass.Opacity(this,opacity);MayFinderGlass.Shape(this);});
        var handle=new WindowInteropHelper(this).Handle;int style=Native.GetWindowLong(handle,-20);
        Native.SetWindowLong(handle,-20,value&&plan.Mode==MonitoringPinHideMode.Fade?style|0x20:style&~0x20);
        MayFinderGlass.Opacity(this,opacity);MayFinderGlass.Shape(this);
    }
    private void KeepPanelsAbove()
    {
        // Every visible MayBi editor/panel remains above notes, including when
        // a note is focused. Own app surfaces are checked only on event turns.
        foreach(Window window in app.Windows)
        {
            if(window is FloatingNoteWindow||!window.IsVisible)continue;
            var hwnd=new WindowInteropHelper(window).Handle;if(hwnd==IntPtr.Zero||!Native.GetWindowRect(hwnd,out var r))continue;
            if(rest.IntersectsWith(new Rect(r.Left,r.Top,Math.Max(0,r.Right-r.Left),Math.Max(0,r.Bottom-r.Top))))Native.SetWindowPos(new WindowInteropHelper(this).Handle,hwnd,0,0,0,0,0x13);
        }
    }
    private void StartDrag(object sender,MouseButtonEventArgs args)
    {
        if(args.OriginalSource is DependencyObject origin&&(origin==pin||IsButton(origin)))return;
        if(!Native.GetCursorPos(out var cursor))return;dragging=true;dragScreens=WorkspaceService.Screens();dragCursor=new(cursor.X,cursor.Y);dragOrigin=rest.TopLeft;
        ((UIElement)sender).CaptureMouse();((UIElement)sender).Focus();Reveal();args.Handled=true;
    }
    private static bool IsButton(DependencyObject origin)
    {for(DependencyObject? node=origin;node!=null;node=VisualTreeHelper.GetParent(node))if(node is Button)return true;return false;}
    private void MoveDrag(object sender,MouseEventArgs args)
    {if(!dragging||!Native.GetCursorPos(out var cursor))return;MoveTo(new(dragOrigin.X+cursor.X-dragCursor.X,dragOrigin.Y+cursor.Y-dragCursor.Y));}
    private void EndDrag(object sender,MouseButtonEventArgs args)
    {
        if(!dragging)return;bool moved=(rest.TopLeft-dragOrigin).Length>3;FinishDrag();((UIElement)sender).ReleaseMouseCapture();args.Handled=true;
        if(!moved&&OwnLook)FocusEditor();
    }
    private void FinishDrag(){if(!dragging)return;dragging=false;dragScreens=null;Place();service.RequestSave();service.Reevaluate();}
    private void MoveKey(object sender,KeyEventArgs args)
    {
        int step=app.Settings.FloatingNoteSnapToGrid?app.Settings.MayFinderMonitoringGridSize:1;
        Vector delta=args.Key switch{Key.Left=>new(-step,0),Key.Right=>new(step,0),Key.Up=>new(0,-step),Key.Down=>new(0,step),_=>new()};
        if(delta.Length==0)return;MoveTo(rest.TopLeft+delta*(screen?.Scale??1));service.RequestSave();args.Handled=true;
    }
    private void MoveTo(Point point)
    {
        var screens=dragScreens??WorkspaceService.Screens();var target=screens.OrderBy(s=>Distance(s.Bounds,point+new Vector(NoteSize.Width*s.Scale/2,NoteSize.Height*s.Scale/2))).First();
        var rect=MayFinderMonitoringPlacement.ClampAndSnap(target.Work,target.Scale,NoteSize,point,app.Settings.FloatingNoteSnapToGrid,app.Settings.MayFinderMonitoringGridSize);
        data.Position=MayFinderMonitoringPlacement.Save(target.Id,target.Work,rect);Place();
    }
    private static double Distance(Rect rect,Point point)=>Math.Pow(Math.Max(rect.Left-point.X,Math.Max(0,point.X-rect.Right)),2)+Math.Pow(Math.Max(rect.Top-point.Y,Math.Max(0,point.Y-rect.Bottom)),2);
}

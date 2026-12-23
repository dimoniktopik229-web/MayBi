using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace MayBi;

internal sealed partial class MayFinderEdgeMonitoring
{
    private Pin? dragPin;private Point dragStartPoint;private Vector dragOffset;private MayFinderFloatingPin? dragGhost;
    private Rect dragCandidate=Rect.Empty;private Forms.Screen? dragScreen;
    private Point? diagnosticPointer;private bool diagnosticInput;
    private Point? Pointer()=>diagnostics&&diagnosticPointer.HasValue?diagnosticPointer:Native.GetCursorPos(out var point)?new Point(point.X,point.Y):null;
    private void AttachDrag(Pin pin)
    {
        pin.Button.PreviewMouseLeftButtonDown+=(_,_)=>
        {
            if(!MayFinderMonitoringPlacement.MoveEnabled(app.Settings,pin.Id)||Pointer() is not Point pointer)return;
            BeginDrag(pin,pointer);
        };
        pin.Button.PreviewMouseMove+=(_,e)=>
        {
            if(dragPin!=pin||e.LeftButton!=MouseButtonState.Pressed&&!(diagnostics&&diagnosticInput)||Pointer() is not Point pointer)return;
            ContinueDrag(pointer);if(dragGhost!=null)e.Handled=true;
        };
        pin.Button.PreviewMouseLeftButtonUp+=(_,e)=>
        {
            if(dragPin!=pin)return;bool moved=dragGhost!=null;
            FinishDrag(true);if(moved)e.Handled=true;
        };
        pin.Button.LostMouseCapture+=(_,_)=>{if(dragPin==pin&&dragGhost!=null)CancelDrag();};
        pin.Button.PreviewKeyDown+=(_,e)=>
        {
            if(e.Key==Key.Escape&&dragPin!=null){CancelDrag();e.Handled=true;return;}
            if(!MayFinderMonitoringPlacement.MoveEnabled(app.Settings,pin.Id)||e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down))return;
            var current=MayFinderWindow.ScreenBounds(pin.Wrapper);if(current.IsEmpty)return;
            var screen=Forms.Screen.FromPoint(new((int)(current.X+current.Width/2),(int)(current.Y+current.Height/2)));double scale=Native.Scale(screen);
            bool snap=MayFinderMonitoringPlacement.SnapToGrid(app.Settings,pin.Id);double step=(snap?app.Settings.MayFinderMonitoringGridSize:1)*scale;
            var moved=new Point(current.X+(e.Key==Key.Left?-step:e.Key==Key.Right?step:0),current.Y+(e.Key==Key.Up?-step:e.Key==Key.Down?step:0));
            var target=MayFinderMonitoringPlacement.ClampAndSnap(Work(screen),scale,PinSize(pin.Id),moved,snap,app.Settings.MayFinderMonitoringGridSize);
            StorePosition(pin,screen,target);e.Handled=true;
        };
    }
    private void BeginDrag(Pin pin,Point pointer)
    {
        CancelDrag();var bounds=MayFinderWindow.ScreenBounds(pin.Wrapper);if(bounds.IsEmpty)return;
        dragPin=pin;dragStartPoint=pointer;dragOffset=pointer-bounds.TopLeft;dragCandidate=bounds;pin.SuppressClick=false;
    }
    private void ContinueDrag(Point pointer)
    {
        if(dragPin==null)return;
        var screen=Forms.Screen.FromPoint(new((int)pointer.X,(int)pointer.Y));double scale=Native.Scale(screen);
        if(dragGhost==null)
        {
            if((pointer-dragStartPoint).Length<Math.Max(SystemParameters.MinimumHorizontalDragDistance,SystemParameters.MinimumVerticalDragDistance)*scale)return;
            dragPin.SuppressClick=true;Mouse.Capture(dragPin.Button,CaptureMode.Element);
            var option=(dragPin.Id,dragPin.Demand,MayFinderDrivePins.FromPanel("widget-"+dragPin.Id) is string drive?MayFinderDrivePins.Caption(drive):Options.First(item=>item.Id==dragPin.Id).Label);
            var preview=CreatePin(option,new Rect(new Point(),PinSize(dragPin.Id)));
            if(preview.Fill!=null&&dragPin.Fill!=null)preview.Fill.Height=dragPin.Fill.Height;
            if(preview.Caption!=null&&dragPin.Caption!=null)preview.Caption.Text=dragPin.Caption.Text;
            if(preview.Upload!=null&&dragPin.Upload!=null)preview.Upload.Text=dragPin.Upload.Text;
            if(preview.Download!=null&&dragPin.Download!=null)preview.Download.Text=dragPin.Download.Text;
            var previewContour=new RectangleGeometry(new Rect(new Point(),PinSize(preview.Id)),12,12);previewContour.Freeze();
            dragGhost=new(preview.Wrapper,()=>previewContour){Opacity=.85};
            if(preview.SplitMaterial)MayFinderGlass.SetMaterialContour(dragGhost,Geometry.Empty);
            dragPin.Wrapper.Opacity=.35;
        }
        dragScreen=screen;
        dragCandidate=MayFinderMonitoringPlacement.ClampAndSnap(Work(screen),scale,PinSize(dragPin.Id),pointer-dragOffset,MayFinderMonitoringPlacement.SnapToGrid(app.Settings,dragPin.Id),app.Settings.MayFinderMonitoringGridSize);
        dragGhost.Place(dragCandidate,PinSize(dragPin.Id));
    }
    private void FinishDrag(bool save)
    {
        var pin=dragPin;var screen=dragScreen;var target=dragCandidate;bool moved=dragGhost!=null;
        dragPin=null;dragScreen=null;dragCandidate=Rect.Empty;dragGhost?.Close();dragGhost=null;
        if(pin!=null){pin.Wrapper.Opacity=1;if(Mouse.Captured==pin.Button)pin.Button.ReleaseMouseCapture();}
        if(save&&moved&&pin!=null&&screen!=null&&!target.IsEmpty)
        {
            var occupied=pins.Where(other=>other!=pin&&other.Wrapper.IsVisible).Select(other=>MayFinderWindow.ScreenBounds(other.Wrapper));
            target=MayFinderMonitoringPlacement.AvoidOverlap(target,Work(screen),Native.Scale(screen),MayFinderMonitoringPlacement.SnapToGrid(app.Settings,pin.Id),app.Settings.MayFinderMonitoringGridSize,occupied);
            StorePosition(pin,screen,target);
        }
        else if(pin?.PendingRestore==true)RestoreRailPin(pin,pin.HideGeneration);
    }
    private void StorePosition(Pin pin,Forms.Screen screen,Rect target)
    {
        app.Settings.MayFinderMonitoringPositions[pin.Id]=MayFinderMonitoringPlacement.Save(screen.DeviceName,Work(screen),target);app.ChangeSettings();
    }
    private void CancelDrag()=>FinishDrag(false);

    // Exercises the same threshold, preview and save pipeline without injecting
    // real mouse input or touching any native disk/performance provider.
    internal bool DiagnosticDrag(string id,Vector delta)
    {
        if(!diagnostics||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Drag fixtures require isolated diagnostics.");
        var pin=pins.Single(pin=>pin.Id==id);var bounds=MayFinderWindow.ScreenBounds(pin.Wrapper);if(bounds.IsEmpty)return false;
        var point=new Point(bounds.X+12,bounds.Y+12);diagnosticInput=true;diagnosticPointer=point;
        try
        {
            pin.Button.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){RoutedEvent=System.Windows.UIElement.PreviewMouseLeftButtonDownEvent});
            diagnosticPointer=point+delta;
            pin.Button.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,Environment.TickCount){RoutedEvent=Mouse.PreviewMouseMoveEvent});
            bool preview=dragGhost?.IsVisible==true;
            pin.Button.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){RoutedEvent=System.Windows.UIElement.PreviewMouseLeftButtonUpEvent});
            return preview&&app.Settings.MayFinderMonitoringPositions.ContainsKey(id);
        }
        finally{diagnosticInput=false;diagnosticPointer=null;CancelDrag();}
    }
}

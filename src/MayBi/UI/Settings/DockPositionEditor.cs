using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
namespace MayBi;

// A retained screen map; redraws only on a geometry change or a user gesture.
internal sealed class DockPositionEditor : UserControl
{
    private readonly Settings settings;
    private readonly Action save;
    private readonly Canvas map=new(){Height=168,Background=UI.Brush("#730B121E"),ClipToBounds=true};
    private const double MarkerWidth=132,MarkerHeight=22;
    private readonly TextBlock coordinates=UI.Text(Localization.Text(""),11,UI.Muted);
    private readonly Slider horizontal=new(){Minimum=0,Maximum=100,TickFrequency=.1,IsSnapToTickEnabled=true},vertical=new();
    private readonly TextBlock magnet=UI.Text(Localization.Text("The island snaps near the center"),11);
    private bool syncing,dragging;
    internal DockPositionEditor(App app,Action save,Settings settings)
    {
        this.settings=settings;this.save=save;var p=new StackPanel();
        // The exact numbers have rows of their own on the page; the map only says where the island is.
        coordinates.Foreground=magnet.Foreground=UI.Brush("#E6FFFFFF");coordinates.Margin=magnet.Margin=new(14,0,14,10);
        coordinates.VerticalAlignment=magnet.VerticalAlignment=VerticalAlignment.Bottom;magnet.HorizontalAlignment=HorizontalAlignment.Right;
        coordinates.IsHitTestVisible=magnet.IsHitTestVisible=false;
        p.Children.Add(new Border{Child=new Grid{Children={map,coordinates,magnet}},CornerRadius=new(14),BorderBrush=SettingsTheme.Line,BorderThickness=new(1),
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill,Opacity=.55},ClipToBounds=true,Margin=new(0,0,0,4)});
        // A double click puts the island back in the middle.
        map.PreviewMouseLeftButtonDown+=(_,e)=>{if(e.ClickCount!=2)return;settings.Horizontal=50;settings.DockVertical=50;Changed();e.Handled=true;};
        horizontal.ValueChanged+=(_,_)=>{if(syncing)return;settings.Horizontal=horizontal.Value;Changed();};
        vertical.ValueChanged+=(_,_)=>{if(syncing)return;if(settings.DockEdge is "Left" or "Right")settings.DockVertical=vertical.Value;else if(settings.DockEdge=="Bottom")settings.DockInset=vertical.Value;else settings.Top=vertical.Value;Changed();};
        map.SizeChanged+=(_,_)=>Draw();map.MouseLeftButtonDown+=(_,e)=>{dragging=true;map.CaptureMouse();Drag(e.GetPosition(map));e.Handled=true;};map.MouseMove+=(_,e)=>{if(dragging && e.LeftButton==MouseButtonState.Pressed)Drag(e.GetPosition(map));};map.MouseLeftButtonUp+=(_,_)=>{dragging=false;map.ReleaseMouseCapture();};map.LostMouseCapture+=(_,_)=>dragging=false;
        map.Cursor=Cursors.SizeAll;map.ToolTip=Localization.Text("Drag the dock marker. Center guides snap within 1%. Values are Windows layout pixels (DIPs).");
        Content=p;Loaded+=(_,_)=>{app.SettingsChanged+=Sync;Sync();};Unloaded+=(_,_)=>app.SettingsChanged-=Sync;Sync();
        IsVisibleChanged+=(_,_)=>{if(IsVisible)Sync();};
    }
    private void Changed(){Sync();save();}
    private void Sync()
    {
        syncing=true;var s=settings;var screen=Native.ChooseScreen(s);double scale=Native.Scale(screen),height=screen.WorkingArea.Height/scale;
        horizontal.Value=s.Horizontal;
        bool side=s.DockEdge is "Left" or "Right",bottom=s.DockEdge=="Bottom";vertical.Minimum=0;vertical.Maximum=side?100:bottom?200:Math.Min(3000,Math.Max(0,height-s.Height));vertical.TickFrequency=side?.1:1;vertical.IsSnapToTickEnabled=true;vertical.Value=side?s.DockVertical:bottom?s.DockInset:s.Top;
        vertical.IsEnabled=!(s.Preset=="Mac" && s.DockEdge=="Top");
        double left=(screen.WorkingArea.Width/scale-s.Width)*s.Horizontal/100,top=side?(height-s.Height)*s.DockVertical/100:bottom?height-s.Height-s.DockInset:s.Top;
        if(side)left=s.DockEdge=="Left"?s.DockInset:screen.WorkingArea.Width/scale-s.Width-s.DockInset;
        coordinates.Text=Localization.Format("Left {0:0} px, top {1:0} px", left, top);syncing=false;Draw();
    }
    private void Drag(Point point)
    {
        var s=settings;var size=Marker();
        double px=Math.Clamp((point.X-size.Width/2)/Math.Max(1,map.ActualWidth-size.Width)*100,0,100),py=Math.Clamp((point.Y-size.Height/2)/Math.Max(1,map.ActualHeight-size.Height)*100,0,100);
        if(Math.Abs(px-50)<1)px=50;if(Math.Abs(py-50)<1)py=50;
        if(s.DockEdge is "Left" or "Right")s.DockVertical=py;else s.Horizontal=px;
        if(s.DockEdge=="Floating" || s.DockEdge=="Top" && s.Preset!="Mac")s.Top=Math.Round(py/100*vertical.Maximum);
        Changed();
    }
    private Size Marker()=>settings.DockEdge is "Left" or "Right"?new(MarkerHeight,MarkerWidth*.62):new(MarkerWidth,MarkerHeight);
    private void Draw()
    {
        if(map.ActualWidth<=MarkerWidth)return;map.Children.Clear();double w=map.ActualWidth,h=map.Height;var s=settings;
        void Line(double a,double b,double c,double d,bool middle=false)=>map.Children.Add(new Line{X1=a,Y1=b,X2=c,Y2=d,Stroke=middle?SettingsTheme.NeutralAccent:UI.Brush("#30FFFFFF"),StrokeThickness=middle?1.4:1,StrokeDashArray=middle?new DoubleCollection{4,3}:null,IsHitTestVisible=false});
        Line(w/4,0,w/4,h);Line(w*3/4,0,w*3/4,h);Line(0,h/2,w,h/2);Line(w/2,0,w/2,h,true);
        double dx=s.Horizontal/100,dy=s.DockEdge=="Bottom"?1:s.DockEdge is "Left" or "Right"?s.DockVertical/100:s.DockEdge=="Floating" || s.Preset!="Mac"?s.Top/Math.Max(1,vertical.Maximum):0;
        if(s.DockEdge=="Left")dx=0;if(s.DockEdge=="Right")dx=1;
        // The island keeps its own shape: poured out of the frame at the top, a capsule anywhere else.
        var size=Marker();bool drop=s.DockEdge=="Top"&&s.Preset=="Mac";
        Geometry shape=drop?IslandGeometry.Create(size.Width,size.Height,9,true):new RectangleGeometry(new Rect(size),11,11);
        var marker=new Path{Data=shape,Fill=UI.Brush("#0B0C0F"),Stroke=SettingsTheme.NeutralAccent,StrokeThickness=1.6,IsHitTestVisible=false};
        Canvas.SetLeft(marker,dx*(w-size.Width));Canvas.SetTop(marker,drop?-1:dy*(h-size.Height));map.Children.Add(marker);
    }
}

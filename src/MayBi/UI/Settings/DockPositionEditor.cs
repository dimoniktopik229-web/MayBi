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
    private readonly Canvas map=new(){Height=168,Background=Brushes.Transparent,ClipToBounds=true};
    private readonly TextBlock coordinates=UI.Text(Localization.Text(""),11,UI.Muted),alignment=UI.Text(Localization.Text(""),11);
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
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill,Opacity=.55},Margin=new(0,0,0,10)});
        var info=new DockPanel();var center=UI.CaptionButton("Center",()=>{settings.Horizontal=50;settings.DockVertical=50;Changed();});center.FontSize=11;center.Padding=new(12,5,12,5);DockPanel.SetDock(center,Dock.Right);info.Children.Add(center);info.Children.Add(alignment);p.Children.Add(info);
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
        double off=side?s.DockVertical-50:s.Horizontal-50;alignment.Text=Math.Abs(off)<.05?Localization.Text("Centered on this screen"):Localization.Format("{0:0.#}% {1} center", Math.Abs(off), (side?(off<0?"above":"below"):(off<0?"left of":"right of")));alignment.Foreground=Math.Abs(off)<.05?UI.Brush("#A4CEC0"):UI.Muted;
        coordinates.Text=Localization.Format("Left {0:0} px, top {1:0} px", left, top);syncing=false;Draw();
    }
    private void Drag(Point point)
    {
        double w=Math.Max(1,map.ActualWidth-32),h=map.ActualHeight-24;var s=settings;double px=Math.Clamp((point.X-45)/Math.Max(1,w-58)*100,0,100),py=Math.Clamp((point.Y-19.5)/Math.Max(1,h-15)*100,0,100);
        if(Math.Abs(px-50)<1)px=50;if(Math.Abs(py-50)<1)py=50;
        if(s.DockEdge is "Left" or "Right")s.DockVertical=py;else s.Horizontal=px;
        if(s.DockEdge=="Floating" || s.DockEdge=="Top" && s.Preset!="Mac")s.Top=Math.Round(py/100*vertical.Maximum);
        Changed();
    }
    private void Draw()
    {
        if(map.ActualWidth<=32)return;map.Children.Clear();double w=map.ActualWidth-32,h=map.Height-24;var s=settings;
        void Line(double a,double b,double c,double d){map.Children.Add(new Line{X1=a,Y1=b,X2=c,Y2=d,Stroke=a==c?SettingsTheme.NeutralAccent:UI.Brush("#40FFFFFF"),StrokeThickness=.7,StrokeDashArray=new DoubleCollection{3,4},IsHitTestVisible=false});}
        Line(16+w/2,8,16+w/2,h+16);Line(12,12+h/2,w+20,12+h/2);
        double dx=s.Horizontal/100,dy=s.DockEdge=="Bottom"?1:s.DockEdge is "Left" or "Right"?s.DockVertical/100:s.DockEdge=="Floating" || s.Preset!="Mac"?s.Top/Math.Max(1,vertical.Maximum):0;
        if(s.DockEdge=="Left")dx=0;if(s.DockEdge=="Right")dx=1;
        var marker=new Border{Width=58,Height=15,CornerRadius=new(6),Background=Brushes.Black,BorderBrush=SettingsTheme.NeutralAccent,BorderThickness=new(1.5),IsHitTestVisible=false};Canvas.SetLeft(marker,16+dx*(w-58));Canvas.SetTop(marker,12+dy*(h-15));map.Children.Add(marker);
    }
}

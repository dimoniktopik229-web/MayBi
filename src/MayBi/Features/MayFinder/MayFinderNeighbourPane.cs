using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

internal sealed class MayFinderNeighbourPane:IDisposable
{
    private static readonly HashSet<MayFinderNeighbourPane> active=new();
    private readonly StableWindow window=new(){Title="MayFinder connection",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,Topmost=true,SizeToContent=SizeToContent.WidthAndHeight};
    private readonly FrameworkElement anchor,surface;
    private readonly Window? parent;
    private Rect source=Rect.Empty;
    private bool disposed,positioning;
    internal bool IsClosed=>disposed;
    internal Window Window=>window;
    internal event Action? Closed;
    internal static bool OwnsActiveWindow{get{foreach(var pane in active)if(pane.window.IsActive)return true;return false;}}
    internal static bool ContainsScreenPoint(Point point)
    {
        foreach(var pane in active)if(pane.window.IsVisible&&Native.GetWindowRect(new WindowInteropHelper(pane.window).Handle,out var r)&&point.X>=r.Left&&point.X<r.Right&&point.Y>=r.Top&&point.Y<r.Bottom)return true;return false;
    }
    internal MayFinderNeighbourPane(FrameworkElement anchor,string caption,FrameworkElement content)
    {
        this.anchor=anchor;parent=Window.GetWindow(anchor);MayFinderGlass.Attach(window,18,Contour);
        var body=new StackPanel{Width=258,Margin=new(12)};var header=new Grid{Margin=new(0,0,0,10)};header.ColumnDefinitions.Add(new(){Width=new GridLength(26)});header.ColumnDefinitions.Add(new());
        var back=UI.CaptionButton("Back",Dispose);back.Width=24;back.Height=24;back.MinHeight=0;back.Padding=new(6);back.Margin=new(0);back.Background=Brushes.Transparent;back.Content=Icons.Create("back",13,MayFinderAppearance.Ink);header.Children.Add(back);
        var title=UI.Text(caption,13,MayFinderAppearance.Ink);title.FontWeight=FontWeights.SemiBold;title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;Grid.SetColumn(title,1);header.Children.Add(title);body.Children.Add(header);body.Children.Add(content);surface=MayFinderAppearance.Card(body,18);window.Content=surface;MayFinderAppearance.Apply(body);
        window.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape){Dispose();e.Handled=true;}};
        window.SizeChanged+=Moved;if(parent!=null){parent.LocationChanged+=Moved;parent.SizeChanged+=Moved;}
        active.Add(this);MayFinderPopupMotion.Prepare(surface);window.Show();Place();MayFinderPopupMotion.Open(surface,new Point(0,.15),()=>MayFinderGlass.QueueShape(window));
    }
    private void Moved(object? sender,EventArgs args)=>Place();
    private void Place()
    {
        if(disposed||positioning)return;positioning=true;try{var current=MayFinderWindow.ScreenBounds(anchor);if(!current.IsEmpty)source=current;if(source.IsEmpty)return;
        var screen=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)(source.X+source.Width/2),(int)(source.Y+source.Height/2)));double scale=Native.Scale(screen);var area=screen.WorkingArea;
        var owner=parent==null?source:MayFinderWindow.ScreenBounds(parent);if(owner.IsEmpty)owner=source;
        static Rect Dips(Rect value,double dpi)=>new(value.X/dpi,value.Y/dpi,value.Width/dpi,value.Height/dpi);
        window.UpdateLayout();var placement=MayFinderPopupPlacement.Place(Dips(source,scale),Dips(owner,scale),new Rect(area.Left/scale+8,area.Top/scale+8,area.Width/scale-16,area.Height/scale-16),new Size(window.ActualWidth,window.ActualHeight),true);
        Native.SetWindowPos(new WindowInteropHelper(window).Handle,IntPtr.Zero,(int)Math.Round(placement.Left*scale),(int)Math.Round(placement.Top*scale),0,0,0x15);
        }finally{positioning=false;}
    }
    private Geometry Contour()
    {
        var rect=new Rect(0,0,Math.Max(1,window.ActualWidth),Math.Max(1,window.ActualHeight));double radius=18;
        if(surface?.RenderTransform is TransformGroup group&&group.Children[0] is ScaleTransform scale&&group.Children[1] is TranslateTransform move){rect=new Rect(rect.Width*surface.RenderTransformOrigin.X*(1-scale.ScaleX),rect.Height*surface.RenderTransformOrigin.Y*(1-scale.ScaleY)+move.Y,Math.Max(1,rect.Width*scale.ScaleX),Math.Max(1,rect.Height*scale.ScaleY));radius*=Math.Min(scale.ScaleX,scale.ScaleY);}return new RectangleGeometry(rect,radius,radius);
    }
    public void Dispose()
    {
        if(disposed)return;disposed=true;Closed?.Invoke();active.Remove(this);if(parent!=null){parent.LocationChanged-=Moved;parent.SizeChanged-=Moved;}window.SizeChanged-=Moved;MayFinderPopupMotion.Close(surface,window.Close);
    }
}

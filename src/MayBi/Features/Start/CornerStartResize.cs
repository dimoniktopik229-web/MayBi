using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace MayBi;

// The open Start is resized by its two free edges and the free corner; the sides
// against the screen corner stay where they are.
internal sealed partial class CornerStartWindow
{
    private Thumb? sideGrip,edgeGrip,cornerGrip;
    private System.Drawing.Point resizeFrom;
    private Size resizeSize;
    private bool resizing;

    private void EnsureResizeGrips()
    {
        if(sideGrip!=null)return;
        sideGrip=Grip("Resize Start width",1,0);edgeGrip=Grip("Resize Start height",0,1);cornerGrip=Grip("Resize Start",1,1);
    }

    private Thumb Grip(string name,int horizontal,int vertical)
    {
        var surface=new FrameworkElementFactory(typeof(Border));surface.SetValue(Border.BackgroundProperty,Brushes.Transparent);
        if(horizontal==1&&vertical==1)
        {
            // A faint mark so the corner can be found.
            var mark=new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
            mark.SetValue(System.Windows.Shapes.Path.DataProperty,Geometry.Parse("M0,8 Q0,0 8,0"));
            mark.SetValue(System.Windows.Shapes.Shape.StrokeProperty,MayFinderAppearance.Muted);
            mark.SetValue(System.Windows.Shapes.Shape.StrokeThicknessProperty,2d);
            mark.SetValue(System.Windows.Shapes.Shape.StrokeStartLineCapProperty,PenLineCap.Round);
            mark.SetValue(System.Windows.Shapes.Shape.StrokeEndLineCapProperty,PenLineCap.Round);
            mark.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
            mark.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            mark.SetValue(UIElement.OpacityProperty,.6);mark.Name="Mark";
            surface.AppendChild(mark);
        }
        var grip=new Thumb{Template=new ControlTemplate(typeof(Thumb)){VisualTree=surface},Focusable=false,Visibility=Visibility.Collapsed};
        UI.LocalizedName(grip,name);
        grip.DragStarted+=(_,_)=>{resizing=true;resizeFrom=Forms.Cursor.Position;resizeSize=new(viewportWidth,viewportHeight);};
        grip.DragDelta+=(_,_)=>
        {
            var now=Forms.Cursor.Position;string corner=app.Settings.StartMenuCorner;
            double dx=(now.X-resizeFrom.X)/positionScale,dy=(now.Y-resizeFrom.Y)/positionScale;
            ResizeTo(horizontal==0?resizeSize.Width:resizeSize.Width+(CornerStartLayout.Left(corner)?dx:-dx),
                vertical==0?resizeSize.Height:resizeSize.Height+(CornerStartLayout.Top(corner)?dy:-dy));
        };
        grip.DragCompleted+=(_,_)=>{resizing=false;app.ChangeSettings();RenderEntries();};
        root.Children.Add(grip);
        return grip;
    }

    internal void ResizeTo(double width,double height)
    {
        app.Settings.StartMenuWidth=Math.Round(Math.Clamp(width,CornerStartLayout.MinimumSize.Width,CornerStartLayout.MaximumSize.Width));
        app.Settings.StartMenuHeight=Math.Round(Math.Clamp(height,CornerStartLayout.MinimumSize.Height,CornerStartLayout.MaximumSize.Height));
        int columns=PinnedColumns(viewportWidth),rows=PinnedRows(viewportHeight);
        MeasureViewport();Paint();PositionCompanion();
        if(columns!=PinnedColumns(viewportWidth)||rows!=PinnedRows(viewportHeight))RenderEntries();
    }

    internal static int PinnedColumns(double viewportWidth)=>Math.Clamp((int)(CornerStartVisual.CardWidth(viewportWidth)/72),3,10);
    internal static int PinnedRows(double viewportHeight)=>viewportHeight>=700?3:2;

    private void PlaceResizeGrips(bool show)
    {
        if(sideGrip==null||edgeGrip==null||cornerGrip==null)return;
        string corner=app.Settings.StartMenuCorner;bool left=CornerStartLayout.Left(corner),top=CornerStartLayout.Top(corner);
        var across=left?HorizontalAlignment.Right:HorizontalAlignment.Left;var down=top?VerticalAlignment.Bottom:VerticalAlignment.Top;
        void Place(Thumb grip,double width,double height,HorizontalAlignment x,VerticalAlignment y,Cursor cursor,Thickness margin)
        {
            grip.Width=width;grip.Height=height;grip.HorizontalAlignment=x;grip.VerticalAlignment=y;grip.Cursor=cursor;grip.Margin=margin;
            grip.Visibility=show||resizing?Visibility.Visible:Visibility.Collapsed;
        }
        Place(sideGrip,6,double.NaN,across,VerticalAlignment.Stretch,Cursors.SizeWE,new(0,24+content.Margin.Top,0,24+content.Margin.Bottom));
        Place(edgeGrip,double.NaN,6,HorizontalAlignment.Stretch,down,Cursors.SizeNS,new(left?Lane+24:24,0,left?24:Lane+24,0));
        Place(cornerGrip,22,22,across,down,left==top?Cursors.SizeNWSE:Cursors.SizeNESW,new(0));
        // Turn the corner mark to face the corner it sits in.
        cornerGrip.RenderTransformOrigin=new(.5,.5);cornerGrip.RenderTransform=new ScaleTransform(left?-1:1,top?-1:1);
    }
}

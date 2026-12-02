using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace MayBi;

// A bounded, measuring layout for compact tool actions and forms. Unlike a
// horizontal stack it constrains every caption, lets a long caption grow in
// height and falls back to one column when the island gets narrower.
internal sealed class SecondaryToolGrid : Panel
{
    private const double Gap=6;
    private readonly int maximumColumns;
    private readonly double minimumCellWidth;

    internal SecondaryToolGrid(int maximumColumns=2,double minimumCellWidth=132)
    {this.maximumColumns=maximumColumns;this.minimumCellWidth=minimumCellWidth;}

    private int Columns(double width)=>double.IsFinite(width)
        ?Math.Max(1,Math.Min(maximumColumns,(int)Math.Floor((Math.Max(0,width)+Gap)/(minimumCellWidth+Gap)))):1;

    protected override Size MeasureOverride(Size availableSize)
    {
        var children=InternalChildren.Cast<UIElement>().Where(c=>c.Visibility!=Visibility.Collapsed).ToArray();
        int columns=Columns(availableSize.Width);
        double width=double.IsFinite(availableSize.Width)?availableSize.Width:double.PositiveInfinity;
        double desiredWidth=0,desiredHeight=0;
        for(int i=0;i<children.Length;i+=columns)
        {
            int count=Math.Min(columns,children.Length-i);
            double cell=double.IsFinite(width)?Math.Max(0,(width-Gap*(count-1))/count):width;
            double rowHeight=0,rowWidth=0;
            for(int j=0;j<count;j++)
            {var child=children[i+j];child.Measure(new Size(cell,double.PositiveInfinity));rowHeight=Math.Max(rowHeight,child.DesiredSize.Height);rowWidth+=child.DesiredSize.Width;}
            desiredHeight+=rowHeight;desiredWidth=Math.Max(desiredWidth,rowWidth+Gap*(count-1));
        }
        return new Size(double.IsFinite(width)?width:desiredWidth,desiredHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var children=InternalChildren.Cast<UIElement>().Where(c=>c.Visibility!=Visibility.Collapsed).ToArray();
        int columns=Columns(finalSize.Width);double y=0;
        for(int i=0;i<children.Length;i+=columns)
        {
            int count=Math.Min(columns,children.Length-i);
            double cell=Math.Max(0,(finalSize.Width-Gap*(count-1))/count),height=0;
            for(int j=0;j<count;j++)height=Math.Max(height,children[i+j].DesiredSize.Height);
            for(int j=0;j<count;j++)children[i+j].Arrange(new Rect(j*(cell+Gap),y,cell,height));
            y+=height;
        }
        return finalSize;
    }
}

internal sealed partial class MayBiTools
{
    private static DataTemplate WrappedSecondaryButtonCaption()
    {
        var content=new FrameworkElementFactory(typeof(TextBlock));content.SetBinding(TextBlock.TextProperty,new Binding());
        content.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
        return new DataTemplate{VisualTree=content};
    }

    private static FrameworkElement SecondaryRow(bool compact,params UIElement[] children)=>SecondaryRow(compact,2,132,children);

    private static FrameworkElement SecondaryRow(bool compact,int columns,double minimumCellWidth,params UIElement[] children)
    {
        Panel panel=compact?new SecondaryToolGrid(columns,minimumCellWidth):new StackPanel();
        foreach(var child in children)
        {
            if(compact&&child is Button{Content:string,ContentTemplate:null} button)button.ContentTemplate=WrappedSecondaryButtonCaption();
            panel.Children.Add(child);
        }
        return panel;
    }

    private static FrameworkElement SecondaryField(string caption,UIElement input)
    {
        var field=new StackPanel();field.Children.Add(ToolText(caption,11,true));field.Children.Add(input);return field;
    }
}

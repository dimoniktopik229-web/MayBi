using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class MayDockLibraryWindow
{
    private readonly List<LibrarySettingsSample> librarySettingsSamples=[];
    private readonly List<FrameworkElement> libraryMineSections=[];
    private readonly List<FrameworkElement> libraryAllSections=[];
    private const string ExampleAutomationPrefix="LibrarySettingPreview";

    private StackPanel LibrarySection(Panel parent,string caption,bool mineOnly=false)
    {
        var section=new StackPanel{Margin=new(0,4,0,12)};
        AutomationProperties.SetName(section,Localization.Text(caption));
        section.Children.Add(new Border{Height=1,Background=Line,Margin=new(0,0,0,8),Focusable=false});
        section.Children.Add(new TextBlock{Text=Localization.Text(caption),Foreground=Ink,FontSize=13,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=new(0,0,0,8)});
        parent.Children.Add(section);
        if(mineOnly)libraryMineSections.Add(section);
        return section;
    }

    private static Grid SettingWithExample(FrameworkElement control,FrameworkElement example)
    {
        var layout=new Grid{Margin=new(0,0,0,9)};
        layout.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
        layout.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        control.Margin=new(0,0,8,0);control.VerticalAlignment=VerticalAlignment.Center;
        layout.Children.Add(control);Grid.SetColumn(example,1);layout.Children.Add(example);
        return layout;
    }

    private FrameworkElement LibrarySettingExample(string caption,Func<int> value,bool refreshWithEditor=true)
    {
        var drawing=new LibrarySettingsSample((dc,frame)=>DrawLibrarySample(dc,frame,caption,value())){Width=104,Height=48};
        AutomationProperties.SetAutomationId(drawing,ExampleAutomationPrefix+caption.Replace(" ","",StringComparison.Ordinal));
        UI.Named(drawing,Localization.Format("{0} preview",Localization.Text(caption)));
        if(refreshWithEditor)librarySettingsSamples.Add(drawing);
        return drawing;
    }

    private void RefreshLibrarySettingExamples()
    {
        foreach(var sample in librarySettingsSamples)sample.InvalidateVisual();
    }

    private void DrawLibrarySample(DrawingContext dc,Rect frame,string caption,int value)
    {
        var surface=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#161F26");
        dc.DrawRoundedRectangle(surface,new Pen(Line,.8),frame,6,6);
        Rect board=new(frame.X+5,frame.Y+5,frame.Width-10,frame.Height-10);
        var ink=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#C5DBE1");
        var art=Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush("#72929F");
        var key=new Pen(ink,.7);
        dc.PushClip(new RectangleGeometry(board));
        switch(caption)
        {
            case "Library field width":
            case "Library field height":
                double xScale=caption=="Library field width"?tiles.Width/Math.Max(1,boardWidth):1;
                double yScale=caption=="Library field height"?tiles.Height/Math.Max(1,boardHeight):1;
                double w=board.Width*Math.Clamp(xScale,0,1),h=board.Height*Math.Clamp(yScale,0,1);
                // Show the actual field within a page, including synthetic applications,
                // so width and height are judged against the surrounding page.
                dc.DrawRectangle(null,key,board);
                var field=new Rect(board.X+(board.Width-w)/2,board.Y+(board.Height-h)/2,w,h);
                dc.DrawRectangle(Accessibility.HighContrast?SystemColors.WindowBrush:Fill,new Pen(ink,.65),field);
                dc.PushClip(new RectangleGeometry(field));
                double appSize=Math.Clamp(Math.Min(field.Width/5,field.Height/2.7),3,8);
                for(int row=0;row<2;row++)for(int column=0;column<3;column++)
                    Icon(field.X+4+column*(appSize+5),field.Y+4+row*(appSize+4),appSize,column);
                dc.Pop();
                break;
            case "Grid columns":
            case "Grid rows":
            case "Grid precision":
            case "Show grid guides":
            case "Page grid":
                // Grid settings remain about placement, not generic dots: the same
                // synthetic icons remain visible when guides are switched off.
                dc.DrawRectangle(null,key,board);
                if(caption!="Show grid guides"||value!=0)
                {
                    var fine=MayDockLibraryExtras.FineGrid(Math.Max(1,columns),Math.Max(1,rows),caption=="Grid precision"?value:1);
                    int across=caption=="Grid rows"?2:fine.Columns,down=caption=="Grid columns"?2:fine.Rows;
                    foreach(var point in MayDockLibraryExtras.GridCenters(across,down,board.Width,board.Height,0,0))
                        dc.DrawEllipse(art,null,new Point(board.X+point.X,board.Y+point.Y),caption=="Grid precision"?.65:1.1,caption=="Grid precision"?.65:1.1);
                }
                for(int i=0;i<3;i++)Icon(board.X+8+i*22,board.Y+board.Height/2-5,10,i);
                break;
            case "Grid placement":
            case "Free placement":
            case "Snap alignment guides":
                bool snap=caption=="Grid placement";
                double offset=caption=="Free placement"?5:0;
                for(int i=0;i<3;i++)Icon(board.X+10+i*23,board.Y+3+(i==1?offset:0),13,i);
                if(snap)
                    dc.DrawLine(key,new Point(board.X,board.Y+18),new Point(board.Right,board.Y+18));
                if(caption=="Snap alignment guides"&&value>0)
                {
                    var center=new Pen(ink,.7){DashStyle=DashStyles.Dash};
                    dc.DrawLine(center,new Point(board.X+39.5,board.Y),new Point(board.X+39.5,board.Bottom));
                    foreach(double start in new[]{board.X+23,board.X+46})
                    {
                        dc.DrawLine(key,new Point(start,board.Y+23),new Point(start+10,board.Y+23));
                        dc.DrawLine(key,new Point(start,board.Y+20),new Point(start,board.Y+26));
                        dc.DrawLine(key,new Point(start+10,board.Y+20),new Point(start+10,board.Y+26));
                    }
                }
                break;
            case "Library background blur":
            case "Page background blur":
                // Compare projected edge softness on synthetic geometry. The
                // real desktop blur still belongs to MayFinderGlass/Windows.
                var strips=new DrawingGroup();
                using(var d=strips.Open())
                {
                    d.DrawRectangle(UI.Brush("#618695"),null,new Rect(board.X+9,board.Y+2,24,28));
                    d.DrawRectangle(UI.Brush("#A4BCBF"),null,new Rect(board.X+45,board.Y+4,24,24));
                }
                if(!Accessibility.HighContrast&&value>0)
                {
                    double radius=value*.062;
                    var fade=new LinearGradientBrush(Colors.Transparent,Color.FromRgb(97,134,149),0);
                    dc.DrawRoundedRectangle(fade,null,new Rect(board.X+9-radius,board.Y+2,24+radius,28),radius,radius);
                    fade=new(Color.FromRgb(164,188,191),Colors.Transparent,0);
                    dc.DrawRoundedRectangle(fade,null,new Rect(board.X+45,board.Y+4,24+radius,24),radius,radius);
                }
                else dc.DrawDrawing(strips);
                break;
            default:
                double projectedSize=caption=="Application icon size"||caption=="Size of selected icons"
                    ? Math.Min(value,Math.Max(32,Math.Min(cellX-24,cellY-46))) : icon;
                double size=Math.Clamp(projectedSize*.166,4,25);
                if(caption=="Vertical icon spacing")
                {
                    size=Math.Min(size,12);
                    double spacing=Math.Clamp((cellY-projectedSize)*.04+size,12,board.Height-size);
                    Icon(board.X+board.Width/2-size/2,board.Y,size,0);Icon(board.X+board.Width/2-size/2,board.Y+spacing,size,1);
                }
                else
                {
                    double spacing=Math.Clamp((cellX-projectedSize)*.10+size,size,board.Width/2-size/2);
                    for(int i=-1;i<=1;i++)
                    {
                        double glyph=i==0||caption=="Library icon size"?size:Math.Min(15,size);
                        Icon(board.X+board.Width/2+i*spacing-glyph/2,board.Y+(board.Height-glyph)/2,glyph,i+1);
                    }
                }
                break;
        }
        dc.Pop();
        void Icon(double x,double y,double size,int variant)
        {
            var fill=Accessibility.HighContrast?SystemColors.HighlightBrush:(variant%3) switch
            {
                0=>UI.Brush("#799B95"),1=>UI.Brush("#8495AD"),_=>UI.Brush("#AE9E85"),
            };
            dc.DrawRoundedRectangle(fill,null,new Rect(x,y,size,size),size*.24,size*.24);
            if(size<7)return;
            var detail=new Pen(Accessibility.HighContrast?SystemColors.HighlightTextBrush:surface,Math.Max(.7,size*.075));
            if(variant%3==0)
            {
                dc.DrawLine(detail,new Point(x+size*.28,y+size*.34),new Point(x+size*.72,y+size*.34));
                dc.DrawLine(detail,new Point(x+size*.28,y+size*.55),new Point(x+size*.65,y+size*.55));
            }
            else if(variant%3==1)
                dc.DrawRectangle(null,detail,new Rect(x+size*.25,y+size*.25,size*.5,size*.5));
            else
                dc.DrawLine(detail,new Point(x+size*.25,y+size*.50),new Point(x+size*.75,y+size*.50));
        }
    }

    private FrameworkElement LibraryArtworkExample(string shape,int size,int shadow,bool showLabel=true)
    {
        var column=new StackPanel{Width=116,Height=56,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        var tile=DockIconVisual.Create(26,true,"nav-launch",Muted);
        ShapeLibraryArtwork(tile,shape,shadow,false);
        tile.HorizontalAlignment=HorizontalAlignment.Center;column.Children.Add(tile);
        if(showLabel)column.Children.Add(new TextBlock{Text=Localization.Text("Sample application"),Foreground=Ink,FontSize=size,TextTrimming=TextTrimming.CharacterEllipsis,HorizontalAlignment=HorizontalAlignment.Center});
        return column;
    }

    private static FrameworkElement MenuExample(string caption,FrameworkElement example)
    {
        var label=new TextBlock{Text=Localization.Text(caption),Foreground=Ink,FontSize=12,TextWrapping=TextWrapping.Wrap,Width=126};
        example.IsHitTestVisible=false;
        return SettingWithExample(label,example);
    }

    private Brush PageMaterialBrush(string material,int opacity)=>PageMaterialBrush(app.Settings,material,opacity);

    internal static Brush PageMaterialBrush(Settings settings,string material,int opacity)
    {
        if(material=="Inherit"||Accessibility.HighContrast)return LibraryMaterial(settings);
        var rgb=material switch{"Warm"=>Color.FromRgb(46,31,28),"Cool"=>Color.FromRgb(17,37,52),_=>Color.FromRgb(16,23,29)};
        rgb.A=material=="Solid"?(byte)255:(byte)Math.Round(opacity*2.55);
        return new SolidColorBrush(rgb);
    }

    private FrameworkElement MaterialExample(string material,int opacity)
    {
        var backdrop=new Grid{Width=86,Height=36,Background=Accessibility.HighContrast?SystemColors.WindowBrush:new LinearGradientBrush(Color.FromRgb(89,105,117),Color.FromRgb(33,49,65),22)};
        var art=new Border{Background=PageMaterialBrush(material,opacity),BorderBrush=Line,BorderThickness=new(1),CornerRadius=new(5),Margin=new(7,4,7,4)};
        backdrop.Children.Add(art);
        return backdrop;
    }

    private sealed class LibrarySettingsSample(Action<DrawingContext,Rect> draw):FrameworkElement
    {
        protected override AutomationPeer OnCreateAutomationPeer()=>new SamplePeer(this);
        protected override void OnRender(DrawingContext dc)
        {
            if(ActualWidth>=20&&ActualHeight>=20)draw(dc,new Rect(.5,.5,ActualWidth-1,ActualHeight-1));
        }
        private sealed class SamplePeer(LibrarySettingsSample owner):FrameworkElementAutomationPeer(owner)
        {
            protected override AutomationControlType GetAutomationControlTypeCore()=>AutomationControlType.Text;
            protected override bool IsContentElementCore()=>true;
        }
    }
}


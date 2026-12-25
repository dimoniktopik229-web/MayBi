using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace MayBi;

// A wallpaper made in the Sandbox: a gradient or a photo, soft shapes over it and a vignette.
// The design is kept in MayBi's folder between visits; saving renders it at the display's size.
internal sealed class SandboxDesign
{
    public string Background {get;set;}="Gradient";
    public List<string> Colors {get;set;}=["#2B3A67","#6A4C93","#F28482"];
    public double Angle {get;set;}=120;
    public string PhotoPath {get;set;}="";
    public double PhotoBlur {get;set;}=8;
    public double PhotoDim {get;set;}=20;
    public double Vignette {get;set;}=35;
    public List<SandboxShape> Shapes {get;set;}=new();
    public string Effect {get;set;}="None";
    public int Seed {get;set;}=7;

    internal static readonly (string Name,string[] Colors)[] Palettes=
    [
        ("Dawn",["#F6D5C2","#E8A0BF","#7C6FB0"]),("Ocean",["#0B2545","#13315C","#3FA7D6"]),("Lavender",["#E6E0F8","#B8A9E3","#6B5CA5"]),
        ("Mint",["#D8F3DC","#74C69D","#1B4332"]),("Sunset",["#FFB347","#FF6F61","#6A2C70"]),("Night",["#05060A","#1B1F3B","#3C3F70"]),
        ("Sakura",["#FFE4EC","#F7A8C4","#B5487A"]),("Graphite",["#111214","#2A2D33","#5C6370"]),
    ];
    internal static readonly string[] ShapeKinds=["Blob","Circle","Ring","Wave"];

    internal static SandboxDesign Load(string path)
    {
        try{if(File.Exists(path))return Normalize(JsonSerializer.Deserialize<SandboxDesign>(File.ReadAllText(path))??new());}catch{}
        return Normalize(new());
    }
    internal void Store(string path)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        // The finished file replaces the old one in one step: a stop in the middle leaves the last saved design.
        string temp=path+".tmp-"+Guid.NewGuid().ToString("N");
        try
        {
            using(var stream=FreshTempFile.Open(temp)){JsonSerializer.Serialize(stream,this);stream.Flush(true);}
            File.Move(temp,path,true);
        }
        finally{try{if(File.Exists(temp))File.Delete(temp);}catch{/* A stale temp is harmless and is never loaded. */}}
    }
    internal static SandboxDesign Normalize(SandboxDesign design)
    {
        if(design.Background is not ("Gradient" or "Photo"))design.Background="Gradient";
        design.Colors=(design.Colors??new()).Where(Valid).Take(3).ToList();
        while(design.Colors.Count<3)design.Colors.Add(Palettes[0].Colors[design.Colors.Count]);
        design.Angle=Math.Clamp(design.Angle,0,360);design.PhotoBlur=Math.Clamp(design.PhotoBlur,0,40);design.PhotoDim=Math.Clamp(design.PhotoDim,0,80);
        design.Vignette=Math.Clamp(design.Vignette,0,100);design.PhotoPath??="";
        design.Shapes=(design.Shapes??new()).Where(shape=>ShapeKinds.Contains(shape.Kind)&&Valid(shape.Color)).Take(24).ToList();
        if(!DesktopEffectLayer.Draws(design.Effect))design.Effect="None";
        return design;
    }
    private static bool Valid(string? color){try{ColorConverter.ConvertFromString(color);return color!=null;}catch{return false;}}
    internal static Color ColorOf(string color)=>(Color)ColorConverter.ConvertFromString(color);

    // A new shape lands somewhere pleasant: away from the very edge, in one of the design's colors.
    internal SandboxShape NewShape(string kind)
    {
        var random=new Random(Seed+Shapes.Count*31);
        bool wave=kind=="Wave";
        // Waves lie along the lower part of the picture, like hills or water.
        return new SandboxShape{Kind=kind,X=wave?.5:.12+random.NextDouble()*.76,Y=wave?.68+random.NextDouble()*.22:.12+random.NextDouble()*.76,Size=wave?1:.18+random.NextDouble()*.3,
            Color=Colors[random.Next(Colors.Count)],Opacity=kind=="Ring"?.7:.55,Blur=kind is "Blob"?60:kind=="Wave"?6:0,Turn=random.NextDouble()*360};
    }
    internal void Shuffle()
    {
        Seed=Environment.TickCount&0x7FFF;var random=new Random(Seed);
        foreach(var shape in Shapes)
        {
            bool wave=shape.Kind=="Wave";
            shape.X=wave?.5:.1+random.NextDouble()*.8;shape.Y=wave?.66+random.NextDouble()*.24:.1+random.NextDouble()*.8;shape.Turn=random.NextDouble()*360;
            shape.Color=Colors[random.Next(Colors.Count)];
        }
    }

    // The picture at a size in pixels; the preview builds the same picture at 1600 × 900 and scales it.
    internal FrameworkElement Build(double width,double height,BitmapSource? photo)
    {
        var root=new Grid{Width=width,Height=height,ClipToBounds=true};
        double unit=Math.Min(width,height);
        if(Background=="Photo"&&photo!=null)
        {
            var image=new Image{Source=photo,Stretch=Stretch.UniformToFill,Width=width,Height=height};
            if(PhotoBlur>0)image.Effect=new BlurEffect{Radius=PhotoBlur*unit/900,KernelType=KernelType.Gaussian};
            root.Children.Add(image);
            root.Children.Add(new Rectangle{Fill=new SolidColorBrush(Color.FromArgb((byte)(PhotoDim/100*255),0,0,0))});
        }
        else
        {
            double radians=Angle*Math.PI/180;var direction=new Vector(Math.Cos(radians),Math.Sin(radians));
            var gradient=new LinearGradientBrush{StartPoint=new Point(.5-direction.X/2,.5-direction.Y/2),EndPoint=new Point(.5+direction.X/2,.5+direction.Y/2)};
            for(int i=0;i<Colors.Count;i++)gradient.GradientStops.Add(new GradientStop(ColorOf(Colors[i]),i/(double)Math.Max(1,Colors.Count-1)));
            root.Children.Add(new Rectangle{Fill=gradient});
        }
        var canvas=new Canvas{Width=width,Height=height};
        foreach(var shape in Shapes)canvas.Children.Add(Shape(shape,width,height,unit));
        root.Children.Add(canvas);
        if(Vignette>0)
            root.Children.Add(new Rectangle{Fill=new RadialGradientBrush(Color.FromArgb(0,0,0,0),Color.FromArgb((byte)(Vignette/100*200),0,0,0)){RadiusX=.75,RadiusY=.75}});
        return root;
    }

    private static FrameworkElement Shape(SandboxShape shape,double width,double height,double unit)
    {
        var color=ColorOf(shape.Color);double size=shape.Size*unit;
        FrameworkElement element;
        switch(shape.Kind)
        {
            case "Ring":
                element=new Ellipse{Width=size,Height=size,Stroke=new SolidColorBrush(color),StrokeThickness=Math.Max(2,size*.06)};
                break;
            case "Wave":
                // A soft band across the picture, like a dune or a wave.
                double w=width*shape.Size*1.4,h=unit*.22;
                var wave=Geometry.Parse("M0,60 C150,0 300,120 450,60 C600,0 750,120 900,60 L900,140 L0,140 Z");
                element=new System.Windows.Shapes.Path{Data=wave,Fill=new SolidColorBrush(color),Stretch=Stretch.Fill,Width=w,Height=h};
                size=w;
                break;
            default:
                element=new Ellipse{Width=size,Height=size,Fill=shape.Kind=="Blob"?new RadialGradientBrush(color,Color.FromArgb(0,color.R,color.G,color.B)):new SolidColorBrush(color)};
                break;
        }
        element.Opacity=Math.Clamp(shape.Opacity,.05,1);
        if(shape.Blur>0)element.Effect=new BlurEffect{Radius=shape.Blur*unit/900,KernelType=KernelType.Gaussian};
        element.RenderTransformOrigin=new Point(.5,.5);element.RenderTransform=new RotateTransform(shape.Kind=="Wave"?shape.Turn%20-10:shape.Turn);
        Canvas.SetLeft(element,shape.X*width-size/2);Canvas.SetTop(element,shape.Y*height-(element.Height is double eh&&!double.IsNaN(eh)?eh:size)/2);
        return element;
    }

    // Renders the design at full size into a PNG and returns its path.
    internal string Export(string folder,int width,int height,BitmapSource? photo)
    {
        var picture=Build(width,height,photo);
        picture.Measure(new Size(width,height));picture.Arrange(new Rect(0,0,width,height));picture.UpdateLayout();
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render(picture);
        Directory.CreateDirectory(folder);
        string path=System.IO.Path.Combine(folder,"sandbox-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".png");
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using(var stream=File.Create(path))encoder.Save(stream);
        return path;
    }
}

internal sealed class SandboxShape
{
    public string Kind {get;set;}="Blob";
    public double X {get;set;}=.5;
    public double Y {get;set;}=.5;
    public double Size {get;set;}=.3;
    public string Color {get;set;}="#FFFFFF";
    public double Opacity {get;set;}=.5;
    public double Blur {get;set;}
    public double Turn {get;set;}
}

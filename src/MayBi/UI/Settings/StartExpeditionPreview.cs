using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

internal sealed class StartExpeditionPreview:Viewbox
{
    private const double WidthDip=580,HeightDip=298;
    private readonly Canvas stage=new(){Width=WidthDip,Height=HeightDip,ClipToBounds=true};
    private readonly StartExpeditionDrawing spark=new(){Width=96,Height=96,IsHitTestVisible=false};
    private readonly Border lightVeil=new(){Width=WidthDip,Height=HeightDip,IsHitTestVisible=false};
    private readonly RadialGradientBrush light=new()
    {
        MappingMode=BrushMappingMode.Absolute,RadiusX=125,RadiusY=100,
        GradientStops={new(Colors.Transparent,0),new(Color.FromArgb(45,0,0,0),.35),new(Colors.Black,1)}
    };
    private readonly CornerStartSpark seated=new(CornerStartIcon.SparkSize);
    private readonly Point home,floor,visit,survey,firstGrip,secondGrip;
    private readonly double direction;
    private readonly bool upper;
    internal double RimDuration=>SparkRimSequence.Duration(upper);
    private StartSparkRimSurface? rimChase;

    internal StartExpeditionPreview(string corner)
    {
        Child=stage;
        Stretch=Stretch.Uniform;
        Margin=new(8);
        stage.Background=PetStudio.StageSurface();
        bool left=CornerStartLayout.Left(corner),top=CornerStartLayout.Top(corner);
        direction=left?1:-1;
        upper=top;
        home=new(left?72:WidthDip-72,top?64:HeightDip-64);
        floor=home+new Vector(direction*96,top?118:-64);
        visit=new(left?242:WidthDip-242,top?180:HeightDip-157);
        survey=new(left?397:WidthDip-397,top?220:HeightDip-186);
        AddWindow(visit,142,96);
        AddWindow(survey,158,105);
        var ledge=new Point(home.X-30,home.Y-30);
        var grips=StartExpeditionChoreography.LedgeGrip(corner);
        firstGrip=ledge+(Vector)grips.Left;
        secondGrip=ledge+(Vector)grips.Right;
        var shell=new Path
        {
            Data=CornerStartLayout.Contour(new Rect(0,0,60,60),0,corner),
            Fill=SettingsTheme.Void,Stroke=SettingsTheme.Line,StrokeThickness=1
        };
        Canvas.SetLeft(shell,ledge.X);
        Canvas.SetTop(shell,ledge.Y);
        stage.Children.Add(shell);
        lightVeil.Background=light;
        stage.Children.Add(lightVeil);
        Canvas.SetLeft(seated,home.X-seated.Width/2);
        Canvas.SetTop(seated,home.Y-seated.Height/2);
        stage.Children.Add(seated);
        stage.Children.Add(spark);
    }

    private void AddWindow(Point stop,double width,double height)
    {
        var line=new Border {BorderBrush=SettingsTheme.Line,BorderThickness=new(0,0,0,1),Height=23};
        var body=new Grid();
        body.RowDefinitions.Add(new(){Height=GridLength.Auto});
        body.RowDefinitions.Add(new());
        body.Children.Add(line);
        var frame=new Border
        {
            Child=body,Width=width,Height=height,
            Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),CornerRadius=new(8)
        };
        Canvas.SetLeft(frame,direction>0?stop.X-29:stop.X+29-width);
        Canvas.SetTop(frame,stop.Y-height+42);
        stage.Children.Add(frame);
    }

    internal Point ShowFrame(int scene,double progress)
    {
        if(scene==2)
        {
            if(rimChase==null)
            {
                rimChase=new(){Width=WidthDip,Height=HeightDip,Enlarged=true};
                stage.Children.Add(rimChase);
            }
            foreach(UIElement child in stage.Children)child.Visibility=child==rimChase?Visibility.Visible:Visibility.Collapsed;
            rimChase.ShowFrame(RimDuration*progress,direction<0,upper);
            var bounds=StartSparkRimBounds.Fit(WidthDip,HeightDip);
            var pose=SparkRimSequence.At(bounds,progress*RimDuration,direction<0,upper).Pose;
            return new Point(pose.X*WidthDip/bounds.W,HeightDip-pose.Jump*HeightDip/bounds.H);
        }
        if(rimChase!=null)
        {
            foreach(UIElement child in stage.Children)child.Visibility=child==rimChase?Visibility.Collapsed:Visibility.Visible;
        }
        var sample=StartExpeditionChoreography.Sample(scene,progress,home,floor,visit,survey,1);
        Canvas.SetLeft(spark,sample.Center.X-48);
        Canvas.SetTop(spark,sample.Center.Y-48);
        seated.Opacity=1-Math.Clamp(Math.Min(progress/.035,(1-progress)/.035),0,1);
        spark.ShowFrame(sample,1,progress,direction,scene,firstGrip,secondGrip);
        bool spotlight=scene==3&&progress>.27&&progress<.78&&!Accessibility.HighContrast;
        lightVeil.Visibility=spotlight?Visibility.Visible:Visibility.Collapsed;
        if(spotlight)
        {
            var center=sample.Center+new Vector(direction*100,20);
            light.Center=light.GradientOrigin=center;
            lightVeil.Opacity=.25*Math.Clamp(Math.Min((progress-.27)/.07,(.78-progress)/.07),0,1);
        }
        return sample.Center;
    }
}

using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace MayBi;

internal static class CornerStartIcon
{
    internal const string SparkStyle="Spark";
    internal const double SparkSize=56;
    internal static readonly string[] Styles=[SparkStyle,"Concept10","WindowsBlue","WindowsGray","WindowsGlass","WindowsWhite"];
    internal static string Normalize(string? style)=>style switch
    {
        "Windows"=>"WindowsBlue",
        SparkStyle or "Concept10" or "WindowsBlue" or "WindowsGray" or "WindowsGlass" or "WindowsWhite"=>style,
        _=>"Concept10"
    };
    private static BitmapImage? concept10;

    internal static void React(FrameworkElement visual,Settings settings)
    {
        if(settings.ReduceMotion||settings.AnimationMs<=0||MonitoringPolicy.SimplifyEffects(settings)||!SystemParameters.ClientAreaAnimation)return;
        // A finite light pulse keeps the former wink's timing without bending
        // the Windows silhouette or changing the corner's hit-test geometry.
        var animation=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromMilliseconds(330),FillBehavior=FillBehavior.Stop};
        StartMotion.Pace(animation);
        animation.KeyFrames.Add(new LinearDoubleKeyFrame(1,KeyTime.FromPercent(0)));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(.65,KeyTime.FromPercent(.28)));
        animation.KeyFrames.Add(new LinearDoubleKeyFrame(.65,KeyTime.FromPercent(.48)));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(1,KeyTime.FromPercent(1)));
        visual.BeginAnimation(UIElement.OpacityProperty,animation);
    }

    internal static FrameworkElement Create(Settings settings,double size,Brush ink)
    {
        string style=Normalize(settings.StartMenuIconStyle);
        FrameworkElement visual;
        if(style==SparkStyle)
        {
            WeatherSnapshot? weather=null;
            if(settings.StartPetOutfit=="Island")
                try{weather=(Application.Current as App)?.Weather?.Saved(settings);}
                catch(Exception ex) when(ex is InvalidOperationException or FormatException){}
            visual=new CornerStartSpark(size){Accessory=StartPetOutfit.Resolve(settings,DateTime.Now,DateTimeOffset.UtcNow,weather)};
        }
        else if(style=="Concept10")
        {
            if(concept10==null)
            {
                concept10=new BitmapImage(new Uri("pack://application:,,,/Assets/Start/start-concept-10.png"));
                concept10.Freeze();
            }
            visual=new Image{Source=concept10,Width=size,Height=size,Stretch=Stretch.Uniform};
            RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
        }
        else
        {
            // All the Windows materials share the standard upright four-pane
            // silhouette, with no dependency on an installed symbol font.
            var panes=new Canvas{Width=24,Height=24};
            for(int row=0;row<2;row++)for(int column=0;column<2;column++)
            {
                var pane=new Rectangle{Width=10,Height=10};
                if(Accessibility.HighContrast)pane.Fill=ink;
                // White follows the ink it stands beside, so it turns dark on a light surface.
                else if(style=="WindowsWhite"){pane.Fill=ink;pane.RadiusX=pane.RadiusY=1.4;}
                else if(style=="WindowsBlue")pane.Fill=UI.Brush("#0078D4");
                else if(style=="WindowsGray")pane.Fill=UI.Brush("#AEB6C0");
                else
                {
                    pane.Fill=new LinearGradientBrush(new GradientStopCollection
                    {
                        new(Color.FromArgb(220,239,249,255),0),
                        new(Color.FromArgb(130,165,199,218),.45),
                        new(Color.FromArgb(90,94,135,163),1)
                    },new Point(0,0),new Point(1,1));
                    pane.Stroke=UI.Brush("#E6F4FBFF");pane.StrokeThickness=.65;
                }
                Canvas.SetLeft(pane,1+column*12);Canvas.SetTop(pane,1+row*12);panes.Children.Add(pane);
            }
            visual=new Viewbox{Width=size,Height=size,Child=panes,Stretch=Stretch.Uniform};
        }
        visual.IsHitTestVisible=false;
        visual.HorizontalAlignment=HorizontalAlignment.Center;
        visual.VerticalAlignment=VerticalAlignment.Center;
        AutomationProperties.SetAutomationId(visual,"MayBiStartIcon:"+style);
        MayFinderAppearance.Preserve(visual);
        return visual;
    }
}

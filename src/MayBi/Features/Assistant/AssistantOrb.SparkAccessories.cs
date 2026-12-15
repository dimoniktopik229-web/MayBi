using System;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

// Spark's holiday, weather and season accessories. They are drawn inside the head's
// own transforms, so they lean, tilt, squash and bob with her; antenna items sway
// with the antenna.
internal sealed partial class AssistantOrb
{
    private readonly record struct SparkAccessoryInputs(Settings Settings,bool On,string Mode,string Item,bool Holidays,bool Weather,bool Seasons,string Off,double? Latitude,long Minute);
    private SparkAccessoryInputs? sparkAccessoryInputs;
    private string? sparkAccessoryResolved,sparkAccessoryDrawn;
    // The head's top rim and the antenna ball, in Spark units: accessories that must
    // shrink to fit keep touching these points.
    private const double SparkHeadAnchorX=50,SparkHeadAnchorY=22.6,SparkTipAnchorX=23.6,SparkTipAnchorY=5.8;

    internal string? SparkAccessory=>character=="Spark"?CurrentSparkAccessory(PreviewSettings??(Application.Current as App)?.Settings):null;

    private string? CurrentSparkAccessory(Settings? preferences)
    {
        if(preferences==null)return null;
        var now=DateTimeOffset.UtcNow;
        var inputs=new SparkAccessoryInputs(preferences,preferences.PetSparkAccessories,preferences.PetSparkAccessoryMode??"",preferences.PetSparkAccessory??"",
            preferences.PetSparkAccessoryHolidays,preferences.PetSparkAccessoryWeather,preferences.PetSparkAccessorySeasons,preferences.PetSparkAccessoryAutoOff??"",
            preferences.WeatherLatitude,now.ToUnixTimeSeconds()/60);
        if(sparkAccessoryInputs==inputs)return sparkAccessoryResolved;
        sparkAccessoryInputs=inputs;
        WeatherSnapshot? weather=null;
        if(preferences.PetSparkAccessories&&preferences.PetSparkAccessoryMode!="Manual"&&preferences.PetSparkAccessoryWeather)
        {
            try{weather=(Application.Current as App)?.Weather?.Saved(preferences);}
            catch(Exception ex) when(ex is InvalidOperationException or FormatException){weather=null;}
        }
        sparkAccessoryResolved=SparkAccessories.Resolve(preferences,DateTime.Now,now,weather);
        return sparkAccessoryResolved;
    }

    // Called once a minute by the app: a Spark that is resting without animation
    // still changes into her new accessory when the day, weather or season turns.
    internal static void RefreshSparkAccessories()
    {
        for(int i=livePets.Count-1;i>=0;i--)
        {
            if(!livePets[i].TryGetTarget(out var pet)){livePets.RemoveAt(i);continue;}
            if(pet.character!="Spark")continue;
            if(pet.SparkAccessory!=pet.sparkAccessoryDrawn)pet.InvalidateVisual();
        }
    }

    // Full character: when a tall hat would leave the canvas, Spark stands a little
    // smaller with her feet where they were, so nothing is cut off.
    private static double SparkAccessoryFit(SparkAccessoryLook? look)
    {
        if(look==null)return 1;
        double top=SparkAccessoryArt.Top(look,true);
        return top<1?Math.Clamp(96/(97-top),.75,1):1;
    }

    private static void DrawSparkAccessory(DrawingContext dc,SparkAccessoryLook look,bool withNeck,double antennaAngle,double limit)
    {
        if(withNeck)SparkAccessoryArt.Draw(dc,look.Neck);
        Fitted(look.Head,SparkHeadAnchorX,SparkHeadAnchorY);
        if(look.Tip!=null)
        {
            dc.PushTransform(new RotateTransform(antennaAngle,30,21));
            Fitted(look.Tip,SparkTipAnchorX,SparkTipAnchorY);
            dc.Pop();
        }
        void Fitted(SparkSprite? sprite,double anchorX,double anchorY)
        {
            if(sprite==null)return;
            double top=SparkAccessoryArt.UnitRect(sprite).Top;
            double fit=top<limit&&anchorY>top?Math.Clamp((anchorY-limit)/(anchorY-top),.6,1):1;
            if(fit<1)dc.PushTransform(new ScaleTransform(fit,fit,anchorX,anchorY));
            SparkAccessoryArt.Draw(dc,sprite);
            if(fit<1)dc.Pop();
        }
    }
}

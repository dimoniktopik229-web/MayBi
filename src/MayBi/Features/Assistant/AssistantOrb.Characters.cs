using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

public sealed partial class Settings
{
    public string PetCharacter {get;set;}="Spark";
    internal void NormalizePetCharacter()
    {
        PetCharacter=PetCharacters.Normalize(PetCharacter);
        NormalizePetProfiles();
        NormalizeSparkAccessories();
    }
}

internal static class PetCharacters
{
    internal static readonly string[] Ids=["Spark","Orb","Cat","Ghost"];
    // The round original pet appears only when it is chosen; anything unknown is Spark.
    internal static string Normalize(string? id)=>Array.IndexOf(Ids,id??"")>=0?id!:"Spark";
    internal static string Caption(string id)=>id switch{"Spark"=>"Spark","Cat"=>"Cat","Ghost"=>"Ghost",_=>"Original character"};
    private static Geometry Shape(string path){var g=Geometry.Parse(path);g.Freeze();return g;}
    // Both alternate silhouettes preserve the original eye centers and keep
    // small-size details on the outer contour rather than inside the face.
    internal static readonly Geometry Cat=Shape("M14,39 L15,7 Q16,3 20,7 L35,20 Q50,15 65,20 L80,7 Q84,3 85,7 L86,39 C99,61 88,92 50,93 C12,92 1,61 14,39 Z");
    internal static readonly Geometry Ghost=Shape("M9,50 C9,23 26,7 50,7 C74,7 91,23 91,50 L91,87 Q91,96 82,91 L72,84 Q69,82 66,86 L57,94 Q50,100 43,94 L34,86 Q31,82 28,84 L18,91 Q9,96 9,87 Z");
    internal static readonly Geometry Spark=Shape("M18,21 Q18,13 27,13 L73,13 Q82,13 82,22 L82,63 Q82,71 73,71 L70,80 70,92 58,92 58,81 42,81 42,92 30,92 30,80 28,71 Q18,71 18,62 Z");
    internal static Geometry ShapeFor(string id)=>id switch{"Spark"=>Spark,"Cat"=>Cat,"Ghost"=>Ghost,_=>new EllipseGeometry(new Point(50,50),43,43)};
}

internal enum PetPresentation { IslandHead, FullCharacter }

internal sealed partial class AssistantOrb
{
    private static readonly List<WeakReference<AssistantOrb>> livePets=[];
    private PetPresentation presentation;
    internal PetPresentation Presentation {get=>presentation;set{if(presentation==value)return;presentation=value;InvalidateVisual();}}
    // Weak references include temporarily unloaded views without retaining windows.
    internal static void ApplyLivePetSettings(Settings settings)
    {
        for(int i=livePets.Count-1;i>=0;i--)
        {
            if(!livePets[i].TryGetTarget(out var pet)){livePets.RemoveAt(i);continue;}
            if(pet.PreviewSettings!=null||pet.PreviewMode)continue;
            pet.Character=settings.PetCharacter;pet.ReduceMotion=settings.ReduceMotion;pet.ApplyPetSettings();
        }
    }
    private string character=PetCharacters.Normalize((Application.Current as App)?.Settings?.PetCharacter);
    internal string Character {get=>character;set{value=PetCharacters.Normalize(value);if(character==value)return;character=value;InvalidateVisual();}}
    internal Settings? PreviewSettings { get; set; }
    private void DrawSelectedBody(DrawingContext dc,Pen border,Point center,double radius)
    {
        var preferences=PreviewSettings??(Application.Current as App)?.Settings;
        string color=preferences?.PetBodyColor??"#23262D";
        if(petBodyBrush==null||petBodyBrushKey!=color){petBodyBrushKey=color;petBodyBrush=Ink(color);}
        var fill=color=="#23262D"?body:petBodyBrush;
        if(character=="Orb")dc.DrawEllipse(fill,border,center,radius,radius);
        else
        {
        dc.PushTransform(new TranslateTransform(0,center.Y-50));
        dc.DrawGeometry(fill,border,PetCharacters.ShapeFor(character));
        dc.Pop();
        }
        if(preferences?.PetEditorHat==true)
        {dc.DrawRoundedRectangle(eyes,null,new Rect(30,12+center.Y-50,40,8),3,3);dc.DrawRoundedRectangle(eyes,null,new Rect(37,2+center.Y-50,26,15),4,4);}
        if(preferences?.PetEditorMood=="Happy"&&state==AssistantState.Idle&&EffectiveCountdownMood==null)
        {
            var smile=new StreamGeometry();using(var path=smile.Open()){path.BeginFigure(new Point(40,70+center.Y-50),false,false);path.QuadraticBezierTo(new Point(50,80+center.Y-50),new Point(60,70+center.Y-50),true,false);}smile.Freeze();dc.DrawGeometry(null,new Pen(eyes,2),smile);
        }
    }
    private string petBodyBrushKey="";
    private Brush? petBodyBrush;
    internal bool CanPlayDesktopCue=>IsLoaded&&IsVisible&&state==AssistantState.Idle&&!hovered&&!pressed&&Environment.TickCount64>=petGestureUntil;
    internal bool StaticDesktopScene=>(sceneCue is PetCue.CpuPeak or PetCue.Download or PetCue.IdlePlay)&&(reduceMotion||!Motion.Enabled);
    internal bool DownloadSceneActive=>sceneCue==PetCue.Download&&SceneProgress<1;
}

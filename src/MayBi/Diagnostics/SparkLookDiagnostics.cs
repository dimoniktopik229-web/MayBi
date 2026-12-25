using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Spark's shadow and the way between two poses, on the board of the approved mockup mk63-spark.
// profile: --diagnostics <dir> --isolated-diagnostics --spark-look-only
internal static class SparkLookDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        app.Settings.ReduceMotion=false;app.Settings.PetEditorMood="Calm";app.Settings.PetSparkAccessories=false;Accessibility.Configure(app.Settings);Motion.Configure(app.Settings);
        Directory.CreateDirectory(directory);
        AssistantOrb Pet(double size,double x,double y)
        {
            var pet=new AssistantOrb{Character="Spark",Presentation=PetPresentation.FullCharacter,PreviewMode=true,PreviewSettings=new Settings{PetCharacter="Spark",PetSparkAccessories=false},IsHitTestVisible=false,Width=size,Height=size,ReduceMotion=false};
            Canvas.SetLeft(pet,x);Canvas.SetTop(pet,y);return pet;
        }
        AssistantOrb large=Pet(650,110,50),small=Pet(130,860,524);
        var glow=new RadialGradientBrush(Color.FromRgb(103,96,90),Color.FromRgb(52,49,46)){Center=new Point(.42,.45),GradientOrigin=new Point(.42,.45),RadiusX=1,RadiusY=1};
        var board=new Canvas{Width=1060,Height=760,Background=glow};board.Children.Add(large);board.Children.Add(small);
        var window=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,ShowActivated=false,SizeToContent=SizeToContent.WidthAndHeight,Left=0,Top=0,Content=board};
        window.Show();await Task.Delay(500);
        try
        {
            void Pose(PetCue? cue,double p,double? moment)
            {
                foreach(var pet in new[]{large,small})
                {
                    pet.SparkPoseProgressForDiagnostics=moment;
                    if(cue is PetCue next){pet.StartPetScene(next,null,null,1600);pet.SeekPetScene(p);}else pet.StopCountdownGesture();
                    pet.InvalidateVisual();
                }
            }
            async Task Picture(string name){await Task.Delay(60);StartVisualDiagnostics.Save(board,Path.Combine(directory,"spark-"+name+".png"));}
            // Scene moments are those of the mockup: wave .9 s, walk 2.5 s, sleep 4.3 s.
            Pose(null,0,null);await Task.Delay(480);await Picture("1-idle");
            foreach(double q in new[]{.25,.5,.75}){Pose(null,0,null);await Task.Delay(480);Pose(PetCue.Wake,.34*q/2.6,q);await Picture($"2-to-wave-{q*100:00}");}
            Pose(PetCue.Wake,.42,null);await Picture("3-wave");
            foreach(double q in new[]{.25,.5,.75}){Pose(PetCue.Wake,.42,null);await Task.Delay(60);Pose(PetCue.IslandWalk,.34*q/1.8,q);await Picture($"4-to-walk-{q*100:00}");}
            Pose(PetCue.IslandWalk,.0625,null);await Picture("5-walk-left");
            Pose(PetCue.IslandWalk,.1875,null);await Picture("5-walk-right");
            foreach(double q in new[]{.25,.5,.75}){Pose(PetCue.IslandWalk,.0625,null);await Task.Delay(60);Pose(PetCue.Idle,.34*q/1.6,q);await Picture($"6-to-sleep-{q*100:00}");}
            Pose(PetCue.Idle,.5,null);await Picture("7-sleep");
            Pose(null,0,null);await Task.Delay(480);

            check("Animations are on for these pictures",Motion.Enabled);
            large.StartPetScene(PetCue.Wake,null,null,1600);await Task.Delay(90);
            check("A new pose of Spark flows in",large.SparkPoseChanging);
            await Task.Delay(700);check("The flow between poses comes to its end",!large.SparkPoseChanging);
            large.StopCountdownGesture();await Task.Delay(700);
            large.ReduceMotion=true;large.StartPetScene(PetCue.Idle,null,null,1600);await Task.Delay(60);
            check("Without motion Spark changes the pose at once",!large.SparkPoseChanging);
        }
        finally{window.Close();}
    }
}

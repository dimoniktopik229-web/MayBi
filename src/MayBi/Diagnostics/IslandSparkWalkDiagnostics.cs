using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace MayBi;

internal static class IslandSparkWalkDiagnostics
{
    internal static async Task Run(App app, OverlayWindow island, string directory, Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("The Spark walk requires isolated diagnostics.");

        app.Settings.SelectPetCharacter("Spark");
        app.Settings.PetLiveReactions=app.Settings.PetRareReactions=app.Settings.PetSparkIdleMotion=true;
        app.Settings.PetReactionChance=100;
        app.Settings.ReduceMotion=false;
        app.Notifications.Clear();
        app.ChangeSettings();
        island.Show();
        island.Collapse();
        await Task.Delay(350);

        double headOpacity=island.CountdownPet.Opacity;
        double[] times=[.45,1.3,2.52,4.33,5.74,7.9];
        Rect first=Rect.Empty,furthest=Rect.Empty;
        bool bounded=true,visible=true;
        for(int i=0;i<times.Length;i++)
        {
            visible &= island.DiagnosticIslandSparkWalk(times[i]);
            await island.Dispatcher.InvokeAsync(()=>{},System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Rect bounds=island.IslandSparkWalkBounds;
            if(i==0)first=bounds;
            if(i==3)furthest=bounds;
            bounded &= !bounds.IsEmpty&&bounds.Left>=0&&bounds.Top>=0&&bounds.Right<=island.PaintedWidth&&bounds.Bottom<=island.PaintedHeight;
            StartVisualDiagnostics.Save(island,Path.Combine(directory,$"island-spark-walk-{i+1:00}.png"),2);
        }

        check("Spark materializes and walks only inside the compact island",visible&&bounded);
        check("Spark walks away from the original head and returns",!first.IsEmpty&&!furthest.IsEmpty&&
            Math.Abs(first.Left-furthest.Left)>42&&Math.Abs(first.Left-island.IslandSparkWalkBounds.Left)<1);
        island.DiagnosticIslandSparkWalk(8.3);
        check("A completed Spark walk restores the original head",!island.IslandSparkWalkActive&&island.CountdownPet.Opacity==headOpacity);

        bool active=island.DiagnosticIslandSparkWalk(4.3);
        app.PetEvent(PetCue.TimerStart);
        check("A timer reaction cuts off the Spark walk and restores the head",active&&!island.IslandSparkWalkActive&&island.CountdownPet.Opacity==headOpacity);
        island.InterruptPetReaction();
        app.Settings.ReduceMotion=true;
        app.ChangeSettings();
        check("Reduced motion suppresses the compact Spark expedition",!island.DiagnosticIslandSparkWalk(2)&&!island.IslandSparkWalkActive);
    }
}

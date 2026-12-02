using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace MayBi;

internal static class PetCharactersDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Pet character fixtures require isolated diagnostics.");
        Directory.CreateDirectory(directory);var due=app.PowerTimer.Due;long session=app.PowerTimer.Reactions.Id;
        if(app.MainWindow is OverlayWindow island)
        {
            string original=app.Settings.PetCharacter;
            try
            {
                app.Settings.SelectPetCharacter("Spark");app.ChangeSettings();island.Show();island.Collapse();await Task.Delay(180);
                var pet=island.CountdownPet;
                check("Spark appears in the actual closed island with no connected AI provider",pet.Character=="Spark"&&pet.IsVisible&&pet.ActualWidth>0&&!app.Assistant.VoiceConnected);
                StartVisualDiagnostics.Save(island,Path.Combine(directory,"spark-closed-island.png"));
                check("Island renders the explicit head presentation",pet.Presentation==PetPresentation.IslandHead);
                using var chat=new AssistantView(app);var voice=new AssistantVoiceView(app);
                var surfaces=new System.Windows.Controls.Grid();surfaces.ColumnDefinitions.Add(new());surfaces.ColumnDefinitions.Add(new());surfaces.Children.Add(chat);System.Windows.Controls.Grid.SetColumn(voice,1);surfaces.Children.Add(voice);
                var liveWindow=new System.Windows.Window{Content=surfaces,Width=840,Height=600,ShowActivated=false,ShowInTaskbar=false};
                try
                {
                    liveWindow.Show();await Task.Delay(80);
                    app.Settings.SelectPetCharacter("Cat");app.ChangeSettings();await Task.Delay(40);
                    var native=Diagnostics.Descendants(surfaces).OfType<AssistantOrb>().ToArray();
                    check("Open chat and voice follow the applied pet",native.Length==2&&native.All(orb=>orb.Character=="Cat"));
                    surfaces.Children.Remove(voice);app.Settings.SelectPetCharacter("Spark");app.ChangeSettings();surfaces.Children.Add(voice);await Task.Delay(40);
                    check("Reattached voice and existing chat share Spark head",native.All(orb=>orb.Character=="Spark"&&orb.Presentation==PetPresentation.IslandHead));
                    StartVisualDiagnostics.Save(liveWindow,Path.Combine(directory,"spark-chat-and-voice.png"));
                    check("Pet surface changes do not start voice or screen capture",!app.Assistant.VoiceConnected&&!app.Assistant.Desktop.Sharing);
                }
                finally{liveWindow.Close();}

            }
            finally{app.Settings.SelectPetCharacter(original);app.ChangeSettings();}
        }
        var preferences=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(app.Settings))!;preferences.ReduceMotion=false;Motion.Configure(preferences);
        var window=new PetAnimationPreviewWindow(preferences){ShowInTaskbar=false};window.Show();await Task.Delay(100);var view=window.Preview;
        try
        {
            foreach(string character in PetCharacters.Ids)
            {
                view.SelectCharacter(character);view.Stop();view.UpdateLayout();
                StartVisualDiagnostics.Save(window,Path.Combine(directory,"character-"+character+"-rest.png"));
                check("Studio keeps a full character while island mock keeps the head",view.NativePet.Presentation==PetPresentation.IslandHead&&view.PreviewPet.Presentation==PetPresentation.FullCharacter);
                check("Preview uses selected native character at 26 and 112 DIP: "+character,view.NativePet.Character==character&&view.PreviewPet.Character==character&&view.NativePet.Width==26&&view.PreviewPet.Width==112);
                foreach(var cue in new[]{PetCue.CpuPeak,PetCue.Download,PetCue.IdlePlay})
                {
                    view.Cue(cue);foreach(double progress in new[]{.25,.52,.8})
                    {view.Seek(progress);await Task.Delay(25);StartVisualDiagnostics.Save(window,Path.Combine(directory,$"character-{character}-{cue}-{progress*100:00}.png"));}
                    check("New character scene uses the finite existing timeline: "+character+"/"+cue,view.PreviewPet.LastCue==cue&&Math.Abs(view.PreviewPet.SceneProgress-.8)<.001&&view.PreviewPet.ScenePaused);
                }
                foreach(var pack in Enum.GetValues<PowerReactionPack>())
                {view.SelectPack(pack);view.Phase(5);view.Seek(.52);check("Character retains timer pack and priority phase: "+character+"/"+pack,view.PreviewPet.CountdownPack==pack&&view.PreviewPet.CountdownMood==PowerCountdownMood.Burst);}
            }
            preferences.ReduceMotion=true;Motion.Configure(preferences);view.SelectCharacter("Ghost");view.Cue(PetCue.CpuPeak);await Task.Delay(30);
            check("Reduced motion keeps a static new-scene expression without rendering",view.PreviewPet.StaticDesktopScene&&!view.PreviewPet.Rendering&&view.PreviewPet.ScenePaused);
            StartVisualDiagnostics.Save(window,Path.Combine(directory,"character-Ghost-cpu-reduced.png"));
            check("Character previews never create or alter a production power timer",app.PowerTimer.Due==due&&app.PowerTimer.Reactions.Id==session);
        }
        finally{view.Dispose();window.Close();Motion.Configure(app.Settings);}
    }
}

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class PetCharactersDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Pet character fixtures require isolated diagnostics.");
        Directory.CreateDirectory(directory);var due=app.PowerTimer.Due;long session=app.PowerTimer.Reactions.Id;
        var freshStore=new Store(Path.Combine(directory,"fresh-profile"));
        check("The native store selects Spark when the settings file is absent",freshStore.Load<Settings>("settings").PetCharacter=="Spark");
        foreach(string oldPet in new[]{"Orb","Cat","Ghost"})
        {
            freshStore.Save("settings",new Settings{PetCharacter=oldPet});
            check("Opening an existing store preserves its pet: "+oldPet,freshStore.Load<Settings>("settings").PetCharacter==oldPet);
        }
        if(app.MainWindow is OverlayWindow island)
        {
            string original=app.Settings.PetCharacter;
            double originalHeight=app.Settings.Height;
            try
            {
                app.Settings.SelectPetCharacter("Spark");app.ChangeSettings();island.Show();island.Collapse();await Task.Delay(180);
                var pet=island.CountdownPet;
                check("Spark appears in the actual closed island with no connected AI provider",pet.Character=="Spark"&&pet.IsVisible&&pet.ActualWidth>0&&!app.Assistant.VoiceConnected);
                StartVisualDiagnostics.Save(island,Path.Combine(directory,"spark-closed-island.png"));
                check("Island head preserves high-quality bitmap downsampling",pet.Presentation==PetPresentation.IslandHead&&System.Windows.Media.RenderOptions.GetBitmapScalingMode(pet)==System.Windows.Media.BitmapScalingMode.HighQuality);
                check("Spark's head is noticeably larger in the island launcher",pet.SparkHeadMagnification>=1.25);
                StartVisualDiagnostics.Save(island,Path.Combine(directory,"spark-closed-island-125.png"),1.25);
                StartVisualDiagnostics.Save(island,Path.Combine(directory,"spark-closed-island-150.png"),1.5);
                pet.SetHover(true);await Task.Delay(200);
                CheckFace(pet,"default height while hovered",check);
                StartVisualDiagnostics.Save(island,Path.Combine(directory,"spark-closed-island-hover.png"));
                pet.SetHover(false);
                foreach(double height in new[]{28d,41d,52d})
                {
                    app.Settings.Height=height;
                    app.ChangeSettings();
                    island.UpdateLayout();
                    await Task.Delay(150);
                    CheckFace(pet,$"{height:0} DIP at rest",check);
                    StartVisualDiagnostics.Save(island,Path.Combine(directory,$"spark-island-{height:0}.png"));
                    pet.SetHover(true);
                    await Task.Delay(220);
                    CheckFace(pet,$"{height:0} DIP while hovered",check);
                    StartVisualDiagnostics.Save(island,Path.Combine(directory,$"spark-island-{height:0}-hover.png"));
                    pet.SetHover(false);
                }
                app.Settings.Height=originalHeight;app.ChangeSettings();await Task.Delay(220);
                int initialReactions=pet.EventReactions;
                app.PetEvent(PetCue.Search);await Task.Delay(260);
                check("A live MayBi event reaches the actual closed-island Spark",pet.EventReactions==initialReactions+1&&pet.LastCue==PetCue.Search);
                CheckFace(pet,"search reaction",check);
                StartVisualDiagnostics.Save(island,Path.Combine(directory,"spark-island-search.png"));
                app.InterruptPetReaction();
                bool originalPetMotion=app.Settings.PetEditorReduceMotion;
                bool originalIdle=app.Settings.PetSparkIdleMotion;
                bool originalFollow=app.Settings.PetSparkFollowPointer;
                try
                {
                    app.Settings.PetSparkIdleMotion=false;app.Settings.PetSparkFollowPointer=false;
                    app.ChangeSettings();pet.LookAt(1,.8);await Task.Delay(220);
                    check("Spark can rest without idle motion or cursor following",!pet.IdleAnimating&&pet.Gaze==new Point());
                    app.Settings.PetSparkFollowPointer=true;app.Settings.PetSparkIdleMotion=true;
                    app.Settings.PetEditorReduceMotion=true;app.ChangeSettings();
                    pet.LookAt(-1,.8);await Task.Delay(220);
                    check("The selected pet's reduced-motion setting prevents idle, blinks, and gaze",
                        pet.ReduceMotion&&!pet.IdleAnimating&&!pet.BlinkScheduled&&pet.Gaze==new Point());
                    StartVisualDiagnostics.Save(island,Path.Combine(directory,"spark-island-reduced.png"));
                }
                finally
                {
                    app.Settings.PetEditorReduceMotion=originalPetMotion;
                    app.Settings.PetSparkIdleMotion=originalIdle;
                    app.Settings.PetSparkFollowPointer=originalFollow;
                    app.ChangeSettings();
                }
                using var chat=new AssistantView(app);var voice=new AssistantVoiceView(app);
                var surfaces=new System.Windows.Controls.Grid();surfaces.ColumnDefinitions.Add(new());surfaces.ColumnDefinitions.Add(new());surfaces.Children.Add(chat);System.Windows.Controls.Grid.SetColumn(voice,1);surfaces.Children.Add(voice);
                var liveWindow=new System.Windows.Window{Content=surfaces,Width=840,Height=600,ShowActivated=false,ShowInTaskbar=false};
                try
                {
                    liveWindow.Show();await Task.Delay(80);
                    app.Settings.SelectPetCharacter("Cat");app.ChangeSettings();await Task.Delay(40);
                    var native=Diagnostics.Descendants(surfaces).OfType<AssistantOrb>().Where(orb=>orb.Presentation==PetPresentation.IslandHead).ToArray();
                    check("Open chat and voice follow the applied pet",native.Length==2&&native.All(orb=>orb.Character=="Cat"));
                    surfaces.Children.Remove(voice);app.Settings.SelectPetCharacter("Spark");app.ChangeSettings();surfaces.Children.Add(voice);await Task.Delay(40);
                    check("Reattached voice and existing chat share Spark head",native.All(orb=>orb.Character=="Spark"&&orb.Presentation==PetPresentation.IslandHead));
                    StartVisualDiagnostics.Save(liveWindow,Path.Combine(directory,"spark-chat-and-voice.png"));
                    foreach(string character in PetCharacters.Ids)
                    {
                        app.Settings.SelectPetCharacter(character);app.ChangeSettings();
                        await Task.Delay(45);
                        check("The visible island, chat and voice agree on "+character,
                            pet.IsVisible&&native.All(orb=>orb.Character==character)&&pet.Character==character);
                    }
                    check("Pet surface changes do not start voice or screen capture",!app.Assistant.VoiceConnected&&!app.Assistant.Desktop.Sharing);
                }
                finally{liveWindow.Close();}

            }
            finally{app.Settings.Height=originalHeight;app.Settings.SelectPetCharacter(original);app.ChangeSettings();}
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

    private static void CheckFace(AssistantOrb pet,string state,Action<string,bool> check)
    {
        Rect screen=Rect.Empty;
        Rect eyes=Rect.Empty;
        bool faceplate=false,body=false;
        void Read(Drawing drawing,Matrix transform)
        {
            if(drawing is DrawingGroup group)
            {
                var local=group.Transform?.Value??Matrix.Identity;
                local.Append(transform);
                foreach(var child in group.Children)Read(child,local);
                return;
            }
            if(drawing is ImageDrawing {ImageSource:BitmapImage image})
            {
                var name=image.UriSource?.OriginalString??"";
                faceplate|=name.EndsWith("/faceplate.png",StringComparison.Ordinal);
                body|=name.EndsWith("/body.png",StringComparison.Ordinal)||name.EndsWith("/arm-broad.png",StringComparison.Ordinal)||
                    name.EndsWith("/left-foot.png",StringComparison.Ordinal)||name.EndsWith("/right-foot.png",StringComparison.Ordinal);
            }
            if(drawing is GeometryDrawing {Brush:SolidColorBrush ink,Geometry:{} geometry})
            {
                var bounds=new MatrixTransform(transform).TransformBounds(geometry.Bounds);
                if(ink.Color==Color.FromRgb(21,22,24))screen.Union(bounds);
                if(ink.Color==Color.FromRgb(255,200,111))eyes.Union(bounds);
            }
        }
        if(VisualTreeHelper.GetDrawing(pet) is Drawing drawing)Read(drawing,Matrix.Identity);
        var host=new Rect(new Size(pet.ActualWidth,pet.ActualHeight));
        check("Spark draws its head without the body at "+state,faceplate&&!body);
        check("Spark keeps the entire display and eye pixels visible at "+state,
            !screen.IsEmpty&&!eyes.IsEmpty&&host.Contains(screen)&&host.Contains(eyes));
    }
}

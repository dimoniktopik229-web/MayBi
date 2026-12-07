using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class PetAnimationPreviewDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        island.Hide();var due=app.PowerTimer.Due;var action=app.PowerTimer.Action;long session=app.PowerTimer.Reactions.Id;
        app.Settings.SelectPetCharacter("Spark");
        CheckNamedTimerCues(app,check);
        CheckLocalCountdownCues(app,check);
        string settings=System.Text.Json.JsonSerializer.Serialize(app.Settings);app.Settings.ReduceMotion=false;Motion.Configure(app.Settings);
        if(Environment.GetCommandLineArgs().Contains("--pet-preview-accessibility")){app.Settings.AccessibilityTextScale=1.5;app.Settings.AccessibilityHighContrast=true;Accessibility.Configure(app.Settings);}
        var settingsWindow=new SettingsWindow(app);settingsWindow.Show();settingsWindow.OpenCategory("Appearance");await Task.Delay(100);
        var petSection=Diagnostics.Descendants(settingsWindow).OfType<Expander>().Single(e=>UI.Identity(e)=="section:Pet appearance");
        petSection.IsExpanded=true;settingsWindow.UpdateLayout();
        check("Pet preview entry is available from Settings Appearance",Diagnostics.Descendants(petSection).OfType<Button>().Any(b=>
            UI.Identity(b)=="illustrated-control:petAnimations"||System.Windows.Automation.AutomationProperties.GetName(b)==Localization.Text("Preview pet animations")));
        var window=new PetAnimationPreviewWindow(app.Settings){Owner=settingsWindow,ShowInTaskbar=false};var view=window.Preview;
        try
        {
            window.Show();await Task.Delay(150);view.SelectCharacter("Spark");
            int listIndex=0;foreach(var combo in Diagnostics.Descendants(window).OfType<ComboBox>().ToArray())
            {
                combo.BringIntoView();combo.IsDropDownOpen=true;await Task.Delay(100);
                var popup=(Popup)combo.Template.FindName("PART_Popup",combo);
                var popupBody=(FrameworkElement)popup.Child;
                StartVisualDiagnostics.Save(popupBody,Path.Combine(directory,$"preview-dropdown-{++listIndex}.png"));
                if(Accessibility.HighContrast)
                {
                    bool Same(Brush brush,Color color)=>brush is SolidColorBrush solid&&solid.Color==color;
                    var background=(Border)popupBody;
                    var selected=(ComboBoxItem)combo.ItemContainerGenerator.ContainerFromIndex(combo.SelectedIndex);
                    check("High contrast list uses system background and readable selected text: "+listIndex,
                        Same(background.Background,SystemColors.WindowColor)&&Same(combo.Foreground,SystemColors.WindowTextColor)&&
                        Same(selected.Foreground,SystemColors.HighlightTextColor)&&
                        Same((Brush)combo.FindResource("SelectionFill"),SystemColors.HighlightColor));
                }
                combo.IsDropDownOpen=false;
            }
            view.ControlsViewport.ScrollToTop();await Task.Delay(60);
            foreach(var pack in Enum.GetValues<PowerReactionPack>())
            {
                view.SelectPack(pack);
                foreach(int seconds in new[]{30,10,5}){view.Phase(seconds);view.Seek(.52);await Task.Delay(50);check($"Native preview {pack}/{seconds} selects real renderer phase",view.PreviewPet.CountdownPack==pack&&view.PreviewPet.CountdownMood==PowerCountdownState.Mood(seconds));StartVisualDiagnostics.Save(window,Path.Combine(directory,$"preview-{pack}-{seconds}.png"));}
            }
            foreach(var mode in Enum.GetValues<TimerAppearance>()){view.SelectAppearance(mode);view.Appearance();await Task.Delay(110);StartVisualDiagnostics.Save(window,Path.Combine(directory,$"appearance-{mode}-opening.png"));await Task.Delay(850);check("Native appearance finishes: "+mode,view.OvalVisible);view.CancelPreview();await Task.Delay(420);check("Native appearance cancels: "+mode,!view.OvalVisible);}
            foreach(var cue in Enum.GetValues<PetCue>())
            {
                int prior=view.PreviewPet.EventReactions;view.Cue(cue);view.Seek(.52);await Task.Delay(50);
                check("Native event preview plays "+cue,view.PreviewPet.EventReactions==prior+1&&view.PreviewPet.LastCue==cue);
                var frame=Path.Combine(directory,$"cue-{cue}.png");
                StartVisualDiagnostics.Save(window,frame);
                if(PetReactionPolicy.SparkOnly(cue))SaveNativeCrt(window,view.NativePet,frame,Path.Combine(directory,$"spark-crt-{cue}.png"));
            }
            view.SelectCharacter("Orb");int otherReactions=view.PreviewPet.EventReactions;view.Cue(PetCue.WindowFocus);
            check("The native Spark-only preview leaves other characters alone",view.PreviewPet.EventReactions==otherReactions);
            view.SelectCharacter("Spark");
            foreach(var pack in Enum.GetValues<PowerReactionPack>()){view.SelectPack(pack);view.CancelPreview();await Task.Delay(200);StartVisualDiagnostics.Save(window,Path.Combine(directory,$"cancel-{pack}.png"));check("Pack cancellation returns calm expression: "+pack,view.PreviewPet.CountdownMood==null);}
            int before=view.PreviewPet.CountdownScenes;view.Rare();await Task.Delay(350);check("Rare scene preview uses real pet animation",view.PreviewPet.CountdownScenes==before+1);StartVisualDiagnostics.Save(window,Path.Combine(directory,"preview-rare.png"));
            var fingerprints=new System.Collections.Generic.HashSet<string>();
            string Fingerprint(FrameworkElement element)
            {
                var image=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth),(int)Math.Ceiling(window.ActualHeight),96,96,PixelFormats.Pbgra32);image.Render(window);
                var origin=element.TransformToAncestor(window).Transform(new Point());
                var pixels=new byte[4096];image.CopyPixels(new Int32Rect((int)Math.Floor(origin.X),(int)Math.Floor(origin.Y),32,32),pixels,128,0);
                return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(pixels));
            }
            foreach(var rare in Enum.GetValues<PetRareScene>())
            {
                view.SelectRare(rare);view.Rare();view.Seek(.55);await Task.Delay(40);StartVisualDiagnostics.Save(window,Path.Combine(directory,$"rare-{rare}.png"));fingerprints.Add(Fingerprint(view.NativePet));
                for(int i=0;i<20;i++){view.Seek(i/20d);await Task.Delay(25);StartVisualDiagnostics.Save(window,Path.Combine(directory,$"film-{rare}-{i:00}.png"));}
            }
            check("All three rare scenes have different native-size pixels",fingerprints.Count==3);
            foreach(var pack in Enum.GetValues<PowerReactionPack>())
            {
                view.SelectPack(pack);view.Phase(5);
                for(int i=0;i<20;i++){view.Seek(i/20d);await Task.Delay(25);StartVisualDiagnostics.Save(window,Path.Combine(directory,$"film-{pack}-{i:00}.png"));}
            }
            fingerprints.Clear();foreach(var cue in Enum.GetValues<PetCue>()){view.Cue(cue);view.Seek(.52);await Task.Delay(25);fingerprints.Add(Fingerprint(view.NativePet));}
            check("Every event reaction is visually distinct at 32 DIP",fingerprints.Count==Enum.GetValues<PetCue>().Length);
            view.Cue(PetCue.Music);view.Seek(.4);await Task.Delay(40);string frozen=Fingerprint(view.NativePet);await Task.Delay(300);check("Paused frame stays fixed with no blink overwrite",frozen==Fingerprint(view.NativePet));view.Resume();await Task.Delay(200);check("Resuming advances the same scene",view.PreviewPet.SceneProgress>.4);
            view.SceneViewport.Background=UI.Brush("#59616D");foreach(var mode in Enum.GetValues<TimerAppearance>()){view.SelectAppearance(mode);view.Appearance();foreach(double p in new[]{0d,.25,.5,.75,1}){view.Seek(p);await Task.Delay(40);StartVisualDiagnostics.Save(window,Path.Combine(directory,$"material-{mode}-{p*100:000}.png"));}}
            foreach(var mode in new[]{TimerAppearance.Spring,TimerAppearance.Quiet}){view.SelectAppearance(mode);view.Appearance();for(int frame=0;frame<20;frame++){await Task.Delay(40);StartVisualDiagnostics.Save(window,Path.Combine(directory,$"reveal-{mode}-{frame:00}.png"));}}
            view.Sequence();await Task.Delay(80);view.Phase(5);await Task.Delay(1200);check("An interrupted sequence cannot overwrite a newly selected phase",view.PreviewPet.CountdownMood==PowerCountdownMood.Burst&&!view.Playing);
            view.Appearance();await Task.Delay(50);view.Stop();await Task.Delay(450);check("Stopping appearance rejects late completions",view.OvalVisible&&view.PreviewPet.CountdownMood==null);
            view.CancelPreview();await Task.Delay(420);check("Cancellation preview hides its own oval",!view.OvalVisible);
            view.Rare();await Task.Delay(50);view.Stop();check("Stop restores calm pet and clears playback",view.PreviewPet.CountdownMood==null&&!view.Playing);
            window.Width=360;window.Height=420;window.UpdateLayout();StartVisualDiagnostics.Save(window,Path.Combine(directory,"preview-narrow.png"));
            var viewport=view.ControlsViewport;check("Narrow preview stays within horizontal viewport",view.ActualWidth<=window.ActualWidth+.5);
            bool reachable=true;foreach(var control in Diagnostics.Descendants(viewport).OfType<Control>().Where(c=>c is Button or ComboBox&&c.IsEnabled&&c.Focusable).ToArray())
            {reachable&=control.Focus();control.BringIntoView();await Task.Delay(20);window.UpdateLayout();var bounds=control.TransformToAncestor(viewport).TransformBounds(new Rect(control.RenderSize));reachable&=bounds.Top>=-.5&&bounds.Bottom<=viewport.ActualHeight+.5;}
            check("Every narrow preview control can receive focus and scroll fully into view",reachable);viewport.ScrollToBottom();await Task.Delay(50);StartVisualDiagnostics.Save(window,Path.Combine(directory,"preview-narrow-bottom.png"));

            app.Settings.ReduceMotion=true;Motion.Configure(app.Settings);view.Phase(5);int scenes=view.PreviewPet.CountdownScenes;view.Rare();check("Reduced motion keeps controls but suppresses rare motion",view.PreviewPet.CountdownScenes==scenes);StartVisualDiagnostics.Save(window,Path.Combine(directory,"preview-reduced-motion.png"));
            check("Every preview action leaves the production power timer untouched",app.PowerTimer.Due==due&&app.PowerTimer.Action==action&&app.PowerTimer.Reactions.Id==session);
        }
        finally
        {
            view.Dispose();window.Close();settingsWindow.Close();app.Settings.ReduceMotion=System.Text.Json.JsonSerializer.Deserialize<Settings>(settings)!.ReduceMotion;Motion.Configure(app.Settings);
        }
        check("Preview lifecycle leaves production timer untouched after closing",app.PowerTimer.Due==due&&app.PowerTimer.Reactions.Id==session);
    }

    private static void SaveNativeCrt(Window window,FrameworkElement pet,string frame,string path)
    {
        var bounds=pet.TransformToAncestor(window).TransformBounds(new Rect(pet.RenderSize));
        var source=new BitmapImage();source.BeginInit();source.CacheOption=BitmapCacheOption.OnLoad;source.UriSource=new Uri(frame);source.EndInit();
        int x=Math.Max(0,(int)Math.Floor(bounds.X)),y=Math.Max(0,(int)Math.Floor(bounds.Y));
        int width=Math.Min(source.PixelWidth-x,(int)Math.Ceiling(bounds.Width)),height=Math.Min(source.PixelHeight-y,(int)Math.Ceiling(bounds.Height));
        if(width<=0||height<=0)throw new InvalidOperationException("The compact CRT is outside the animation preview.");
        var crop=new CroppedBitmap(source,new Int32Rect(x,y,width,height));
        var drawing=new DrawingVisual();RenderOptions.SetBitmapScalingMode(drawing,BitmapScalingMode.NearestNeighbor);
        using(var dc=drawing.RenderOpen())dc.DrawImage(crop,new Rect(0,0,width*4,height*4));
        var result=new RenderTargetBitmap(width*4,height*4,96,96,PixelFormats.Pbgra32);result.Render(drawing);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(result));
        using var output=File.Create(path);encoder.Save(output);
    }

    private static void CheckNamedTimerCues(App app,Action<string,bool> check)
    {
        var cues=new System.Collections.Generic.List<PetCue>();
        app.PetReaction+=cues.Add;
        try
        {
            bool started=app.TryStartNamedTimer("Synthetic timer",60,false);
            var clock=app.Session.NamedTimers.Single();
            app.ToggleNamedTimer(clock.Id);app.ToggleNamedTimer(clock.Id);app.CancelNamedTimer(clock.Id);
            app.TryStartNamedTimer("Synthetic completion",60,false);
            app.Session.NamedTimers.Single().Clock.Start(1,DateTimeOffset.UtcNow.AddSeconds(-2));
            app.CheckCountdowns();app.CheckCountdowns();
            check("Real named timer actions dispatch Spark's lifecycle cues exactly once",started &&
                cues.Where(cue=>cue!=PetCue.Notification).SequenceEqual(new[]{PetCue.TimerStart,PetCue.TimerPause,PetCue.TimerResume,PetCue.TimerCancel,PetCue.TimerStart,PetCue.TimerFinished}));
        }
        finally { app.PetReaction-=cues.Add;app.Notifications.Clear(); }
    }

    private static void CheckLocalCountdownCues(App app,Action<string,bool> check)
    {
        var cues=new System.Collections.Generic.List<PetCue>();
        app.PetReaction+=cues.Add;
        try
        {
            foreach(var clock in new[]{app.Session.Timer,app.Session.Focus})
            {
                var now=DateTimeOffset.UtcNow;
                app.ChangePetCountdown(clock,()=>clock.Start(60,now));
                app.ChangePetCountdown(clock,()=>clock.Pause(now));
                app.ChangePetCountdown(clock,()=>clock.Resume(now));
                app.ChangePetCountdown(clock,clock.Reset);
                app.ChangePetCountdown(clock,clock.Reset);
            }
            PetCue[] expected=[PetCue.TimerStart,PetCue.TimerPause,PetCue.TimerResume,PetCue.TimerCancel];
            check("The standard timer and focus dispatch start, pause, resume and cancel once",cues.SequenceEqual(expected.Concat(expected)));
            app.Settings.SelectPetCharacter("Orb");cues.Clear();
            app.TryStartNamedTimer("Synthetic timer without Spark",60,false);
            app.CancelNamedTimer(app.Session.NamedTimers.Single().Id);
            check("New standalone timer animations belong only to Spark",cues.Count==0);
        }
        finally { app.Settings.SelectPetCharacter("Spark");app.PetReaction-=cues.Add; }
    }
}

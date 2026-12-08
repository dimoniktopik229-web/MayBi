using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

internal static class PetAnimationPreviewDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        island.Hide();var due=app.PowerTimer.Due;var action=app.PowerTimer.Action;long session=app.PowerTimer.Reactions.Id;
        string settings=System.Text.Json.JsonSerializer.Serialize(app.Settings);app.Settings.ReduceMotion=false;Motion.Configure(app.Settings);
        if(Environment.GetCommandLineArgs().Contains("--pet-preview-russian")){app.Settings.UiLanguage="ru";Localization.Configure(app.Settings);}
        if(Environment.GetCommandLineArgs().Contains("--pet-preview-accessibility")){app.Settings.AccessibilityTextScale=1.5;app.Settings.AccessibilityHighContrast=true;Accessibility.Configure(app.Settings);}
        string originalPet=app.Settings.PetCharacter;
        app.Settings.SelectPetCharacter("Spark");
        try
        {
            CheckNamedTimerCues(app,check);
            CheckLocalCountdownCues(app,check);
        }
        finally { app.Settings.SelectPetCharacter(originalPet); }
        var settingsWindow=new SettingsWindow(app);settingsWindow.Show();settingsWindow.OpenCategory("IslandPet");await Task.Delay(100);
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var page=(Panel)typeof(SettingsWindow).GetField("page",flags)!.GetValue(settingsWindow)!;
        var petSection=SettingsWindow.SettingTree(page).OfType<Expander>().Single(e=>UI.Identity(e)=="section:Pet appearance");
        petSection.IsExpanded=true;
        await settingsWindow.Dispatcher.InvokeAsync(settingsWindow.UpdateLayout,System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        // Expanding a workspace tile moves its controls into the shared inspector host.
        var editor=Diagnostics.Descendants(settingsWindow).OfType<Border>().Single(control=>UI.Identity(control)=="settings-editor");
        var entry=Diagnostics.Descendants(editor).OfType<Button>().SingleOrDefault(b=>
            UI.Identity(b) is "illustrated-control:petAnimations" or "Preview pet animations");
        entry?.BringIntoView();settingsWindow.UpdateLayout();
        check("Pet preview entry is available from the Island pet category",entry is {IsEnabled:true,IsVisible:true});
        if(entry==null)throw new InvalidOperationException("The Island pet category has no pet animation preview command.");
        // Invoke the settings command, including its draft and owner wiring, rather than constructing a replacement.
        _ = settingsWindow.Dispatcher.BeginInvoke(new Action(()=>entry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent))));
        PetAnimationPreviewWindow? opened=null;
        var opening=System.Diagnostics.Stopwatch.StartNew();
        while(opened==null&&opening.ElapsedMilliseconds<1500)
        {
            await Task.Delay(20);
            opened=Application.Current.Windows.OfType<PetAnimationPreviewWindow>().SingleOrDefault(candidate=>candidate.Owner==settingsWindow&&candidate.IsVisible);
        }
        check("The Island pet category opens the native animation player",opened!=null);
        var window=opened??throw new InvalidOperationException("Pet animation preview command did not open its native window.");var view=window.Preview;
        async Task CheckCancellation(string label)
        {
            var elapsed=System.Diagnostics.Stopwatch.StartNew();view.CancelPreview();
            // Wait for complete disappearance, not merely a first frame below the visible threshold.
            while(!view.OvalHidden&&elapsed.ElapsedMilliseconds<1000)await Task.Delay(20);
            File.AppendAllText(Path.Combine(directory,"cancellation-timing.txt"),$"{label}: hidden={view.OvalHidden}; elapsed={elapsed.ElapsedMilliseconds} ms{Environment.NewLine}");
            check(label,view.OvalHidden);
            await Task.Delay(120);
            check(label+" remains hidden after completion",view.OvalHidden);
        }
        try
        {
            await Task.Delay(150);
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
            view.SelectCharacter("Spark");view.Cue(PetCue.Wake);view.Seek(.5);
            StartVisualDiagnostics.Save(window,Path.Combine(directory,"preview-studio-wide.png"));
            foreach(var pack in Enum.GetValues<PowerReactionPack>())
            {
                view.SelectPack(pack);
                foreach(int seconds in new[]{30,10,5}){view.Phase(seconds);view.Seek(.52);await Task.Delay(50);check($"Native preview {pack}/{seconds} selects real renderer phase",view.PreviewPet.CountdownPack==pack&&view.PreviewPet.CountdownMood==PowerCountdownState.Mood(seconds));StartVisualDiagnostics.Save(window,Path.Combine(directory,$"preview-{pack}-{seconds}.png"));}
            }
            foreach(var mode in Enum.GetValues<TimerAppearance>()){view.SelectAppearance(mode);view.Appearance();await Task.Delay(110);StartVisualDiagnostics.Save(window,Path.Combine(directory,$"appearance-{mode}-opening.png"));await Task.Delay(850);check("Native appearance finishes: "+mode,view.OvalVisible);await CheckCancellation("Native appearance cancels: "+mode);}
            foreach(var cue in Enum.GetValues<PetCue>())
            {
                int prior=view.PreviewPet.EventReactions;
                view.Cue(cue);view.Seek(.52);
                await Task.Delay(50);
                check("Native event preview plays "+cue,view.PreviewPet.EventReactions==prior+1&&view.PreviewPet.LastCue==cue);
                StartVisualDiagnostics.Save(window,Path.Combine(directory,$"cue-{cue}.png"));
            }
            view.Cue(PetCue.IslandWalk);
            view.Seek(.16);double walkStart=view.IslandWalkerX;
            view.Seek(.52);double walkEnd=view.IslandWalkerX;
            view.Seek(.89);
            check("The studio Island walk leaves its native slot and returns",walkStart-walkEnd>42&&Math.Abs(walkStart-view.IslandWalkerX)<1);
            view.SelectCharacter("Orb");
            int otherReactions=view.PreviewPet.EventReactions;
            view.Cue(PetCue.WindowFocus);
            check("Spark-only reactions are excluded from other pets",view.PreviewPet.EventReactions==otherReactions);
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
            await CheckCancellation("Cancellation preview hides its own oval");
            view.Rare();await Task.Delay(50);view.Stop();check("Stop restores calm pet and clears playback",view.PreviewPet.CountdownMood==null&&!view.Playing);
            window.Width=700;window.Height=600;window.UpdateLayout();
            view.SceneViewport.ClearValue(Panel.BackgroundProperty);
            StartVisualDiagnostics.Save(window,Path.Combine(directory,"preview-studio-single-column.png"));
            window.Width=360;window.Height=420;window.UpdateLayout();view.Cue(PetCue.Wake);view.Seek(.4);await Task.Delay(70);
            StartVisualDiagnostics.Save(window,Path.Combine(directory,"preview-narrow.png"));
            var petBounds=view.PreviewPet.TransformToAncestor(view).TransformBounds(new Rect(view.PreviewPet.RenderSize));
            check("The narrow scene displays the enlarged pet",petBounds.Width>=36&&petBounds.Height>=36);
            var viewport=view.ControlsViewport;check("Narrow preview stays within horizontal viewport",view.ActualWidth<=window.ActualWidth+.5);
            bool reachable=true;foreach(var control in Diagnostics.Descendants(viewport).OfType<Control>().Where(c=>c is Button or ComboBox&&c.IsEnabled&&c.Focusable).ToArray())
            {reachable&=control.Focus();control.BringIntoView();await Task.Delay(20);window.UpdateLayout();var bounds=control.TransformToAncestor(viewport).TransformBounds(new Rect(control.RenderSize));reachable&=bounds.Top>=-.5&&bounds.Bottom<=viewport.ActualHeight+.5;}
            check("Every narrow preview control can receive focus and scroll fully into view",reachable);viewport.ScrollToBottom();await Task.Delay(50);StartVisualDiagnostics.Save(window,Path.Combine(directory,"preview-narrow-bottom.png"));

            app.Settings.ReduceMotion=true;Motion.Configure(app.Settings);view.Phase(5);int scenes=view.PreviewPet.CountdownScenes;view.Rare();check("Reduced motion keeps controls but suppresses rare motion",view.PreviewPet.CountdownScenes==scenes);StartVisualDiagnostics.Save(window,Path.Combine(directory,"preview-reduced-motion.png"));
            check("Every preview action leaves the production power timer untouched",app.PowerTimer.Due==due&&app.PowerTimer.Action==action&&app.PowerTimer.Reactions.Id==session);
        }
        finally
        {
            view.Dispose();window.Close();app.Settings.ReduceMotion=System.Text.Json.JsonSerializer.Deserialize<Settings>(settings)!.ReduceMotion;Motion.Configure(app.Settings);
        }
        check("Preview lifecycle leaves production timer untouched after closing",app.PowerTimer.Due==due&&app.PowerTimer.Reactions.Id==session);
        try
        {
            var original=app.Settings.StartMenuIconStyle;
            settingsWindow.OpenSettingsSearchResult(new("Preview Start animations","StartPet","Start mascot","Preview Start animations",""));
            await Task.Delay(150);
            var startEntry=Diagnostics.Descendants(settingsWindow).OfType<Button>().Single(button=>UI.Identity(button)=="Preview Start animations");
            _=settingsWindow.Dispatcher.BeginInvoke(new Action(()=>startEntry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent))));
            await Task.Delay(180);
            var start=Application.Current.Windows.OfType<StartPetPreviewWindow>().Single(candidate=>candidate.Owner==settingsWindow&&candidate.IsVisible);
            try
            {
                var picker=Diagnostics.Descendants(start).OfType<ComboBox>().Single(choice=>UI.Identity(choice)=="Start icon");
                picker.SelectedIndex=Array.IndexOf(CornerStartIcon.Styles,CornerStartIcon.SparkStyle);
                Button Control(string id)=>Diagnostics.Descendants(start).OfType<Button>().Single(button=>UI.Identity(button)==id);
                var spark=Diagnostics.Descendants(start).OfType<CornerStartSpark>().Single();
                Control("Look toward Start").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var turning=System.Diagnostics.Stopwatch.StartNew();
                while(Math.Abs(spark.HeadTurn)<4.9&&turning.ElapsedMilliseconds<1500)await Task.Delay(20);
                check("Start animation studio turns the real corner Spark renderer",Math.Abs(spark.HeadTurn)>=4.9);
                StartVisualDiagnostics.Save(start,Path.Combine(directory,"preview-start-look.png"));
                if(Motion.Enabled&&!app.Settings.ReduceMotion)
                {
                    Control("Swing feet").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await Task.Delay(260);
                    check("Start animation studio plays the native foot swing",Math.Abs(spark.LeftFootSwing)>.5);
                }
                Control("Stop preview").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                check("Stopping Start preview returns Spark to rest",Math.Abs(spark.HeadTurn)<.01&&Math.Abs(spark.LeftFootSwing)<.01);
                var expeditions=Diagnostics.Descendants(start).OfType<ComboBox>().Single(choice=>UI.Identity(choice)=="Spark expeditions");
                var timeline=Diagnostics.Descendants(start).OfType<Slider>().Single(control=>UI.Identity(control)=="Expedition timeline");
                var paths=new System.Collections.Generic.HashSet<Point>();
                for(int scene=0;scene<expeditions.Items.Count;scene++)
                {
                    expeditions.SelectedIndex=scene;
                    timeline.Value=.48;
                    await Task.Delay(25);
                    paths.Add(start.ExpeditionCenter);
                    StartVisualDiagnostics.Save(start,Path.Combine(directory,$"start-studio-expedition-{scene+1}.png"));
                }
                check("All six native Start scenarios can be scrubbed safely within the studio",
                    start.ExpeditionVisible&&paths.Count==expeditions.Items.Count&&expeditions.Items.Count==6&&
                    !Application.Current.Windows.OfType<StartExpeditionWindow>().Any());
                Control("Stop preview").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                check("Stopping an expedition restores the Start studio character",!start.ExpeditionVisible);
                picker.SelectedIndex=Array.IndexOf(CornerStartIcon.Styles,"WindowsBlue");
                check("Start studio selects a different trigger without applying the icon",Control("Hover highlight").IsVisible&&app.Settings.StartMenuIconStyle==original);
                start.Width=360;start.Height=420;start.UpdateLayout();
                StartVisualDiagnostics.Save(start,Path.Combine(directory,"preview-start-narrow.png"));
            }
            finally{start.Close();}
        }
        finally{settingsWindow.Close();}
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

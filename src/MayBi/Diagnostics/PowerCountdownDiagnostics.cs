using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class PowerCountdownDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        app.Settings.ReduceMotion=false;app.Settings.HideFullscreen=app.Settings.HideMaximized=app.Settings.AlwaysTucked=false;app.Settings.DockEdge="Top";app.Settings.Width=400;app.Settings.Height=42;app.Assistant.Options.IslandCharacter=true;app.ChangeSettings();island.Collapse();await Task.Delay(400);
        int executions=0;using var timer=new StartPowerTimer(_=>executions++,ex=>throw ex,_=>0);island.DiagnosticPowerCountdown(timer);
        var now=DateTimeOffset.UtcNow;timer.Schedule(StartPowerAction.Restart,2,now,automatic:false);await Task.Delay(100);
        var drop=island.PowerCountdown;check("Power countdown appears beside the closed island",drop?.IsVisible==true);
        if(drop==null)return;
        check("Countdown numbers wait until the drop opens",!Motion.Enabled||!drop.NumbersVisible);await Task.Delay(850);check("Countdown numbers appear after opening",drop.NumbersVisible);
        check("Countdown is physically right of the pet or island anchor",!drop.OnLeft&&drop.ScreenBounds.Left>=island.PowerCountdownAnchor.Right+PowerDropPlacement.Gap-1);
        void Capture(string file,double seconds){island.DiagnosticPetCountdown(seconds);StartVisualDiagnostics.Save(drop,Path.Combine(directory,file),backdrop:UI.Brush("#59616D"));}
        Capture("countdown-calm.png",95);check("Countdown shows accurate minute and second text",drop.DisplayedTime=="01:35");
        Capture("countdown-worried.png",30);island.DiagnosticPetCountdown(30);check("Countdown becomes worried at thirty seconds",drop.DisplayedMood==PowerCountdownMood.Worried&&island.CountdownPet.CountdownMood==PowerCountdownMood.Worried);await Task.Delay(100);Joined(drop,island.CountdownPet,Path.Combine(directory,"joined-worried.png"));
        Capture("countdown-panic.png",10);island.DiagnosticPetCountdown(10);check("Countdown panics in the last ten seconds",drop.DisplayedMood==PowerCountdownMood.Panic&&island.CountdownPet.CountdownMood==PowerCountdownMood.Panic);
        island.DiagnosticPetCountdown(5);await Task.Delay(80);StartVisualDiagnostics.Save(drop,Path.Combine(directory,"countdown-burst.png"),backdrop:UI.Brush("#59616D"));
        island.DiagnosticPetCountdown(4);await Task.Delay(430);StartVisualDiagnostics.Save(drop,Path.Combine(directory,"countdown-final.png"),backdrop:UI.Brush("#59616D"));
        check("Countdown bursts once and remains readable",drop.BurstCount==1&&drop.DisplayedTime=="00:04");
        island.DiagnosticPetCountdown(4);await Task.Delay(180);StartVisualDiagnostics.Save(island.CountdownPet,Path.Combine(directory,"pet-final.png"),3,backdrop:UI.Brush("#59616D"));Joined(drop,island.CountdownPet,Path.Combine(directory,"joined-final.png"));check("Existing island pet receives countdown reactions",island.CountdownPet.CountdownMood==PowerCountdownMood.Burst&&(!Motion.Enabled||island.CountdownPet.CountdownReactions>=3));
        var menu=new CornerStartWindow(app,true);try{menu.Show();menu.Open(false);await Task.Delay(380);menu.DiagnosticShowPower(timer);menu.Collapse();await Task.Delay(300);check("Power countdown continues after Start closes",timer.Due!=null&&drop.IsVisible);}finally{menu.DisposeMenu();}
        // DisposeMenu owns this synthetic timer, so start a separate manual-clock timer for cancellation.
        using var second=new StartPowerTimer(_=>executions++,ex=>throw ex);island.DiagnosticPowerCountdown(second);second.Schedule(StartPowerAction.Sleep,1,DateTimeOffset.UtcNow,automatic:false);await Task.Delay(250);
        island.PowerCountdown?.DiagnosticCancel();await Task.Delay(110);check("Cancellation retracts the drop before hiding",!Motion.Enabled||island.PowerCountdown is {IsVisible:true,RevealProgress:<1});await Task.Delay(290);check("Timer cancellation clears the countdown drop",second.Due==null&&island.PowerCountdown?.IsVisible==false);check("Cancellation restores the pet",island.CountdownPet.CountdownMood==null);
        second.Schedule(StartPowerAction.Sleep,1,DateTimeOffset.UtcNow,automatic:false);second.Cancel();second.Schedule(StartPowerAction.Sleep,1,DateTimeOffset.UtcNow,automatic:false);await Task.Delay(220);check("Replacing a timer during drop dismissal keeps the new drop",island.PowerCountdown?.IsVisible==true);
        app.Settings.ReduceMotion=true;Motion.Configure(app.Settings);island.PowerCountdown?.Update(second,second.Due!.Value.AddSeconds(-5));second.Cancel();check("Reduced-motion countdown hides without animation",island.PowerCountdown?.IsVisible==false);
        app.Settings.ReduceMotion=false;Motion.Configure(app.Settings);
        foreach(string style in new[]{"Glass","Light","Dark"})
        foreach(var appearance in Enum.GetValues<TimerAppearance>())
        {
            app.Settings.MayFinderStyle=style;app.ChangeSettings();
            using var fixture=new StartPowerTimer(_=>executions++,ex=>throw ex,_=>0,()=>appearance.ToString(),()=>0);
            island.DiagnosticPowerCountdown(fixture);fixture.ScheduleDuration(StartPowerAction.Restart,TimeSpan.FromMinutes(5),DateTimeOffset.UtcNow,false);await Task.Delay(850);
            var live=island.PowerCountdown!;live.RefreshMaterial();
            var label=$"{style}-{appearance}";StartVisualDiagnostics.Save(live,Path.Combine(directory,"material-"+label+".png"),backdrop:UI.Brush("#59616D"));
            check(label+" countdown shares capsule fill and readable theme ink",ReferenceEquals(live.MaterialFill,MayFinderAppearance.Capsule)&&ReferenceEquals(live.MaterialInk,MayFinderAppearance.Ink)&&live.DisplayedTime=="05:00");
            check(label+" keeps its selected animation",fixture.Reactions.Appearance==appearance&&live.RevealProgress==1);
            fixture.Cancel();await Task.Delay(390);
        }
        app.Settings.MayFinderStyle="Glass";app.ChangeSettings();
        foreach(var pack in Enum.GetValues<PowerReactionPack>())
        {
            using var fixture=new StartPowerTimer(_=>executions++,ex=>throw ex,max=>max==4?(int)pack:0);island.DiagnosticPowerCountdown(fixture);fixture.ScheduleDuration(StartPowerAction.Restart,TimeSpan.FromMinutes(5),DateTimeOffset.UtcNow,false);await Task.Delay(400);
            foreach(int remaining in new[]{30,10,5})
            {
                island.DiagnosticPetCountdown(remaining);await Task.Delay(170);Joined(island.PowerCountdown!,island.CountdownPet,Path.Combine(directory,$"pack-{pack}-{remaining}.png"));
                var pose=(ScaleTransform)typeof(AssistantOrb).GetField("squash",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(island.CountdownPet)!;
                File.AppendAllText(Path.Combine(directory,"poses.txt"),$"{pack}/{remaining}: layout={island.CountdownPet.ActualWidth}x{island.CountdownPet.ActualHeight}, scale={pose.ScaleX:0.###},{pose.ScaleY:0.###}\n");
                StartVisualDiagnostics.Save(island.CountdownPet,Path.Combine(directory,$"face-{pack}-{remaining}.png"),3,backdrop:UI.Brush("#59616D"));
            }
            check("Session pack survives stage updates: "+pack,island.CountdownPet.CountdownPack==pack&&fixture.Reactions.Pack==pack);
            fixture.Cancel();await Task.Delay(380);check("Pack cancellation restores original pet: "+pack,island.CountdownPet.CountdownMood==null);
        }
        using(var fixture=new StartPowerTimer(_=>executions++,ex=>throw ex,_=>0))
        {
            island.DiagnosticPowerCountdown(fixture);fixture.ScheduleDuration(StartPowerAction.Restart,TimeSpan.FromDays(1),DateTimeOffset.UtcNow,false);await Task.Delay(420);island.DiagnosticPetCountdown(86400);
            foreach(double dpi in new[]{1d,1.25,1.5,2})StartVisualDiagnostics.Save(island.PowerCountdown!,Path.Combine(directory,$"hours-{dpi*100:0}.png"),dpi,backdrop:UI.Brush("#59616D"));
            var originalDue=fixture.Due;island.Hide();fixture.Tick(DateTimeOffset.UtcNow);check("Hidden island hides oval without cancelling timer",island.PowerCountdown?.IsVisible==false&&fixture.Due==originalDue);island.Show();fixture.Tick(DateTimeOffset.UtcNow);await Task.Delay(420);
            island.Reveal(false);fixture.Tick(DateTimeOffset.UtcNow);check("Expanded island hides oval without cancelling timer",island.PowerCountdown?.IsVisible==false&&fixture.Due==originalDue);island.Collapse();await Task.Delay(420);fixture.Tick(DateTimeOffset.UtcNow);await Task.Delay(420);island.DiagnosticPetCountdown(86400);
            check("Hour format fits without shrinking below readable size",island.PowerCountdown!.DisplayedTime=="24:00:00");
            var due=fixture.Due;var action=fixture.Action;island.DiagnosticPetCountdown(86379);await Task.Delay(100);
            check("Rare scene leaves the real deadline and action unchanged",fixture.Due==due&&fixture.Action==action&&fixture.Reactions.SceneConsumed);
            for(int frame=0;frame<5;frame++){Joined(island.PowerCountdown!,island.CountdownPet,Path.Combine(directory,$"scene-{frame}.png"));await Task.Delay(250);}fixture.Cancel();
        }
        using(var edgeTimer=new StartPowerTimer(_=>executions++,ex=>throw ex,_=>0))
        {
            island.DiagnosticPowerCountdown(edgeTimer);edgeTimer.ScheduleDuration(StartPowerAction.Restart,TimeSpan.FromMinutes(5),DateTimeOffset.UtcNow,false);await Task.Delay(850);var edge=island.PowerCountdown!;
            var work=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)edge.ScreenBounds.X,(int)edge.ScreenBounds.Y)).WorkingArea;var area=new Rect(work.X,work.Y,work.Width,work.Height);
            foreach(bool bottom in new[]{false,true})foreach(bool left in new[]{false,true})foreach(var scene in new[]{PetRareScene.StarBurst,PetRareScene.BubbleTrick})
            {
                var at=new Rect(left?area.Left:area.Right-96,bottom?area.Bottom-38:area.Top,96,38);edge.Place(at,false);await Task.Delay(40);edge.DiagnosticSeekReaction(scene,.5);await Task.Delay(50);var painted=edge.DiagnosticEffectBounds();check($"Decorative scene fits screen at {left}/{bottom}/{scene}",area.Contains(painted));StartVisualDiagnostics.Save(edge,Path.Combine(directory,$"edge-{left}-{bottom}-{scene}.png"));
            }
            edge.Dismiss(true);check("Interrupted edge scene hides without executing timer",executions==0&&edgeTimer.Due!=null);edgeTimer.Cancel();
        }
        check("Countdown checks never execute a system power action",executions==0);island.DiagnosticPowerCountdown(app.PowerTimer);
    }
    private static void Joined(PowerCountdownDrop drop,AssistantOrb pet,string path)
    {
        // A synthetic island with the real indicator and character visuals. No media/user text is captured.
        var visual=new DrawingVisual();using(var dc=visual.RenderOpen())
        {
            dc.DrawRectangle(UI.Brush("#59616D"),null,new Rect(0,0,520,66));dc.DrawRoundedRectangle(Brushes.Black,null,new Rect(12,12,400,42),15,15);
            dc.DrawRectangle(new VisualBrush(pet){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,pet.ActualWidth,pet.ActualHeight)},null,new Rect(12+400-43,17,32,32));dc.DrawRectangle(new VisualBrush(drop){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,drop.ActualWidth,drop.ActualHeight)},null,new Rect(418,14,96,38));
        }
        var bitmap=new RenderTargetBitmap(520,66,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(path);png.Save(stream);
    }
}

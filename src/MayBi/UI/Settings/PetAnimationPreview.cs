using System;
using System.Windows.Automation;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace MayBi;

// This view deliberately accepts Settings only. It has no App, power timer or executor.
internal sealed class PetAnimationPreview:Grid,IDisposable
{
    private readonly Settings settings;
    private readonly AssistantOrb walkingPet=new()
    {
        Width=34,Height=34,PreviewMode=true,Character="Spark",Presentation=PetPresentation.FullCharacter,
        TrackPointerLocally=false,IsHitTestVisible=false
    };
    private readonly Canvas walkLayer=new(){IsHitTestVisible=false,ClipToBounds=true,Visibility=Visibility.Collapsed};
    private readonly DockPanel island;
    internal double IslandWalkerX=>Canvas.GetLeft(walkingPet);
    private readonly AssistantOrb small=new(){Width=26,Height=26,IsHitTestVisible=false,PreviewMode=true},large=new(){Presentation=PetPresentation.FullCharacter,Width=112,Height=112,IsHitTestVisible=false,PreviewMode=true};
    private readonly ComboBox characters=new(){ItemsSource=Array.ConvertAll(PetCharacters.Ids,PetCharacters.Caption),ItemTemplate=Localization.OptionTemplate};
    private readonly ComboBox packs=new(){ItemTemplate=Localization.OptionTemplate};
    private readonly Border oval;
    private readonly TextBlock digits=UI.Text("04:59",13),status=UI.Text("",12,SettingsTheme.Quiet);
    private readonly TextBlock position=UI.Text("0%",11,SettingsTheme.Quiet);
    private readonly TranslateTransform dodge=new();
    private readonly ScaleTransform timerSceneScale=new(1,1,48,19);
    private readonly PowerTimerSkin appearanceSkin=new();
    private readonly ComboBox appearanceModes=new(){ItemsSource=new[]{"Liquid glass","Soft spring","Quiet appearance"},ItemTemplate=Localization.OptionTemplate,SelectedIndex=0,Margin=new(0,0,0,8)};
    private static readonly DependencyProperty SampleRevealProperty=DependencyProperty.Register("SampleReveal",typeof(double),typeof(PetAnimationPreview),new PropertyMetadata(1d,(d,_)=>((PetAnimationPreview)d).PaintAppearance()));
    private TimerAppearance SampleMode=>(TimerAppearance)Math.Max(0,appearanceModes.SelectedIndex);
    private void PaintAppearance(){if(oval==null)return;double p=(double)GetValue(SampleRevealProperty);appearanceSkin.Mode=SampleMode;appearanceSkin.Progress=p;appearanceSkin.Refresh();oval.Opacity=SampleMode==TimerAppearance.Liquid?Math.Clamp(p*3,0,1):Math.Clamp(p,0,1);if(currentKind is "appearance" or "cancel"){syncing=true;playhead.Value=currentKind=="cancel"?1-p:p;syncing=false;}}

    private CancellationTokenSource? playback;
    private long session;
    private bool disposed;
    internal AssistantOrb PreviewPet=>large;
    internal AssistantOrb NativePet=>small;
    internal PowerReactionPack SelectedPack=>(PowerReactionPack)Math.Max(0,packs.SelectedIndex);
    internal bool Playing=>playback!=null;
    internal bool OvalVisible=>oval.Opacity>.99&&(double)GetValue(SampleRevealProperty)>.99;
    internal bool OvalHidden=>oval.Opacity<.01&&(double)GetValue(SampleRevealProperty)<.01;
    internal ScrollViewer ControlsViewport {get;}
    internal Grid SceneViewport {get;}
    private readonly Slider playhead=new(){Minimum=0,Maximum=1,SmallChange=.04,LargeChange=.2,Margin=new(4,4,4,8)};
    private readonly ComboBox rareModes=new(){ItemsSource=new[]{"Timer duel","Pocket fireworks","Bubble trick"},ItemTemplate=Localization.OptionTemplate,SelectedIndex=0};
    private bool syncing,stopped=true;
    private string currentKind="phase";
    private Action? replay;
    internal PetAnimationPreview(Settings settings,bool embedded=false)
    {
        this.settings=settings.CopyForPetPreview();
        small.PreviewSettings=large.PreviewSettings=walkingPet.PreviewSettings=this.settings;
        Background=embedded?SettingsTheme.FloatingSurface:SettingsTheme.Void;
        ClipToBounds=true;
        RowDefinitions.Add(new());
        RowDefinitions.Add(new(){Height=GridLength.Auto});
        ColumnDefinitions.Add(new());
        ColumnDefinitions.Add(new(){Width=new GridLength(0)});
        ColumnDefinitions.Add(new(){Width=new GridLength(0)});

        var stage=new Grid{Margin=new(embedded?4:18,embedded?4:14,embedded?4:9,0)};
        stage.RowDefinitions.Add(new());
        stage.RowDefinitions.Add(new(){Height=GridLength.Auto});

        var display=new Grid{ClipToBounds=true};
        display.RowDefinitions.Add(new(){Height=GridLength.Auto});
        display.RowDefinitions.Add(new());
        display.ColumnDefinitions.Add(new());
        display.ColumnDefinitions.Add(new(){Width=new GridLength(0)});
        var displayFrame=new Border
        {
            Child=display, Background=embedded?PetStudio.EmbeddedStageSurface():PetStudio.StageSurface(), BorderBrush=SettingsTheme.Line,
            BorderThickness=new(1), CornerRadius=new(embedded?12:16)
        };
        stage.Children.Add(displayFrame);

        var scene=new Grid{HorizontalAlignment=HorizontalAlignment.Center,Width=244};
        SceneViewport=scene;
        scene.ColumnDefinitions.Add(new());
        scene.ColumnDefinitions.Add(new(){Width=new GridLength(6)});
        scene.ColumnDefinitions.Add(new(){Width=new GridLength(96)});
        island=new DockPanel{LastChildFill=false,Margin=new(9,0,7,0)};
        var nativeInk=Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White;
        var clock=UI.Text("15:47",11,nativeInk);
        clock.VerticalAlignment=VerticalAlignment.Center;
        DockPanel.SetDock(small,Dock.Right);
        island.Children.Add(small);
        DockPanel.SetDock(clock,Dock.Right);
        clock.Margin=new(0,0,9,0);
        island.Children.Add(clock);
        var brand=UI.Text("MayBi",11,nativeInk);
        brand.VerticalAlignment=VerticalAlignment.Center;
        island.Children.Add(brand);
        walkLayer.Children.Add(walkingPet);
        var islandContent=new Grid{Children={island,walkLayer}};
        scene.Children.Add(new Border
        {
            Height=38,Background=Accessibility.HighContrast?SystemColors.WindowBrush:Brushes.Black,
            BorderBrush=nativeInk,BorderThickness=new(Accessibility.HighContrast?1:0),CornerRadius=new(13),Child=islandContent
        });
        digits.FontFamily=SettingsTheme.Mono;
        digits.TextAlignment=TextAlignment.Center;
        digits.VerticalAlignment=VerticalAlignment.Center;
        var ovalBody=new Grid{Children={appearanceSkin,digits}};
        var timerTransform=new TransformGroup{Children={timerSceneScale,dodge}};
        oval=new Border{Width=96,Height=38,Child=ovalBody,RenderTransform=timerTransform};
        PaintAppearance();
        Grid.SetColumn(oval,2);
        scene.Children.Add(oval);
        var dockSample=new Viewbox
        {
            Child=scene,Stretch=Stretch.Uniform,MaxWidth=scene.Width,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Margin=new(0,embedded?9:16,0,0)
        };
        display.Children.Add(dockSample);

        var magnifier=new Viewbox
        {
            Child=large,Stretch=Stretch.Uniform,MaxWidth=embedded?115:220,MaxHeight=embedded?115:220,
            Margin=new(6),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center
        };
        Grid.SetRow(magnifier,1);
        display.Children.Add(magnifier);
        display.SizeChanged+=(_,_)=>
        {
            bool shortStage=display.ActualHeight<150;
            display.ColumnDefinitions[1].Width=shortStage?new GridLength(.55,GridUnitType.Star):new GridLength(0);
            Grid.SetColumn(magnifier,shortStage?1:0);
            Grid.SetRow(magnifier,shortStage?0:1);
            if(shortStage){Grid.SetRowSpan(magnifier,2);Grid.SetRowSpan(dockSample,2);}
            else{Grid.SetRowSpan(magnifier,1);Grid.SetRowSpan(dockSample,1);}
            dockSample.MaxWidth=shortStage?172:scene.Width;
            dockSample.Margin=shortStage?new Thickness(4):new Thickness(0,embedded?9:16,0,0);
        };

        var transport=new StackPanel{Margin=new(0,10,0,8)};
        Grid.SetRow(transport,1);
        stage.Children.Add(transport);
        var reading=new DockPanel{Margin=new(4,0,4,1),LastChildFill=true};
        position.FontFamily=SettingsTheme.Mono;
        DockPanel.SetDock(position,Dock.Right);
        reading.Children.Add(position);
        Accessibility.Live(status);
        status.TextTrimming=TextTrimming.CharacterEllipsis;
        reading.Children.Add(status);
        transport.Children.Add(reading);
        UI.LocalizedName(playhead,"Scene timeline");
        playhead.IsMoveToPointEnabled=true;
        playhead.Margin=new(4,1,4,3);
        playhead.ValueChanged+=(_,_)=>
        {
            position.Text=playhead.Value.ToString("P0",Localization.DisplayCulture);
            if(!syncing)Seek(playhead.Value);
        };
        transport.Children.Add(playhead);
        var buttons=new WrapPanel();
        buttons.Children.Add(PetStudio.IconButton("reset","Replay scene",()=>replay?.Invoke(),embedded));
        buttons.Children.Add(PetStudio.IconButton("prev","Previous frame",()=>Seek(Math.Max(0,playhead.Value-.05)),embedded));
        buttons.Children.Add(PetStudio.IconButton("play","Resume scene",PlayOrResume,embedded));
        buttons.Children.Add(PetStudio.IconButton("pause","Pause scene",Pause,embedded));
        buttons.Children.Add(PetStudio.IconButton("next","Next frame",()=>Seek(Math.Min(1,playhead.Value+.05)),embedded));
        buttons.Children.Add(PetStudio.IconButton("stop","Stop preview",Stop,embedded));
        transport.Children.Add(buttons);
        Children.Add(stage);

        large.SceneChanged+=p=>
        {
            if(currentKind is "appearance" or "cancel")return;
            if(currentKind=="rare")PaintTimerReaction(p);
            if(currentKind=="walk")PaintIslandWalk(p);
            syncing=true;
            playhead.Value=p;
            syncing=false;
        };

        var controls=new StackPanel{Margin=new(1,0,11,8)};
        ControlsViewport=UI.Scroll(controls);
        UI.LocalizedName(ControlsViewport,"Animation scenes");
        ScrollChrome.SetEnabled(ControlsViewport,false);
        ControlsViewport.ClipToBounds=true;
        Children.Add(ControlsViewport);

        UI.LocalizedName(characters,"Preview character");
        characters.SelectedIndex=Array.IndexOf(PetCharacters.Ids,PetCharacters.Normalize(settings.PetCharacter));
        characters.SelectionChanged+=(_,_)=>
        {
            if(characters.SelectedIndex<0)return;
            this.settings.SelectPetCharacter(PetCharacters.Ids[characters.SelectedIndex]);
            foreach(var pet in new[]{small,large})
            {
                pet.Character=this.settings.PetCharacter;
                pet.ApplyPetSettings();
            }
            replay?.Invoke();
        };
        foreach(var pet in new[]{small,large})pet.Character=this.settings.PetCharacter;
        PetStudio.Section(controls,"Character",characters);

        var everyday=new ComboBox{ItemTemplate=Localization.OptionTemplate};
        if(!embedded)SettingsDialogChrome.RoundInputs(characters,everyday,packs,rareModes,appearanceModes);
        var cues=Enum.GetValues<PetCue>();
        everyday.ItemsSource=Array.ConvertAll(cues,PetCueTitle);
        everyday.SelectedIndex=0;
        UI.LocalizedName(everyday,"Everyday reactions");
        PetStudio.Section(controls,"Everyday reactions",everyday,SettingsDialogChrome.ActionButton("Play reaction",()=>Cue(cues[everyday.SelectedIndex])));
        everyday.SelectionChanged+=(_,_)=>{if(everyday.SelectedIndex>=0)Cue(cues[everyday.SelectedIndex]);};

        packs.ItemsSource=new[]{"Original","Sleepy","Spring","Ninja"};
        packs.SelectedIndex=0;
        UI.LocalizedName(packs,"Animation pack");
        var phases=new UniformGrid{Columns=3,Margin=new(0,6,0,0)};
        foreach(int seconds in new[]{30,10,5})
        {
            var button=SettingsDialogChrome.ActionButton(seconds+" seconds",()=>Phase(seconds));
            button.Margin=new(0,0,3,0);
            button.Padding=new(3,6,3,6);
            button.FontSize=12;
            phases.Children.Add(button);
        }
        var actions=new WrapPanel();
        actions.Children.Add(SettingsDialogChrome.ActionButton("Play whole pack",Sequence));
        actions.Children.Add(SettingsDialogChrome.ActionButton("Preview cancellation",CancelPreview));
        PetStudio.Section(controls,"Timer packs",packs,phases,actions);

        UI.LocalizedName(rareModes,"Rare scene");
        PetStudio.Section(controls,"Rare scenes",rareModes,SettingsDialogChrome.ActionButton("Play rare scene",Rare));

        UI.LocalizedName(appearanceModes,"Timer appearance preview");
        PetStudio.Section(controls,"Timer appearance",appearanceModes,SettingsDialogChrome.ActionButton("Preview appearance",Appearance));

        packs.SelectionChanged+=(_,_)=>Phase(30);
        rareModes.SelectionChanged+=(_,_)=>Rare();
        appearanceModes.SelectionChanged+=(_,_)=>Appearance();

        void Arrange()
        {
            bool wide=!embedded&&ActualWidth>=790;
            ColumnDefinitions[1].Width=new GridLength(wide?18:0);
            ColumnDefinitions[2].Width=new GridLength(wide?318:0);
            RowDefinitions[0].Height=wide||embedded?new GridLength(1,GridUnitType.Star):
                new GridLength(Math.Clamp(ActualHeight*.55,175,350));
            RowDefinitions[1].Height=wide||embedded?new GridLength(0):new GridLength(1,GridUnitType.Star);
            Grid.SetRow(ControlsViewport,wide?0:1);
            Grid.SetColumn(ControlsViewport,wide?2:0);
            ControlsViewport.Margin=new(wide?0:18,wide?14:4,12,0);
            stage.Margin=new(embedded?4:18,embedded?4:14,wide?0:embedded?4:18,0);
        }
        if(embedded)ControlsViewport.Visibility=Visibility.Collapsed;
        SizeChanged+=(_,_)=>Arrange();
        Arrange();
        Unloaded+=(_,_)=>Stop();
        Reset();
        status.Text=Localization.Text("Choose an animation");
    }

    private void PlayOrResume()
    {
        if(stopped||playhead.Value>=.999)
        {
            if(replay!=null)replay.Invoke();else Cue(PetCue.Menu);
        }
        else Resume();
    }
    internal void Pause(){if(disposed)return;double p=currentKind=="cancel"?1-(double)GetValue(SampleRevealProperty):currentKind=="appearance"?(double)GetValue(SampleRevealProperty):large.SceneProgress;Seek(p);}
    internal void Resume(){if(disposed)return;if(currentKind is "appearance" or "cancel"){double target=currentKind=="cancel"?0:1;AnimateAppearance(target,650,()=>{if(currentKind=="appearance")Motion.Fade(digits,1,110);});}else foreach(var pet in new[]{small,large})pet.ResumePetScene();}
    internal void Seek(double progress)
    {
        if(disposed)return;playback?.Cancel();playback?.Dispose();playback=null;
        if(currentKind is "appearance" or "cancel")
        {foreach(var pet in new[]{small,large})pet.SeekPetScene(progress);appearanceRevision++;BeginAnimation(SampleRevealProperty,null);digits.BeginAnimation(OpacityProperty,null);double p=currentKind=="cancel"?1-progress:progress;SetValue(SampleRevealProperty,p);digits.Opacity=p>=.98?1:0;}
        else {foreach(var pet in new[]{small,large})pet.SeekPetScene(progress);dodge.BeginAnimation(TranslateTransform.YProperty,null);if(currentKind=="rare")PaintTimerReaction(progress);else dodge.Y=0;}
        syncing=true;playhead.Value=progress;syncing=false;
    }
    private void PaintTimerReaction(double p){var scene=(PetRareScene)Math.Max(0,rareModes.SelectedIndex);var pose=TimerSceneMotion.Pose(scene,p);dodge.X=pose.X;dodge.Y=pose.Y;timerSceneScale.ScaleX=timerSceneScale.ScaleY=pose.Scale;appearanceSkin.ReactionScene=scene;appearanceSkin.ReactionProgress=p;appearanceSkin.Refresh();}
    internal void SelectRare(PetRareScene scene)=>rareModes.SelectedIndex=(int)scene;
    private void Feedback(string text)=>Accessibility.Announce(status,Localization.Text(text)+(Motion.Enabled?"":" · "+Localization.Text("Motion is disabled; expressions remain visible.")));
    private void Reset()
    {
        appearanceRevision++;playback?.Cancel();playback?.Dispose();playback=null;dodge.BeginAnimation(TranslateTransform.YProperty,null);dodge.X=dodge.Y=0;timerSceneScale.ScaleX=timerSceneScale.ScaleY=1;appearanceSkin.ReactionScene=null;appearanceSkin.ReactionProgress=1;appearanceSkin.Refresh();
        oval.BeginAnimation(OpacityProperty,null);digits.BeginAnimation(OpacityProperty,null);BeginAnimation(SampleRevealProperty,null);SetValue(SampleRevealProperty,1d);PaintAppearance();oval.Opacity=digits.Opacity=1;
        foreach(var pet in new[]{small,large}){pet.ReduceMotion=settings.ReduceMotion;pet.ResetCountdownSession();pet.ReactToCountdown(null,0);}
        walkingPet.StopCountdownGesture();
        walkLayer.Visibility=Visibility.Collapsed;
        island.Opacity=1;
        digits.Text="04:59";
        syncing=true;playhead.Value=0;syncing=false;
    }
    internal void Stop(){if(disposed)return;stopped=true;Reset();Feedback("Preview stopped.");}
    private void Begin(){stopped=false;Reset();session++;foreach(var pet in new[]{small,large})pet.CountdownSession(session,SelectedPack);}
    private void ApplyPhase(int seconds){digits.Text=PowerDropPlacement.Remaining(seconds);foreach(var pet in new[]{small,large})pet.ReactToCountdown(PowerCountdownState.Mood(seconds),seconds);Feedback(seconds+" seconds");}
    internal void Phase(int seconds){if(disposed)return;currentKind="phase";replay=()=>Phase(seconds);Begin();ApplyPhase(seconds);}
    internal async void Sequence()
    {
        if(disposed)return;currentKind="phase";replay=Sequence;Begin();var source=new CancellationTokenSource();playback=source;var token=source.Token;
        try{foreach(int seconds in new[]{30,10,5}){token.ThrowIfCancellationRequested();ApplyPhase(seconds);await Task.Delay(2500,token);}}
        catch(OperationCanceledException){}
        finally{if(ReferenceEquals(playback,source)){playback=null;source.Dispose();}}
    }
    internal void Rare()
    {
        if(disposed)return;currentKind="rare";replay=Rare;Begin();foreach(var pet in new[]{small,large})pet.PlayCountdownScene((PetRareScene)Math.Max(0,rareModes.SelectedIndex));Feedback("Rare scene preview (forced).");
    }
    internal void Appearance()
    {
        if(disposed)return;currentKind="appearance";replay=Appearance;Begin();int revision=++appearanceRevision;digits.Opacity=0;SetValue(SampleRevealProperty,0d);
        AnimateAppearance(1,650,()=>{if(!disposed&&revision==appearanceRevision)Motion.Fade(digits,1,110);});Feedback("Appearance preview.");
    }
    private void AnimateAppearance(double to,int milliseconds,Action? done=null)
    {
        double from=(double)GetValue(SampleRevealProperty);BeginAnimation(SampleRevealProperty,null);SetValue(SampleRevealProperty,to);
        if(!Motion.Enabled){done?.Invoke();return;}var animation=PowerCountdownAnimation.Reveal(from,to,milliseconds,SampleMode);if(done!=null)animation.Completed+=(_,_)=>done();BeginAnimation(SampleRevealProperty,animation);
    }
    internal static string PetCueTitle(PetCue cue)=>cue switch{PetCue.WindowFocus=>"Spark · inspect new window",PetCue.WindowMaximized=>"Spark · look up at window",PetCue.WindowRestored=>"Spark · relaxed window",PetCue.TimerPause=>"Spark · timer paused",PetCue.TimerResume=>"Spark · timer resumed",PetCue.TimerFinished=>"Spark · timer finished",PetCue.IslandWalk=>"Spark · island walk",PetCue.Menu=>"Menu curiosity",PetCue.Search=>"Search glance",PetCue.AppLaunch=>"Launch wink",PetCue.Minute=>"Watch the minute",PetCue.Music=>"Two music beats",PetCue.Drag=>"Find balance",PetCue.Idle=>"Sleepy guard",PetCue.Wake=>"Wake up",PetCue.Notification=>"Catch notification",PetCue.Stretch=>"Morning stretch",PetCue.Sneeze=>"Tiny sneeze",PetCue.Bubbles=>"Soap bubbles",PetCue.TimerStart=>"Timer start",PetCue.TimerCancel=>"Timer cancelled",PetCue.CpuPeak=>"Warm CPU · wipe forehead",PetCue.Download=>"Carry a downloaded box",PetCue.IdlePlay=>"Play with a tiny ball",_=>"Pet behind bars"};
    internal void Cue(PetCue cue)
    {
        if(disposed)return;
        if(PetReactionPolicy.SparkOnly(cue)&&settings.PetCharacter!="Spark")
        {
            Feedback("This scene is available for Spark. Select Spark to preview it.");
            return;
        }
        currentKind=cue==PetCue.IslandWalk?"walk":"cue";
        replay=()=>Cue(cue);
        stopped=false;
        Reset();
        if(cue==PetCue.IslandWalk&&!settings.ReduceMotion&&!settings.PetEditorReduceMotion&&Motion.Enabled)
        {
            walkingPet.ApplyPetSettings();
            walkingPet.Opacity=0;
            walkLayer.Visibility=Visibility.Visible;
            walkingPet.PlayPetCue(cue);
        }
        small.PlayPetCue(cue);
        large.PlayPetCue(cue);
        Feedback(PetCueTitle(cue));
    }

    private void PaintIslandWalk(double progress)
    {
        if(settings.ReduceMotion||settings.PetEditorReduceMotion||!Motion.Enabled)return;
        var (reveal,travel)=IslandSparkWalkMotion.Pose(progress);
        walkLayer.Visibility=reveal>0?Visibility.Visible:Visibility.Collapsed;
        island.Opacity=1-reveal;
        walkingPet.Opacity=reveal;
        Canvas.SetLeft(walkingPet,104-96*travel);
        Canvas.SetTop(walkingPet,2-3*Math.Sin(reveal*Math.PI));
        walkingPet.RenderTransformOrigin=new(.5,.48);
        walkingPet.RenderTransform=new ScaleTransform(.86+.14*reveal,.78+.22*reveal);
        walkingPet.SeekPetScene(progress);
    }

    internal void SelectAppearance(TimerAppearance mode)=>appearanceModes.SelectedIndex=(int)mode;

    private int appearanceRevision;
    internal void CancelPreview()
    {
        if(disposed)return;currentKind="cancel";replay=CancelPreview;Begin();int revision=++appearanceRevision;foreach(var pet in new[]{small,large})pet.ReactToCountdown(null,0);
        Motion.Fade(digits,0,70,completed:()=>{if(disposed||revision!=appearanceRevision)return;AnimateAppearance(0,260);});Feedback("Cancellation preview.");
    }
    internal void SelectPack(PowerReactionPack pack)=>packs.SelectedIndex=(int)pack;
    internal void SelectCharacter(string character)=>characters.SelectedIndex=Array.IndexOf(PetCharacters.Ids,PetCharacters.Normalize(character));
    public void Dispose(){if(disposed)return;Stop();appearanceRevision++;disposed=true;}
}

internal sealed class PetAnimationPreviewWindow:StableWindow
{
    internal PetAnimationPreview Preview {get;}
    internal PetAnimationPreviewWindow(Settings settings)
    {
        Preview=new(settings);
        PetStudio.Configure(this,"Pet animation preview","Island pet",Preview);
        Deactivated+=(_,_)=>Preview.Pause();
        Closed+=(_,_)=>Preview.Dispose();
    }
}

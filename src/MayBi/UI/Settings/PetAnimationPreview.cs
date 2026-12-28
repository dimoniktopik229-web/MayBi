using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace MayBi;

// This view deliberately accepts Settings only. It has no App, power timer or executor.
internal sealed class PetAnimationPreview:Grid,IDisposable
{
    private readonly Settings settings;
    private readonly AssistantOrb small=new(){Width=26,Height=26,IsHitTestVisible=false,PreviewMode=true},large=new(){Presentation=PetPresentation.FullCharacter,Width=112,Height=112,IsHitTestVisible=false,PreviewMode=true};
    private readonly ComboBox characters=new(){ItemsSource=Array.ConvertAll(PetCharacters.Ids,PetCharacters.Caption),ItemTemplate=Localization.OptionTemplate,Margin=new(0,5,0,12)};
    private readonly ComboBox packs=new(){ItemTemplate=Localization.OptionTemplate,Margin=new(0,5,0,12)};
    private readonly Border oval;
    private readonly TextBlock digits=UI.Text("04:59",13),status=UI.Text("",12,UI.Muted);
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
    internal ScrollViewer ControlsViewport {get;}
    internal Grid SceneViewport {get;}
    private readonly Slider playhead=new(){Minimum=0,Maximum=1,SmallChange=.04,LargeChange=.2,Margin=new(4,4,4,8)};
    private readonly ComboBox rareModes=new(){ItemsSource=new[]{"Timer duel","Pocket fireworks","Bubble trick"},ItemTemplate=Localization.OptionTemplate,SelectedIndex=0};
    private bool syncing;
    private string currentKind="phase";
    private Action? replay;
    private static TextBlock StudioCaption(string text,double size=13,Brush? color=null)=>UI.Caption(text,size,color??SettingsTheme.Bone);
    internal PetAnimationPreview(Settings settings)
    {
        this.settings=settings.CopyForPetPreview();small.PreviewSettings=large.PreviewSettings=this.settings;
        Background=SettingsTheme.FloatingSurface;ClipToBounds=true;status.Foreground=SettingsTheme.Quiet;
        RowDefinitions.Add(new(){Height=GridLength.Auto});RowDefinitions.Add(new());
        var stage=new StackPanel{Margin=new(16,12,16,8)};
        stage.Children.Add(StudioCaption("Animation studio",18));
        var scene=new Grid{Margin=new(0,10,0,0)};SceneViewport=scene;scene.ColumnDefinitions.Add(new());scene.ColumnDefinitions.Add(new(){Width=new GridLength(6)});scene.ColumnDefinitions.Add(new(){Width=new GridLength(96)});
        var island=new DockPanel{LastChildFill=false,Margin=new(9,0,6,0)};var clock=UI.Text("15:47",11);clock.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(small,Dock.Right);island.Children.Add(small);DockPanel.SetDock(clock,Dock.Right);clock.Margin=new(0,0,12,0);island.Children.Add(clock);var brand=UI.Text("MayBi",12);brand.VerticalAlignment=VerticalAlignment.Center;island.Children.Add(brand);
        scene.Children.Add(new Border{Height=42,Background=Accessibility.HighContrast?SystemColors.WindowBrush:Brushes.Black,BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:null,BorderThickness=new(Accessibility.HighContrast?1:0),CornerRadius=new(13),Child=island});
        digits.FontFamily=new("Cascadia Mono, Consolas");digits.TextAlignment=TextAlignment.Center;digits.VerticalAlignment=VerticalAlignment.Center;
        var ovalBody=new Grid();ovalBody.Children.Add(appearanceSkin);ovalBody.Children.Add(digits);oval=new Border{Width=96,Height=38,Child=ovalBody,RenderTransform=dodge};var timerTransform=new TransformGroup();timerTransform.Children.Add(timerSceneScale);timerTransform.Children.Add(dodge);oval.RenderTransform=timerTransform;PaintAppearance();Grid.SetColumn(oval,2);scene.Children.Add(oval);stage.Children.Add(scene);
        large.HorizontalAlignment=HorizontalAlignment.Center;large.Margin=new(0,4,0,0);stage.Children.Add(large);
        status.Margin=new(0,0,0,4);Accessibility.Live(status);stage.Children.Add(status);
        var transport=new WrapPanel();
        void Tool(string icon,string caption,Action action){var button=Icons.Button(icon,caption,action,false,32);button.Content=Icons.Create(icon,20,SettingsTheme.Bone);button.Margin=new(2);button.MinHeight=32;transport.Children.Add(button);}
        Tool("reset","Replay scene",()=>replay?.Invoke());Tool("pause","Pause scene",Pause);Tool("play","Resume scene",Resume);Tool("next","Next frame",()=>Seek(Math.Min(1,playhead.Value+.05)));Tool("stop","Stop preview",Stop);stage.Children.Add(transport);
        SizeChanged+=(_,_)=>{large.Width=large.Height=ActualHeight<500?64:112;};
        UI.LocalizedName(playhead,"Scene timeline");playhead.ValueChanged+=(_,_)=>{if(!syncing)Seek(playhead.Value);};stage.Children.Add(playhead);
        large.SceneChanged+=p=>{if(currentKind=="appearance"||currentKind=="cancel")return;if(currentKind=="rare")PaintTimerReaction(p);syncing=true;playhead.Value=p;syncing=false;};
        Children.Add(stage);
        var controls=new StackPanel{Margin=new(16,0,16,16)};
        ControlsViewport=UI.Scroll(controls);ControlsViewport.Margin=new(0,0,0,8);ControlsViewport.Padding=new(0,0,0,16);ControlsViewport.ClipToBounds=true;Grid.SetRow(ControlsViewport,1);Children.Add(ControlsViewport);
        controls.Children.Add(StudioCaption("Character",14));UI.LocalizedName(characters,"Preview character");characters.SelectedIndex=Array.IndexOf(PetCharacters.Ids,PetCharacters.Normalize(settings.PetCharacter));controls.Children.Add(characters);
        characters.SelectionChanged+=(_,_)=>
        {
            this.settings.SelectPetCharacter(PetCharacters.Ids[Math.Max(0,characters.SelectedIndex)]);
            foreach(var pet in new[]{small,large}){pet.Character=this.settings.PetCharacter;pet.ReduceMotion=this.settings.ReduceMotion;pet.ApplyPetSettings();}
            replay?.Invoke();
        };
        foreach(var pet in new[]{small,large})pet.Character=PetCharacters.Ids[Math.Max(0,characters.SelectedIndex)];
        controls.Children.Add(StudioCaption("Timer packs",14));foreach(string name in new[]{"Original","Sleepy","Spring","Ninja"})packs.Items.Add(name);packs.SelectedIndex=0;UI.LocalizedName(packs,"Animation pack");controls.Children.Add(packs);
        var phases=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};foreach(int seconds in new[]{30,10,5}){int value=seconds;var button=UI.CaptionButton(seconds+" seconds",()=>Phase(value));button.Margin=new(2);button.Padding=new(4,7,4,7);button.FontSize=12;phases.Children.Add(button);}controls.Children.Add(phases);
        var actions=new WrapPanel();actions.Children.Add(UI.CaptionButton("Play whole pack",Sequence));actions.Children.Add(UI.CaptionButton("Preview cancellation",CancelPreview));controls.Children.Add(actions);
        controls.Children.Add(StudioCaption("Rare scenes",14));UI.LocalizedName(rareModes,"Rare scene");controls.Children.Add(rareModes);controls.Children.Add(UI.CaptionButton("Play rare scene",Rare));
        controls.Children.Add(StudioCaption("Timer appearance",14));UI.LocalizedName(appearanceModes,"Timer appearance preview");controls.Children.Add(appearanceModes);controls.Children.Add(UI.CaptionButton("Preview appearance",Appearance));
        controls.Children.Add(StudioCaption("Everyday reactions",14));var cues=new WrapPanel();foreach(var cue in Enum.GetValues<PetCue>()){var selected=cue;var button=UI.CaptionButton(PetCueTitle(cue),()=>Cue(selected));button.FontSize=12;button.Padding=new(8,6,8,6);cues.Children.Add(button);}controls.Children.Add(cues);
        controls.Children.Add(StudioCaption("Preview only. No power timer is created and no Windows command is executed.",11,SettingsTheme.Quiet));
        packs.SelectionChanged+=(_,_)=>Phase(30);rareModes.SelectionChanged+=(_,_)=>Rare();appearanceModes.SelectionChanged+=(_,_)=>Appearance();
        Unloaded+=(_,_)=>Stop();Reset();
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
        digits.Text="04:59";
        syncing=true;playhead.Value=0;syncing=false;
    }
    internal void Stop(){if(disposed)return;Reset();Feedback("Preview stopped.");}
    private void Begin(){Reset();session++;foreach(var pet in new[]{small,large})pet.CountdownSession(session,SelectedPack);}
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
    internal void Cue(PetCue cue){if(disposed)return;if(PetReactionPolicy.SparkOnly(cue)&&settings.PetCharacter!="Spark"){Feedback("This scene is available for Spark. Select Spark to preview it.");return;}currentKind="cue";replay=()=>Cue(cue);Reset();foreach(var pet in new[]{small,large})pet.PlayPetCue(cue);Feedback(PetCueTitle(cue));}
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
        Title=Localization.Text("Pet animation preview");Width=700;Height=760;MinWidth=340;MinHeight=300;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=SettingsTheme.FloatingSurface;Foreground=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Bone;FontFamily=SettingsTheme.Body;
        Resources.MergedDictionaries.Add(SettingsTheme.ChromeResources());Preview=new(settings);var body=new Grid{Background=SettingsTheme.FloatingSurface,ClipToBounds=true};body.RowDefinitions.Add(new());body.RowDefinitions.Add(new(){Height=GridLength.Auto});body.Children.Add(Preview);var close=UI.CaptionButton("Close",Close);close.HorizontalAlignment=HorizontalAlignment.Right;close.MinWidth=84;var footer=new Border{Background=SettingsTheme.FloatingSurface,BorderBrush=SettingsTheme.Line,BorderThickness=new(0,1,0,0),Padding=new(16,10,16,12),Child=close};Grid.SetRow(footer,1);body.Children.Add(footer);Content=body;
        SourceInitialized+=(_,_)=>{Native.DarkTitleBar(this);var area=System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;double scale=Native.Scale(System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position));MaxWidth=area.Width/scale;MaxHeight=area.Height/scale;MinWidth=Math.Min(MinWidth,MaxWidth);MinHeight=Math.Min(MinHeight,MaxHeight);};
        PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape){Close();e.Handled=true;}};Deactivated+=(_,_)=>Preview.Pause();Closed+=(_,_)=>Preview.Dispose();
    }
}



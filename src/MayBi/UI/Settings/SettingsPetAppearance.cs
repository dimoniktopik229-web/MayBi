using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private const string IslandPetCategory="IslandPet";
    private const string StartPetCategory="StartPet";

    private void OpenIslandPetStudio()=>new PetAnimationPreviewWindow(Draft){Owner=this}.ShowDialog();

    private void StartPetSettings()
    {
        var settings=Draft;
        var options=new StackPanel();
        options.Children.Add(UI.Caption("Start icon",12,SettingsTheme.Quiet));
        options.Children.Add(StartIconDesign(settings));
        var surprises=Check("Little surprises",settings.StartMenuPlayful,value=>settings.StartMenuPlayful=value);
        const string help="Offer a playful message when the corner character is tapped.";
        surprises.ToolTip=Localization.Text(help);
        AutomationProperties.SetHelpText(surprises,Localization.Text(help));
        options.Children.Add(surprises);
        options.Children.Add(UI.CaptionButton("Preview Start animations",()=>new StartPetPreviewWindow(settings){Owner=this}.ShowDialog(),true));
        page.Children.Add(Section("Start mascot",options));
    }
}

internal static class PetStudio
{
    internal static void Configure(Window window,string title,string context,FrameworkElement content)
    {
        window.Title=Localization.Text(title);
        window.Width=980;
        window.Height=660;
        window.MinWidth=340;
        window.MinHeight=360;
        window.WindowStartupLocation=WindowStartupLocation.CenterOwner;
        SettingsDialogChrome.Configure(window);

        var body=new Grid{ClipToBounds=true};
        body.RowDefinitions.Add(new(){Height=GridLength.Auto});
        body.RowDefinitions.Add(new());
        body.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var heading=SettingsDialogChrome.Title(Localization.Text("Animation studio"));
        var label=UI.Caption(context,12,SettingsTheme.Quiet);
        label.Margin=new(0,3,0,0);
        var headings=new StackPanel{Children={heading,label}};
        var header=new Border
        {
            BorderBrush=SettingsTheme.Line,BorderThickness=new(0,0,0,1),Padding=new(18,13,18,12),Child=headings
        };
        body.Children.Add(header);
        Grid.SetRow(content,1);
        body.Children.Add(content);

        var close=SettingsDialogChrome.ActionButton("Close",window.Close,true);
        close.HorizontalAlignment=HorizontalAlignment.Right;
        var footer=SettingsDialogChrome.Footer(close);
        Grid.SetRow(footer,2);
        body.Children.Add(footer);
        window.Content=body;
        window.SourceInitialized+=(_,_)=>
        {
            Native.DarkTitleBar(window);
            var owner=window.Owner;
            var handle=owner==null?IntPtr.Zero:new System.Windows.Interop.WindowInteropHelper(owner).Handle;
            var screen=handle==IntPtr.Zero
                ?System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position)
                :System.Windows.Forms.Screen.FromHandle(handle);
            double scale=Native.Scale(screen);
            window.MaxWidth=screen.WorkingArea.Width/scale;
            window.MaxHeight=screen.WorkingArea.Height/scale;
            window.MinWidth=Math.Min(window.MinWidth,window.MaxWidth);
            window.MinHeight=Math.Min(window.MinHeight,window.MaxHeight);
        };
        window.PreviewKeyDown+=(_,args)=>
        {
            if(args.Key!=Key.Escape||Keyboard.FocusedElement is ComboBox {IsDropDownOpen:true})return;
            window.Close();
            args.Handled=true;
        };
    }

    internal static Brush StageSurface()=>SettingsTheme.CardRaised;

    // The existing inline preview on the settings page keeps its own artwork.
    internal static Brush EmbeddedStageSurface()
    {
        if(Accessibility.HighContrast)return SystemColors.WindowBrush;
        bool light=MayFinderAppearance.Light;
        return new RadialGradientBrush
        {
            GradientOrigin=new(.51,.48),Center=new(.51,.48),RadiusX=.72,RadiusY=.69,
            GradientStops=
            {
                new((Color)ColorConverter.ConvertFromString(light?"#F5ECE1":"#3A302D"),0),
                new((Color)ColorConverter.ConvertFromString(light?"#E5DED6":"#282527"),.6),
                new((Color)ColorConverter.ConvertFromString(light?"#DAD6D3":"#212124"),1)
            }
        };
    }

    internal static void Section(Panel parent,string heading,params UIElement[] controls)
    {
        if(parent.Children.Count>0)
            parent.Children.Add(new Border{Height=1,Background=SettingsTheme.Line,Margin=new(0,10,0,10)});
        var title=UI.Caption(heading,14,SettingsTheme.Bone);
        title.FontWeight=FontWeights.Bold;
        title.Margin=new(0,0,0,5);
        AutomationProperties.SetHeadingLevel(title,AutomationHeadingLevel.Level2);
        parent.Children.Add(title);
        foreach(var control in controls)parent.Children.Add(control);
    }

    internal static Button IconButton(string icon,string title,Action action,bool embedded=false)
    {
        var button=Icons.Button(icon,title,action,false,32);
        var glyph=Icons.Create(icon=="prev"?"next":icon,17,SettingsTheme.Bone);
        if(icon=="prev")
        {
            glyph.RenderTransformOrigin=new(.5,.5);
            glyph.RenderTransform=new ScaleTransform(-1,1);
        }
        button.Content=glyph;
        if(!embedded)
        {
            button.Tag=new CornerRadius(10);
            button.Background=SettingsTheme.Card;
            button.BorderBrush=SettingsTheme.Line;
            button.BorderThickness=new(1);
        }
        button.Margin=new(0,2,4,0);
        button.MinHeight=32;
        UI.LocalizedName(button,title);
        return button;
    }
}

internal sealed class StartPetPreviewWindow:StableWindow
{
    private readonly Settings settings;
    private readonly Border viewport;
    private readonly Button turn,swing,pulse;
    private readonly ComboBox expeditionScenes;
    private readonly StackPanel expeditionControls=new();
    private readonly Slider expeditionTimeline=new(){Minimum=0,Maximum=1,IsMoveToPointEnabled=true,SmallChange=.02};
    private readonly DispatcherTimer expeditionClock=new(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(32)};
    private readonly StartExpeditionPreview expedition;
    private long expeditionStarted;
    private bool expeditionRunning;
    private static readonly string[] ExpeditionNames=
    [
        "Inspect two windows","Tap on the screen","Catch a stray pixel","Flashlight patrol","Peek below the ledge","Stretch and kick"
    ];
    private readonly DispatcherTimer hoverDuration=new(){Interval=TimeSpan.FromMilliseconds(1450)};
    private readonly TextBlock status=UI.Caption("Choose an animation",12,SettingsTheme.Quiet);
    private readonly ComboBox icons;
    private FrameworkElement character=null!;
    private bool MenuOnRight=>CornerStartLayout.Left(settings.StartMenuCorner);
    private bool Animate=>Motion.Enabled&&!settings.ReduceMotion;

    internal StartPetPreviewWindow(Settings source)
    {
        settings=source.CopyForPetPreview();
        var content=new Grid{Margin=new(18,14,18,8)};
        content.RowDefinitions.Add(new());
        content.RowDefinitions.Add(new(){Height=GridLength.Auto});
        viewport=new Border
        {
            MinHeight=115,Background=PetStudio.StageSurface(),BorderBrush=SettingsTheme.Line,
            BorderThickness=new(1),CornerRadius=new(16),ClipToBounds=true
        };
        content.Children.Add(viewport);
        var controls=new StackPanel{Margin=new(0,9,0,0)};
        Accessibility.Live(status);
        controls.Children.Add(status);
        var actions=new WrapPanel();
        turn=SettingsDialogChrome.ActionButton("Look toward Start",()=>
        {
            Stop();
            if(character is CornerStartSpark spark)spark.SetPose(true,MenuOnRight,false,Animate);
            Report("Look toward Start");
        });
        swing=SettingsDialogChrome.ActionButton("Swing feet",()=>
        {
            Stop();
            if(character is CornerStartSpark spark)
            {
                spark.SetPose(false,MenuOnRight,true,Animate);
                if(Animate)hoverDuration.Start();
            }
            Report("Swing feet");
        });
        pulse=SettingsDialogChrome.ActionButton("Hover highlight",()=>
        {
            Stop();
            CornerStartIcon.React(character,settings);
            Report("Hover highlight");
        });
        actions.Children.Add(turn);
        actions.Children.Add(swing);
        actions.Children.Add(pulse);
        actions.Children.Add(SettingsDialogChrome.ActionButton("Stop preview",Stop));
        controls.Children.Add(actions);
        icons=new ComboBox
        {
            ItemsSource=Array.ConvertAll(CornerStartIcon.Styles,SettingsWindow.StartIconCaption),
            ItemTemplate=Localization.OptionTemplate,MaxWidth=320,HorizontalAlignment=HorizontalAlignment.Left,MinWidth=220,
            SelectedIndex=Array.IndexOf(CornerStartIcon.Styles,CornerStartIcon.Normalize(settings.StartMenuIconStyle))
        };
        UI.LocalizedName(icons,"Start icon");
        controls.Children.Add(icons);
        icons.SelectionChanged+=(_,_)=>{if(icons.SelectedIndex>=0)ShowCharacter();};
        expedition=new(settings.StartMenuCorner);
        expeditionScenes=new ComboBox
        {
            ItemsSource=ExpeditionNames,ItemTemplate=Localization.OptionTemplate,SelectedIndex=0,
            MinWidth=220,HorizontalAlignment=HorizontalAlignment.Left
        };
        UI.LocalizedName(expeditionScenes,"Spark expeditions");
        SettingsDialogChrome.RoundInputs(icons,expeditionScenes);
        UI.LocalizedName(expeditionTimeline,"Expedition timeline");
        expeditionTimeline.ValueChanged+=(_,_)=>
        {
            if(!expeditionRunning){expeditionClock.Stop();ShowExpeditionFrame();}
        };
        expeditionScenes.SelectionChanged+=(_,_)=>
        {
            PauseExpedition();
            if(expeditionScenes.SelectedIndex>=0)
            {
                SetExpeditionPosition(0);
                ShowExpeditionFrame();
            }
        };
        var expeditionButtons=new WrapPanel();
        expeditionButtons.Children.Add(PetStudio.IconButton("play","Resume scene",PlayExpedition));
        expeditionButtons.Children.Add(PetStudio.IconButton("pause","Pause scene",PauseExpedition));
        expeditionButtons.Children.Add(PetStudio.IconButton("reset","Replay scene",()=>{SetExpeditionPosition(0);PlayExpedition();}));
        var expeditionChoice=new WrapPanel{Children={expeditionScenes,expeditionButtons}};
        PetStudio.Section(expeditionControls,"Spark expeditions",expeditionChoice,expeditionTimeline);
        controls.Children.Add(expeditionControls);
        expeditionClock.Tick+=(_,_)=>
        {
            if(!Animate){PauseExpedition();return;}
            double progress=(Environment.TickCount64-expeditionStarted)/(double)ExpeditionDuration;
            SetExpeditionPosition(Math.Min(1,progress));
            ShowExpeditionFrame();
            if(progress>=1)PauseExpedition();
        };
        var scroll=UI.Scroll(controls);
        scroll.MaxHeight=248;
        content.SizeChanged+=(_,_)=>scroll.MaxHeight=Math.Clamp(content.ActualHeight-115,0,248);
        Grid.SetRow(scroll,1);
        content.Children.Add(scroll);
        hoverDuration.Tick+=(_,_)=>
        {
            hoverDuration.Stop();
            if(character is CornerStartSpark spark)spark.SetPose(false,MenuOnRight,false,Animate);
        };
        PetStudio.Configure(this,"Start animation preview","Start pet",content);
        ShowCharacter();
        Deactivated+=(_,_)=>Stop();
        Closed+=(_,_)=>{hoverDuration.Stop();PauseExpedition();};
    }

    private void ShowCharacter()
    {
        hoverDuration.Stop();
        PauseExpedition();
        SetExpeditionPosition(0);
        settings.StartMenuIconStyle=CornerStartIcon.Styles[icons.SelectedIndex];
        character=CornerStartIcon.Create(settings,settings.StartMenuIconStyle==CornerStartIcon.SparkStyle?56:34,SettingsTheme.Bone);
        ShowSeatedCharacter();
        bool spark=character is CornerStartSpark;
        turn.Visibility=swing.Visibility=spark?Visibility.Visible:Visibility.Collapsed;
        pulse.Visibility=spark?Visibility.Collapsed:Visibility.Visible;
        expeditionControls.Visibility=spark?Visibility.Visible:Visibility.Collapsed;
        Report("Choose an animation");
    }

    private void Stop()
    {
        hoverDuration.Stop();
        PauseExpedition();
        SetExpeditionPosition(0);
        if(viewport.Child==expedition)ShowSeatedCharacter();
        character.BeginAnimation(OpacityProperty,null);
        if(character is CornerStartSpark spark)spark.SetPose(false,MenuOnRight,false,false);
        Report("Preview stopped.");
    }

    private void ShowSeatedCharacter()
    {
        if(character.Parent is Viewbox previous)previous.Child=null;
        viewport.Child=new Viewbox{Child=character,Margin=new(8),MaxWidth=220,MaxHeight=220};
    }

    private int ExpeditionDuration=>StartExpeditionChoreography.DurationMilliseconds(expeditionScenes.SelectedIndex);

    private void SetExpeditionPosition(double progress)
    {
        bool wasRunning=expeditionRunning;
        expeditionRunning=true;
        expeditionTimeline.Value=progress;
        expeditionRunning=wasRunning;
    }

    private void ShowExpeditionFrame()
    {
        int scene=expeditionScenes.SelectedIndex;
        if(scene<0||character is not CornerStartSpark)return;
        hoverDuration.Stop();
        if(viewport.Child!=expedition)
        {
            viewport.Child=expedition;
            Report(ExpeditionNames[scene]);
        }
        ExpeditionCenter=expedition.ShowFrame(scene,expeditionTimeline.Value);
    }

    private void PlayExpedition()
    {
        if(!Animate)
        {
            SetExpeditionPosition(.5);
            ShowExpeditionFrame();
            return;
        }
        if(expeditionTimeline.Value>=1)SetExpeditionPosition(0);
        expeditionStarted=Environment.TickCount64-(long)(expeditionTimeline.Value*ExpeditionDuration);
        ShowExpeditionFrame();
        expeditionClock.Start();
    }

    private void PauseExpedition()=>expeditionClock.Stop();

    internal Point ExpeditionCenter {get;private set;}
    internal bool ExpeditionVisible=>viewport.Child==expedition;

    private void Report(string text)=>Accessibility.Announce(status,Localization.Text(text));
}

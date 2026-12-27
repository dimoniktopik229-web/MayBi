using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MayBi;

// The Sounds page of mockup v3-27: every pack shows the real shape of its sound and plays it under the
// pointer, and each sound can be heard and turned off by itself. There is no preview: a sound has no look.
public sealed partial class SettingsWindow
{
    private const int SoundTileBars=26;

    // Each pack is drawn with the shape mockup v3-27 gives it, so all six read apart at a glance.
    private static double SoundShape(string pack,double f)=>pack switch
    {
        "Glass"=>Math.Pow(1-f,1.6),
        "Wood"=>Math.Pow(1-f,4)+.05,
        "Bubble"=>Math.Abs(Math.Sin(f*9))*Math.Pow(1-f,.7),
        "Retro"=>((int)(f*8)%2==0?1:.35)*(1-f*.6),
        "Whisper"=>.22*Math.Sin(Math.PI*f)+.04,
        _=>Math.Pow(Math.Sin(Math.PI*f),1.5)
    };

    private void SoundsSettings()
    {
        var s=Draft;
        var followers=new List<FrameworkElement>();
        var switches=new List<(StackPanel Controls,CheckBox Toggle)>();
        void ShowState()
        {
            foreach(var item in followers)
                Depend(item,s.UiSoundsEnabled,"Sounds of presses and events¦sound","Sounds","Sound pack",nameof(Settings.UiSoundsEnabled));
            // Hearing a sound stays possible while sounds are off; only its switch waits.
            foreach(var (controls,toggle) in switches)
            {
                controls.IsEnabled=true;controls.Opacity=1;
                toggle.IsEnabled=s.UiSoundsEnabled;toggle.Opacity=s.UiSoundsEnabled?1:.45;
            }
        }
        // Trying a sound plays it even while sounds are off, so a pack can be picked before turning them on.
        void Hear(string pack,string sound)=>UiSoundPlayer.Shared.Play(pack,sound,Math.Max(10,s.UiSoundVolume));

        var master=GestureSwitch("Play interface sounds",s.UiSoundsEnabled,on=>{s.UiSoundsEnabled=on;ShowState();if(on)Hear(s.UiSoundPack,UiSoundEvents.ToggleOn);});
        AutomationProperties.SetAutomationId(master,nameof(Settings.UiSoundsEnabled));
        var volume=new ArcDial{Minimum=0,Maximum=100,Value=s.UiSoundVolume,TickFrequency=5,IsSnapToTickEnabled=true,SmallChange=5,LargeChange=10,
            Unit="%",Label="Sound volume",Foreground=MayFinderAppearance.Ink};
        UI.LocalizedName(volume,"Sound volume");AutomationProperties.SetAutomationId(volume,nameof(Settings.UiSoundVolume));
        volume.SetValue(PrecisePreviewAttachedProperty,true);
        volume.ValueChanged+=(_,_)=>{s.UiSoundVolume=(int)Math.Round(volume.Value);Save();};
        var loudness=new Border{Child=DialLayout(volume,DialText(RowBadge("Overall volume¦sound"),"Overall volume¦sound",Localization.Text("For every MayBi sound. The Windows volume stays as it is.")))};
        StyleDialCard(loudness,volume);
        var sounds=TaggedCard("Sound pack",PageCard("MayBi sounds¦sound",
            CardRow("Sounds of presses and events¦sound","Off by default.",master),CardRow(loudness)));
        AutomationProperties.SetAutomationId(sounds,"sounds-page");

        var packs=StageTiles("Sound pack",UiSoundPacks.All.Select(pack=>(pack.Title,(string?)pack.Description,(FrameworkElement)SoundPicture(pack),
            (Func<bool>)(()=>s.UiSoundPack==pack.Id),(Action)(()=>{s.UiSoundPack=pack.Id;Hear(pack.Id,UiSoundEvents.Notification);}))).ToArray());
        packs.Columns=3;
        // A short rest keeps a pointer that only crosses the tiles from setting them all off.
        var rest=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(220)};
        string? pointed=null;
        rest.Tick+=(_,_)=>{rest.Stop();if(pointed!=null)Hear(pointed,UiSoundEvents.Notification);};
        packs.Unloaded+=(_,_)=>rest.Stop();
        foreach(var (tile,pack) in packs.Children.OfType<Button>().Zip(UiSoundPacks.All))
        {
            AutomationProperties.SetAutomationId(tile,"sound-pack-"+pack.Id);
            tile.MouseEnter+=(_,_)=>{pointed=pack.Id;rest.Stop();rest.Start();};
            tile.MouseLeave+=(_,_)=>{pointed=null;rest.Stop();};
            // The press itself plays the sound, so the waiting one is dropped.
            tile.PreviewMouseLeftButtonDown+=(_,_)=>rest.Stop();
        }
        var choose=PageCard("Pack¦sound",CardBlock("How it sounds¦sound","Point to hear it. Press to choose.",packs));

        var list=new StackPanel();
        // These five tiles are a step larger in the mockup.
        static FrameworkElement SoundBadge(string title){var badge=RowBadge(title);badge.LayoutTransform=new ScaleTransform(36/SettingsBadgeArt.Size,36/SettingsBadgeArt.Size);return badge;}
        void SoundRow(string title,string help,string name,string sound,bool value,Action<bool> change)
        {
            var toggle=GestureSwitch(name,value,change);
            AutomationProperties.SetAutomationId(toggle,UiSoundEvents.Setting(sound));
            bool on=false;
            var play=PagePill("Hear it",()=>
            {
                // The switch has two sounds: they take turns.
                on=!on;Hear(s.UiSoundPack,sound==UiSoundEvents.ToggleOn&&!on?UiSoundEvents.ToggleOff:sound);
            });
            var glyph=Icons.Create("play",12,SettingsTheme.Bone);glyph.Margin=new(0,0,7,0);glyph.VerticalAlignment=VerticalAlignment.Center;
            var caption=UI.Caption("Hear it",13,SettingsTheme.Bone);caption.FontWeight=FontWeights.SemiBold;
            play.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={glyph,caption}};
            play.Margin=new(0);
            play.Padding=new(14,6,14,7);play.Tag=new CornerRadius(11);play.Background=SettingsTheme.ButtonFace;play.BorderBrush=SettingsTheme.ButtonEdge;
            AutomationProperties.SetName(play,Localization.Text("Hear it")+": "+Localization.Text(title));
            AutomationProperties.SetAutomationId(play,"sound-play-"+sound);
            var controls=new StackPanel{Orientation=Orientation.Horizontal,Children={play,toggle}};
            var heading=RowHeading(SoundBadge(title),RowTitle(title),help);heading.ColumnDefinitions[0].Width=new GridLength(51);
            var row=new Border{CornerRadius=new(14),BorderThickness=new(1),BorderBrush=SettingsTheme.Line,Background=SettingsTheme.CardRaised,Padding=new(14,10,14,10),Margin=new(0,0,0,8),
                Child=RowLayout(heading,controls)};
            followers.Add(row);switches.Add((controls,toggle));
            MayFinderAppearance.Preserve(row);
            list.Children.Add(row);
        }
        SoundRow("Button press¦sound","","Clicks",UiSoundEvents.Click,s.UiSoundClick,on=>s.UiSoundClick=on);
        SoundRow("Switch¦sound","Two sounds: on and off","Switches",UiSoundEvents.ToggleOn,s.UiSoundToggle,on=>s.UiSoundToggle=on);
        SoundRow("Notification¦sound","","Notifications",UiSoundEvents.Notification,s.UiSoundNotification,on=>s.UiSoundNotification=on);
        SoundRow("Opening a program from the dock¦sound","","Opening apps from the dock",UiSoundEvents.DockLaunch,s.UiSoundDockLaunch,on=>s.UiSoundDockLaunch=on);
        SoundRow("Changing the window in the dock¦sound","","Switching windows in the dock",UiSoundEvents.DockSwitch,s.UiSoundDockSwitch,on=>s.UiSoundDockSwitch=on);
        var which=TaggedCard("Which sounds play",PageCard("Which sounds play",CardBlock("Each one by itself¦sound","",list)));

        var hours=CardRow("During quiet hours¦sound","",GestureSwitch("Stay quiet during quiet hours",s.UiSoundFollowQuiet,on=>s.UiSoundFollowQuiet=on));
        var games=CardRow("In games and Gaming mode¦sound","",GestureSwitch("Stay quiet during games and in Gaming mode",s.UiSoundPauseGames,on=>s.UiSoundPauseGames=on));
        followers.Add(hours);followers.Add(games);followers.Add(loudness);
        var quiet=TaggedCard("When to stay quiet",PageCard("When to stay quiet",hours,games));

        foreach(var card in new[]{sounds,choose,which,quiet}){UiSounds.SetSilent(card,true);page.Children.Add(card);}
        ShowState();
    }

    // The shape of the pack's own notification sound on a dark plate with a glow of its color.
    private static Border SoundPicture(UiSoundPack pack)
    {
        var color=(ColorConverter.ConvertFromString(pack.Color) as Color?)??Colors.White;
        var fill=new SolidColorBrush(color);fill.Freeze();
        var bars=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        for(int i=0;i<SoundTileBars;i++)
            bars.Children.Add(new Rectangle{Width=4,Height=Math.Max(4,64*SoundShape(pack.Id,(double)i/SoundTileBars)),RadiusX=2,RadiusY=2,Margin=new(1.5,0,1.5,0),Fill=fill,VerticalAlignment=VerticalAlignment.Center});
        var glow=new RadialGradientBrush(Color.FromArgb(0x30,color.R,color.G,color.B),Color.FromArgb(0,color.R,color.G,color.B)){Center=new(.5,.4),GradientOrigin=new(.5,.4),RadiusX=.55,RadiusY=.8};glow.Freeze();
        return new Border{Height=112,CornerRadius=new(14,14,0,0),Background=UI.Brush("#14161C"),IsHitTestVisible=false,
            Child=new Border{CornerRadius=new(14,14,0,0),Background=glow,Child=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Margin=new(12,0,12,0),Child=bars}}};
    }
}

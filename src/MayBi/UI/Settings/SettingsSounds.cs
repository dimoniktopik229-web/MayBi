using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static readonly (string Sound,string Title,string Icon)[] UiSoundTryouts=
        [(UiSoundEvents.Click,"Button press","mouse"),(UiSoundEvents.ToggleOn,"Switch","check"),(UiSoundEvents.Notification,"Notification","bell"),
         (UiSoundEvents.DockLaunch,"Open an app","nav-launch"),(UiSoundEvents.DockSwitch,"Switch windows","layers")];

    // The Sounds page: a card to try every sound of the chosen pack, the packs themselves, one switch
    // per sound and when MayBi stays quiet. Everything here is off until the first switch is turned on.
    private void SoundsSettings()
    {
        var s=Draft;
        var body=new StackPanel();AutomationProperties.SetAutomationId(body,"sounds-page");
        // The page plays its own previews, so its buttons and switches never add a second sound.
        UiSounds.SetSilent(body,true);
        var layout=new Grid();
        layout.ColumnDefinitions.Add(new());layout.ColumnDefinitions.Add(new());
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var controls=new StackPanel();

        // Preview card: a waveform of the last sound and a row of things to press.
        const int bars=36;
        var scope=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Height=90,Margin=new(18,64,18,0),IsHitTestVisible=false};
        var scopeBars=new List<Rectangle>();
        for(int index=0;index<bars;index++)
        {
            var bar=new Rectangle{Width=5,Height=4,RadiusX=2.5,RadiusY=2.5,Margin=new(2,0,2,0),VerticalAlignment=VerticalAlignment.Center,Fill=Brushes.White,Opacity=.35};
            scopeBars.Add(bar);scope.Children.Add(bar);
        }
        UI.LocalizedName(scope,"Sound waveform");
        var tryouts=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center,Margin=new(14,18,14,10)};
        var hint=new Border{CornerRadius=new(10),Padding=new(10,5,10,6),Margin=new(0,0,0,14),Background=new SolidColorBrush(Color.FromArgb(0x99,0,0,0)),
            HorizontalAlignment=HorizontalAlignment.Center,IsHitTestVisible=false,
            Child=UI.Caption("Press a button to hear it.",11.5,Brushes.White)};
        var stage=new StackPanel{MinHeight=300,Children={scope,tryouts,hint}};
        UI.LocalizedName(stage,"Sound preview");AutomationProperties.SetAutomationId(stage,"sound-preview");
        var pill=new Border
        {
            CornerRadius=new(12),Padding=new(12,5,12,6),Margin=new(12),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false,
            Background=new SolidColorBrush(Color.FromArgb(70,0,0,0)),BorderBrush=new SolidColorBrush(Color.FromArgb(46,255,255,255)),BorderThickness=new(.8),
            Child=new TextBlock{Text=SpacedTitle(Localization.Text("Sounds")),FontFamily=SettingsTheme.Display,FontWeight=FontWeights.Bold,
                FontSize=10.5*Accessibility.TextScale,Foreground=Brushes.White}
        };
        var packName=new TextBlock{FontFamily=SettingsTheme.Display,FontWeight=FontWeights.SemiBold,FontSize=12*Accessibility.TextScale,Foreground=Brushes.White,
            Margin=new(14),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false};
        var card=new Border
        {
            CornerRadius=new(18),BorderThickness=new(1),BorderBrush=PreviewCardRim,Background=PreviewCardWallpaper,ClipToBounds=true,
            VerticalAlignment=VerticalAlignment.Top,Child=new Grid{Children={stage,pill,packName}},
            Effect=Accessibility.HighContrast?null:new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=28,ShadowDepth=6,Direction=270,Opacity=.32,Color=Colors.Black}
        };
        var panel=new Border{CornerRadius=new(18),BorderThickness=new(1),BorderBrush=SettingsTheme.Line,Background=SettingsTheme.CardRaised,
            Padding=new(18,14,18,16),VerticalAlignment=VerticalAlignment.Top,Child=controls};
        layout.Children.Add(card);layout.Children.Add(panel);body.Children.Add(layout);
        void Arrange()
        {
            bool wide=layout.ActualWidth>=770*Accessibility.TextScale;
            layout.ColumnDefinitions[0].Width=new GridLength(wide?1.2:1,GridUnitType.Star);
            layout.ColumnDefinitions[1].Width=wide?new GridLength(1,GridUnitType.Star):new GridLength(0);
            Grid.SetColumn(panel,wide?1:0);Grid.SetRow(panel,wide?0:1);
            panel.Margin=wide?new Thickness(16,0,0,0):new Thickness(0,16,0,0);
        }
        layout.SizeChanged+=(_,args)=>{if(args.WidthChanged)Arrange();};
        Arrange();

        Color PackColor(string id)=>(ColorConverter.ConvertFromString(UiSoundPacks.For(id).Color) as Color?)??Colors.White;
        void Draw(string pack,string sound)
        {
            var outline=UiSoundSynth.Outline(UiSoundSynth.Render(pack,sound),bars);
            var brush=new SolidColorBrush(PackColor(pack));
            for(int index=0;index<bars;index++)
            {
                var bar=scopeBars[index];
                bar.Fill=brush;
                bar.Height=4+86*Math.Clamp(outline[index],0,1);
                if(Accessibility.HighContrast||!SystemParameters.ClientAreaAnimation){bar.Opacity=.9;continue;}
                bar.BeginAnimation(OpacityProperty,new DoubleAnimation(1,.45,TimeSpan.FromMilliseconds(900))
                    {BeginTime=TimeSpan.FromMilliseconds(index*8),EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
            }
        }
        // Trying a sound plays it even while sounds are off, so a pack can be picked before turning them on.
        void Hear(string pack,string sound)
        {
            Draw(pack,sound);
            UiSoundPlayer.Shared.Play(pack,sound,Math.Max(10,s.UiSoundVolume));
        }

        bool switchOn=false;
        foreach(var (sound,title,icon) in UiSoundTryouts)
        {
            string current=sound;
            var text=UI.Caption(title,11.5,Brushes.White);MayFinderAppearance.Preserve(text);
            var glyph=Icons.Create(icon,14,Brushes.White);glyph.Margin=new(0,0,6,0);
            var button=UI.CaptionButton(title,()=>{});
            button.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={glyph,text}};
            button.Padding=new(12,6,12,7);button.Margin=new(4);button.Tag=new CornerRadius(16);
            button.Background=new SolidColorBrush(Color.FromArgb(0x33,0xFF,0xFF,0xFF));
            MayFinderAppearance.Preserve(button);
            button.Click+=(_,_)=>
            {
                string play=current;
                if(current==UiSoundEvents.ToggleOn){switchOn=!switchOn;play=switchOn?UiSoundEvents.ToggleOn:UiSoundEvents.ToggleOff;}
                Hear(s.UiSoundPack,play);
            };
            AutomationProperties.SetAutomationId(button,"sound-try-"+current);
            tryouts.Children.Add(button);
        }

        var options=new StackPanel();
        var soundRows=new StackPanel();
        void Refresh()
        {
            var pack=UiSoundPacks.For(s.UiSoundPack);
            packName.Text=Localization.Text(pack.Title);
            options.IsEnabled=s.UiSoundsEnabled;options.Opacity=s.UiSoundsEnabled?1:.5;
        }
        void Heading(Panel target,string text,bool first=false)
        {
            var label=UI.Caption(text,13,SettingsTheme.Bone);label.FontWeight=FontWeights.SemiBold;label.Margin=new(0,first?0:16,0,6);
            target.Children.Add(label);
        }
        var master=Check("Play interface sounds",s.UiSoundsEnabled,v=>{s.UiSoundsEnabled=v;Refresh();if(v)Hear(s.UiSoundPack,UiSoundEvents.ToggleOn);});
        AutomationProperties.SetAutomationId(master,nameof(Settings.UiSoundsEnabled));
        controls.Children.Add(master);
        controls.Children.Add(options);
        AddSlider(options,"Sound volume",s.UiSoundVolume,0,100,v=>{s.UiSoundVolume=(int)v;},"%",5);

        // Packs: each tile shows the shape of its click and plays it when picked.
        Heading(options,"Sound pack");
        var packs=new WrapPanel();UI.LocalizedName(packs,"Sound pack");
        var packTiles=new List<(Button Button,string Id)>();
        void PaintPacks()
        {
            foreach(var (button,id) in packTiles)
            {
                bool on=id==s.UiSoundPack;
                button.BorderBrush=on?(Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.Bone):SettingsTheme.Line;
                button.BorderThickness=new(on?1.6:.7);
                AutomationProperties.SetItemStatus(button,on?Localization.Text("Selected"):"");
            }
        }
        foreach(var pack in UiSoundPacks.All)
        {
            string id=pack.Id;
            var picture=new StackPanel{Orientation=Orientation.Horizontal,Height=34,HorizontalAlignment=HorizontalAlignment.Center};
            var color=new SolidColorBrush(PackColor(id));
            foreach(double peak in UiSoundSynth.Outline(UiSoundSynth.Render(id,UiSoundEvents.Notification),14))
                picture.Children.Add(new Rectangle{Width=3,Height=3+29*Math.Clamp(peak,0,1),RadiusX=1.5,RadiusY=1.5,Margin=new(1.5,0,1.5,0),Fill=color,VerticalAlignment=VerticalAlignment.Center});
            var frame=new Border{CornerRadius=new(9),Background=UI.Brush("#661A1D24"),Padding=new(6,5,6,5),Child=picture};
            var title=UI.Caption(pack.Title,11.5,SettingsTheme.Bone);title.FontWeight=FontWeights.SemiBold;title.Margin=new(0,6,0,0);
            var about=UI.Caption(pack.Description,10.5,SettingsTheme.Quiet);about.TextWrapping=TextWrapping.Wrap;about.Margin=new(0,2,0,0);
            var button=UI.CaptionButton(pack.Title,()=>{s.UiSoundPack=id;PaintPacks();Refresh();Hear(id,UiSoundEvents.Notification);Save();});
            button.Content=new StackPanel{Children={frame,title,about}};button.Width=150;button.Padding=new(8,8,8,8);button.Margin=new(0,0,6,6);
            button.Tag=new CornerRadius(12);button.Background=UI.Brush("#14FFFFFF");button.HorizontalContentAlignment=HorizontalAlignment.Left;
            AutomationProperties.SetAutomationId(button,"sound-pack-"+id);
            packTiles.Add((button,id));packs.Children.Add(button);
        }
        options.Children.Add(packs);

        // One switch per sound, each with a button to hear it.
        Heading(options,"Which sounds play");
        void SoundRow(string name,string sound,bool value,Action<bool> change)
        {
            var check=Check(name,value,change);
            AutomationProperties.SetAutomationId(check,UiSoundEvents.Setting(sound));
            var play=Icons.Button("play",Localization.Text("Hear it")+": "+Localization.Text(name),()=>Hear(s.UiSoundPack,sound),false,30);
            play.VerticalAlignment=VerticalAlignment.Center;play.Margin=new(8,0,0,0);
            AutomationProperties.SetAutomationId(play,"sound-play-"+sound);
            var row=new DockPanel{LastChildFill=true};
            DockPanel.SetDock(play,Dock.Right);row.Children.Add(play);row.Children.Add(check);
            soundRows.Children.Add(row);
        }
        SoundRow("Clicks",UiSoundEvents.Click,s.UiSoundClick,v=>s.UiSoundClick=v);
        SoundRow("Switches",UiSoundEvents.ToggleOn,s.UiSoundToggle,v=>s.UiSoundToggle=v);
        SoundRow("Notifications",UiSoundEvents.Notification,s.UiSoundNotification,v=>s.UiSoundNotification=v);
        SoundRow("Opening apps from the dock",UiSoundEvents.DockLaunch,s.UiSoundDockLaunch,v=>s.UiSoundDockLaunch=v);
        SoundRow("Switching windows in the dock",UiSoundEvents.DockSwitch,s.UiSoundDockSwitch,v=>s.UiSoundDockSwitch=v);
        options.Children.Add(soundRows);

        Heading(options,"When to stay quiet");
        options.Children.Add(Check("Stay quiet during quiet hours",s.UiSoundFollowQuiet,v=>s.UiSoundFollowQuiet=v));
        options.Children.Add(Check("Stay quiet during games and in Gaming mode",s.UiSoundPauseGames,v=>s.UiSoundPauseGames=v));
        var note=UI.Caption("MayBi makes these sounds itself, so they work without any sound files. The timer keeps its own chime.",11,UI.Muted);
        note.TextWrapping=TextWrapping.Wrap;note.Margin=new(0,12,0,0);
        options.Children.Add(note);

        PaintPacks();Refresh();Draw(s.UiSoundPack,UiSoundEvents.Click);
        page.Children.Add(body);
    }
}

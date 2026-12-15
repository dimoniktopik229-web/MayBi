using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private DesktopEffectLayer? effectsPreview;

    // The card is the wallpaper with the chosen effect falling over it; the panel beside it holds the choice,
    // four sliders and the pause rules. Every change shows on the card at once and stays a draft until Apply.
    private void EffectsSettings()
    {
        var s=Draft;
        var body=new StackPanel();AutomationProperties.SetAutomationId(body,"effects-page");
        var layout=new Grid();
        layout.ColumnDefinitions.Add(new());layout.ColumnDefinitions.Add(new());
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var controls=new StackPanel();

        effectsPreview=new DesktopEffectLayer(DesktopEffectLayer.Look.From(s),1080);
        var scene=new Grid{Height=340};
        scene.Children.Add(effectsPreview);
        var empty=UI.Caption("Choose an effect to see it here.",12,Brushes.White);
        empty.HorizontalAlignment=HorizontalAlignment.Center;empty.VerticalAlignment=VerticalAlignment.Center;
        var emptyChip=new Border{Child=empty,CornerRadius=new(10),Padding=new(12,6,12,7),Background=new SolidColorBrush(Color.FromArgb(0x99,0,0,0)),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        scene.Children.Add(emptyChip);
        UI.LocalizedName(scene,"Effects preview");AutomationProperties.SetAutomationId(scene,"effects-preview");
        var pill=new Border
        {
            CornerRadius=new(12),Padding=new(12,5,12,6),Margin=new(12),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
            Background=new SolidColorBrush(Color.FromArgb(70,0,0,0)),BorderBrush=new SolidColorBrush(Color.FromArgb(46,255,255,255)),BorderThickness=new(.8),
            Child=new TextBlock{Text=SpacedTitle(Localization.Text("Effects")),FontFamily=SettingsTheme.Display,FontWeight=FontWeights.Bold,
                FontSize=10.5*Accessibility.TextScale,Foreground=Brushes.White}
        };
        var card=new Border
        {
            CornerRadius=new(18),BorderThickness=new(1),BorderBrush=PreviewCardRim,Background=PreviewCardWallpaper,ClipToBounds=true,
            VerticalAlignment=VerticalAlignment.Top,Child=new Grid{Children={scene,pill}},
            Effect=Accessibility.HighContrast?null:new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=28,ShadowDepth=6,Direction=270,Opacity=.32,Color=Colors.Black}
        };
        var panel=new Border{CornerRadius=new(18),BorderThickness=new(1),BorderBrush=SettingsTheme.Line,Background=SettingsTheme.CardRaised,
            Padding=new(18,14,18,16),VerticalAlignment=VerticalAlignment.Top,Child=controls};
        layout.Children.Add(card);layout.Children.Add(panel);body.Children.Add(layout);
        void Arrange()
        {
            bool wide=layout.ActualWidth>=770*Accessibility.TextScale;
            layout.ColumnDefinitions[0].Width=new GridLength(wide?1.35:1,GridUnitType.Star);
            layout.ColumnDefinitions[1].Width=wide?new GridLength(1,GridUnitType.Star):new GridLength(0);
            Grid.SetColumn(panel,wide?1:0);Grid.SetRow(panel,wide?0:1);
            panel.Margin=wide?new Thickness(16,0,0,0):new Thickness(0,16,0,0);
        }
        layout.SizeChanged+=(_,args)=>{if(args.WidthChanged)Arrange();};
        Arrange();

        var tuning=new StackPanel();
        var nowLine=UI.Caption("",11,UI.Muted);nowLine.TextWrapping=TextWrapping.Wrap;nowLine.Margin=new(0,2,0,0);
        AutomationProperties.SetAutomationId(nowLine,"effect-now");
        void Paint()
        {
            bool on=s.DesktopEffect!="None";
            // Seasons and weather show what they would draw today, and say so under the choice.
            string kind=DesktopEffectPolicy.Resolve(s,DateTimeOffset.UtcNow,DateTime.Now,app.Weather?.Saved(s));
            effectsPreview?.Configure(DesktopEffectLayer.Look.From(s) with {Kind=kind});
            nowLine.Text=s.DesktopEffect switch
            {
                "Seasons"=>Localization.Format("Now: {0}.",Localization.Text(EffectName(kind))),
                "Weather" when WeatherService.Key(s).Length==0=>Localization.Format("Choose a city on the Weather page to follow it. Until then: {0}.",Localization.Text(EffectName(kind))),
                "Weather" when kind=="None"=>Localization.Text("Nothing is falling outside right now."),
                "Weather"=>Localization.Format("Now: {0}.",Localization.Text(EffectName(kind))),
                _=>""
            };
            nowLine.Visibility=nowLine.Text.Length>0?Visibility.Visible:Visibility.Collapsed;
            emptyChip.Visibility=on&&DesktopEffectLayer.Draws(kind)?Visibility.Collapsed:Visibility.Visible;
            empty.Text=Localization.Text(on?"Nothing is falling outside right now.":"Choose an effect to see it here.");
            tuning.IsEnabled=on;tuning.Opacity=on?1:.5;
        }
        void Heading(string text,bool first=false)
        {
            var label=UI.Caption(text,13,SettingsTheme.Bone);label.FontWeight=FontWeights.SemiBold;label.Margin=new(0,first?0:16,0,6);
            controls.Children.Add(label);
        }
        Heading("Effect",true);
        // One choice across two rows of chips: an effect of your own, or one MayBi picks for you.
        var chips=new System.Collections.Generic.List<(Button Button,string Kind)>();
        void PaintChips()
        {
            foreach(var (button,kind) in chips)
            {
                bool on=kind==s.DesktopEffect;
                button.Background=on?(Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.Line):Brushes.Transparent;
                if(button.Content is TextBlock text)text.Foreground=on?(Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.Bone):SettingsTheme.Quiet;
                AutomationProperties.SetItemStatus(button,on?Localization.Text("Selected"):"");
            }
        }
        WrapPanel ChipRow(string name,params (string Kind,string Label)[] items)
        {
            var row=new WrapPanel{Margin=new(0,0,0,6)};UI.LocalizedName(row,name);
            foreach(var (kind,label) in items)
            {
                var button=UI.CaptionButton(label,()=>{s.DesktopEffect=kind;PaintChips();Paint();Save();});
                var text=UI.Caption(label,12,SettingsTheme.Quiet);MayFinderAppearance.Preserve(text);
                button.Content=text;button.Padding=new(12,4,12,5);button.MinHeight=28;button.Margin=new(0,0,6,6);button.Tag=new CornerRadius(14);
                button.BorderThickness=new(.7);button.BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Line;
                AutomationProperties.SetAutomationId(button,"effect-"+kind);MayFinderAppearance.Preserve(button);
                chips.Add((button,kind));row.Children.Add(button);
            }
            return row;
        }
        controls.Children.Add(ChipRow("Effect",("None","No effect"),("Snow","Snow"),("Rain","Rain"),("Sakura","Sakura"),("Leaves","Leaves"),("Fireflies","Fireflies"),("Stars","Stars"),("Fog","Fog")));
        var automatic=UI.Caption("Automatic",12,UI.Muted);automatic.Margin=new(0,4,0,4);controls.Children.Add(automatic);
        controls.Children.Add(ChipRow("Automatic effect",("Seasons","By season"),("Weather","As outside")));
        controls.Children.Add(nowLine);
        PaintChips();
        controls.Children.Add(tuning);
        void Slider(string caption,string key,double value,double min,double max,Action<double> change,string unit)
        {
            AddSlider(tuning,caption,value,min,max,next=>{change(next);Paint();},unit,1);
            AutomationProperties.SetAutomationId(SettingTree(tuning).OfType<System.Windows.Controls.Slider>().Last(),key);
        }
        var look=UI.Caption("Look",13,SettingsTheme.Bone);look.FontWeight=FontWeights.SemiBold;look.Margin=new(0,16,0,6);tuning.Children.Add(look);
        Slider("Intensity",nameof(Settings.DesktopEffectIntensity),s.DesktopEffectIntensity,10,100,value=>s.DesktopEffectIntensity=(int)value,"%");
        Slider("Speed",nameof(Settings.DesktopEffectSpeed),s.DesktopEffectSpeed,25,200,value=>s.DesktopEffectSpeed=(int)value,"%");
        Slider("Size",nameof(Settings.DesktopEffectSize),s.DesktopEffectSize,50,200,value=>s.DesktopEffectSize=(int)value,"%");
        Slider("Wind",nameof(Settings.DesktopEffectWind),s.DesktopEffectWind,-100,100,value=>s.DesktopEffectWind=(int)value,"%");
        var pause=UI.Caption("Pause",13,SettingsTheme.Bone);pause.FontWeight=FontWeights.SemiBold;pause.Margin=new(0,16,0,6);tuning.Children.Add(pause);
        tuning.Children.Add(Check("Pause while a window fills the screen",s.DesktopEffectPauseCovered,v=>s.DesktopEffectPauseCovered=v));
        tuning.Children.Add(Check("Pause on battery power",s.DesktopEffectPauseBattery,v=>s.DesktopEffectPauseBattery=v));
        tuning.Children.Add(Check("Pause during games and in Gaming mode",s.DesktopEffectPauseGames,v=>s.DesktopEffectPauseGames=v));
        var note=UI.Caption("Effects fall over the wallpaper and the desktop icons, under every window. Clicks go through them.",11,UI.Muted);
        note.TextWrapping=TextWrapping.Wrap;note.Margin=new(0,10,0,0);controls.Children.Add(note);
        controls.Children.Add(UI.Caption("Changes stay in this draft until Apply.",11,UI.Muted));
        WindowMotionSection(body);
        page.Children.Add(body);
        Paint();
    }

    private static string EffectName(string kind)=>kind switch
    {
        "Snow"=>"snow","Rain"=>"rain","Sakura"=>"sakura","Leaves"=>"autumn leaves","Fireflies"=>"fireflies","Stars"=>"stars","Fog"=>"fog",_=>"no effect"
    };
}

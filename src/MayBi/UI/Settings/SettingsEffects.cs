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

        effectsPreview=new DesktopEffectLayer(DesktopEffectLayer.Look.From(s),1080);
        var scene=new Grid();
        scene.Children.Add(effectsPreview);
        var empty=UI.Caption("Choose an effect to see it here.",12,Brushes.White);
        empty.HorizontalAlignment=HorizontalAlignment.Center;empty.VerticalAlignment=VerticalAlignment.Center;
        var emptyChip=new Border{Child=empty,CornerRadius=new(10),Padding=new(12,6,12,7),Background=new SolidColorBrush(Color.FromArgb(0x99,0,0,0)),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        scene.Children.Add(emptyChip);
        UI.LocalizedName(scene,"Effects preview");AutomationProperties.SetAutomationId(scene,"effects-preview");

        var stage=CreateStudioStage("Effects",scene);
        var controls=StudioSection("Effect",stage);AutomationProperties.SetAutomationId(controls,"effects-page");
        var pause=StudioSection("Pause",stage);
        var tuning=new StackPanel();
        var nowLine=UI.Caption("",11,UI.Muted);nowLine.TextWrapping=TextWrapping.Wrap;nowLine.Margin=new(0,2,0,0);
        AutomationProperties.SetAutomationId(nowLine,"effect-now");
        void Paint()
        {
            var s=Draft;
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
            stage.Value=on?Localization.Text(EffectName(kind)):"";
            EnableRows(on,tuning,pause);
        }
        stage.Repaint=Paint;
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
        controls.Children.Add(StudioRow("Effect",ChipRow("Effect",("None","No effect"),("Snow","Snow"),("Rain","Rain"),("Sakura","Sakura"),("Leaves","Leaves"),("Fireflies","Fireflies"),("Stars","Stars"),("Fog","Fog"))));
        controls.Children.Add(StudioRow("Automatic effect",new StackPanel{Children={ChipRow("Automatic effect",("Seasons","By season"),("Weather","As outside")),nowLine}}));
        PaintChips();
        controls.Children.Add(tuning);
        void Slider(string caption,string key,double value,double min,double max,Action<double> change,string unit)
        {
            AddSlider(tuning,caption,value,min,max,next=>{change(next);Paint();},unit,1);
            AutomationProperties.SetAutomationId(SettingTree(tuning).OfType<System.Windows.Controls.Slider>().Last(),key);
        }
        Slider("Intensity",nameof(Settings.DesktopEffectIntensity),s.DesktopEffectIntensity,10,100,value=>s.DesktopEffectIntensity=(int)value,"%");
        Slider("Speed",nameof(Settings.DesktopEffectSpeed),s.DesktopEffectSpeed,25,200,value=>s.DesktopEffectSpeed=(int)value,"%");
        Slider("Size",nameof(Settings.DesktopEffectSize),s.DesktopEffectSize,50,200,value=>s.DesktopEffectSize=(int)value,"%");
        Slider("Wind",nameof(Settings.DesktopEffectWind),s.DesktopEffectWind,-100,100,value=>s.DesktopEffectWind=(int)value,"%");
        pause.Children.Add(Check("Pause while a window fills the screen",s.DesktopEffectPauseCovered,v=>s.DesktopEffectPauseCovered=v));
        pause.Children.Add(Check("Pause on battery power",s.DesktopEffectPauseBattery,v=>s.DesktopEffectPauseBattery=v));
        pause.Children.Add(Check("Pause during games and in Gaming mode",s.DesktopEffectPauseGames,v=>s.DesktopEffectPauseGames=v));
        controls.Children.Add(StudioNote("Effects fall over the wallpaper and the desktop icons, under every window. Clicks go through them."));
        WindowMotionSection();
        Paint();
    }

    private static string EffectName(string kind)=>kind switch
    {
        "Snow"=>"snow","Rain"=>"rain","Sakura"=>"sakura","Leaves"=>"autumn leaves","Fireflies"=>"fireflies","Stars"=>"stars","Fog"=>"fog",_=>"no effect"
    };
}

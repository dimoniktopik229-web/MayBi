using System.Windows;
namespace MayBi;
public sealed partial class SettingsWindow
{
    // Built from the shared rows, so each reason reads as a switch row and its limit as a dial (template v3).
    private void SmartWarningsSettings()
    {
        var s=Draft;var body=new System.Windows.Controls.StackPanel();
        AddSlider(body,"Free space below, GB",s.SmartDiskFreeGb,1,1000,v=>s.SmartDiskFreeGb=v,"",1);
        AddSlider(body,"Memory usage above, %",s.SmartRamPercent,30,99,v=>s.SmartRamPercent=(int)v,"",1);
        body.Children.Add(UI.Caption("Warnings appear inside the island. The cooldown applies separately to each reason.",11,UI.Muted));
        body.Children.Add(Check("Low disk space",s.SmartDiskWarnings,v=>s.SmartDiskWarnings=v));
        body.Children.Add(Check("Memory almost full",s.SmartRamWarnings,v=>s.SmartRamWarnings=v));
        body.Children.Add(Check("App not responding",s.SmartHungWarnings,v=>s.SmartHungWarnings=v));
        AddSlider(body,"Not responding, seconds",s.SmartHungSeconds,5,300,v=>s.SmartHungSeconds=(int)v,"",1);
        AddSlider(body,"Warning cooldown, minutes",s.SmartWarningCooldownMinutes,1,1440,v=>s.SmartWarningCooldownMinutes=(int)v,"",1);
        page.Children.Add(Section("Smart warnings",body));
    }
    private void ActivityCapsulesSettings()=>page.Children.Add(Section("Activity capsules",app.Tools.ActivityPage(draft:Draft,stage:Save,refresh:()=>Navigate(current))));
}

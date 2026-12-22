using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private event Action? ShortcutDraftChanged;

    private static SettingsSearchItem ShortcutSetting(string id)=>id switch
    {
        "Visibility"=>new("Hide or show the island","Controls","Hide or show the island","Visibility hotkey key",""),
        "Tuck"=>new("Manual tuck shortcut","Controls","Manual tuck shortcut","Tuck hotkey key",""),
        "WindowsTaskbar"=>WindowsIntegrationTarget("windowsTaskbarKey") with {Title=WindowsTaskbarSection},
        "Library"=>new("Library shortcut","MayDock","Application library","Library shortcut key",""),
        "FocusDim"=>new("Focus dimming shortcut","Content","Focus sessions","Focus dimming shortcut key",""),
        "Recording"=>new("Recording shortcut","CaptureTools","Screen recording","Recording frame rate",""),
        _=>new("Open dock shortcut","Controls","Global hotkey","Hotkey key","")
    };

    private FrameworkElement ShortcutPreview(string action)
    {
        var key=UI.Text("",14,SettingsTheme.Bone);key.FontFamily=SettingsTheme.Mono;
        var status=UI.Text("",11,SettingsTheme.Quiet);Accessibility.Live(status);
        var jump=UI.CaptionButton("Go to conflicting shortcut",()=>
        {
            if(HotkeyPolicy.ConflictTarget(Draft,action) is string target)OpenSettingsSearchResult(ShortcutSetting(target));
        });
        jump.HorizontalAlignment=HorizontalAlignment.Left;jump.Margin=new(0,5,0,0);
        var content=new StackPanel();content.Children.Add(key);content.Children.Add(status);content.Children.Add(jump);
        var card=new Border{Child=content,Background=SettingsTheme.Void,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),CornerRadius=new(8),Padding=new(10),Margin=new(0,5,0,7)};
        void Update(bool draft)
        {
            var binding=HotkeyPolicy.Bindings(Draft).First(item=>item.Id==action);
            key.Text=binding.Modifiers+" + "+binding.Key;
            string? conflict=HotkeyPolicy.ConflictTarget(Draft,action);
            jump.Visibility=conflict==null?Visibility.Collapsed:Visibility.Visible;
            string label;
            if(!binding.Enabled)label=Localization.Text("Shortcut is disabled.");
            else if(conflict!=null)label=Localization.Format("Also assigned to {0}.",Localization.Text(ShortcutSetting(conflict).Title));
            else if(draft && HotkeyPolicy.Bindings(app.Settings).First(item=>item.Id==action)!=binding)
                label=Localization.Text("Windows will check this shortcut when you apply the changes.");
            else if(app.DiagnosticMode)label=Localization.Text("No MayBi shortcut conflicts in this example.");
            else label=Localization.Text(action switch
            {
                "Panel"=>app.HotkeyStatus,"Visibility"=>app.VisibilityHotkeyStatus,"Tuck"=>app.TuckHotkeyStatus,
                "Library"=>app.LibraryHotkey?.Status??"Windows registration is unavailable.",
                "FocusDim"=>app.FocusDim?.HotkeyStatus??"Windows registration is unavailable.",
                "Recording"=>app.RecordingKeys?.Status??"Windows registration is unavailable.",
                _=>app.WindowsShell?.ShortcutRegistered==true?"Windows registered this shortcut.":app.WindowsShell?.Status??"Windows registration is unavailable."
            });
            if(status.Text!=label)status.Text=label;
        }
        void OnDraftChanged()=>Update(true);
        void Applied(){if((app.CurrentUpdate&RuntimeChange.Settings)!=0)Update(false);}
        card.Loaded+=(_,_)=>{ShortcutDraftChanged+=OnDraftChanged;app.Updated+=Applied;Update(true);};
        card.Unloaded+=(_,_)=>{ShortcutDraftChanged-=OnDraftChanged;app.Updated-=Applied;};
        Update(true);
        return card;
    }
}

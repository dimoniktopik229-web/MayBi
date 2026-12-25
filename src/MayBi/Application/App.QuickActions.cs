using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace MayBi;

// One-press actions shared by the hot corners and the tray menu.
public sealed partial class App
{
    // Everything MayBi draws is out of sight until it is called back; the screen edges still bring it back for a moment.
    internal bool InterfaceHidden {get;private set;}
    internal void ToggleInterface(){InterfaceHidden=!InterfaceHidden;VisibilityCoordinator.For(this).Request();}
    internal void ShowInterface(){if(InterfaceHidden)ToggleInterface();}
    internal bool GameModeOn=>Settings.EcoMode&&Settings.HideFullscreen;
    internal void ToggleGameMode()
    {
        bool on=!GameModeOn;Settings.EcoMode=Settings.GameBoostEnabled=on;if(on)Settings.HideFullscreen=true;
        ChangeSettings();Notify(Localization.Text("Game mode"),Localization.Text(on?"On":"Off"));
    }
    internal void ToggleQuiet(){NotificationPolicy.ToggleQuiet(Settings,DateTimeOffset.Now);ChangeSettings();}
    internal void NewNote(){var note=Tools.DesktopNotes.Create();Tools.DesktopNotes.Focus(note);}
    internal void TogglePlayback(){if(Media is {CanToggle:true} media)_=media.Command("toggle");else KeyChord.Press(0xB3);}
    internal void ToggleMicrophone()
    {
        if(Audio.ToggleMicrophoneMute())Notify(Localization.Text("Microphone"),Localization.Text(Audio.MicrophoneMuted?"Off":"On"));
    }
    // The pointer that has just reached the corner is still moving and would wake the screen at once.
    internal async void TurnOffScreen()
    {
        await Task.Delay(600);if(quitting||overlay==null)return;
        PostMessage(new System.Windows.Interop.WindowInteropHelper(overlay).Handle,0x0112,0xF170,2);
    }
    [DllImport("user32.dll")]private static extern bool PostMessage(IntPtr window,uint message,nint wparam,nint lparam);
}

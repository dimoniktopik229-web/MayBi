using System;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void DesktopToolsSettings()
    {
        var s=Draft;var notes=new StackPanel();
        notes.Children.Add(Check("Show floating notes",s.FloatingNoteEnabled,v=>s.FloatingNoteEnabled=v));
        notes.Children.Add(Check("Auto-hide floating notes",s.FloatingNoteAutoHide,v=>s.FloatingNoteAutoHide=v));
        notes.Children.Add(Check("Align notes to widget grid",s.FloatingNoteSnapToGrid,v=>s.FloatingNoteSnapToGrid=v));
        notes.Children.Add(UI.Caption("Notes use the same grid step as monitoring widgets. A pinned or focused note stays visible; other notes follow fullscreen and maximized-window visibility settings.",11,UI.Muted));
        notes.Children.Add(FloatingNoteZoneEditor.Build(app,()=>app.Tools?.DesktopNotes,Draft,Save));
        notes.Children.Add(UI.CaptionButton("Open floating notes",()=>app.Tools.OpenPage("tools-note")));
        page.Children.Add(Section("Floating notes",notes));
        var sound=new StackPanel();sound.Children.Add(Check("Enable microphone ducking",s.MusicDuckingEnabled,v=>s.MusicDuckingEnabled=v));
        AddSlider(sound,"Music volume during speech",s.MusicDuckingPercent,0,100,v=>s.MusicDuckingPercent=(int)v,"%",1);
        AddSlider(sound,"Smooth transition",s.MusicDuckingTransitionMs,100,3000,v=>s.MusicDuckingTransitionMs=(int)v,"ms",50);
        sound.Children.Add(UI.Caption("Only selected app sessions are changed. Microphone peak detection does not record or save audio.",11,UI.Muted));
        sound.Children.Add(UI.CaptionButton("Choose ducking applications",()=>app.Tools.OpenPage("tools-ducking")));
        page.Children.Add(Section("Microphone ducking",sound));
        var transfer=new StackPanel();AddSlider(transfer,"Receiver link lifetime",s.PhoneTransferExpiryMinutes,1,30,v=>s.PhoneTransferExpiryMinutes=(int)v,"min",1);
        transfer.Children.Add(UI.Caption("Sharing starts only when you choose a file and press Send to phone. Cancel or expiry closes the receiver.",11,UI.Muted));
        transfer.Children.Add(UI.CaptionButton("Open file to phone",()=>app.Tools.OpenPage("tools-phone")));
        page.Children.Add(Section("File to phone",transfer));
    }
    // Reusable entry for the existing Visibility category.
    private void DesktopNotesVisibilitySettings()
    {
        var s=Draft;
        page.Children.Add(Section("Floating notes",Check("Show floating notes",s.FloatingNoteEnabled,v=>s.FloatingNoteEnabled=v),Check("Auto-hide floating notes",s.FloatingNoteAutoHide,v=>s.FloatingNoteAutoHide=v),UI.Caption("Pinned and focused notes stay visible. Other notes follow the shared fullscreen and maximized-window rules.",11,UI.Muted)));
    }
}

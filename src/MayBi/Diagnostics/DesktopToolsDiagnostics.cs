using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

internal static class DesktopToolsDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Desktop fixtures require isolated diagnostics.");
        Directory.CreateDirectory(directory);
        var screen=WorkspaceService.Screens().FirstOrDefault(s=>s.Primary)??WorkspaceService.Screens()[0];
        var fixture=new Window{Title="MayBi owned workspace fixture",Width=360,Height=240,ShowActivated=false,Background=Brushes.DimGray};
        try
        {
            fixture.Show();await Task.Delay(60);var hwnd=new WindowInteropHelper(fixture).Handle;
            var captured=WorkspaceService.Windows(h=>h==hwnd);
            check("Workspace capture fixture only enumerates its explicitly owned HWND",captured.Count==1&&captured[0].Handle==hwnd);
            var saved=new WorkspaceApp{X=.2,Y=.25,Width=.35,Height=.4,Monitor=screen.Id};var target=WorkspaceLayout.Restore(saved,screen);
            bool placed=WorkspaceService.Place(hwnd,target,false,screen);await Task.Delay(100);
            Native.GetWindowRect(hwnd,out var r);
            check("Workspace restore places only the owned fixture within its work area",placed&&Math.Abs(r.Left-target.Left)<=3&&Math.Abs(r.Top-target.Top)<=3&&Math.Abs(r.Right-r.Left-target.Width)<=3&&Math.Abs(r.Bottom-r.Top-target.Height)<=3);
            bool maximized=WorkspaceService.Place(hwnd,target,true,screen);await Task.Delay(100);
            check("Workspace owned fixture restores maximized state",maximized&&WorkspaceService.Windows(h=>h==hwnd).Any(w=>w.Maximized));
        }
        finally{fixture.Close();}
        bool enabled=app.Settings.FloatingNoteEnabled,autoHide=app.Settings.FloatingNoteAutoHide;var zone=app.Settings.FloatingNoteZone;
        var notes=app.Tools.DesktopNotes;FloatingNoteData? note=null,neighbor=null;
        try
        {
            app.Settings.FloatingNoteEnabled=true;app.Settings.FloatingNoteAutoHide=false;app.Settings.FloatingNoteZone=new();app.ChangeSettings();
            note=notes.Create();note.Position=new(){Monitor=screen.Id,X=.5,Y=.5};app.ChangeSettings();notes.Update(note,"Синтетическая заметка\nТекст сохраняется без потерь.");
            await Task.Delay(520);
            var persisted=app.Store.Load<FloatingNoteDocument>("floating-notes");
            check("Floating note debounced save retains exact multiline text",persisted.Items.Any(n=>n.Id==note.Id&&n.Text==note.Text));
            var window=notes.Windows.Single(w=>w.NoteId==note.Id);
            window.DiagnosticTuck(true);await Task.Delay((int)Math.Clamp(app.Settings.AnimationMs,0,1000)+80);
            check("Center note fades completely and has empty native hit geometry",window.RevealOpacity<=.00001&&MayFinderGlass.Contour(window)?.IsEmpty()==true);
            window.DiagnosticTuck(false);await Task.Delay((int)Math.Clamp(app.Settings.AnimationMs,0,1000)+80);
            check("Floating note restores visible surface and hit geometry",window.RevealOpacity>=.999&&MayFinderGlass.Contour(window)?.IsEmpty()==false);
            notes.Pin(note,true);app.Settings.FloatingNoteAutoHide=true;app.ChangeSettings();await Task.Delay(30);
            check("Pinned floating note stays visible under auto-hide",window.RevealOpacity>=.999);
            StartVisualDiagnostics.Save(window,Path.Combine(directory,"floating-note-owned-fixture.png"));
            check("Floating note uses only a bounded note-sized presentation HWND",window.ActualWidth<=FloatingNoteWindow.NoteSize.Width+64&&window.ActualHeight<=FloatingNoteWindow.NoteSize.Height+64);
            var configured=new FloatingNoteZonePreferences{Enabled=true,Monitor=screen.Id,Left=0,Top=0,Width=100,Height=100,Gap=20};
            var original=window.RestBounds;
            app.Settings.FloatingNoteZone=configured;app.ChangeSettings();
            check("Saving a floating-note zone leaves existing note coordinates unchanged",window.RestBounds==original);
            neighbor=notes.CreateInCurrentZone().Note;
            var other=neighbor==null?null:notes.Windows.Single(w=>w.NoteId==neighbor.Id);
            check("A new zone note appears within the selected display without overlapping the existing note",other!=null&&screen.Work.Contains(other.RestBounds)&&!other.RestBounds.IntersectsWith(original));
            var planned=notes.PlanZoneArrangement();
            app.Settings.FloatingNoteZone=configured with{Gap=21};
            check("Confirming a stale plan does not overwrite note positions",notes.ApplyZoneArrangement(planned)==FloatingNoteZoneStatus.Changed&&window.RestBounds==original);
            app.Settings.FloatingNoteZone=configured;
            bool arranged=notes.ApplyZoneArrangement(planned)==FloatingNoteZoneStatus.Ready;
            var stored=app.Store.Load<FloatingNoteDocument>("floating-notes");
            check("Confirmed note arrangement persists normalized placement and keeps text and pins",arranged&&window.RestBounds!=original&&stored.Items.Any(item=>item.Id==note.Id&&item.Text==note.Text&&item.Pinned&&item.Position.Monitor==screen.Id));
        }
        finally
        {if(note!=null)notes.Delete(note);if(neighbor!=null)notes.Delete(neighbor);app.Settings.FloatingNoteZone=zone;app.Settings.FloatingNoteEnabled=enabled;app.Settings.FloatingNoteAutoHide=autoHide;app.ChangeSettings();}
    }
}

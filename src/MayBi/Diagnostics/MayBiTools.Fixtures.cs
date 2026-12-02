using System;
using System.IO;
namespace MayBi;
internal sealed partial class MayBiTools
{
    internal void ReloadDiagnosticEvent()
    {
        if(!App.DiagnosticMode||!Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--isolated-diagnostics"))throw new InvalidOperationException("Event reload fixtures require an isolated profile.");
        RestoreEventState(App.Store.Load<MayBiEventState>("tools-event"));
    }
    internal FloatingNoteData SeedDiagnosticTools()
    {
        if(!App.DiagnosticMode||!Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--isolated-diagnostics"))throw new InvalidOperationException("Synthetic tools data requires an isolated profile.");
        captureOcrText=Localization.Text("Synthetic recognized text. No screen was captured.");captureOcrStatus="Ready. You can edit the text before copying.";
        var workspace=new SavedWorkspace{Name=Localization.Text("Work · synthetic example"),Saved=DateTimeOffset.Now,Apps=[new(){Path="C:/synthetic/Browser.exe",Title=Localization.Text("Synthetic document"),Monitor="fixture-primary",X=0,Y=0,Width=.55,Height=.9},new(){Path="C:/synthetic/Notes.exe",Title=Localization.Text("Synthetic notes"),Monitor="fixture-second",X=.6,Y=.05,Width=.35,Height=.8}]};desktopWorkspaces.Document.Items.Add(workspace);desktopWorkspaces.Save();
        var note=desktopNotes.Create();desktopNotes.Update(note,Localization.Text("Synthetic note.\nNo personal content is used."));desktopNotes.Pin(note,true);
        string file=Path.Combine(App.Store.DirectoryPath,"synthetic-phone-file.txt");File.WriteAllText(file,"Synthetic file for local UI diagnostics. No transfer is started.");DesktopChoosePhoneFile(file);StartEvent(Localization.Text("Example event"),300,DateTimeOffset.UtcNow);return note;
    }
}

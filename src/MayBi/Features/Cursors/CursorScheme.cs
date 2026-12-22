using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Media;
using Microsoft.Win32;

namespace MayBi;

// Where cursor values live: the current user's Windows cursor scheme, or a stand-in for tests.
internal interface ICursorTarget
{
    Dictionary<string,string?> Read(IEnumerable<string> names);
    void Write(IReadOnlyDictionary<string,string?> values);
    void Broadcast();
}

internal sealed class RegistryCursorTarget:ICursorTarget
{
    private const string KeyPath=@"Control Panel\Cursors";
    public Dictionary<string,string?> Read(IEnumerable<string> names)
    {
        using var key=Registry.CurrentUser.OpenSubKey(KeyPath);
        return names.ToDictionary(name=>name,name=>key?.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames)?.ToString());
    }
    public void Write(IReadOnlyDictionary<string,string?> values)
    {
        using var key=Registry.CurrentUser.CreateSubKey(KeyPath);
        foreach(var (name,value) in values)
        {
            if(value==null){key.DeleteValue(name,false);continue;}
            if(name==CursorScheme.SchemeSource||name==CursorScheme.BaseSize){key.SetValue(name,int.TryParse(value,out int number)?number:0,RegistryValueKind.DWord);continue;}
            key.SetValue(name,value,name.Length==0?RegistryValueKind.String:RegistryValueKind.ExpandString);
        }
    }
    // Tells Windows to load the scheme again, as the Mouse control panel does after Apply.
    public void Broadcast()=>SystemParametersInfo(0x0057,0,IntPtr.Zero,0x01|0x02);
    [DllImport("user32.dll",SetLastError=true)]private static extern bool SystemParametersInfo(uint action,uint parameter,IntPtr value,uint flags);
}

internal sealed class MemoryCursorTarget:ICursorTarget
{
    internal readonly Dictionary<string,string?> Values=new(StringComparer.Ordinal);
    internal int Broadcasts;
    public Dictionary<string,string?> Read(IEnumerable<string> names)=>names.ToDictionary(name=>name,name=>Values.TryGetValue(name,out var value)?value:null);
    public void Write(IReadOnlyDictionary<string,string?> values){foreach(var (name,value) in values){if(value==null)Values.Remove(name);else Values[name]=value;}}
    public void Broadcast()=>Broadcasts++;
}

// Applies MayBi cursors as the user's scheme and puts the previous scheme back exactly. The scheme
// found before the first MayBi cursor is saved once and kept until it has been restored.
internal sealed class CursorScheme
{
    internal const string SchemeSource="Scheme Source";
    // Windows' own pointer size (Settings > Accessibility > Mouse pointer). Windows loads every cursor
    // at this size times the display scale, so MayBi sets it to the chosen size; otherwise a 64 px
    // MayBi cursor would be shrunk to the 32 px Windows asks for.
    internal const string BaseSize="CursorBaseSize";
    private readonly string directory;
    private readonly ICursorTarget target;
    private string BackupPath=>Path.Combine(directory,"cursor-restore.json");
    private string AppliedPath=>Path.Combine(directory,"cursor-applied.txt");
    private static IEnumerable<string> Names=>CursorArt.Roles.Select(role=>role.Role).Concat(["",SchemeSource,BaseSize]);

    internal CursorScheme(string directory,ICursorTarget? target=null){this.directory=directory;this.target=target??new RegistryCursorTarget();}

    internal static string Signature(Settings settings,Color accent)=>settings.CursorStyle=="Windows"?"Windows":
        string.Join('-',"v2",settings.CursorStyle,settings.CursorPalette,settings.CursorSize,settings.CursorShadow?"shadow":"flat",settings.CursorPalette=="Accent"?accent.ToString().TrimStart('#'):"");
    internal string Applied=>File.Exists(AppliedPath)?File.ReadAllText(AppliedPath).Trim():"Windows";
    internal bool HasBackup=>File.Exists(BackupPath);

    // Brings the system to what the settings ask for; nothing is written when it already matches.
    internal bool Sync(Settings settings,Color accent)
    {
        string wanted=Signature(settings,accent);
        if(wanted==Applied)return false;
        if(wanted=="Windows"){Restore();return true;}
        Apply(settings,accent,wanted);return true;
    }

    private void Apply(Settings settings,Color accent,string signature)
    {
        Directory.CreateDirectory(directory);
        if(!HasBackup)File.WriteAllText(BackupPath,JsonSerializer.Serialize(target.Read(Names)));
        else
        {
            // A backup made by an older MayBi has no pointer size; it is still the user's own value, since only now does MayBi change it.
            var saved=JsonSerializer.Deserialize<Dictionary<string,string?>>(File.ReadAllText(BackupPath))??new();
            if(!saved.ContainsKey(BaseSize)){saved[BaseSize]=target.Read([BaseSize])[BaseSize];File.WriteAllText(BackupPath,JsonSerializer.Serialize(saved));}
        }
        string folder=Path.Combine(directory,"cursors",signature);Directory.CreateDirectory(folder);
        var shape=CursorArt.ShapeFor(settings.CursorStyle);var palette=CursorArt.PaletteFor(settings.CursorPalette);
        var values=new Dictionary<string,string?>(StringComparer.Ordinal);
        foreach(var (role,_) in CursorArt.Roles)
        {
            string file=Path.Combine(folder,role+".cur");
            if(!File.Exists(file))File.WriteAllBytes(file,CursorArt.CursorFile(role,shape,palette,settings.CursorSize,settings.CursorShadow,accent));
            values[role]=file;
        }
        values[""]="MayBi "+Localization.Text(shape.Title)+" · "+Localization.Text(palette.Title);
        values[SchemeSource]="1";
        values[BaseSize]=settings.CursorSize.ToString(System.Globalization.CultureInfo.InvariantCulture);
        target.Write(values);target.Broadcast();
        File.WriteAllText(AppliedPath,signature);
        // Older MayBi cursor files are no longer in use.
        foreach(var old in Directory.GetDirectories(Path.Combine(directory,"cursors")).Where(path=>Path.GetFileName(path)!=signature))
            try{Directory.Delete(old,true);}catch{}
    }

    internal void Restore()
    {
        if(HasBackup)
        {
            var saved=JsonSerializer.Deserialize<Dictionary<string,string?>>(File.ReadAllText(BackupPath))??new();
            // Values Windows did not have before are removed again, so the previous scheme comes back as it was.
            var values=Names.ToDictionary(name=>name,name=>saved.TryGetValue(name,out var value)?value:null);
            target.Write(values);target.Broadcast();
            File.Delete(BackupPath);
        }
        if(File.Exists(AppliedPath))File.Delete(AppliedPath);
    }
}

// Keeps the Windows cursors in step with the settings. Runs only in the real app, never in diagnostics.
internal sealed class CursorController
{
    private readonly App app;
    internal CursorScheme Scheme {get;}
    internal CursorController(App app){this.app=app;Scheme=new CursorScheme(app.Store.DirectoryPath);SettingsChanged();app.Exit+=Exited;}
    // MayBi cursors live only while MayBi runs: on exit the user's own Windows scheme comes back,
    // and the next start applies the MayBi cursors again (the applied marker is gone, so Sync writes them).
    private void Exited(object? sender,System.Windows.ExitEventArgs e)
    {
        try{Scheme.Restore();}
        catch(Exception ex){try{app.Store.Log(ex);}catch{}}
    }
    internal void SettingsChanged()
    {
        try{Scheme.Sync(app.Settings,Accent(app.Settings));}
        catch(Exception ex){app.Store.Log(ex);}
    }
    internal static Color Accent(Settings settings)
    {
        return ThemePalette.Accent(ThemeSurface.Settings, settings);
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace MayBi;

public sealed partial class Settings
{
    // Display metadata is independent from launch targets and from the list
    // of currently running applications; closing an app cannot lose its icon.
    public Dictionary<string,string> MayDockCustomNames {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public List<string> MayDockItemOrder {get;set;}=[];
    public List<string> MayDockHiddenUtilities {get;set;}=[];
    private void NormalizeDockPersonalization()
    {
        MayDockCustomNames=(MayDockCustomNames??new()).Where(x=>DockPersonalization.ValidId(x.Key)&&DockPersonalization.ValidName(x.Value)).GroupBy(x=>x.Key,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).Take(4096).ToDictionary(x=>x.Key,x=>x.Value.Trim(),StringComparer.OrdinalIgnoreCase);
        MayDockCustomIcons=(MayDockCustomIcons??new()).Where(x=>DockPersonalization.ValidId(x.Key)&&DockPinPolicy.ValidIconPath(x.Value)).GroupBy(x=>x.Key,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).Take(4096).ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);
        MayDockItemOrder=(MayDockItemOrder??[]).Where(DockPersonalization.ValidId).Distinct(StringComparer.OrdinalIgnoreCase).Take(4096).ToList();
        MayDockHiddenUtilities=(MayDockHiddenUtilities??[]).Where(DockPersonalization.Utility).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}

internal static class DockPersonalization
{
    internal static bool Utility(string? id)=>id is "utility:start" or "utility:search" or "utility:library" or "utility:add" or "utility:recycle" or "utility:settings" or "utility:recent";
    internal static bool ValidId(string? id)
    {
        if(string.IsNullOrWhiteSpace(id)||id.Length>32768||id.Any(char.IsControl))return false;
        if(Utility(id))return true;
        if(DockAppGroupPolicy.IsGroupId(id))return true;
        if(id.StartsWith("app:",StringComparison.OrdinalIgnoreCase))return WindowsAppCatalog.ValidAppId(id[4..]);
        if(id.StartsWith("target:",StringComparison.OrdinalIgnoreCase))return DockPinPolicy.Valid(new Shortcut{Name="App",Target=id[7..]});
        return false;
    }
    internal static bool ValidName(string? value)=>!string.IsNullOrWhiteSpace(value)&&value.Trim().Length<=120&&!value.Any(char.IsControl);
    internal static string Name(IMayDockSurfaceSettings s,string id,string fallback)=>s.MayDockCustomNames.TryGetValue(id,out var custom)&&ValidName(custom)?custom:fallback;
    internal static string? Icon(IMayDockSurfaceSettings s,string id)=>s.MayDockCustomIcons.TryGetValue(id,out var icon)&&DockPinPolicy.ValidIconPath(icon)?icon:null;
    internal static void ResetName(App app,string id,IMayDockSurfaceSettings? surface=null){if((surface??app.Settings).MayDockCustomNames.Remove(id))app.ChangeSettings();}
    internal static void ResetIcon(App app,string id,IMayDockSurfaceSettings? surface=null){if((surface??app.Settings).MayDockCustomIcons.Remove(id))app.ChangeSettings();}
    internal static void SearchIcon(string displayName)
    {
        if(App.Current?.DiagnosticMode==true||string.IsNullOrWhiteSpace(displayName))return;
        var name=new string(displayName.Where(c=>!char.IsControl(c)).Take(120).ToArray()).Trim();if(name.Length==0)return;
        try
        {
            var uri="https://www.google.com/search?tbm=isch&q="+Uri.EscapeDataString(name+" application icon transparent PNG");
            // Browsing is an explicit user action. Nothing is downloaded or
            // installed automatically; Choose custom icon imports the chosen file.
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri){UseShellExecute=true});
        }
        catch(Exception ex){App.Current?.Store.Log(ex);App.Current?.Notify(Localization.Text("Could not open icon search"),ex.Message);}
    }
    internal static void Rename(Window owner,App app,string id,string fallback,IMayDockSurfaceSettings? surface=null)
    {
        if(app.DiagnosticMode||!ValidId(id))return;
        var settings=surface??app.Settings;
        var input=new TextBox{Text=Name(settings,id,fallback),MaxLength=120,FontSize=15,MinHeight=34};UI.LocalizedName(input,"Application name");
        var layout=new StackPanel{Margin=new(17)};layout.Children.Add(UI.Caption("Rename application",16));layout.Children.Add(input);
        var dialog=new StableWindow{Title=Localization.Text("Rename application"),WindowStyle=WindowStyle.ToolWindow,ResizeMode=ResizeMode.NoResize,
            Width=345,SizeToContent=SizeToContent.Height,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=MayFinderAppearance.Surface,Content=layout};
        if(owner.IsVisible)dialog.Owner=owner;
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,10,0,0)};
        var cancel=new Button{Content=Localization.Text("Cancel"),IsCancel=true,MinWidth=86,Margin=new(0,0,7,0)};var save=new Button{Content=Localization.Text("Save"),IsDefault=true,MinWidth=90};
        cancel.Click+=(_,_)=>dialog.DialogResult=false;save.Click+=(_,_)=>{if(ValidName(input.Text))dialog.DialogResult=true;};input.TextChanged+=(_,_)=>save.IsEnabled=ValidName(input.Text);save.IsEnabled=ValidName(input.Text);
        actions.Children.Add(cancel);actions.Children.Add(save);layout.Children.Add(actions);
        dialog.Loaded+=(_,_)=>{input.Focus();input.SelectAll();};
        if(dialog.ShowDialog()!=true)return;
        string value=input.Text.Trim();if(value.Equals(fallback,StringComparison.Ordinal))ResetName(app,id,settings);
        else{settings.MayDockCustomNames[id]=value;app.ChangeSettings();}
    }
    internal static async void ChooseIcon(Window owner,App app,string id,IMayDockSurfaceSettings? surface=null)
    {
        if(app.DiagnosticMode||!ValidId(id))return;
        var picker=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Choose custom icon"),Filter=Localization.Text("Image files")+"|*.png;*.jpg;*.jpeg;*.ico;*.bmp",CheckFileExists=true};
        if(picker.ShowDialog(owner)!=true)return;
        try
        {
            if(!MayDockLibraryIcons.Local(picker.FileName)||!DockPinPolicy.ValidIconPath(picker.FileName))throw new InvalidDataException();
            var icon=await DockFiles.Icon(picker.FileName,256)??throw new InvalidDataException();
            // Copy a bounded PNG into MayBi's profile, so deleting/moving the
            // chosen original later doesn't unexpectedly change the dock.
            var path=SaveIcon(app.Store.DirectoryPath,icon);
            (surface??app.Settings).MayDockCustomIcons[id]=path;app.ChangeSettings();
        }
        catch(Exception ex){app.Store.Log(ex);app.Notify(Localization.Text("Could not load the custom icon"),Localization.Text("Choose a valid PNG, JPG, BMP or ICO image."));}
    }
    internal static string SaveIcon(string profile,BitmapSource source)
    {
        if(source.PixelWidth<1||source.PixelHeight<1||source.PixelWidth>2048||source.PixelHeight>2048)throw new InvalidDataException();
        double ratio=Math.Min(1,256d/Math.Max(source.PixelWidth,source.PixelHeight));
        BitmapSource image=ratio<1?new TransformedBitmap(source,new System.Windows.Media.ScaleTransform(ratio,ratio)):source;
        using var data=new MemoryStream();var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));encoder.Save(data);byte[] bytes=data.ToArray();
        var dir=Path.Combine(profile,"DockIcons");Directory.CreateDirectory(dir);var path=Path.Combine(dir,Convert.ToHexString(SHA256.HashData(bytes))+".png");
        if(!File.Exists(path))File.WriteAllBytes(path,bytes);return path;
    }
}

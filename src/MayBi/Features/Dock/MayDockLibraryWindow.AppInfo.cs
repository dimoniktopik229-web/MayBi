using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// "App details" and "Uninstall" in the library's icon menu. Details read
// Windows' installed programs list; uninstalling always asks first and then
// opens the app's own uninstaller, so the user sees and confirms every step
// in the vendor's window. Store apps are sent to Windows' Installed apps page.
internal sealed partial class MayDockLibraryWindow
{
    private static Task<IReadOnlyList<InstalledProgram>>? programs;
    private static DateTime programsRead;

    private static Task<IReadOnlyList<InstalledProgram>> InstalledPrograms()
    {
        if(programs==null||programs.IsFaulted||DateTime.UtcNow-programsRead>TimeSpan.FromMinutes(1))
        {programsRead=DateTime.UtcNow;programs=Task.Run(MayDockLibraryAppInfo.ReadPrograms);}
        return programs;
    }

    private static string? Executable(Shortcut item)=>LocalTarget(item) is {} target?WorkspaceService.MatchExecutable(target):null;

    private async Task<InstalledProgram?> FindProgram(Shortcut item)
    {
        if(item.AppId!=null||coordinator.Fixture)return null;
        try{return MayDockLibraryAppInfo.Match(await InstalledPrograms(),item.Name,Executable(item));}
        catch(Exception ex){app.Store.Log(ex);return null;}
    }

    private void AddAppInfoChoices(ContextMenu choice,Shortcut item)
    {
        if(coordinator.Fixture||app.DiagnosticMode)return;
        choice.Items.Add(new Separator());
        AddMenu(choice,"App details",()=>ShowAppDetails(item));
        AddMenu(choice,"Uninstall…",()=>Uninstall(item));
    }

    private async void ShowAppDetails(Shortcut item)
    {
        string id=MayDockLibraryPolicy.Id(item);
        string name=DockPersonalization.Name(app.Settings,id,item.Name);
        var program=await FindProgram(item);
        if(closed)return;
        string? exe=Executable(item);
        string? version=program?.Version is {Length:>0} v?v:null;
        if(version==null&&exe!=null){try{version=FileVersionInfo.GetVersionInfo(exe).ProductVersion;}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){}}
        var usage=app.Settings.MayDockLibraryUsage.GetValueOrDefault(id);
        var rows=new List<(string Label,string Value)>();
        void Row(string label,string? value){if(!string.IsNullOrWhiteSpace(value))rows.Add((label,value.Trim()));}
        Row("Publisher",program?.Publisher);
        Row("Version",version);
        Row("Installed",MayDockLibraryAppInfo.InstallDate(program?.InstallDate) is {} date?date.ToString("d",CultureInfo.CurrentCulture):
            app.Settings.MayDockLibraryAddedAt.TryGetValue(id,out long added)&&MayDockLibraryNew.IsNew(app.Settings,id)?DateTimeOffset.FromUnixTimeMilliseconds(added).LocalDateTime.ToString("d",CultureInfo.CurrentCulture):null);
        Row("Size",MayDockLibraryAppInfo.Size(program?.SizeKb??0));
        Row("Category",Localization.Text(MayDockCategorization.Category(item,app.Settings)));
        Row("Opened from the library",usage is {Count:>0}?Localization.Format("{0} times",usage.Count):Localization.Text("Not yet"));
        if(usage is {LastOpened:>0})Row("Last opened",DateTimeOffset.FromUnixTimeMilliseconds(usage.LastOpened).LocalDateTime.ToString("g",CultureInfo.CurrentCulture));
        Row("Location",item.AppId!=null?Localization.Text("Microsoft Store app"):exe??LocalTarget(item)??item.Target);

        var layout=new StackPanel{Margin=new(18)};
        var head=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,0,0,14)};
        var artwork=DockIconVisual.Create(44,true,"nav-launch",UI.Muted);artwork.Tag=id;artwork.Margin=new(0,0,12,0);head.Children.Add(artwork);
        var title=new TextBlock{Text=name,FontSize=17,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=330};
        head.Children.Add(title);layout.Children.Add(head);
        var table=new Grid();table.ColumnDefinitions.Add(new(){Width=new GridLength(150)});table.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        foreach(var (label,value) in rows)
        {
            table.RowDefinitions.Add(new(){Height=GridLength.Auto});int row=table.RowDefinitions.Count-1;
            var caption=new TextBlock{Text=Localization.Text(label),Foreground=UI.Muted,Margin=new(0,4,12,4)};Grid.SetRow(caption,row);table.Children.Add(caption);
            var text=new TextBox{Text=value,IsReadOnly=true,Foreground=MayFinderAppearance.Ink,BorderThickness=new(0),Background=Brushes.Transparent,TextWrapping=TextWrapping.Wrap,Margin=new(0,4,0,4),Padding=new(0)};
            UI.LocalizedName(text,label);Grid.SetRow(text,row);Grid.SetColumn(text,1);table.Children.Add(text);
        }
        layout.Children.Add(table);
        var dialog=new StableWindow{Title=Localization.Text("App details"),WindowStyle=WindowStyle.ToolWindow,ResizeMode=ResizeMode.NoResize,Width=480,SizeToContent=SizeToContent.Height,
            ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=MayFinderAppearance.Surface,Foreground=MayFinderAppearance.Ink,Content=layout};
        if(IsVisible)dialog.Owner=this;
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,16,0,0)};
        bool uninstall=false;
        if(exe!=null||LocalTarget(item)!=null)
        {
            var reveal=new Button{Content=Localization.Text("Open file location"),MinWidth=90,Margin=new(0,0,7,0),Padding=new(10,3,10,3)};
            reveal.Click+=(_,_)=>{if(!ExplorerLaunch.TryRevealItem(exe??LocalTarget(item)!))app.Notify(Localization.Text("Could not open item"),Localization.Text("The folder could not be opened."));};
            actions.Children.Add(reveal);
        }
        var remove=new Button{Content=Localization.Text("Uninstall…"),MinWidth=90,Margin=new(0,0,7,0),Padding=new(10,3,10,3)};
        remove.Click+=(_,_)=>{uninstall=true;dialog.DialogResult=false;};actions.Children.Add(remove);
        var close=new Button{Content=Localization.Text("Close"),IsCancel=true,IsDefault=true,MinWidth=90};close.Click+=(_,_)=>dialog.DialogResult=false;actions.Children.Add(close);
        layout.Children.Add(actions);
        dialog.Loaded+=async(_,_)=>
        {
            try
            {
                string? custom=DockPersonalization.Icon(app.Settings,id);
                var loaded=await LoadLibraryArtwork(item,custom,await LibraryArtworkKey(item,custom),LibraryArtworkPixels);
                if(loaded.Source is {} source)DockIconVisual.SetImage(artwork,source,44,true,false);
            }
            catch(Exception ex){app.Store.Log(ex);}
        };
        WithLibraryDialog(()=>dialog.ShowDialog());
        if(uninstall&&!closed)Uninstall(item,program);
    }

    private async void Uninstall(Shortcut item,InstalledProgram? known=null)
    {
        string id=MayDockLibraryPolicy.Id(item);
        string name=DockPersonalization.Name(app.Settings,id,item.Name);
        if(item.AppId!=null)
        {
            // Store apps have no uninstaller of their own; Windows removes them.
            if(Confirm(Localization.Format("Uninstall {0}?",name),Localization.Text("Windows Settings will open on Installed apps. Find the app there and choose Uninstall."),"Open Settings"))
                try{Process.Start(new ProcessStartInfo("ms-settings:appsfeatures"){UseShellExecute=true});}catch(Exception ex){app.Notify(Localization.Text("Could not open item"),ex.Message);}
            return;
        }
        var program=known??await FindProgram(item);
        if(closed)return;
        if(program==null||MayDockLibraryAppInfo.Command(program.UninstallString) is not {} command)
        {
            app.Notify(Localization.Text("Uninstaller not found"),Localization.Format("MayBi could not find the uninstaller for {0}. You can remove it in Windows Settings under Apps.",name));
            return;
        }
        string who=string.Join(" ",new[]{program.Name,program.Version}.Where(s=>s.Length>0));
        string detail=(program.Publisher.Length>0?Localization.Format("{0} by {1}.",who,program.Publisher):who+".")+"\n\n"+
            Localization.Text("Its own uninstaller will open, and Windows may ask for permission. Nothing is removed until you confirm in that window.");
        if(!Confirm(Localization.Format("Uninstall {0}?",name),detail,"Uninstall"))return;
        try
        {
            Process.Start(new ProcessStartInfo(command.File,command.Arguments){UseShellExecute=true});
            programs=null;
        }
        catch(System.ComponentModel.Win32Exception ex) when(ex.NativeErrorCode==1223){}
        catch(Exception ex){app.Notify(Localization.Text("Could not start the uninstaller"),ex.Message);}
    }

    private bool Confirm(string title,string text,string action)
    {
        var layout=new StackPanel{Margin=new(18)};
        layout.Children.Add(new TextBlock{Text=title,FontSize=16,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=new(0,0,0,10)});
        layout.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Foreground=UI.Muted});
        var dialog=new StableWindow{Title=title,WindowStyle=WindowStyle.ToolWindow,ResizeMode=ResizeMode.NoResize,Width=420,SizeToContent=SizeToContent.Height,
            ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=MayFinderAppearance.Surface,Foreground=MayFinderAppearance.Ink,Content=layout};
        if(IsVisible)dialog.Owner=this;
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,16,0,0)};
        // Cancel is the default so a stray Enter never starts an uninstall.
        var cancel=new Button{Content=Localization.Text("Cancel"),IsCancel=true,IsDefault=true,MinWidth=86,Margin=new(0,0,7,0)};
        var go=new Button{Content=Localization.Text(action),MinWidth=96};
        cancel.Click+=(_,_)=>dialog.DialogResult=false;go.Click+=(_,_)=>dialog.DialogResult=true;
        actions.Children.Add(cancel);actions.Children.Add(go);layout.Children.Add(actions);
        bool result=false;WithLibraryDialog(()=>result=dialog.ShowDialog()==true);
        return result;
    }
}

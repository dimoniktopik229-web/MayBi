using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace MayBi;

internal sealed partial class CornerStartWindow
{
    private ContextMenu? searchPathMenu;
    private readonly HashSet<string> selectedSearchPaths=new(StringComparer.OrdinalIgnoreCase);
    private string searchBatchStatus="";

    private void AppendFileSearchResults(string[] paths)
    {
        if(paths.Length==0)return;
        selectedSearchPaths.IntersectWith(paths);
        var batch=new StackPanel{Margin=new(0,1,0,7)};
        var buttons=new WrapPanel();batch.Children.Add(buttons);
        var count=UI.Text("",11,UI.Muted);var status=UI.Text(searchBatchStatus,11,UI.Muted);batch.Children.Add(count);batch.Children.Add(status);
        void Update()
        {
            count.Text=Localization.Format("Selected files: {0}",selectedSearchPaths.Count);
            batch.Visibility=selectedSearchPaths.Count>0||searchBatchStatus.Length>0?Visibility.Visible:Visibility.Collapsed;
            status.Text=searchBatchStatus;
            buttons.IsEnabled=selectedSearchPaths.Count>0;
        }
        buttons.Children.Add(UI.CaptionButton("Add selected files to shelf",()=>
        {
            var ready=paths.Where(path=>selectedSearchPaths.Contains(path)&&CanStageSearchFile(path)).Select(Path.GetFullPath).ToArray();
            var shelf=app.Productivity.Shelf.Select(item=>item.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
            int duplicates=ready.Count(shelf.Contains);
            int added=app.Productivity.AddFiles(ready);
            int unavailable=selectedSearchPaths.Count-ready.Length;
            int capacity=ready.Length-added-duplicates;
            searchBatchStatus=Localization.Format("Added: {0} · already on shelf: {1} · unavailable: {2} · shelf full: {3}",added,duplicates,unavailable,capacity);
            Update();
        }));
        void CopySelected(bool powerShell)
        {
            var selected=paths.Where(selectedSearchPaths.Contains);
            if(powerShell)selected=selected.Select(StartFilePath.PowerShellLiteral);
            if(CopySearchText(string.Join(Environment.NewLine,selected)))
            {searchBatchStatus=Localization.Text("Selected paths copied, one per line.");Update();}
        }
        buttons.Children.Add(UI.CaptionButton("Copy selected paths",()=>CopySelected(false)));
        buttons.Children.Add(UI.CaptionButton("Copy selection for PowerShell",()=>CopySelected(true)));
        entries.Children.Add(batch);
        var reveal=new List<Action>();
        foreach(string path in paths)
        {
            string name=Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
            var shortcut=new Shortcut{Name=name.Length>0?name:path,Target=path};
            var row=SearchResult(shortcut.Name,ShortPlace(path),SearchFileTile(path,SearchTile,!diagnostic||diagnosticIcons,MayFinderAppearance.Live),()=>ShortcutService.Open(shortcut),"file:"+path);
            row.ToolTip=path;
            var selector=new CheckBox{IsChecked=selectedSearchPaths.Contains(path),VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,4,0)};
            System.Windows.Automation.AutomationProperties.SetName(selector,Localization.Format("Select {0}",shortcut.Name));
            var menu=CreateFilePathMenu(row,path);
            Button? more=null;
            more=UI.CaptionButton("File actions",()=>{menu.PlacementTarget=more;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;});
            more.Content="···";more.MinWidth=34;more.Margin=new(0);more.ToolTip=Localization.Text("File actions");
            row.ContextMenu=menu;
            row.ContextMenuOpening+=(_,_)=>{menu.PlacementTarget=row;menu.Placement=PlacementMode.Bottom;};
            // The checkbox and the menu button appear under the pointer or the keyboard, and stay while files are chosen.
            var tools=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,12,0),Children={selector,more}};
            var line=new Grid();line.Children.Add(row);line.Children.Add(tools);
            void Reveal()
            {
                bool shown=line.IsMouseOver||line.IsKeyboardFocusWithin||selectedSearchPaths.Count>0;tools.Opacity=shown?1:0;
                if(searchKeys.TryGetValue(row,out var key))key.Opacity=shown?0:1;
            }
            reveal.Add(Reveal);line.MouseEnter+=(_,_)=>Reveal();line.MouseLeave+=(_,_)=>Reveal();line.IsKeyboardFocusWithinChanged+=(_,_)=>Reveal();Reveal();
            selector.Click+=(_,_)=>
            {
                if(selector.IsChecked==true)selectedSearchPaths.Add(path);else selectedSearchPaths.Remove(path);
                searchBatchStatus="";Update();foreach(var update in reveal)update();
            };
            KeyboardNavigation.SetTabNavigation(line,KeyboardNavigationMode.Local);
            row.TabIndex=0;more.TabIndex=1;selector.TabIndex=2;
            entries.Children.Add(line);SearchExtraCount++;
        }
        Update();
    }

    private static bool CanStageSearchFile(string path)=>Path.IsPathFullyQualified(path)&&File.Exists(path);

    private void AddCommandAlias(string query)
    {
        if(StartUniversalSearch.MatchAlias(app.Settings.StartCommandAliases,query) is not StartMayBiCommand target)return;
        Action open=()=>{if(target.Id=="notifications")app.OpenNotifications();else app.OpenStartFeature(target.Id);};
        var row=SearchResult(Localization.Text(target.Title),Localization.Format("Your phrase: {0}",query),ToolTile("star"),open,"alias:"+target.Id);row.Margin=new(0,10,0,0);
        entries.Children.Add(row);
    }

    private void AddCalculation(string query)
    {
        if(StartCalculation.Evaluate(query) is not StartCalculationResult result)return;
        string value=result.Display(Localization.DisplayCulture);
        var body=new StackPanel();
        body.Children.Add(UI.Caption("Calculator",11,UI.Muted));
        var display=UI.Text(value,21,Ink);
        UI.LocalizedName(display,"Calculation result");
        System.Windows.Automation.AutomationProperties.SetName(display,value);
        body.Children.Add(display);

        var actions=new WrapPanel{Margin=new(0,7,0,0)};
        Action copy=()=>CopySearchText(value);
        var copyButton=UI.CaptionButton("Copy calculation result",copy);
        actions.Children.Add(copyButton);
        RegisterSearchResult(copyButton,copy,"calculation:copy");
        if(result.IsDuration&&result.Value is >=1 and <=86400)
        {
            Action timer=()=>
            {
                if(diagnostic)return;
                var confirm=MessageBox.Show(this,Localization.Format("Start a timer for {0}?",value),Localization.Text("Timer"),
                    MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel);
                if(confirm!=MessageBoxResult.OK)return;
                if(app.TryStartNamedTimer(null,(double)result.Value))Collapse();
                else app.Notify(Localization.Text("Could not start a timer"),Localization.Text("Cancel one of the existing timers and try again."));
            };
            var button=UI.CaptionButton("Start a timer from result",timer);
            actions.Children.Add(button);
            RegisterSearchResult(button,timer,"calculation:timer",primary:false);
        }
        body.Children.Add(actions);
        var surface=new Border{Child=body,Padding=new(16,12,16,12),CornerRadius=new(StartCards.Radius),Margin=new(0,12,0,0),BorderBrush=StartCards.Line(MayFinderAppearance.Live),BorderThickness=new(1),Background=StartCards.Fill(MayFinderAppearance.Live)};
        entries.Children.Add(surface);
    }

    private ContextMenu CreateFilePathMenu(Button source,string path)
    {
        var menu=SearchActionMenu(source);
        menu.Items.Add(Format("Copy path for PowerShell",StartFilePath.PowerShellLiteral(path)));
        if(StartFilePath.FileLink(path) is string link)menu.Items.Add(Format("Copy file link",link));
        menu.Items.Add(new Separator());
        var copyFile=new MenuItem{Header=Localization.Text("Copy file to folder…"),IsEnabled=CanStageSearchFile(path)};
        UI.LocalizedName(copyFile,"Copy file to folder…");copyFile.Click+=(_,_)=>ChooseSearchCopyDestination(path);menu.Items.Add(copyFile);
        return menu;

        MenuItem Format(string caption,string value)
        {
            var header=new StackPanel();
            header.Children.Add(UI.Caption(caption));
            var example=UI.Text(value,11,UI.Muted);
            example.TextWrapping=TextWrapping.Wrap;
            example.MaxWidth=276;
            header.Children.Add(example);
            var item=new MenuItem{Header=header,ToolTip=value};
            UI.LocalizedName(item,caption);
            item.Click+=(_,_)=>CopySearchText(value);
            return item;
        }
    }

    private ContextMenu SearchActionMenu(Button source)
    {
        var menu=new ContextMenu{PlacementTarget=source};
        menu.Opened+=(_,_)=>searchPathMenu=menu;
        menu.Closed+=(_,_)=>{if(ReferenceEquals(searchPathMenu,menu))searchPathMenu=null;};
        return menu;
    }

    private ContextMenu CreatePreferredAppMenu(Button source,InstalledApp entry,bool preferred)
    {
        var menu=SearchActionMenu(source);
        string caption=preferred?"Clear preferred version":"Prefer this version";
        var command=new MenuItem{Header=Localization.Text(caption)};UI.LocalizedName(command,caption);menu.Items.Add(command);
        command.Click+=(_,_)=>
        {
            var choices=app.Settings.StartPreferredAppVariants;
            if(preferred)choices.Remove(entry.Name);
            else
            {
                if(choices.Count>=32&&!choices.ContainsKey(entry.Name))
                {app.Inform(Localization.Text("Clear a preferred version before saving another."),"");return;}
                choices[entry.Name]=entry.Identity;
            }
            menu.IsOpen=false;app.ChangeSettings();if(opened)RenderEntries();
        };
        return menu;
    }

    private void ChooseSearchCopyDestination(string path)
    {
        if(diagnostic||!CanStageSearchFile(path))return;
        Collapse(false);
        Dispatcher.BeginInvoke(new Action(async()=>
        {
            try
            {
                var picker=new Microsoft.Win32.OpenFolderDialog{Title=Localization.Text("Choose a folder for the copy")};
                if(picker.ShowDialog()!=true)return;
                string destination=Path.Combine(picker.FolderName,Path.GetFileName(path));
                if(MessageBox.Show(Localization.Format("Copy this file?\n\nFrom: {0}\nTo: {1}",path,destination),Localization.Text("Copy file to folder…"),MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
                await System.Threading.Tasks.Task.Run(()=>File.Copy(path,destination,overwrite:false));
                app.Inform(Localization.Text("File copied"),destination);
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or System.ComponentModel.Win32Exception)
            {app.Store.Log(ex);app.Notify(Localization.Text("Could not copy file"),ex.Message);}
        }));
    }

    private bool SearchPathMenuContains(Point point)
    {
        if(searchPathMenu is not {IsOpen:true} menu)return false;
        IntPtr handle=ContextMenuMaterial.Handle(menu);
        if(handle==IntPtr.Zero&&PresentationSource.FromVisual(menu) is System.Windows.Interop.HwndSource popup)handle=popup.Handle;
        return handle!=IntPtr.Zero&&Native.GetWindowRect(handle,out var rect)
            &&point.X>=rect.Left&&point.X<rect.Right&&point.Y>=rect.Top&&point.Y<rect.Bottom;
    }

    private bool CopySearchText(string value)
    {
        if(diagnostic)return false;
        try{Clipboard.SetText(value);return true;}
        catch(System.Runtime.InteropServices.ExternalException ex)
        {
            app.Store.Log(ex);
            app.Notify(Localization.Text("Could not copy. Try again."),"");
            return false;
        }
    }
}

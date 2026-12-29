using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QRCoder;

namespace MayBi;

// A later refresh supersedes earlier snapshots, even when the same visual is
// unloaded and loaded again while a background enumeration is still running.
internal sealed class DesktopAppRefreshState
{
    private long generation;
    internal bool Loaded {get;private set;}
    internal void Load(){Loaded=true;generation++;}
    internal void Unload(){Loaded=false;generation++;}
    internal long Begin()=>++generation;
    internal bool CanApply(long request)=>Loaded&&request==generation;
}

internal sealed partial class MayBiTools
{
    private WorkspaceService desktopWorkspaces=null!;
    private FloatingNotesService desktopNotes=null!;
    private MusicDuckingService desktopDucking=null!;
    private PhoneFileTransfer? desktopTransfer;
    private CancellationTokenSource? desktopWorkspaceCancel;
    private string desktopPhonePath="",desktopPhoneStatus="",desktopWorkspaceStatus="";
    private bool desktopPhoneCompletionReported, phoneReceiveSelected;
    private event Action? desktopPhoneRefresh;
    private event Action? desktopWorkspaceRefresh;
    internal FloatingNotesService DesktopNotes=>desktopNotes;
    partial void InitializeDesktopTools()
    {
        desktopWorkspaces=new(App.Store);desktopNotes=new(App,App.DiagnosticMode);desktopDucking=new();
        desktopDucking.Changed+=DesktopDuckingChanged;App.SettingsChanged+=DesktopSettingsChanged;
        DesktopSettingsChanged();
    }
    private void DesktopSettingsChanged(){if(!App.DiagnosticMode)desktopDucking.Configure(App.Settings);}
    private void DesktopDuckingChanged()=>RaiseChanged();
    partial void DisposeDesktopTools()
    {
        App.SettingsChanged-=DesktopSettingsChanged;desktopDucking.Changed-=DesktopDuckingChanged;
        desktopWorkspaceCancel?.Cancel();ClearPhonePackage();desktopNotes.Dispose();desktopDucking.Dispose();
        if(desktopTransfer!=null){desktopTransfer.Changed-=DesktopTransferChanged;desktopTransfer.Dispose();desktopTransfer=null;}
    }
    internal FrameworkElement? DesktopPage(string id, ToolPageNavigation? navigation = null)=>id switch
    {"tools-workspaces"=>DesktopWorkspacePage(navigation),"tools-note"=>DesktopNotePage(navigation),"tools-ducking"=>DesktopDuckingPage(navigation),"tools-phone"=>DesktopPhonePage(navigation),_=>null};
    private static TextBlock DesktopCaption(string key,double size=12,bool muted=false)=>UI.Caption(key,size,muted?MayFinderAppearance.Muted:MayFinderAppearance.Ink);
    private static Button DesktopButton(string key,Action action)
    {var b=UI.CaptionButton(key,action);b.Padding=new(12,9,12,9);b.Margin=new(0,4,0,4);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;return b;}
    private static Border DesktopCard(UIElement child)
    {var card=MayFinderAppearance.Card(child,15);card.Padding=new(12);card.Margin=new(0,5,0,7);return card;}
    private static CheckBox DesktopCheck(string key,bool value,Action<bool> changed,bool authored=true)
    {
        var caption=new TextBlock{Text=authored?Localization.Text(key):key,TextWrapping=TextWrapping.Wrap,TextTrimming=TextTrimming.None,VerticalAlignment=VerticalAlignment.Center};
        var c=new CheckBox{Content=caption,IsChecked=value,Margin=new(0,6,0,6),HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        if(authored)UI.LocalizedName(c,key);else UI.Named(c,key);c.Checked+=(_,_)=>changed(true);c.Unchecked+=(_,_)=>changed(false);return c;
    }
    private void DesktopSaveSettings(){App.Settings.NormalizeDesktopTools();App.ChangeSettings();}
    private FrameworkElement DesktopWorkspacePage(ToolPageNavigation? navigation = null)
    {
        bool compact=navigation!=null;
        var body=new StackPanel();int monitors=App.DiagnosticMode?1:WorkspaceService.Screens().Count;
        var restoreButtons=new List<(Button Button,SavedWorkspace Workspace)>();
        if(!compact)body.Children.Add(DesktopCaption("Apps and windows",15));body.Children.Add(UI.Text(Localization.Format("Connected displays: {0}",monitors),12,MayFinderAppearance.Muted));
        var help=DesktopCaption("Save the current apps and their window positions. Disconnected displays fall back to the primary display.",11,true);
        if(!compact)body.Children.Add(help);
        var name=UI.Input("Workspace name","", "Workspace name");name.MaxLength=100;name.Margin=new(0,9,0,3);
        var save=DesktopButton("Save current workspace",()=>
        {
            if(string.IsNullOrWhiteSpace(name.Text)){name.Focus();return;}
            if(App.DiagnosticMode){desktopWorkspaceStatus=Localization.Text("Live window capture is disabled in isolated diagnostics.");Navigate(navigation,"tools-workspaces");return;}
            try{desktopWorkspaces.Capture(name.Text);desktopWorkspaceStatus=Localization.Text("Workspace saved");Navigate(navigation,"tools-workspaces");}catch(Exception ex){App.Store.Log(ex);desktopWorkspaceStatus=ex.Message;desktopWorkspaceRefresh?.Invoke();}
        });
        if(compact)body.Children.Add(DesktopCaption("Workspace name",11,true));
        body.Children.Add(PrimaryRow(compact,name,PrimaryShortCaption(save,compact,"Save")));
        var status=UI.Text(desktopWorkspaceStatus,11,MayFinderAppearance.Muted);body.Children.Add(status);
        var cancelButton=DesktopButton("Cancel restore",()=>desktopWorkspaceCancel?.Cancel());body.Children.Add(cancelButton);
        foreach(var item in desktopWorkspaces.Document.Items.ToArray())
        {
            var box=new StackPanel();var title=UI.Input("Workspace name",item.Name);title.MaxLength=100;title.LostKeyboardFocus+=(_,_)=>{if(!string.IsNullOrWhiteSpace(title.Text)){item.Name=title.Text.Trim();desktopWorkspaces.Save();}};box.Children.Add(title);
            box.Children.Add(UI.Text(Localization.Format("{0} apps · {1} saved displays",item.Apps.Count,item.Apps.Select(a=>a.Monitor).Where(x=>x.Length>0).Distinct().Count()),11,MayFinderAppearance.Muted));
            var preview=PrimaryDetails(compact,WorkspacePreview(item),"Saved window layout");
            var restore=DesktopButton("Restore workspace",()=>_=DesktopRestoreWorkspace(item));restoreButtons.Add((restore,item));
            var delete=DesktopButton("Delete workspace",()=>{desktopWorkspaces.Document.Items.Remove(item);desktopWorkspaces.Save();Navigate(navigation,"tools-workspaces");});
            if(compact){box.Children.Add(PrimaryRow(true,restore,PrimaryShortCaption(delete,true,"Delete")));box.Children.Add(preview);}
            else {box.Children.Add(preview);box.Children.Add(restore);}
            var details=new StackPanel();
            foreach(var entry in item.Apps.ToArray())
            {
                var row=new DockPanel{Margin=new(0,3,0,3)};var remove=DesktopButton("Remove app",()=>{item.Apps.Remove(entry);desktopWorkspaces.Save();Navigate(navigation,"tools-workspaces");});remove.Content="×";remove.MinWidth=28;remove.Padding=new(4);DockPanel.SetDock(remove,Dock.Right);row.Children.Add(remove);
                var label=UI.Text(Path.GetFileNameWithoutExtension(entry.Path)+(entry.Title.Length>0?" · "+entry.Title:""),11,MayFinderAppearance.Ink);label.TextTrimming=TextTrimming.CharacterEllipsis;label.ToolTip=entry.Path;row.Children.Add(label);details.Children.Add(row);
            }
            var add=DesktopButton("Add application…",()=>
            {
                if(item.Apps.Count>=WorkspaceService.MaximumApps)return;
                using var suspension=navigation?.SuspendForPicker();
                var picker=new Microsoft.Win32.OpenFileDialog{Filter=Localization.Text("Applications")+"|*.exe;*.lnk",Title=Localization.Text("Choose application")};if(picker.ShowDialog()!=true||navigation?.IsCurrent==false)return;
                if(!WorkspaceService.SafeLaunch(picker.FileName))return;var screen=WorkspaceService.Screens().FirstOrDefault(s=>s.Primary)??WorkspaceService.Screens()[0];item.Apps.Add(new(){Path=picker.FileName,Monitor=screen.Id,X=.1,Y=.1});desktopWorkspaces.Save();Navigate(navigation,"tools-workspaces");
            });add.IsEnabled=item.Apps.Count<WorkspaceService.MaximumApps;details.Children.Add(add);
            if(item.Apps.Count>=WorkspaceService.MaximumApps)details.Children.Add(UI.Text(Localization.Format("At most {0} apps can be restored. Remove an app to add another.",WorkspaceService.MaximumApps),11,MayFinderAppearance.Muted));
            box.Children.Add(new Expander{Header=Localization.Text("Apps in this workspace"),Content=details,Margin=new(0,5,0,4)});
            if(!compact)box.Children.Add(delete);body.Children.Add(DesktopCard(box));
        }
        if(desktopWorkspaces.Document.Items.Count==0)body.Children.Add(DesktopCaption("No saved workspaces yet",12,true));
        if(compact)body.Children.Add(PrimaryDetails(true,help));
        void Refresh()
        {
            bool busy=desktopWorkspaceCancel!=null;
            status.Text=busy?Localization.Text("Restoring workspace"):desktopWorkspaceStatus;status.Visibility=status.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
            foreach(var row in restoreButtons)row.Button.IsEnabled=!busy&&row.Workspace.Apps.Count>0;
            cancelButton.Visibility=busy?Visibility.Visible:Visibility.Collapsed;
        }
        body.Loaded+=(_,_)=>{desktopWorkspaceRefresh-=Refresh;desktopWorkspaceRefresh+=Refresh;Refresh();};
        body.Unloaded+=(_,_)=>desktopWorkspaceRefresh-=Refresh;
        Refresh();
        return body;
    }
    private async Task DesktopRestoreWorkspace(SavedWorkspace item)
    {
        if(App.DiagnosticMode||desktopWorkspaceCancel!=null||item.Apps.Count==0)return;desktopWorkspaceCancel=new();var cancel=desktopWorkspaceCancel;
        void Cancel(){if(desktopWorkspaceCancel==cancel)cancel.Cancel();}
        string name=item.Name;desktopWorkspaceStatus=Localization.Text("Restoring workspace");
        PublishActivity("workspace-restore",Localization.Text("Restoring workspace"),"windows","0%",name,()=>OpenPage("tools-workspaces"),Cancel,0);
        desktopWorkspaceRefresh?.Invoke();
        try
        {
            var result=await desktopWorkspaces.Restore(item,cancel.Token,(done,total)=>PublishActivity("workspace-restore",Localization.Text("Restoring workspace"),"windows",$"{done}/{total}",name,()=>OpenPage("tools-workspaces"),Cancel,total>0?(double)done/total:1));
            desktopWorkspaceStatus=Localization.Format("Restored: {0} · launched: {1} · unavailable: {2}",result.Restored,result.Launched,result.Failed);
            if(result.Restored>0||result.Launched>0)RecordLocalActivity("workspace-restored");
        }
        catch(OperationCanceledException){desktopWorkspaceStatus=Localization.Text("Workspace restore canceled");}
        catch(Exception ex){App.Store.Log(ex);desktopWorkspaceStatus=Localization.Text("Workspace restore failed");}
        finally{RemoveActivity("workspace-restore");desktopWorkspaceCancel=null;cancel.Dispose();if(!IsDisposed)desktopWorkspaceRefresh?.Invoke();}
    }
    private FrameworkElement DesktopNotePage(ToolPageNavigation? navigation = null)
    {
        bool compact=navigation!=null;
        var body=new StackPanel();if(!compact)body.Children.Add(DesktopCaption("Notes on your desktop",15));
        var help=DesktopCaption("Drag a note by its header. Arrow keys move a focused header. Text is saved automatically.",11,true);
        if(!compact)body.Children.Add(help);
        body.Children.Add(PrimaryRow(compact,DesktopCheck("Show floating notes",App.Settings.FloatingNoteEnabled,v=>{App.Settings.FloatingNoteEnabled=v;DesktopSaveSettings();}),
            DesktopCheck("Auto-hide floating notes",App.Settings.FloatingNoteAutoHide,v=>{App.Settings.FloatingNoteAutoHide=v;DesktopSaveSettings();})));
        body.Children.Add(DesktopCheck("Align notes to widget grid",App.Settings.FloatingNoteSnapToGrid,v=>{App.Settings.FloatingNoteSnapToGrid=v;DesktopSaveSettings();}));
        body.Children.Add(UI.Text(Localization.Format("Grid step: {0} px (same as monitoring widgets)",App.Settings.MayFinderMonitoringGridSize),11,MayFinderAppearance.Muted));
        var creationStatus=DesktopCaption("",11,true);
        body.Children.Add(DesktopButton("New floating note",()=>
        {
            var result=desktopNotes.CreateInCurrentZone();
            creationStatus.Text=result.Note==null?FloatingNoteZoneEditor.Status(result.Status):"";
            creationStatus.Visibility=result.Note==null?Visibility.Visible:Visibility.Collapsed;
        }));
        creationStatus.Visibility=Visibility.Collapsed;body.Children.Add(creationStatus);
        body.Children.Add(FloatingNoteZoneEditor.Build(App,()=>desktopNotes));
        var notes=new StackPanel();body.Children.Add(notes);
        if(compact)body.Children.Add(PrimaryDetails(true,help));
        var rows=new Dictionary<FloatingNoteData,(FrameworkElement Card,Action Sync)>();
        var empty=DesktopCaption("No floating notes yet",12,true);notes.Children.Add(empty);
        (FrameworkElement Card,Action Sync) CreateRow(FloatingNoteData note)
        {
            var box=new StackPanel();var input=UI.Input("Note text",note.Text);input.AcceptsReturn=true;input.TextWrapping=TextWrapping.Wrap;input.MinHeight=compact?80:100;input.MaxHeight=220;input.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            bool syncing=false;input.TextChanged+=(_,_)=>{if(!syncing)desktopNotes.Update(note,input.Text);};
            box.Children.Add(input);
            var pin=DesktopCheck("Keep note visible",note.Pinned,v=>{if(!syncing)desktopNotes.Pin(note,v);});box.Children.Add(pin);
            var expiryStatus=DesktopCaption("",11,true);var expiryBody=new StackPanel();expiryBody.Children.Add(expiryStatus);
            var minutes=UI.Input("Expiry minutes","15");UI.LocalizedName(minutes,"Expiry minutes");
            var expiryAction=new ComboBox{ItemsSource=new[]{Localization.Text("Hide after time"),Localization.Text("Delete after time")},SelectedIndex=note.DeleteOnExpiry?1:0};UI.LocalizedName(expiryAction,"Expiry action");
            expiryBody.Children.Add(PrimaryRow(compact,minutes,expiryAction));
            expiryBody.Children.Add(PrimaryRow(compact,DesktopButton("Set expiry",()=>{if(double.TryParse(minutes.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double value)&&double.IsFinite(value)&&value>=.1&&value<=525600)desktopNotes.SetExpiry(note,TimeSpan.FromMinutes(value),expiryAction.SelectedIndex==1);else expiryStatus.Text=Localization.Text("Enter a valid number of minutes.");}),DesktopButton("Keep permanently",()=>desktopNotes.SetExpiry(note,null,false))));
            box.Children.Add(PrimaryDetails(compact,expiryBody,"Temporary note"));
            void Sync()
            {
                syncing=true;
                try
                {
                    if(input.Text!=note.Text)
                    {
                        int start=input.SelectionStart,length=input.SelectionLength;double offset=input.VerticalOffset;
                        input.Text=note.Text;start=Math.Min(start,input.Text.Length);input.Select(start,Math.Min(length,input.Text.Length-start));input.ScrollToVerticalOffset(offset);
                    }
                    pin.IsChecked=note.Pinned;
                    expiryStatus.Text=note.ExpiredHidden?Localization.Text("Hidden after expiry. Show on desktop to restore."):note.ExpiresAt is {} due?Localization.Format("Expires {0}",due.ToLocalTime().ToString("g")):Localization.Text("No expiry");
                }
                finally{syncing=false;}
            }
            box.Children.Add(PrimaryRow(compact,DesktopButton("Show on desktop",()=>desktopNotes.Focus(note)),PrimaryShortCaption(DesktopButton("Delete note",()=>desktopNotes.Delete(note)),compact,"Delete")));
            Sync();
            var card=DesktopCard(box);if(navigation!=null)ApplyInlineAppearance(card);else MayFinderAppearance.Apply(card);
            return(card,Sync);
        }
        void RefreshNotes()
        {
            foreach(var note in rows.Keys.Where(note=>!desktopNotes.Document.Items.Contains(note)).ToArray()){notes.Children.Remove(rows[note].Card);rows.Remove(note);}
            foreach(var note in desktopNotes.Document.Items)
            {
                if(!rows.TryGetValue(note,out var row)){row=CreateRow(note);rows.Add(note,row);notes.Children.Add(row.Card);}
                row.Sync();
            }
            empty.Visibility=rows.Count==0?Visibility.Visible:Visibility.Collapsed;
        }
        body.Loaded+=(_,_)=>{desktopNotes.Changed-=RefreshNotes;desktopNotes.Changed+=RefreshNotes;RefreshNotes();};
        body.Unloaded+=(_,_)=>desktopNotes.Changed-=RefreshNotes;
        RefreshNotes();
        return body;
    }
    private FrameworkElement DesktopDuckingPage(ToolPageNavigation? navigation = null)
    {
        bool compact=navigation!=null;
        var body=new StackPanel();if(!compact)body.Children.Add(DesktopCaption("Quieter while you speak",15));
        var privacy=DesktopCaption("Only selected app sessions are changed. Microphone peak detection does not record or save audio.",11,true);
        if(!compact)body.Children.Add(privacy);
        body.Children.Add(DesktopCheck("Enable microphone ducking",App.Settings.MusicDuckingEnabled,v=>{App.Settings.MusicDuckingEnabled=v;DesktopSaveSettings();}));
        var level=DesktopCaption("Music volume during speech",12);body.Children.Add(level);var slider=new Slider{Minimum=0,Maximum=100,TickFrequency=1,IsSnapToTickEnabled=true,Value=App.Settings.MusicDuckingPercent,Margin=new(0,8,0,6)};UI.LocalizedName(slider,"Music volume during speech");
        var amount=UI.Text(App.Settings.MusicDuckingPercent+"%",12,MayFinderAppearance.Muted);slider.ValueChanged+=(_,_)=>{App.Settings.MusicDuckingPercent=(int)slider.Value;amount.Text=(int)slider.Value+"%";App.Settings.NormalizeDesktopTools();App.ChangeSettingsSoon();};
        if(compact)
        {
            var volumeRow=new DockPanel();amount.Margin=new(8,0,0,0);amount.MinWidth=34;amount.TextAlignment=TextAlignment.Right;DockPanel.SetDock(amount,Dock.Right);volumeRow.Children.Add(amount);volumeRow.Children.Add(slider);body.Children.Add(volumeRow);
        }
        else {body.Children.Add(slider);body.Children.Add(amount);}
        var volumeHelp=DesktopCaption("Selected sessions are lowered to this level; quieter sessions stay unchanged.",11,true);
        if(!compact)body.Children.Add(volumeHelp);
        var transitionLabel=DesktopCaption("Smooth transition",12);var transition=new ComboBox{SelectedValuePath="Tag"};foreach(int time in new[]{200,350,800,1500,3000})transition.Items.Add(new ComboBoxItem{Tag=time,Content=Localization.Format("{0} ms",time)});transition.SelectedValue=App.Settings.MusicDuckingTransitionMs;UI.LocalizedName(transition,"Smooth transition");transition.SelectionChanged+=(_,_)=>{if(transition.SelectedValue is int time){App.Settings.MusicDuckingTransitionMs=time;DesktopSaveSettings();}};body.Children.Add(PrimaryRow(compact,transitionLabel,transition));
        body.Children.Add(DesktopCaption("Selected applications",13));
        var choices=new StackPanel();body.Children.Add(choices);var status=UI.Text(Localization.Text(desktopDucking.Status),11,MayFinderAppearance.Muted);body.Children.Add(status);
        var refreshState=new DesktopAppRefreshState();
        async Task RefreshApps()
        {
            if(IsDisposed||!refreshState.Loaded)return;
            long request=refreshState.Begin();
            var snapshot=App.DiagnosticMode?new MixerSnapshot([],new[]{new MixerItem(new(MixerScope.Apps,"fixture-output","fixture-music"),"Music player","Synthetic output",.72,false,"C:\\MayBi-Fixtures\\Music.exe"),new MixerItem(new(MixerScope.Apps,"fixture-output","fixture-browser"),"Browser","Synthetic output",.6,false,"C:\\MayBi-Fixtures\\Browser.exe")},[]):await Task.Run(()=>new AudioMixer().Snapshot());if(IsDisposed||!refreshState.CanApply(request))return;choices.Children.Clear();
            foreach(var app in snapshot.Apps.Where(a=>!string.IsNullOrWhiteSpace(a.ProcessPath)).DistinctBy(DuckingPolicy.AppKey))
            {string key=DuckingPolicy.AppKey(app);choices.Children.Add(DesktopCheck(app.Name,App.Settings.MusicDuckingApps.Contains(key,StringComparer.OrdinalIgnoreCase),v=>{if(v){if(!App.Settings.MusicDuckingApps.Contains(key,StringComparer.OrdinalIgnoreCase))App.Settings.MusicDuckingApps.Add(key);}else App.Settings.MusicDuckingApps.RemoveAll(x=>x.Equals(key,StringComparison.OrdinalIgnoreCase));DesktopSaveSettings();},false));}
            foreach(string missing in App.Settings.MusicDuckingApps.Where(key=>!snapshot.Apps.Any(a=>DuckingPolicy.AppKey(a).Equals(key,StringComparison.OrdinalIgnoreCase))).ToArray())
            {string key=missing;choices.Children.Add(DesktopCheck(Path.GetFileNameWithoutExtension(key)+" · "+Localization.Text("Not running"),true,v=>{if(!v){App.Settings.MusicDuckingApps.Remove(key);DesktopSaveSettings();}},false));}
            if(choices.Children.Count==0)choices.Children.Add(DesktopCaption("Play music in an app, then refresh the list.",11,true));
        }
        void UpdateStatus()=>App.Dispatcher.BeginInvoke(()=>{if(!IsDisposed&&refreshState.Loaded)status.Text=Localization.Text(desktopDucking.Status);});
        body.Loaded+=(_,_)=>{refreshState.Load();desktopDucking.Changed-=UpdateStatus;desktopDucking.Changed+=UpdateStatus;status.Text=Localization.Text(desktopDucking.Status);_=RefreshApps();};
        body.Unloaded+=(_,_)=>{refreshState.Unload();desktopDucking.Changed-=UpdateStatus;};
        body.Children.Add(PrimaryRow(compact,DesktopButton("Refresh applications",()=>_=RefreshApps()),
            DesktopButton("Choose music app…",()=>{using var suspension=navigation?.SuspendForPicker();var picker=new Microsoft.Win32.OpenFileDialog{Filter="Applications|*.exe"};if(picker.ShowDialog()!=true||navigation?.IsCurrent==false)return;if(!App.Settings.MusicDuckingApps.Contains(picker.FileName,StringComparer.OrdinalIgnoreCase))App.Settings.MusicDuckingApps.Add(picker.FileName);DesktopSaveSettings();_=RefreshApps();})));
        if(compact){var help=new StackPanel();help.Children.Add(privacy);help.Children.Add(volumeHelp);body.Children.Add(PrimaryDetails(true,help));}return body;
    }
    private FrameworkElement DesktopPhonePage(ToolPageNavigation? navigation = null)
    {
        var body = new StackPanel();
        var segments = new Grid { Margin = new(0, 0, 0, 8) };
        segments.ColumnDefinitions.Add(new()); segments.ColumnDefinitions.Add(new());
        var segmentUpdates = new List<Action>();
        void Segment(string label, bool receive, int column)
        {
            var cell = new StackPanel { Margin = new(column == 0 ? 0 : 3, 0, column == 0 ? 3 : 0, 0) };
            var button = DesktopButton(label, () =>
            {
                if (phoneReceiveSelected == receive) return;
                phoneReceiveSelected = receive;
                Navigate(navigation, "tools-phone");
            });
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            bool selected = phoneReceiveSelected == receive;
            if (selected) button.FontWeight = FontWeights.SemiBold;
            // Reserve the underline in both columns so the switch remains aligned.
            var indicator = new Border { Width = 28, Height = 2, CornerRadius = new(1), Margin = new(0, 1, 0, 1), Visibility = selected ? Visibility.Visible : Visibility.Hidden };
            indicator.SetResourceReference(Border.BackgroundProperty, "ControlText");
            cell.Children.Add(button); cell.Children.Add(indicator);
            void Update()
            {
                bool running = receive ? phoneUpload?.IsActive == true : desktopTransfer?.IsActive == true;
                // Sessions are independent; make a running session visible from the other direction.
                string caption = Localization.Text(label);
                string? status = running ? Localization.Text("Phone exchange session active") : null;
                button.Content = caption + (running ? " •" : "");
                button.ToolTip = status;
                UI.Named(button, status == null ? caption : caption + " · " + status);
            }
            segmentUpdates.Add(Update);
            Grid.SetColumn(cell, column); segments.Children.Add(cell);
        }
        Segment("To phone", false, 0); Segment("From phone", true, 1); body.Children.Add(segments);
        var wifi = DesktopCaption("Both devices on the same Wi-Fi", 11, true);
        wifi.HorizontalAlignment = HorizontalAlignment.Center; wifi.Margin = new(0, 0, 0, 8); body.Children.Add(wifi);
        body.Children.Add(phoneReceiveSelected ? PhoneUploadPanel(navigation) : PhoneDownloadPanel(navigation));
        void RefreshSegments() { foreach (var update in segmentUpdates) update(); }
        body.Loaded += (_, _) => { desktopPhoneRefresh -= RefreshSegments; desktopPhoneRefresh += RefreshSegments; RefreshSegments(); };
        body.Unloaded += (_, _) => desktopPhoneRefresh -= RefreshSegments;
        RefreshSegments();
        return body;
    }

    private FrameworkElement PhoneDownloadPanel(ToolPageNavigation? navigation)
    {
        var selection = desktopPhonePackage;
        var body = new StackPanel { AllowDrop = selection == null };
        FrameworkElement review;
        Button? single = null;
        if (selection != null)
        {
            review = PhonePackageReview(selection);
            single = DesktopButton("Back to single file", () =>
            {
                ClearPhonePackage();
                DesktopCancelTransfer();
                desktopPhoneStatus = "";
                Navigate(navigation, "tools-phone");
            });
        }
        else
        {
            review = PhoneSelection("file-text", "Choose file…", desktopPhonePath.Length > 0 ? Path.GetFileName(desktopPhonePath) : Localization.Text("Drop a file here"), desktopPhonePath, () =>
            {
                using var suspension = navigation?.SuspendForPicker();
                var picker = new Microsoft.Win32.OpenFileDialog { CheckFileExists = true, Multiselect = false };
                if (picker.ShowDialog() != true || navigation?.IsCurrent == false) return;
                DesktopChoosePhoneFile(picker.FileName); Navigate(navigation, "tools-phone");
            });
            body.PreviewDragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
            body.Drop += (_, e) =>
            {
                if (e.Data.GetData(DataFormats.FileDrop) is string[] paths && paths.Length == 1 && File.Exists(paths[0]))
                { DesktopChoosePhoneFile(paths[0]); Navigate(navigation, "tools-phone"); }
                e.Handled = true;
            };
        }
        body.Children.Add(review);
        string startCaption=selection==null?"Start sharing":"Prepare ZIP and share";
        var start = UI.CaptionButton(startCaption, async () =>
        {
            if (selection == null) DesktopStartTransfer();
            else await DesktopStartPackageTransfer(selection);
            if (!IsDisposed && navigation?.IsCurrent != false) Navigate(navigation, "tools-phone");
        },primary:true);
        var startLabel=UI.Caption(startCaption,12);startLabel.FontWeight=FontWeights.SemiBold;start.Content=startLabel;
        MayFinderAppearance.Preserve(start);
        void ApplyPrimaryInk()
        {
            start.Background=Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush("#DDE5EC");
            start.Foreground=startLabel.Foreground=Accessibility.HighContrast?SystemColors.HighlightTextBrush:UI.Brush("#19242E");
        }
        start.Loaded+=(_,_)=>ApplyPrimaryInk();ApplyPrimaryInk();
        start.Padding=new(12,9,12,9);start.Margin=new(0,4,0,4);start.HorizontalContentAlignment=HorizontalAlignment.Center;
        body.Children.Add(start);
        var state = UI.Text("", 12, MayFinderAppearance.Muted); state.Margin = new(0, 4, 0, 4); body.Children.Add(state);
        var progress = new ProgressBar { Minimum = 0, Maximum = 1, Height = 5, Margin = new(0, 4, 0, 6) };
        UI.LocalizedName(progress, "File transfer progress"); body.Children.Add(progress);
        var active = desktopTransfer;
        var receiver = new StackPanel(); body.Children.Add(receiver);
        if (active?.IsActive == true)
            receiver.Children.Add(PhoneConnection(active.ReceiverUrls, active.Expires, "No local network address. Connect this PC and the phone to the same Wi-Fi."));
        var stop = DesktopButton("Cancel sharing", () => { DesktopCancelTransfer(); Navigate(navigation, "tools-phone"); }); body.Children.Add(stop);
        if (single != null) body.Children.Add(single);
        body.Children.Add(selection == null
            ? PhoneTransferDetails("Choose one file, start sharing, then scan the QR code with your phone on the same Wi-Fi. The browser receives the original file.",
                "Anyone with this link can download this one file until expiry. Use a trusted local network. Windows may ask to allow incoming connections.")
            : PhoneTransferDetails("The phone receives one ZIP. MayBi removes its temporary copy after you cancel sharing or the link expires.",
                "Anyone with this link can download the ZIP until expiry. Use a trusted local network."));
        void Refresh()
        {
            var transfer = desktopTransfer; bool sharing = transfer?.IsActive == true, building = desktopPackageBuild != null;
            start.Visibility = sharing || building ? Visibility.Collapsed : Visibility.Visible;
            start.IsEnabled = !sharing && !building && (selection != null || File.Exists(desktopPhonePath));
            if (selection != null) review.IsEnabled = !sharing && !building;
            if (single != null) single.Visibility = sharing || building ? Visibility.Collapsed : Visibility.Visible;
            stop.Visibility = sharing || building ? Visibility.Visible : Visibility.Collapsed;
            receiver.Visibility = sharing ? Visibility.Visible : Visibility.Collapsed;
            progress.Visibility = sharing && (transfer!.State is PhoneDownloadState.Sending or PhoneDownloadState.Completed) ? Visibility.Visible : Visibility.Collapsed;
            if (transfer == null) { progress.Value = 0; state.Text = desktopPhoneStatus; }
            else
            {
                double value = transfer.Length > 0 ? (double)transfer.Sent / transfer.Length : transfer.Completed ? 1 : 0;
                progress.Value = value;
                state.Text = !sharing ? Localization.Text(DateTimeOffset.UtcNow >= transfer.Expires ? "Sharing link expired" : "File sharing unavailable") : transfer.State switch
                {
                    PhoneDownloadState.Completed => Localization.Text("File sent · link remains active until expiry"),
                    PhoneDownloadState.Sending => Localization.Format("Sending: {0}%", (int)(value * 100)),
                    PhoneDownloadState.Interrupted => Localization.Text("Transfer interrupted · retry from your phone"),
                    _ => Localization.Text("Waiting for your phone")
                };
            }
            state.Visibility = state.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        body.Loaded += (_, _) => { desktopPhoneRefresh -= Refresh; desktopPhoneRefresh += Refresh; Refresh(); };
        body.Unloaded += (_, _) => desktopPhoneRefresh -= Refresh;
        Refresh(); return body;
    }

    private static Button PhoneSelection(string iconName, string pickerKey, string description, string path, Action pick)
    {
        var button = DesktopButton(pickerKey, pick);
        var row = new Grid(); row.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); row.ColumnDefinitions.Add(new());
        var icon = Icons.Create(iconName, 23, MayFinderAppearance.Ink); icon.Margin = new(0, 0, 10, 0); row.Children.Add(icon);
        var labels = new StackPanel(); var action = DesktopCaption(pickerKey, 13); action.FontWeight = FontWeights.Medium; labels.Children.Add(action);
        var value = UI.Text(description, 11, MayFinderAppearance.Muted);
        if (path.Length > 0) { value.TextWrapping = TextWrapping.NoWrap; value.TextTrimming = TextTrimming.CharacterEllipsis; }
        labels.Children.Add(value); Grid.SetColumn(labels, 1); row.Children.Add(labels); button.Content = row;
        if (path.Length > 0) button.ToolTip = path;
        return button;
    }

    private FrameworkElement PhoneConnection(string[] urls, DateTimeOffset expiry, string noAddress)
    {
        var panel = new StackPanel { Margin = new(0, 5, 0, 6) };
        if (urls.Length == 0) panel.Children.Add(DesktopCaption(noAddress, 11, true));
        else
        {
            string link = urls[0]; var image = DesktopQr(link); panel.Children.Add(image);
            var instruction = DesktopCaption("Scan this QR code on your phone", 12); instruction.HorizontalAlignment = HorizontalAlignment.Center; instruction.TextAlignment = TextAlignment.Center;
            panel.Children.Add(instruction);
            if (urls.Length > 1)
            {
                var addresses = new ComboBox { ItemsSource = urls.Select(url => new Uri(url).Authority).ToArray(), SelectedIndex = 0 };
                UI.LocalizedName(addresses, "Local network address");
                addresses.SelectionChanged += (_, _) =>
                {
                    if (addresses.SelectedIndex < 0) return;
                    link = urls[addresses.SelectedIndex]; image.Source = DesktopQrBitmap(link);
                };
                panel.Children.Add(addresses);
            }
            var copy = DesktopButton("Copy receiver link", () => { try { Clipboard.SetText(link); } catch (Exception ex) { App.Store.Log(ex); } });
            copy.HorizontalContentAlignment = HorizontalAlignment.Center; panel.Children.Add(copy);
        }
        var timer = UI.Text(Localization.Format("Link expires at {0}", expiry.ToLocalTime().ToString("HH:mm")), 11, MayFinderAppearance.Muted);
        timer.HorizontalAlignment = HorizontalAlignment.Center; panel.Children.Add(timer);
        return panel;
    }

    private static Expander PhoneTransferDetails(params string[] captions)
    {
        var details = new StackPanel();
        foreach (string key in captions) { var caption = DesktopCaption(key, 11, true); caption.Margin = new(0, 3, 0, 3); details.Children.Add(caption); }
        return new Expander { Header = Localization.Text("Transfer details"), Content = details, Margin = new(0, 5, 0, 0) };
    }

    private static BitmapImage DesktopQrBitmap(string link)
    {
        using var data = QRCodeGenerator.GenerateQrCode(link, QRCodeGenerator.ECCLevel.M); using var code = new BitmapByteQRCode(data);
        using var bytes = new MemoryStream(code.GetGraphic(5)); var image = new BitmapImage();
        image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.StreamSource = bytes; image.EndInit(); image.Freeze(); return image;
    }

    private static Image DesktopQr(string link)
    {
        var view = new Image { Source = DesktopQrBitmap(link), Width = 162, Height = 162, Margin = new(0, 4, 0, 4), Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(view, BitmapScalingMode.NearestNeighbor); UI.LocalizedName(view, "Scan this QR code on your phone"); return view;
    }
    private void DesktopChoosePhoneFile(string path)
    {ClearPhonePackage();DesktopCancelTransfer();desktopPhonePath=path;desktopPhoneStatus=Localization.Text("Ready to share");}
    private void DesktopStartTransfer(int? minutes=null)
    {
        if(desktopTransfer is { IsActive: false })DesktopCancelTransfer();
        if(desktopTransfer!=null||!File.Exists(desktopPhonePath))return;
        if(App.DiagnosticMode){desktopPhoneStatus=Localization.Text("Network sharing requires an explicit live user action.");return;}
        try{desktopPhoneCompletionReported=false;desktopTransfer=new(desktopPhonePath,TimeSpan.FromMinutes(minutes??App.Settings.PhoneTransferExpiryMinutes));desktopTransfer.Changed+=DesktopTransferChanged;desktopPhoneStatus=Localization.Text("Waiting for your phone");DesktopTransferChanged();}
        catch(Exception ex){App.Store.Log(ex);desktopPhoneStatus=Localization.Text("File sharing unavailable")+" · "+ex.Message;}
    }
    private void DesktopTransferChanged()
    {
        if(IsDisposed)return;if(!App.Dispatcher.CheckAccess()){App.Dispatcher.BeginInvoke(DesktopTransferChanged);return;}
        var transfer=desktopTransfer;if(transfer==null)return;desktopPhoneRefresh?.Invoke();
        if(transfer.Completed||!transfer.IsActive){if(transfer.Completed&&!desktopPhoneCompletionReported){desktopPhoneCompletionReported=true;RecordLocalActivity("phone-sent");}RemoveActivity("phone-transfer");return;}
        bool interrupted=transfer.State==PhoneDownloadState.Interrupted;
        double progress=!interrupted&&transfer.Length>0?(double)transfer.Sent/transfer.Length:0;
        string status=interrupted?Localization.Text("Transfer interrupted"):transfer.Sent>0?$"{progress:P0}":Localization.Text("Waiting");
        PublishActivity("phone-transfer",Localization.Text("File to phone"),"phone",status,transfer.Name,()=>{phoneReceiveSelected=false;OpenPage("tools-phone");},DesktopCancelTransfer,progress);
    }
    private void DesktopCancelTransfer()
    {desktopPackageBuild?.Cancel();if(desktopTransfer!=null){desktopTransfer.Changed-=DesktopTransferChanged;desktopTransfer.Dispose();desktopTransfer=null;}desktopPhoneStatus=Localization.Text("Sharing canceled");RemoveActivity("phone-transfer");desktopPhoneRefresh?.Invoke();}
}

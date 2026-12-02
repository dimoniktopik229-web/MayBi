using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

internal sealed partial class MayFinderWidgets
{
    internal const string SafeRemovalPage="widget-safe-removal";
    internal const string SafeRemovalTitle="Safely remove drives";
    private readonly SemaphoreSlim removalGate=new(1,1);

    private void OpenSafeRemoval()=>navigate(SafeRemovalPage,null);

    private FrameworkElement BuildSafeRemoval()
    {
        var root=new StackPanel();
        var heading=new StackPanel();
        heading.Children.Add(Text(Localization.Text("Select USB drives. Windows will report the result for each drive."),12));
        bool fixture=diagnostics||app.DiagnosticMode||MayFinderGlass.Measure;
        IRemovableDriveBackend backend=fixture?new SyntheticRemovableDriveBackend():new WindowsRemovableDrives();
        if(fixture)heading.Children.Add(Text(Localization.Text("Synthetic drive list"),11));
        else heading.Children.Add(Text(Localization.Text("This list includes removable USB drives that MayBi can identify safely."),11));
        root.Children.Add(DetailCard(heading));

        var feedback=Text("",11);Accessibility.Live(feedback);
        var list=new StackPanel{Margin=new(0,6,0,6)};
        root.Children.Add(list);root.Children.Add(feedback);
        var selected=new List<RemovableDrive>();
        var results=new List<(RemovableDrive drive,DriveRemovalResult result)>();
        RemovableDrive[] devices=[];
        CancellationTokenSource? operation=null;
        bool confirmation=false,loaded=false;
        var refresh=RemovalButton("Refresh removable drives");
        var review=RemovalButton("Prepare safe removal",primary:true);
        var confirm=RemovalButton("Confirm safe removal",primary:true);
        var back=RemovalButton("Back to drive selection");
        var onlyAttention=new CheckBox{
            Content=Text(Localization.Text("Only drives needing attention"),12),
            Foreground=MayFinderAppearance.Ink,Margin=new(0,4,0,4)
        };
        UI.LocalizedName(onlyAttention,"Only drives needing attention");
        refresh.Click+=async(_,_)=>await Scan();
        review.Click+=(_,_)=>Review();
        confirm.Click+=async(_,_)=>await RemoveSelected();
        back.Click+=(_,_)=>{confirmation=false;ShowSelection();};
        onlyAttention.Checked+=(_,_)=>ShowResults();onlyAttention.Unchecked+=(_,_)=>ShowResults();
        foreach(var control in new Control[]{onlyAttention,refresh,review,confirm,back})root.Children.Add(control);

        void State(bool selecting=false,bool showingResults=false)
        {
            bool busy=operation!=null;
            refresh.IsEnabled=!busy;refresh.Visibility=confirmation?Visibility.Collapsed:Visibility.Visible;
            review.IsEnabled=!busy&&selected.Count>0;review.Visibility=selecting?Visibility.Visible:Visibility.Collapsed;
            confirm.IsEnabled=!busy&&confirmation&&selected.Count>0;confirm.Visibility=confirmation?Visibility.Visible:Visibility.Collapsed;
            back.IsEnabled=!busy;back.Visibility=confirmation?Visibility.Visible:Visibility.Collapsed;
            onlyAttention.IsEnabled=!busy;onlyAttention.Visibility=showingResults?Visibility.Visible:Visibility.Collapsed;
        }
        void Say(string key)=>Accessibility.Announce(feedback,Localization.Text(key));
        string Title(RemovableDrive drive)=>string.IsNullOrWhiteSpace(drive.Caption)?
            Localization.Format("Disk {0}",drive.Letters):(fixture?Localization.Text(drive.Caption):drive.Caption)+" · "+drive.Letters;

        void ShowSelection()
        {
            list.Children.Clear();
            foreach(var item in devices)
            {
                string title=Title(item);
                var checkbox=new CheckBox{Content=Text(title,12,true),Foreground=MayFinderAppearance.Ink,
                    IsChecked=selected.Contains(item),Margin=new(7,3,7,3),MinHeight=29};
                UI.Named(checkbox,title);
                AutomationProperties.SetAutomationId(checkbox,"DriveRemoval:Select:"+item.Letters);
                checkbox.Checked+=(_,_)=>{selected.Add(item);State(selecting:true);};
                checkbox.Unchecked+=(_,_)=>{selected.Remove(item);State(selecting:true);};
                list.Children.Add(checkbox);
            }
            if(devices.Length==0)Say("No supported removable USB drives found.");
            else Say("Choose the drives you want to remove.");
            State(selecting:devices.Length>0);
        }

        void Review()
        {
            if(operation!=null||selected.Count==0)return;
            confirmation=true;list.Children.Clear();
            foreach(var device in selected)list.Children.Add(Text(Title(device),12,true));
            Say("Windows will attempt to eject the selected drives in this order.");
            State();
            back.Focus();
        }

        async Task Scan()
        {
            if(operation!=null||!root.IsVisible)return;
            using var work=new CancellationTokenSource();operation=work;
            list.Children.Clear();results.Clear();selected.Clear();devices=[];
            Say("Checking removable drives…");State();
            try
            {
                devices=await Task.Run(()=>backend.Scan(work.Token),work.Token);
                if(!work.IsCancellationRequested&&root.IsVisible)
                {operation=null;ShowSelection();}
            }
            catch(OperationCanceledException){}
            catch(Exception error)
            {
                app.Store.Log(error);
                if(root.IsVisible)Say("Windows could not read removable drive information.");
            }
            finally {operation=null;if(root.IsVisible)State(selecting:devices.Length>0);}
        }

        void ShowResults()
        {
            list.Children.Clear();
            foreach(var item in results)
            {
                if(onlyAttention.IsChecked==true&&item.result.Kind==DriveRemovalKind.Removed)continue;
                var heading=Text(Title(item.drive),12,true);
                var status=Text(ResultText(item.result),12);
                AutomationProperties.SetAutomationId(status,"DriveRemoval:Result:"+item.drive.Letters);
                list.Children.Add(DetailCard(new StackPanel{Children={heading,status},Margin=new(0,1,0,1)}));
            }
            if(list.Children.Count==0&&results.Count>0)list.Children.Add(Text(Localization.Text("All selected drives can be unplugged."),12));
            State(showingResults:true);
        }

        async Task RemoveSelected()
        {
            if(!confirmation||operation!=null||selected.Count==0||!root.IsVisible)return;
            var queue=selected.ToArray();
            using var work=new CancellationTokenSource();operation=work;
            confirmation=false;results.Clear();
            Say("Waiting for Windows to confirm removal…");State();
            try
            {
                foreach(var item in queue)
                {
                    work.Token.ThrowIfCancellationRequested();
                    DriveRemovalResult result;
                    try
                    {
                        await removalGate.WaitAsync(work.Token);
                        try {result=await Task.Run(()=>MayFinderSafeRemoval.Remove(backend,item,work.Token),work.Token);}
                        finally {removalGate.Release();}
                    }
                    catch(OperationCanceledException){throw;}
                    catch(Exception error)
                    {
                        app.Store.Log(error);
                        result=new(DriveRemovalKind.Failed);
                    }
                    if(work.IsCancellationRequested||!root.IsVisible)return;
                    results.Add((item,result));ShowResults();
                    Accessibility.Announce(feedback,Title(item)+" · "+ResultText(result));
                }
            }
            catch(OperationCanceledException){}
            finally
            {
                operation=null;selected.Clear();devices=[];
                if(root.IsVisible&&results.Count>0)
                {ShowResults();Say("Drive removal complete. Review the result for each drive.");}
            }
        }

        async Task BeginScan()
        {
            if(loaded||!root.IsLoaded||!root.IsVisible)return;
            loaded=true;await Scan();
        }
        root.Loaded+=async(_,_)=>await BeginScan();
        root.Unloaded+=(_,_)=>operation?.Cancel();
        root.IsVisibleChanged+=async(_,_)=>{if(!root.IsVisible)operation?.Cancel();else await BeginScan();};
        State();return root;
    }

    private static Button RemovalButton(string caption,Action? action=null,bool primary=false)
    {
        var button=UI.CaptionButton(caption,action??(()=>{}),primary);
        var label=Text(Localization.Text(caption),12,true);
        if(primary)label.Foreground=button.Foreground;
        button.Content=label;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        button.MinHeight=32;button.Padding=new(9,4,9,4);button.Margin=new(0,3,0,0);
        return button;
    }

    private static string ResultText(DriveRemovalResult result)
    {
        string status=Localization.Text(result.Kind switch
        {
            DriveRemovalKind.Removed=>"You can unplug this drive.",
            DriveRemovalKind.Busy=>"The drive is still in use. Close files and apps using it before trying again.",
            DriveRemovalKind.Denied=>"Windows denied permission to eject this drive.",
            DriveRemovalKind.Vetoed=>"Windows blocked the removal of this drive.",
            DriveRemovalKind.Changed=>"Drive unavailable or changed. Refresh and check the selection.",
            _=>"Windows could not confirm safe removal."
        });
        return result.Code==0?status:status+" "+Localization.Format("Windows result 0x{0:X} · veto {1}.",result.Code,result.Veto);
    }
}

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MayBi;

internal static class QuickAccessPickerDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode || !Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Picker checks require an isolated synthetic profile.");
        var s=app.Settings;s.CompactLayout=true;s.ReduceMotion=true;s.HideFullscreen=s.HideMaximized=s.AlwaysTucked=false;s.NotificationDelivery="Off";s.QuickAccessTiles=QuickAccessCatalog.Defaults();
        foreach(var widget in s.Widgets)widget.Enabled=widget.Id is "media" or "quick-access";app.ChangeSettings();
        string file=Path.Combine(directory,"synthetic-picker-file.txt");await File.WriteAllTextAsync(file,"MayBi synthetic picker fixture");
        QuickAccessInlineHost Host()=>island.InlineQuickAccess??throw new InvalidOperationException("Missing inline host.");
        async Task Settle(){await Task.Delay(100);island.UpdateLayout();}
        async Task Open()
        {
            island.Show();island.Reveal(false);island.SelectPage(QuickAccessCatalog.PageId,false);await Settle();Host().Reset();await Settle();
            var tile=Diagnostics.Descendants(Host()).OfType<Button>().Single(b=>AutomationProperties.GetAutomationId(b)=="quick-access-tile:tools-phone");tile.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Settle();
        }
        OutsideClick Watch()
        {
            typeof(OverlayWindow).GetMethod("ArmExpandedOutsideClick",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(island,new object[]{true});
            return (OutsideClick)typeof(OverlayWindow).GetField("outside",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(island)!;
        }
        void MouseDown(OutsideClick hook)
        {
            var callback=(Native.HookProc)typeof(OutsideClick).GetField("callback",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(hook)!;
            var point=new Native.Point{X=-30000,Y=-30000};IntPtr data=Marshal.AllocHGlobal(Marshal.SizeOf<Native.Point>());
            try{Marshal.StructureToPtr(point,data,false);callback(0,new IntPtr(0x201),data);}finally{Marshal.FreeHGlobal(data);}
        }
        foreach(bool accepted in new[]{false,true})
        {
            await Open();var current=Host().Navigation!;var oldHook=Watch();
            // Queue before hiding, then deliver more clicks while ShowDialog's
            // real nested dispatcher loop is running. The lease must cancel both.
            MouseDown(oldHook);bool aliveDuringModal=false;bool? selected;
            using(current.SuspendForPicker())
            {
                var modal=new Window{Title="MayBi synthetic picker modal",Width=360,Height=160,Content=new TextBlock{Text="Synthetic file only",Margin=new(20)},ShowActivated=false};
                modal.Loaded+=(_,_)=>modal.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{MouseDown(oldHook);aliveDuringModal=current.IsCurrent && !island.IsVisible;modal.DialogResult=accepted;}));
                selected=modal.ShowDialog();
                if(selected==true && current.IsCurrent)
                {
                    typeof(MayBiTools).GetMethod("DesktopChoosePhoneFile",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(app.Tools,new object[]{file});
                    current.Navigate("tools-phone");
                }
            }
            await Settle();
            check((accepted?"Accepted":"Canceled")+" modal file picker keeps the page alive during actual nested dispatch and returns to the same expanded island",aliveDuringModal && selected==accepted && island.IsVisible && island.IsExpanded && current.IsCurrent && Host().CurrentRoute=="tools-phone");
            if(accepted)check("Accepted synthetic file remains visible on the restored phone page before sharing starts",Diagnostics.Descendants(Host()).OfType<TextBlock>().Any(t=>t.Text==Path.GetFileName(file)));
            var resumed=Watch();MouseDown(resumed);await Settle();
            check("Outside clicking after "+(accepted?"acceptance":"cancellation")+" still collapses the island and releases its inline page",!island.IsExpanded && Host().CurrentRoute.Length==0 && !current.IsCurrent);
        }
        await Open();var departed=Host().Navigation!;var staleHook=Watch();
        using(departed.SuspendForPicker())
        {
            var modal=new Window{Title="MayBi synthetic departed picker",Width=320,Height=140,ShowActivated=false};
            modal.Loaded+=(_,_)=>modal.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{Host().Back();MouseDown(staleHook);modal.DialogResult=true;}));modal.ShowDialog();
            departed.Navigate("tools-record");departed.RefreshCurrent();
        }
        await Settle();check("Leaving during a modal picker invalidates its selection and never reopens the departed page",!departed.IsCurrent && !island.IsVisible && Host().CurrentRoute.Length==0);
        File.WriteAllText(Path.Combine(directory,"quick-access-picker-scope.txt"),"Real WPF modal ShowDialog nested message loops with a generated file, production picker leases and exact OutsideClick callbacks. No global hook is registered and no physical clicks or private file dialogs are inspected. Production phone file selection method is applied only to the generated path. Actual Windows OpenFileDialog interaction remains a live user check.");
    }
}

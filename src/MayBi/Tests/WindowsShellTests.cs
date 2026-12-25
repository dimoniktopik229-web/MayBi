using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

internal static class WindowsShellTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value){if(!value)throw new Exception("Assertion failed");}
        test("Taskbar guard never shows taskbars while MayBi runs or restarts, only after it ended by force",()=>
        {
            var later=TaskbarGuardPolicy.Grace+TimeSpan.FromSeconds(1);
            Assert(TaskbarGuardPolicy.Decide(true,true,false,TimeSpan.Zero)==TaskbarGuardStep.Wait);
            Assert(TaskbarGuardPolicy.Decide(true,true,true,later)==TaskbarGuardStep.Wait);
            // MayBi showed them again itself (normal exit, toggled off): the guard just leaves.
            Assert(TaskbarGuardPolicy.Decide(true,false,false,TimeSpan.Zero)==TaskbarGuardStep.Leave);
            Assert(TaskbarGuardPolicy.Decide(false,false,false,later)==TaskbarGuardStep.Leave);
            // An update or a relaunch: the new MayBi takes the recovery record over.
            Assert(TaskbarGuardPolicy.Decide(false,true,false,TimeSpan.FromSeconds(3))==TaskbarGuardStep.Wait);
            Assert(TaskbarGuardPolicy.Decide(false,true,true,TimeSpan.FromSeconds(3))==TaskbarGuardStep.Leave);
            Assert(TaskbarGuardPolicy.Decide(false,true,true,later)==TaskbarGuardStep.Leave);
            // Ended by force and nothing started again: the taskbars come back.
            Assert(TaskbarGuardPolicy.Decide(false,true,false,later)==TaskbarGuardStep.Restore);
            Assert(!TaskbarGuard.TryRun(["--taskbar-guard","1"])&&!TaskbarGuard.TryRun([]));
        });
        test("Bringing the taskbars back by hand asks only while MayBi keeps them hidden",()=>
        {
            Assert(WindowsShellController.RestoreNeedsAnswer(true,1)&&WindowsShellController.RestoreNeedsAnswer(true,3));
            Assert(!WindowsShellController.RestoreNeedsAnswer(false,0)&&!WindowsShellController.RestoreNeedsAnswer(true,0));
            Assert(!WindowsShellController.RestoreNeedsAnswer(false,2));
        });
        test("GPU sensor is tried again after a failure, sooner at first and then less often",()=>
        {
            var retry=new SensorRetry(5000,600000);
            Assert(retry.Ready(0));
            retry.Failed(1000);
            Assert(!retry.Ready(5999)&&retry.Ready(6000));
            retry.Failed(6000);
            Assert(!retry.Ready(15999)&&retry.Ready(16000));
            for(int i=0;i<20;i++)retry.Failed(0);
            Assert(retry.Ready(600000)&&!retry.Ready(599999));
            retry.Succeeded();
            Assert(retry.Ready(long.MinValue+1));
        });
        test("Windows cursors come back after MayBi cursors and MayBi applies them again on the next start",()=>
        {
            string folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"maybi-cursor-"+Guid.NewGuid().ToString("N"));
            try
            {
                var target=new MemoryCursorTarget();target.Values["Arrow"]=@"%SystemRoot%\cursors\aero_arrow.cur";target.Values[""]="Windows Default";
                var scheme=new CursorScheme(folder,target);
                var settings=new Settings{CursorStyle="Classic"};
                var accent=System.Windows.Media.Colors.SteelBlue;
                Assert(scheme.Sync(settings,accent)&&target.Values["Arrow"]!.StartsWith(folder,StringComparison.OrdinalIgnoreCase));
                scheme.Restore();
                Assert(target.Values["Arrow"]==@"%SystemRoot%\cursors\aero_arrow.cur"&&target.Values[""]=="Windows Default"&&!scheme.HasBackup&&scheme.Applied=="Windows");
                Assert(scheme.Sync(settings,accent)&&target.Values["Arrow"]!.StartsWith(folder,StringComparison.OrdinalIgnoreCase));
                scheme.Restore();
            }
            finally{try{System.IO.Directory.Delete(folder,true);}catch{}}
        });
        test("Soft windows leave windows of other processes alone only when Windows refuses access",()=>
        {
            Assert(!WindowRights.BlockedForMayBi(IntPtr.Zero));
            Assert(!WindowRights.Denied((uint)Environment.ProcessId));
        });
        test("System border settings apply to ordinary framed windows and opt in dialogs or tools", () =>
        {
            const uint caption=0x00C00000, frame=0x00040000, child=0x40000000, noActivate=0x08000000, tool=0x80;
            Assert(WindowBorderController.MatchesWindowStyle(frame, 0, false, false));
            Assert(!WindowBorderController.MatchesWindowStyle(caption, 0, true, false));
            Assert(WindowBorderController.MatchesWindowStyle(caption, 0, true, true));
            Assert(!WindowBorderController.MatchesWindowStyle(frame, tool, false, false));
            Assert(WindowBorderController.MatchesWindowStyle(frame, tool, false, true));
            Assert(!WindowBorderController.MatchesWindowStyle(caption | child, 0, false, true));
            Assert(!WindowBorderController.MatchesWindowStyle(caption, noActivate, false, true));
        });
        test("MayFiles operation style follows Apply and rolls back after a failed save",()=>
        {
            bool active=false;int writes=0;
            void Write(bool value){active=value;writes++;}
            var saveError=new InvalidOperationException("Synthetic save failure");
            try{FileOperationStyleRegistration.Commit(true,()=>active,Write,()=>throw saveError);throw new Exception("The save should fail.");}
            catch(InvalidOperationException error) when(ReferenceEquals(error,saveError)){}
            Assert(!active&&writes==2);
            FileOperationStyleRegistration.Commit(true,()=>active,Write,()=>Assert(active));
            FileOperationStyleRegistration.Commit(true,()=>active,Write,()=>Assert(active));
            FileOperationStyleRegistration.Commit(false,()=>active,Write,()=>Assert(!active));
            Assert(!active&&writes==4);
        });
        test("Windows taskbar defaults are opt-in with a separate recovery binding",()=>
        {
            var s=new Settings();s.Normalize();
            Assert(!s.WindowsTaskbarHideEnabled && s.WindowsTaskbarHotkeyModifiers=="Ctrl+Alt" && s.WindowsTaskbarHotkeyKey=="B" && !WindowsShellHotkeyPolicy.Conflicts(s));
            s.WindowsTaskbarHotkeyModifiers="Win";s.WindowsTaskbarHotkeyKey="F12";s.Normalize();
            Assert(s.WindowsTaskbarHotkeyModifiers=="Ctrl+Alt" && s.WindowsTaskbarHotkeyKey=="B");
            s.WindowsTaskbarHotkeyKey=s.HotkeyKey;s.HotkeyEnabled=true;Assert(WindowsShellHotkeyPolicy.Conflicts(s));
        });
        test("Windows taskbars cannot hide without a working recovery shortcut",()=>
        {
            var fake=new FakeWindows([Bar(1),Bar(2)]);var state=new TaskbarVisibilitySession(fake);
            state.SetHidden(true,false);
            Assert(!state.Hidden && state.OwnedCount==0 && fake.Changes.Count==0 && fake.Windows.All(w=>w.Visible));
        });
        test("Windows taskbars restore all monitors and preserve taskbars initially hidden elsewhere",()=>
        {
            var fake=new FakeWindows([Bar(1),Bar(2) with{ClassName="Shell_SecondaryTrayWnd"},Bar(3) with{Visible=false}]);
            var state=new TaskbarVisibilitySession(fake);state.SetHidden(true,true);
            Assert(state.Hidden && state.OwnedCount==2 && fake.Windows.All(w=>!w.Visible));
            Assert(state.Restore() && !state.Hidden && fake.Windows[0].Visible && fake.Windows[1].Visible && !fake.Windows[2].Visible);
            Assert(fake.Changes.All(c=>c.Handle!=(IntPtr)3));
        });
        test("Windows taskbar refresh rehides only while requested",()=>
        {
            var fake=new FakeWindows([Bar(1)]);var state=new TaskbarVisibilitySession(fake);state.SetHidden(true,true);
            fake.Windows[0]=fake.Windows[0] with{Visible=true};state.Refresh();Assert(!fake.Windows[0].Visible);
            state.Restore();int calls=fake.Changes.Count;state.Refresh();Assert(fake.Windows[0].Visible && fake.Changes.Count==calls);
        });
        test("Windows taskbar restoration rejects reused window handles and process IDs",()=>
        {
            var fake=new FakeWindows([Bar(1)]);var state=new TaskbarVisibilitySession(fake);state.SetHidden(true,true);
            fake.Windows[0]=Bar(1) with{Owner=new(10,999),Visible=false};int calls=fake.Changes.Count;
            Assert(state.Restore() && fake.Changes.Count==calls && !fake.Windows[0].Visible);
        });
        test("Windows taskbar Explorer replacement stops hiding and leaves replacement taskbars visible",()=>
        {
            var fake=new FakeWindows([Bar(1)]);var state=new TaskbarVisibilitySession(fake);state.SetHidden(true,true);
            fake.Windows[0]=Bar(9) with{Owner=new(77,1234)};state.Refresh();
            Assert(!state.Hidden && state.OwnedCount==0 && fake.Windows[0].Visible);
            state.SetHidden(true,true);Assert(state.Hidden && !fake.Windows[0].Visible);
            state.ShellChanged();Assert(!state.Hidden && fake.Windows[0].Visible);
        });
        test("Windows taskbar a TaskbarCreated re-announcement without a new Explorer keeps taskbars hidden",()=>
        {
            var fake=new FakeWindows([Bar(1)]);var state=new TaskbarVisibilitySession(fake);state.SetHidden(true,true);
            state.ShellAnnounced();Assert(state.Hidden && !fake.Windows[0].Visible);
            fake.Windows[0]=Bar(9) with{Owner=new(77,1234)};
            state.ShellAnnounced();Assert(!state.Hidden && fake.Windows[0].Visible);
        });
        test("Windows taskbar partial hiding failure restores earlier monitors",()=>
        {
            var fake=new FakeWindows([Bar(1),Bar(2)]){FailHide=(IntPtr)2};var state=new TaskbarVisibilitySession(fake);
            state.SetHidden(true,true);Assert(!state.Hidden && fake.Windows.All(w=>w.Visible) && state.OwnedCount==0);
        });
        test("Windows taskbar failed restoration retains ownership and retries",()=>
        {
            var fake=new FakeWindows([Bar(1)]);var state=new TaskbarVisibilitySession(fake);state.SetHidden(true,true);
            fake.FailRestore=true;Assert(!state.Restore() && state.OwnedCount==1 && !fake.Windows[0].Visible);
            fake.FailRestore=false;state.Refresh();Assert(state.OwnedCount==0 && fake.Windows[0].Visible);
        });
        test("Windows taskbar recovery lease is durable before hiding and restores on a new session",()=>
        {
            var fake=new FakeWindows([Bar(1),Bar(2) with{ClassName="Shell_SecondaryTrayWnd"}]);
            var lease=new FakeLease();fake.BeforeChange=(window,visible)=>{if(!visible)Assert(lease.Items.Any(w=>w.Handle==window.Handle));};
            var first=new TaskbarVisibilitySession(fake,lease);first.SetHidden(true,true);
            Assert(lease.Items.Length==2 && fake.Windows.All(w=>!w.Visible));
            var afterCrash=new TaskbarVisibilitySession(fake,lease);Assert(afterCrash.Restore() && lease.Items.Length==0 && fake.Windows.All(w=>w.Visible));
        });
        test("Windows taskbar lease write failure prevents the first shell mutation",()=>
        {
            var fake=new FakeWindows([Bar(1)]);var lease=new FakeLease{FailWrites=true};var state=new TaskbarVisibilitySession(fake,lease);
            try{state.SetHidden(true,true);throw new Exception("Expected storage failure");}catch(System.IO.IOException){}
            Assert(fake.Changes.Count==0 && fake.Windows[0].Visible);
            lease.FailWrites=false;Assert(state.Restore());
        });
        test("Windows taskbar local lease round-trips exact shell identities and rejects malformed data",()=>
        {
            string directory=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"MayBi-taskbar-test-"+Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(directory);
            try
            {
                var lease=new WindowsTaskbarLease(directory);Assert(lease.Load().Length==0);
                TaskbarWindow[] records=[Bar(1),Bar(2) with{ClassName="Shell_SecondaryTrayWnd"}];lease.Save(records);
                Assert(lease.Load().SequenceEqual(records));lease.Save([]);Assert(lease.Load().Length==0);
                System.IO.File.WriteAllText(System.IO.Path.Combine(directory,"windows-taskbar-recovery.json"),"[{\"Handle\":12,\"ProcessId\":10,\"StartedTicks\":100,\"ClassName\":\"WorkerW\"}]");
                try{lease.Load();throw new Exception("Expected invalid shell class rejection");}catch(System.IO.IOException){}
            }
            finally
            {
                // The exact GUID-scoped temporary directory is owned by this
                // test; delete its individual files without recursive cleanup.
                foreach(var file in System.IO.Directory.EnumerateFiles(directory))System.IO.File.Delete(file);
                System.IO.Directory.Delete(directory);
            }
        });
        test("Windows taskbar class filter excludes other shell surfaces",()=>
        {
            Assert(NativeTaskbarWindows.IsTaskbarClass("Shell_TrayWnd") && NativeTaskbarWindows.IsTaskbarClass("Shell_SecondaryTrayWnd"));
            foreach(var name in new[]{"Progman","WorkerW","Windows.UI.Core.CoreWindow","XamlExplorerHostIslandWindow","Button","NotifyIconOverflowWindow"})Assert(!NativeTaskbarWindows.IsTaskbarClass(name));
        });
    }
    private static TaskbarWindow Bar(int id)=>new((IntPtr)id,new(10,100),true);
    private sealed class FakeLease : ITaskbarLease
    {
        internal TaskbarWindow[] Items=[];
        internal bool FailWrites;
        public TaskbarWindow[] Load()=>Items.ToArray();
        public void Save(TaskbarWindow[] windows){if(FailWrites)throw new System.IO.IOException("Synthetic storage failure");Items=windows.ToArray();}
    }
    private sealed class FakeWindows(IEnumerable<TaskbarWindow> windows) : ITaskbarWindows
    {
        internal readonly List<TaskbarWindow> Windows=windows.ToList();
        internal readonly List<(IntPtr Handle,bool Visible)> Changes=new();
        internal IntPtr FailHide;
        internal bool FailRestore;
        internal Action<TaskbarWindow,bool>? BeforeChange;
        public TaskbarWindow[] Capture()=>Windows.ToArray();
        public bool IsCurrent(TaskbarWindow window)=>Windows.Any(w=>w.Handle==window.Handle && w.Owner==window.Owner && w.ClassName==window.ClassName);
        public bool SetVisible(TaskbarWindow window,bool visible)
        {
            BeforeChange?.Invoke(window,visible);Changes.Add((window.Handle,visible));
            int index=Windows.FindIndex(w=>w.Handle==window.Handle && w.Owner==window.Owner && w.ClassName==window.ClassName);
            if(index<0 || visible && FailRestore || !visible && FailHide==window.Handle)return false;
            Windows[index]=Windows[index] with{Visible=visible};return true;
        }
    }
}

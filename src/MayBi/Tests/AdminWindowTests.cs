using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal static class AdminWindowTests
{
    private static void Assert(bool ok,string what){if(!ok)throw new InvalidOperationException(what);}
    private static readonly AdminWindowTarget ordinary=new(true,true,true,40,900,true,true,@"C:\Windows\System32\Taskmgr.exe","TaskManagerWindow");
    private static AdminWindowRequest Move(int x=10,int y=20,int width=800,int height=600)=>new(AdminWindowAction.Move,7,40,900,0,x,y,width,height);

    internal static void Run(Action<string,Action> test)
    {
        test("Administrator windows are off by default, reset with Effects and never travel in a shared setup",()=>
        {
            Assert(!new Settings().AdminWindowsEnabled,"default");
            Assert(PreferenceReset.Categories["Effects"].Contains(nameof(Settings.AdminWindowsEnabled))&&!PreferenceReset.ResetCandidate(new Settings{AdminWindowsEnabled=true},"Effects").AdminWindowsEnabled,"reset");
            Assert(!CustomizationProfile.CustomizationKeys.Contains(nameof(Settings.AdminWindowsEnabled)),"not shared");
            Assert(AdminWindowAccess.State==AdminWindowState.Off&&!AdminWindowAccess.Move(1,0,0),"nothing is asked while it is off");
        });
        test("The window helper reads back exactly the listed actions",()=>
        {
            var move=new AdminWindowRequest(AdminWindowAction.Move,7,40,900,1,-5,6);
            foreach(var request in new[]{Move(),move,move with{Option=2,X=0,Y=0,Width=5,Height=6},new(AdminWindowAction.State,7,40,900,2),new(AdminWindowAction.Topmost,7,40,900,1),new(AdminWindowAction.Topmost,7,40,900,0)})
                Assert(AdminWindowProtocol.Read(AdminWindowProtocol.Write(request))==request,request.ToString());
            Assert(Enum.GetValues<AdminWindowAction>().Length==3,"three actions, nothing else");
        });
        test("The window helper refuses every request outside its list",()=>
        {
            byte[] good=AdminWindowProtocol.Write(Move());
            Assert(AdminWindowProtocol.Read(good.AsSpan(1))==null&&AdminWindowProtocol.Read([..good,0])==null,"length");
            foreach(int at in new[]{0,4,7}){var changed=(byte[])good.Clone();changed[at]^=0x40;Assert(AdminWindowProtocol.Read(changed)==null,"byte "+at);}
            foreach(var bad in new[]
            {
                Move() with{Action=0},Move() with{Action=(AdminWindowAction)4},Move() with{Window=0},Move() with{Pid=0},Move() with{Created=0},Move() with{Option=3},
                Move(width:0),Move(height:-1),Move(x:40000),Move(y:-40000),Move(width:int.MaxValue),Move() with{Option=1},Move() with{Option=2},
                new(AdminWindowAction.State,7,40,900,3),new(AdminWindowAction.State,7,40,900,0,X:1),new(AdminWindowAction.Topmost,7,40,900,2),new(AdminWindowAction.Topmost,7,40,900,1,Width:1)
            })Assert(AdminWindowProtocol.Read(AdminWindowProtocol.Write(bad))==null,bad.ToString());
        });
        test("The window helper acts only on an administrator's normal window that is still the same one",()=>
        {
            AdminWindowResult Decide(AdminWindowTarget? target)=>AdminWindowProtocol.Decide(Move(),target,100,200);
            Assert(Decide(ordinary)==AdminWindowResult.Done,"task manager");
            Assert(Decide(null)==AdminWindowResult.Stale&&Decide(ordinary with{Pid=41})==AdminWindowResult.Stale&&Decide(ordinary with{Created=901})==AdminWindowResult.Stale,"number used again");
            foreach(var target in new[]{ordinary with{TopLevel=false},ordinary with{Shown=false},ordinary with{Framed=false},ordinary with{SameSession=false},ordinary with{NeedsAdministrator=false},ordinary with{Image=""},
                ordinary with{Class="Shell_TrayWnd"},ordinary with{Class="Progman"},ordinary with{Class="#32768"}})Assert(Decide(target)==AdminWindowResult.NotAllowed,target.ToString());
            foreach(string system in new[]{"consent.exe","LogonUI.exe","LockApp.exe","CredentialUIBroker.exe","MayBi.NetworkCounters.exe"})Assert(Decide(ordinary with{Image=@"C:\Windows\System32\"+system})==AdminWindowResult.NotAllowed,system);
            Assert(AdminWindowProtocol.Decide(Move(),ordinary,40,200)==AdminWindowResult.NotAllowed&&AdminWindowProtocol.Decide(Move(),ordinary,100,40)==AdminWindowResult.NotAllowed,"not itself and not MayBi");
        });
        test("The window helper slows down a flood and lets the next second through",()=>
        {
            var rate=new AdminWindowRate();
            Assert(Enumerable.Range(0,AdminWindowProtocol.MaximumPerSecond).All(_=>rate.Take(5000))&&!rate.Take(5999)&&rate.Take(6000),"rate");
        });
        test("The window helper answers one by one and closes on an unknown request",()=>
        {
            string name="MayBi.Tests.AdminWindows."+Guid.NewGuid().ToString("N");
            using var server=new NamedPipeServerStream(name,PipeDirection.InOut,1);
            int acted=0;var helper=Task.Run(()=>{server.WaitForConnection();AdminWindowHelper.Serve(server,()=>true,_=>{acted++;return AdminWindowResult.Done;},()=>0);server.Dispose();});
            using var client=new NamedPipeClientStream(".",name,PipeDirection.InOut,PipeOptions.Asynchronous);client.Connect(5000);
            var answer=new byte[4];client.ReadExactly(answer);Assert(BitConverter.ToUInt32(answer)==(uint)AdminWindowResult.Ready,"ready");
            using var link=new AdminWindowLink(client);
            Assert(link.Ask(Move(),5000)==AdminWindowResult.Done&&link.Ask(Move(),5000)==AdminWindowResult.Done&&acted==2,"asked");
            Assert(link.Ask(Move() with{Action=(AdminWindowAction)9},5000)==AdminWindowResult.Unknown&&helper.Wait(5000)&&acted==2,"unknown is not carried out and ends the helper");
            Assert(link.Ask(Move(),5000)==AdminWindowResult.Failed&&link.Closed.IsCompleted,"closed link");
        });
        test("A helper that does not answer never holds MayBi up",()=>
        {
            string name="MayBi.Tests.AdminWindows."+Guid.NewGuid().ToString("N");
            using var server=new NamedPipeServerStream(name,PipeDirection.InOut,1);
            using var client=new NamedPipeClientStream(".",name,PipeDirection.InOut,PipeOptions.Asynchronous);client.Connect(5000);server.WaitForConnection();
            using var link=new AdminWindowLink(client);var time=Stopwatch.StartNew();
            Assert(link.Ask(Move(),100)==AdminWindowResult.Failed&&time.ElapsedMilliseconds<3000&&link.Closed.IsCompleted,"gave up in "+time.ElapsedMilliseconds);
        });
        test("Only the installed MayBi of the same account may ask for the window helper",()=>
        {
            var configuration=new NetworkCounterConfiguration(1,"S-1-5-21-1-2-3-1001",@"C:\Program Files\MayBi\MayBi.exe");
            Assert(AdminWindowCaller.Matches(@"c:\program files\maybi\maybi.exe","S-1-5-21-1-2-3-1001",configuration),"MayBi");
            Assert(!AdminWindowCaller.Matches(@"C:\Users\Public\MayBi.exe","S-1-5-21-1-2-3-1001",configuration)&&!AdminWindowCaller.Matches(configuration.ClientPath,"S-1-5-21-1-2-3-1002",configuration)&&
                !AdminWindowCaller.Matches(configuration.ClientPath,null,configuration)&&!AdminWindowCaller.Matches("","S-1-5-21-1-2-3-1001",configuration),"others");
            Assert(AdminWindowCaller.Verify((uint)Environment.ProcessId,configuration)==null&&AdminWindowCaller.Verify(0,configuration)==null,"this test program is not it");
            string open=Path.GetTempFileName();
            try{Assert(!AdminWindowCaller.ProtectedFile(open),"a file anyone can replace");}finally{File.Delete(open);}
            Assert(!AdminWindowCaller.ProtectedFile(@"C:\nothing\here.exe"),"missing");
            Assert(AdminWindowCaller.ProtectedFile(Path.Combine(Environment.SystemDirectory,"cmd.exe")),"a protected file");
        });
        test("The window helper's door is open to one account only, without the right to open a second one",()=>
        {
            const string sid="S-1-5-21-1-2-3-1001";string rules=AdminWindowBroker.Security(sid).GetSecurityDescriptorSddlForm(System.Security.AccessControl.AccessControlSections.Access);
            Assert(rules.Contains("(D;",StringComparison.Ordinal)&&rules.Contains(";;;NU)",StringComparison.Ordinal)&&rules.Contains("0x120183;;;"+sid,StringComparison.OrdinalIgnoreCase),rules);
            Assert(AdminWindowHelper.TryParse([AdminWindowProtocol.HelperSwitch,"12","34"],out uint pid,out long pipe)&&pid==12&&pipe==34,"start");
            foreach(string[] args in new string[][]{[],["--window-helper"],["--window-helper","0","3"],["--window-helper","1","-3"],["--window-helper","1","2","3"],["--service","1","2"],["--window-helper"," 1","2"]})
                Assert(!AdminWindowHelper.TryParse(args,out _,out _),string.Join(' ',args));
        });
        test("The window helper loses the Administrators group and still moves only a checked administrator window",()=>
        {
            using var identity=WindowsIdentity.GetCurrent();
            if(!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))return; // the build server runs as administrator
            using(var reduced=AdminWindowTokens.Reduce(identity.AccessToken,identity.User!.Value))
            {
                using var helper=new WindowsIdentity(reduced.DangerousGetHandle());
                Assert(!new WindowsPrincipal(helper).IsInRole(WindowsBuiltInRole.Administrator)&&helper.User==identity.User,"no administrator group");
                Assert(helper.Owner==identity.User,"new objects belong to the account");
            }
            using var program=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"charmap.exe")){UseShellExecute=false})!;
            try
            {
                var until=Stopwatch.StartNew();while(program.MainWindowHandle==IntPtr.Zero&&until.ElapsedMilliseconds<15000){Thread.Sleep(100);program.Refresh();}
                var window=program.MainWindowHandle;Assert(window!=IntPtr.Zero,"window");
                uint session=(uint)Process.GetCurrentProcess().SessionId;long created=DockProcessTermination.Capture((uint)program.Id);
                var move=new AdminWindowRequest(AdminWindowAction.Move,window,(uint)program.Id,created,1,60,70);
                Assert(AdminWindowHelper.Act(move with{Created=created+1},1,session)==AdminWindowResult.Stale,"another program under the same number");
                Assert(AdminWindowHelper.Act(move,(uint)program.Id,session)==AdminWindowResult.NotAllowed&&AdminWindowHelper.Act(move,1,session+1)==AdminWindowResult.NotAllowed,"caller and session");
                bool Becomes(Func<bool> ready){var time=Stopwatch.StartNew();while(!ready()&&time.ElapsedMilliseconds<5000)Thread.Sleep(50);return ready();}
                Assert(AdminWindowHelper.Act(move,1,session)==AdminWindowResult.Done&&Becomes(()=>GetWindowRect(window,out var place)&&place.Left==60&&place.Top==70),"moved");
                Assert(AdminWindowHelper.Act(new(AdminWindowAction.Topmost,window,(uint)program.Id,created,1),1,session)==AdminWindowResult.Done&&Becomes(()=>(Native.GetWindowLong(window,-20)&8)!=0),"pinned");
                Assert(AdminWindowHelper.Act(new(AdminWindowAction.Topmost,window,(uint)program.Id,created,0),1,session)==AdminWindowResult.Done&&Becomes(()=>(Native.GetWindowLong(window,-20)&8)==0),"unpinned");
                Assert(AdminWindowHelper.Act(new(AdminWindowAction.State,window,(uint)program.Id,created,0),1,session)==AdminWindowResult.Done&&Becomes(()=>Native.IsIconic(window)),"minimized");
                Assert(AdminWindowHelper.Act(new(AdminWindowAction.State,window,(uint)program.Id,created,2),1,session)==AdminWindowResult.Done&&Becomes(()=>!Native.IsIconic(window)),"restored");
            }
            finally{if(!program.HasExited)program.Kill();}
        });
    }
    [StructLayout(LayoutKind.Sequential)]private struct Place{internal int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")]private static extern bool GetWindowRect(IntPtr window,out Place place);
}

using System;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace MayBi;

// The small process the service starts next to MayBi. It is at the same Windows level as administrator windows, so it may
// move them, but its token has the Administrators group and the privileges taken out: it cannot write files or settings as an
// administrator, and its job does not let it start programs. It ends together with MayBi.
internal static class AdminWindowHelper
{
    internal static bool TryParse(string[] args,out uint caller,out long pipe)
    {
        caller=0;pipe=0;
        return args.Length==3&&args[0]==AdminWindowProtocol.HelperSwitch&&uint.TryParse(args[1],NumberStyles.None,CultureInfo.InvariantCulture,out caller)&&caller!=0&&
            long.TryParse(args[2],NumberStyles.None,CultureInfo.InvariantCulture,out pipe)&&pipe>0;
    }
    internal static int Run(uint callerPid,long pipeHandle,NetworkCounterConfiguration configuration)
    {
        using var stream=new NamedPipeServerStream(PipeDirection.InOut,false,true,new SafePipeHandle((IntPtr)pipeHandle,true));
        using(var identity=WindowsIdentity.GetCurrent())if(identity.User?.Value!=configuration.UserSid)return 5;
        using var caller=AdminWindowCaller.Verify(callerPid,configuration);
        if(caller==null||!AdminWindowCaller.ProcessIdToSessionId((uint)Environment.ProcessId,out uint session)||session!=caller.Session)return 5;
        SetProcessDpiAwarenessContext(-4); // places are in real pixels
        try{Serve(stream,()=>caller.Alive,request=>Act(request,caller.Pid,session));return 0;}
        catch(IOException){return 0;} // MayBi closed
    }

    internal static void Serve(Stream stream,Func<bool> alive,Func<AdminWindowRequest,AdminWindowResult> act,Func<long>? clock=null)
    {
        clock??=()=>Environment.TickCount64;
        var data=new byte[AdminWindowProtocol.RequestSize];var answer=new byte[AdminWindowProtocol.ReplySize];var rate=new AdminWindowRate();
        void Reply(AdminWindowResult result){System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(answer,(uint)result);stream.Write(answer);stream.Flush();}
        Reply(AdminWindowResult.Ready);
        while(true)
        {
            if(stream.ReadAtLeast(data,data.Length,false)<data.Length||!alive())return;
            if(AdminWindowProtocol.Read(data) is not {} request)
            {
                // MayBi never sends this: refuse, write it down and stop listening.
                AdminWindowLog.Write("MayBi window helper refused an unknown request and closed.");Reply(AdminWindowResult.Unknown);return;
            }
            var result=rate.Take(clock())?act(request):AdminWindowResult.TooFast;
            if(result is AdminWindowResult.NotAllowed or AdminWindowResult.TooFast)AdminWindowLog.Write("MayBi window helper refused "+request.Action+": "+result+".");
            Reply(result);
        }
    }

    internal static AdminWindowResult Act(AdminWindowRequest request,uint callerPid,uint session)
    {
        var window=(IntPtr)request.Window;
        var allowed=AdminWindowProtocol.Decide(request,Look(window,session),(uint)Environment.ProcessId,callerPid);
        if(allowed!=AdminWindowResult.Done)return allowed;
        // All of these only leave a message for the window, so a program that hangs cannot hold the helper.
        const uint Quiet=0x0010|0x0200|0x4000; // NOACTIVATE | NOOWNERZORDER | ASYNCWINDOWPOS
        bool done=request.Action switch
        {
            AdminWindowAction.Move=>SetWindowPos(window,IntPtr.Zero,request.X,request.Y,request.Width,request.Height,Quiet|0x0004|request.Option),
            AdminWindowAction.State=>ShowWindowAsync(window,request.Option switch{0=>6,1=>3,_=>9}),
            _=>SetWindowPos(window,request.Option==1?-1:-2,0,0,0,0,Quiet|0x0003)
        };
        return done?AdminWindowResult.Done:AdminWindowResult.Failed;
    }

    private static AdminWindowTarget? Look(IntPtr window,uint session)
    {
        if(!IsWindow(window)||GetWindowThreadProcessId(window,out uint pid)==0||pid==0)return null;
        using var process=AdminWindowCaller.OpenProcess(0x1000,false,pid);
        if(process.IsInvalid||!AdminWindowCaller.GetProcessTimes(process,out long created,out _,out _,out _))return null;
        var name=new StringBuilder(128);GetClassName(window,name,name.Capacity);
        long style=GetWindowLongPtr(window,-16);
        return new(GetAncestor(window,2)==window&&(style&0x40000000)==0,IsWindowVisible(window),(style&0x00C40000)!=0,pid,created,
            AdminWindowCaller.ProcessIdToSessionId(pid,out uint its)&&its==session,Elevated(process),AdminWindowCaller.Image(process),name.ToString());
    }
    // MayBi handles ordinary windows itself. A token this helper may not even open belongs to an administrator program.
    private static bool Elevated(SafeProcessHandle process)
    {
        if(!AdminWindowCaller.OpenProcessToken(process,8,out var token))return Marshal.GetLastWin32Error()==5;
        using(token)return AdminWindowTokens.Number(token,20)!=0;
    }
    [DllImport("user32.dll")]private static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")]private static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")]private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")]private static extern IntPtr GetAncestor(IntPtr window,uint kind);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]private static extern long GetWindowLongPtr(IntPtr window,int index);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    [DllImport("user32.dll",EntryPoint="GetClassNameW",CharSet=CharSet.Unicode)]private static extern int GetClassName(IntPtr window,StringBuilder text,int count);
    [DllImport("user32.dll",SetLastError=true)]private static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
    [DllImport("user32.dll")]private static extern bool ShowWindowAsync(IntPtr window,int command);
}

using System;
using System.Buffers.Binary;
using System.IO;

namespace MayBi;

// The whole list of what MayBi may ask the window helper for. There is no text in a request: no paths, commands, files or keys.
internal enum AdminWindowAction:ushort{Move=1,State=2,Topmost=3}
internal enum AdminWindowResult:uint{Ready=1,Done=2,Unknown=3,Stale=4,NotAllowed=5,TooFast=6,Failed=7,WrongCaller=8,NoAdministrator=9}
// Option: Move = 1 keep the size, 2 keep the place; State = 0 minimize, 1 maximize, 2 restore; Topmost = 1 on, 0 off.
// Created is the start time of the process that owned the window when MayBi decided to act: window numbers are used again.
internal readonly record struct AdminWindowRequest(AdminWindowAction Action,long Window,uint Pid,long Created,uint Option,int X=0,int Y=0,int Width=0,int Height=0);
// What the helper sees behind the number at the moment of the action.
internal readonly record struct AdminWindowTarget(bool TopLevel,bool Shown,bool Framed,uint Pid,long Created,bool SameSession,bool NeedsAdministrator,string Image,string Class);

internal static class AdminWindowProtocol
{
    internal const string HelperSwitch="--window-helper";
    internal const int RequestSize=48,ReplySize=4,MaximumPerSecond=1000;
    internal const int Largest=32767;
    private const uint Magic=0x4157424D;
    private const ushort Version=1;
    internal static string PipeName(string sid)=>"MayBi.AdminWindows."+sid;

    internal static byte[] Write(AdminWindowRequest value)
    {
        var data=new byte[RequestSize];var span=data.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(span,Magic);BinaryPrimitives.WriteUInt16LittleEndian(span[4..],Version);BinaryPrimitives.WriteUInt16LittleEndian(span[6..],(ushort)value.Action);
        BinaryPrimitives.WriteInt64LittleEndian(span[8..],value.Window);BinaryPrimitives.WriteUInt32LittleEndian(span[16..],value.Pid);BinaryPrimitives.WriteUInt32LittleEndian(span[20..],value.Option);
        BinaryPrimitives.WriteInt64LittleEndian(span[24..],value.Created);
        BinaryPrimitives.WriteInt32LittleEndian(span[32..],value.X);BinaryPrimitives.WriteInt32LittleEndian(span[36..],value.Y);
        BinaryPrimitives.WriteInt32LittleEndian(span[40..],value.Width);BinaryPrimitives.WriteInt32LittleEndian(span[44..],value.Height);
        return data;
    }

    // Anything that is not exactly one of the listed actions is null, also when an unused field is filled in.
    internal static AdminWindowRequest? Read(ReadOnlySpan<byte> data)
    {
        if(data.Length!=RequestSize||BinaryPrimitives.ReadUInt32LittleEndian(data)!=Magic||BinaryPrimitives.ReadUInt16LittleEndian(data[4..])!=Version)return null;
        var value=new AdminWindowRequest((AdminWindowAction)BinaryPrimitives.ReadUInt16LittleEndian(data[6..]),BinaryPrimitives.ReadInt64LittleEndian(data[8..]),
            BinaryPrimitives.ReadUInt32LittleEndian(data[16..]),BinaryPrimitives.ReadInt64LittleEndian(data[24..]),BinaryPrimitives.ReadUInt32LittleEndian(data[20..]),
            BinaryPrimitives.ReadInt32LittleEndian(data[32..]),BinaryPrimitives.ReadInt32LittleEndian(data[36..]),BinaryPrimitives.ReadInt32LittleEndian(data[40..]),BinaryPrimitives.ReadInt32LittleEndian(data[44..]));
        if(value.Window==0||value.Pid==0||value.Created<=0)return null;
        bool empty=value is {X:0,Y:0,Width:0,Height:0};
        return value.Action switch
        {
            AdminWindowAction.Move=>value.Option<=2&&Place(value.X)&&Place(value.Y)&&(value.Option==1?value is {Width:0,Height:0}:value.Width is >0 and <=Largest&&value.Height is >0 and <=Largest)&&(value.Option!=2||value is {X:0,Y:0})?value:null,
            AdminWindowAction.State=>value.Option<=2&&empty?value:null,
            AdminWindowAction.Topmost=>value.Option<=1&&empty?value:null,
            _=>null
        };
    }
    private static bool Place(int value)=>value is >=-Largest and <=Largest;

    internal static AdminWindowResult Decide(AdminWindowRequest request,AdminWindowTarget? found,uint ownPid,uint callerPid)
    {
        if(found is not {} target||target.Pid!=request.Pid||target.Created!=request.Created||target.Created<=0)return AdminWindowResult.Stale;
        if(target.Pid==ownPid||target.Pid==callerPid||!target.SameSession||!target.TopLevel||!target.Shown||!target.Framed||!target.NeedsAdministrator||target.Image.Length==0)return AdminWindowResult.NotAllowed;
        // Windows' own questions and the sign-in screen, wherever they are shown.
        if(Path.GetFileName(target.Image).ToLowerInvariant() is "consent.exe" or "logonui.exe" or "lockapp.exe" or "credentialuibroker.exe" or "winlogon.exe" or "csrss.exe" or "dwm.exe" or "maybi.networkcounters.exe")return AdminWindowResult.NotAllowed;
        return target.Class is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Windows.UI.Core.CoreWindow" or "#32768" or "#32769"?AdminWindowResult.NotAllowed:AdminWindowResult.Done;
    }
}

// Enough for a window that follows a 480 Hz screen, and a stop for a program that floods the helper.
internal sealed class AdminWindowRate
{
    private long second=long.MinValue;
    private int count;
    internal bool Take(long now)
    {
        long current=now/1000;if(current!=second){second=current;count=0;}
        return ++count<=AdminWindowProtocol.MaximumPerSecond;
    }
}

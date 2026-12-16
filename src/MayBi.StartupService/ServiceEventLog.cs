using Microsoft.Win32;
using System.Runtime.InteropServices;

internal enum EventKind : ushort { Error=1, Warning=2, Information=4 }

// Writes to the Application log under the MayBiStartup source, as ServiceBase.EventLog did.
// The source keeps the registration .NET made for earlier hosts; a new one uses the same
// message file, the .NET Framework's EventLogMessages.dll, which is part of Windows.
internal static class ServiceEventLog
{
    private const string Source=MayBiStartupService.ServiceName;
    private static readonly object Gate=new();
    private static IntPtr handle;

    internal static void Write(string message,EventKind kind,int eventId)
    {
        try
        {
            lock(Gate)
            {
                if(handle==IntPtr.Zero)
                {
                    EnsureSource();
                    handle=RegisterEventSource(null,Source);
                    if(handle==IntPtr.Zero)return;
                }
                IntPtr text=Marshal.StringToHGlobalUni(message.Length>31000?message[..31000]:message);
                try
                {
                    unsafe{IntPtr* strings=stackalloc IntPtr[1];strings[0]=text;ReportEvent(handle,(ushort)kind,0,(uint)eventId,IntPtr.Zero,1,0,strings,IntPtr.Zero);}
                }
                finally{Marshal.FreeHGlobal(text);}
            }
        }
        catch(Exception error) when(error is UnauthorizedAccessException or System.Security.SecurityException or IOException or OutOfMemoryException){}
    }

    private static void EnsureSource()
    {
        const string key=@"SYSTEM\CurrentControlSet\Services\EventLog\Application\"+Source;
        try
        {
            using(var existing=Registry.LocalMachine.OpenSubKey(key))if(existing!=null)return;
            string messages=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),@"Microsoft.NET\Framework64\v4.0.30319\EventLogMessages.dll");
            if(!File.Exists(messages))return;
            using var created=Registry.LocalMachine.CreateSubKey(key);
            created.SetValue("EventMessageFile",@"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\EventLogMessages.dll",RegistryValueKind.ExpandString);
        }
        catch(Exception error) when(error is UnauthorizedAccessException or System.Security.SecurityException or IOException){}
    }

    [DllImport("advapi32.dll",EntryPoint="RegisterEventSourceW",CharSet=CharSet.Unicode,SetLastError=true)] private static extern IntPtr RegisterEventSource(string? server,string source);
    [DllImport("advapi32.dll",EntryPoint="ReportEventW",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)]
    private static extern unsafe bool ReportEvent(IntPtr log,ushort type,ushort category,uint eventId,IntPtr userSid,ushort stringCount,uint dataSize,IntPtr* strings,IntPtr data);
}

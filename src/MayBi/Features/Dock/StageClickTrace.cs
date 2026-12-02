using System;
using System.Collections.Generic;
using System.IO;

namespace MayBi;

// Opt-in live input telemetry for troubleshooting only. No window names,
// paths, coordinates, content, or keystrokes. At most 160 short records per
// process, and no file I/O when disabled except the opt-in marker check.
internal static class StageClickTrace
{
    private static readonly bool EnabledByArgument=Array.Exists(Environment.GetCommandLineArgs(),arg=>arg=="--stage-click-trace");
    private static readonly string Marker=Path.Combine(Path.GetTempPath(),"MayBi-stage-click-trace.enable");
    private static readonly string FilePath=Path.Combine(Path.GetTempPath(),$"MayBi-stage-click-trace-{Environment.ProcessId}.log");
    private static readonly Queue<string> Records=new();
    private static readonly object Gate=new();
    private static string Id(DockWindowIdentity window)=>$"{window.Handle.ToInt64():X}/{window.Pid}";
    private static void Write(string record)
    {
        try
        {
            if(!EnabledByArgument&&!File.Exists(Marker))return;
            lock(Gate)
            {
                if(Records.Count>=160)Records.Dequeue();
                Records.Enqueue($"{DateTime.UtcNow:O} {record}");
                File.WriteAllLines(FilePath,Records);
            }
        }
        catch(IOException){}catch(UnauthorizedAccessException){}
    }
    internal static void Press(string status,IntPtr surface,DockWindowIdentity target,DockWindowIdentity foreground,DockWindowIdentity captured=default)
        =>Write($"{status} stage={surface.ToInt64():X} target={Id(target)} foreground={Id(foreground)} captured={Id(captured)}");
    internal static void Result(IntPtr surface,DockWindowIdentity target,DockWindowActionResult result,bool iconic,DockWindowIdentity foreground)
        =>Write($"result stage={surface.ToInt64():X} target={Id(target)} foreground={Id(foreground)} status={result.Status} iconic={iconic} minAccepted={result.MinimizeAccepted} restoreAccepted={result.RestoreAccepted} foregroundAccepted={result.ForegroundAccepted}");
}

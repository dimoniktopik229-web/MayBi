using System.Runtime.InteropServices;

// Loaded through DOTNET_STARTUP_HOOKS before Main, only in agents' test runs.
// A crash then ends with an exit code and a stack trace, never a Windows dialog.
internal static class StartupHook
{
    [DllImport("kernel32.dll")] private static extern uint GetErrorMode();
    [DllImport("kernel32.dll")] private static extern uint SetErrorMode(uint mode);
    // SEM_FAILCRITICALERRORS | SEM_NOGPFAULTERRORBOX | SEM_NOOPENFILEERRORBOX
    public static void Initialize() => SetErrorMode(GetErrorMode() | 0x8003);
}

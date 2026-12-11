using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace MayBi;

internal sealed class WindowsMediaDefaults : IDisposable
{
    private static readonly Guid RegistrationClass = new("591209c7-767b-42b2-9fba-44ee4615f2c7");
    private readonly IApplicationAssociationRegistration registration;

    private WindowsMediaDefaults(IApplicationAssociationRegistration registration) => this.registration = registration;

    internal static WindowsMediaDefaults? TryOpen()
    {
        try
        {
            var type = Type.GetTypeFromCLSID(RegistrationClass);
            return type == null ? null : new((IApplicationAssociationRegistration)Activator.CreateInstance(type)!);
        }
        catch (Exception error) when (error is COMException or InvalidCastException) { return null; }
    }

    internal string? Read(string extension)
    {
        int result = registration.QueryCurrentDefault(extension, AssociationType.FileExtension, AssociationLevel.Effective, out IntPtr association);
        try { return result == 0 ? Marshal.PtrToStringUni(association) : null; }
        finally { Marshal.FreeCoTaskMem(association); }
    }

    public void Dispose() => Marshal.ReleaseComObject(registration);

    internal static bool TryLaunch(string path, string? progId)
    {
        if (LocalMediaAssociation.ExternalProgId(progId) is not string external) return false;
        using var key = Registry.ClassesRoot.OpenSubKey(external + @"\shell");
        if (key == null) return false;
        var execute = new ShellExecuteInfo
        {
            Size = (uint)Marshal.SizeOf<ShellExecuteInfo>(),
            Mask = 0x00000001 | 0x00000100 | 0x00000400, // CLASSNAME | NOASYNC | FLAG_NO_UI
            File = path,
            Class = external,
            Show = 1
        };
        return ShellExecuteExW(ref execute);
    }

    internal static bool ShowOpenWith(string path)
    {
        var info = new OpenAsInfo { File = path, Flags = 0x00000004 }; // OAIF_EXEC
        return SHOpenWithDialog(IntPtr.Zero, ref info) >= 0;
    }

    internal static void NotifyRegistrationChanged() => SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);

    private enum AssociationType { FileExtension = 0 }
    private enum AssociationLevel { Effective = 1 }

    [ComImport, Guid("4e530b0a-e611-4c77-a3ac-9031d022281b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IApplicationAssociationRegistration
    {
        [PreserveSig]
        int QueryCurrentDefault([MarshalAs(UnmanagedType.LPWStr)] string association, AssociationType type,
            AssociationLevel level, out IntPtr progId);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellExecuteInfo
    {
        internal uint Size;
        internal uint Mask;
        internal IntPtr Window;
        internal string? Verb;
        internal string File;
        internal string? Parameters;
        internal string? Directory;
        internal int Show;
        internal IntPtr Instance;
        internal IntPtr ItemIdList;
        internal string Class;
        internal IntPtr ClassKey;
        internal uint HotKey;
        internal IntPtr IconOrMonitor;
        internal IntPtr Process;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OpenAsInfo
    {
        internal string File;
        internal string? Class;
        internal uint Flags;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShellExecuteExW(ref ShellExecuteInfo info);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHOpenWithDialog(IntPtr window, ref OpenAsInfo info);

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr first, IntPtr second);
}

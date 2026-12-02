using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace MayBi;

// Official Explorer desktop folder-view commands. The shared helper resolves
// SWC_DESKTOP through IShellWindows -> IShellBrowser -> IFolderView2; it never
// selects an arbitrary Explorer window or sends native context-menu messages.
internal static class DesktopContextMenuCommands
{
    private const uint NoIcons = 0x1000;
    private static readonly Guid StorageProperties = new("B725F130-47EF-101A-A5F1-02608C9EEBAC");

    internal static void SetIconSize(int size)
    {
        if (size is < 16 or > 256)
            throw new ArgumentOutOfRangeException(nameof(size), Localization.Text("Desktop icon size must be between 16 and 256 pixels."));
        WithView(folder =>
        {
            // Keep Explorer's current view mode, alignment flags and stored
            // positions. The command changes only its requested image size.
            Marshal.ThrowExceptionForHR(Method<GetViewModeAndIconSize>(folder, 36)(folder, out uint mode, out _));
            Marshal.ThrowExceptionForHR(Method<SetViewModeAndIconSize>(folder, 35)(folder, mode, size));
        });
    }

    internal static void SortBy(string property)
    {
        uint id = property switch
        {
            "Name" => 10,         // System.ItemNameDisplay
            "Size" => 12,         // System.Size
            "Type" => 4,          // System.ItemTypeText
            "DateModified" => 14, // System.DateModified
            _ => throw new ArgumentException(Localization.Text("Unknown desktop sort option."), nameof(property))
        };
        WithView(folder =>
        {
            // A predictable ascending command, rather than a toggle whose next
            // direction depends on Explorer's previous sort state.
            var sort = new SortColumn { Key = new PropertyKey { Format = StorageProperties, Id = id }, Direction = 1 };
            Marshal.ThrowExceptionForHR(Method<SetSortColumns>(folder, 27)(folder, ref sort, 1));
        });
    }

    internal static void ToggleIcons()
    {
        WithView(folder =>
        {
            Marshal.ThrowExceptionForHR(Method<GetFolderFlags>(folder, 25)(folder, out uint flags));
            Marshal.ThrowExceptionForHR(Method<SetFolderFlags>(folder, 24)(folder, NoIcons, (flags & NoIcons) == 0 ? NoIcons : 0));
        });
    }

    private static void WithView(Action<IntPtr> action)
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            throw new InvalidOperationException(Localization.Text("Desktop commands must run in the MayBi interface thread."));
        try
        {
            MayFinderDesktop.WithDesktopView((folder, _) =>
            {
                if (folder == IntPtr.Zero) throw new COMException("Desktop Shell view unavailable.");
                action(folder);
                return true;
            });
        }
        catch (Exception error) when (error is COMException or InvalidCastException or MissingMethodException or
            System.Reflection.TargetInvocationException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            throw new InvalidOperationException(Localization.Text("Windows Explorer could not run the desktop command. Open or restart Explorer and try again."), error);
        }
    }

    // Slots include IUnknown and the inherited IFolderView methods. Their order
    // and the 24-byte SORTCOLUMN layout follow the Windows SDK ShObjIdl_core.h.
    // https://learn.microsoft.com/windows/win32/api/shobjidl_core/nn-shobjidl_core-ifolderview2
    private static T Method<T>(IntPtr instance, int slot) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance), slot * IntPtr.Size));

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey { internal Guid Format; internal uint Id; }
    [StructLayout(LayoutKind.Sequential)]
    private struct SortColumn { internal PropertyKey Key; internal int Direction; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetViewModeAndIconSize(IntPtr self, out uint mode, out int size);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int SetViewModeAndIconSize(IntPtr self, uint mode, int size);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int SetSortColumns(IntPtr self, ref SortColumn columns, int count);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetFolderFlags(IntPtr self, out uint flags);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int SetFolderFlags(IntPtr self, uint mask, uint flags);
}

using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace MayBi;

// What MayBi last asked of the Windows taskbar, and how it stood before.
public sealed class TaskbarAlignState
{
    public string Asked { get; set; } = "Keep";
    public int? Before { get; set; }
}

// Where Windows keeps its Start button, left or in the middle. Windows itself moves the taskbar; "Keep" gives back what the person had.
internal static class TaskbarAlign
{
    internal static readonly string[] Choices = ["Keep", "Left", "Middle"];
    private const string Document = "taskbar-align", Path = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", Name = "TaskbarAl";

    internal static void Sync(Store store, string wanted) => Sync(store, wanted, Read, Write);

    // Only a new choice is written, so a later change in the settings of Windows stays.
    internal static void Sync(Store store, string wanted, Func<int?> read, Action<int?> write)
    {
        var state = store.Load<TaskbarAlignState>(Document);
        if (state.Asked == wanted) return;
        int? now = read(), before = state.Asked == "Keep" ? now : state.Before;
        bool ours = state.Asked == "Keep" || now == Value(state.Asked);
        store.Save(Document, new TaskbarAlignState { Asked = wanted, Before = wanted == "Keep" ? null : before });
        if (wanted != "Keep") write(Value(wanted)); else if (ours) write(before);
    }

    private static int Value(string choice) => choice == "Left" ? 0 : 1;

    private static int? Read()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Path);
        return key?.GetValue(Name) as int?;
    }

    private static void Write(int? value)
    {
        using (var key = Registry.CurrentUser.CreateSubKey(Path))
            if (value is { } place) key.SetValue(Name, place, RegistryValueKind.DWord); else key.DeleteValue(Name, false);
        SendNotifyMessage(new IntPtr(0xffff), 0x001A, IntPtr.Zero, "TraySettings");
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendNotifyMessageW")]
    private static extern bool SendNotifyMessage(IntPtr window, uint message, IntPtr wparam, string lparam);
}

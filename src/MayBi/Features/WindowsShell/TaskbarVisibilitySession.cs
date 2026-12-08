using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

internal readonly record struct ShellProcessIdentity(uint ProcessId,long StartedTicks);
internal readonly record struct TaskbarWindow(IntPtr Handle,ShellProcessIdentity Owner,bool Visible,string ClassName="Shell_TrayWnd");

internal interface ITaskbarLease
{
    TaskbarWindow[] Load();
    void Save(TaskbarWindow[] windows);
}

// Kept separate from native windows so all ownership and restoration checks can
// be exercised with synthetic windows. The backend accepts only Explorer taskbars.
internal interface ITaskbarWindows
{
    TaskbarWindow[] Capture();
    bool IsCurrent(TaskbarWindow window);
    bool SetVisible(TaskbarWindow window,bool visible);
}

internal sealed class TaskbarVisibilitySession
{
    private readonly ITaskbarWindows windows;
    private readonly ITaskbarLease? lease;
    private readonly Dictionary<IntPtr,TaskbarWindow> owned=new();
    private ShellProcessIdentity? explorer;
    internal bool Hidden {get;private set;}
    internal int OwnedCount=>owned.Count;
    internal string Status {get;private set;}="Windows taskbars are visible";

    internal TaskbarVisibilitySession(ITaskbarWindows windows,ITaskbarLease? lease=null)
    {
        this.windows=windows;this.lease=lease;
        foreach(var window in lease?.Load()??[])owned[window.Handle]=window;
    }

    internal void SetHidden(bool hidden,bool recoveryRegistered)
    {
        if(!hidden || !recoveryRegistered)
        {
            Restore();
            if(hidden && !recoveryRegistered)Status="Taskbar shortcut unavailable. Choose another combination before hiding Windows taskbars.";
            return;
        }
        explorer=null;Hidden=true;Refresh();
    }

    internal void Refresh()
    {
        if(!Hidden){if(owned.Count>0)Restore();return;}
        var current=windows.Capture();
        if(explorer is {} previous && current.Any(w=>w.Owner!=previous))
        {ShellChanged();return;}
        if(current.Length>0)explorer??=current[0].Owner;
        foreach(var stale in owned.Values.Where(w=>!windows.IsCurrent(w)).ToArray())owned.Remove(stale.Handle);
        foreach(var window in current)
        {
            if(!window.Visible)continue;
            // Record before the native call: even a partial failure must be
            // reversible. Never claim windows already hidden by somebody else.
            bool newOwnership=!owned.TryGetValue(window.Handle,out var previousWindow) || previousWindow.Owner!=window.Owner || previousWindow.ClassName!=window.ClassName;
            owned[window.Handle]=window;
            if(newOwnership)lease?.Save(owned.Values.ToArray()); // Durable before changing the user's shell.
            if(!windows.SetVisible(window,false))
            {if(Restore())Status="Windows taskbars could not be hidden safely. They have been restored.";return;}
        }
        Status=current.Length==0?"Waiting for Windows taskbars":"Windows taskbars are hidden";
    }

    internal bool Restore()
    {
        Hidden=false;explorer=null;
        bool hadOwnership=owned.Count>0;
        foreach(var window in owned.Values.ToArray())
        {
            // HWND and PID reuse cannot make restoration show an unrelated app.
            if(!windows.IsCurrent(window) || windows.SetVisible(window,true))owned.Remove(window.Handle);
        }
        Status=owned.Count==0?"Windows taskbars are visible":"Windows taskbar restoration is pending";
        if(hadOwnership)lease?.Save(owned.Values.ToArray());
        return owned.Count==0;
    }

    // TaskbarCreated is also broadcast by MayBi's tray observer so apps
    // re-announce their icons. Only a replaced Explorer taskbar is a real
    // shell change; otherwise keep the user's hidden taskbars hidden.
    internal void ShellAnnounced()
    {
        if(Hidden&&owned.Values.All(windows.IsCurrent)){Refresh();return;}
        ShellChanged();
    }

    internal void ShellChanged()
    {
        Restore();
        if(owned.Count==0)Status="Windows shell changed. Taskbars restored; use the shortcut to hide them again.";
    }
}

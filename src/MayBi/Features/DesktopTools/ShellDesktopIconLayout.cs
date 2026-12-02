using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;

namespace MayBi;

internal sealed class ShellDesktopIconLayout:IDesktopIconLayoutBackend
{
    private const uint AllViewItems=2,AutoArrange=1,NoIcons=0x1000,PositionItem=0x80;
    private const uint DesktopAbsoluteParsing=0x80028000;
    private static readonly Guid ShellFolder=new("000214E6-0000-0000-C000-000000000046");
    private static readonly Guid ShellItem=new("43826D1E-E718-42EE-BC55-A1E261C37BFE");

    public DesktopIconView Read()=>MayFinderDesktop.WithDesktopView((folder,view)=>
    {using var current=new Inventory(folder,view);return current.View;});

    public DesktopIconApplyResult Apply(DesktopIconPlan plan)=>MayFinderDesktop.WithDesktopView<DesktopIconApplyResult>((folder,view)=>
    {
        using var current=new Inventory(folder,view);
        if(!DesktopIconLayoutPolicy.SameView(current.View,plan.Current)||!plan.CanApply)return new(true,0,0,0);
        var moves=plan.Rows.Where(row=>row.Status==DesktopIconPlanStatus.Move).ToArray();
        var pidls=new IntPtr[moves.Length];var points=new Native.Point[moves.Length];
        for(int i=0;i<moves.Length;i++)
        {
            var move=moves[i];pidls[i]=current.PidlFor(move.Saved.Key);
            var point=new Native.Point{X=(int)move.Target.X,Y=(int)move.Target.Y};
            if(!ScreenToClient(current.Window,ref point))throw new InvalidOperationException("Desktop coordinate conversion failed.");
            points[i]=point;
        }
        // Flag only positions items. It does not add selection, focus or an invocation.
        int hr=Method<PositionItems>(folder,16)(folder,(uint)moves.Length,pidls,points,PositionItem);
        using var after=new Inventory(folder,view);
        var positions=after.View.Icons.ToLookup(icon=>icon.Key,StringComparer.OrdinalIgnoreCase);
        var moved=moves.Select(move=>move.Saved.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int confirmed=moves.Count(move=>positions[move.Saved.Key].Any(icon=>DesktopIconLayoutPolicy.Near(icon.Position,move.Target,2)));
        int otherMoved=current.View.Icons.Count(icon=>!moved.Contains(icon.Key)&&!positions[icon.Key].Any(next=>DesktopIconLayoutPolicy.Near(next.Position,icon.Position,2)));
        if(hr<0&&confirmed==0&&otherMoved==0)Marshal.ThrowExceptionForHR(hr);
        return new(false,moves.Length,confirmed,otherMoved);
    });

    private sealed class Inventory:IDisposable
    {
        private readonly List<(IntPtr Pidl,DesktopIconItem Icon)> items=[];
        internal IntPtr Window {get;}
        internal DesktopIconView View {get;}
        internal Inventory(IntPtr folderView,IntPtr shellView)
        {
            IntPtr folder=IntPtr.Zero;
            try
            {
                Marshal.ThrowExceptionForHR(Method<GetWindow>(shellView,3)(shellView,out var hwnd));Window=hwnd;
                if(hwnd==IntPtr.Zero)throw new InvalidOperationException("Desktop view window is unavailable.");
                Marshal.ThrowExceptionForHR(Method<GetFlags>(folderView,25)(folderView,out uint flags));
                var displays=WorkspaceService.Screens().ToArray();
                if((flags&NoIcons)!=0){View=new(displays,[],(flags&AutoArrange)!=0,false,new Size(64,64));return;}
                Marshal.ThrowExceptionForHR(Method<ItemCount>(folderView,7)(folderView,AllViewItems,out int count));
                if(count<0||count>DesktopIconLayoutPolicy.MaxIcons)throw new InvalidOperationException("Desktop icon count is outside the supported range.");
                var spacing=Method<GetSpacing>(folderView,12)(folderView,out var distance)>=0&&distance.X>0&&distance.Y>0?new Size(distance.X,distance.Y):new Size(64,64);
                Marshal.ThrowExceptionForHR(Method<GetFolder>(folderView,5)(folderView,in ShellFolder,out folder));
                var getItem=Method<GetItem>(folderView,6);var getPosition=Method<GetPosition>(folderView,11);
                for(int index=0;index<count;index++)
                {
                    IntPtr pidl=IntPtr.Zero,nativeItem=IntPtr.Zero;
                    try
                    {
                        Marshal.ThrowExceptionForHR(getItem(folderView,index,out pidl));
                        Marshal.ThrowExceptionForHR(getPosition(folderView,pidl,out var point));
                        if(!ClientToScreen(hwnd,ref point))throw new InvalidOperationException("Desktop coordinate conversion failed.");
                        Marshal.ThrowExceptionForHR(SHCreateItemWithParent(IntPtr.Zero,folder,pidl,in ShellItem,out nativeItem));
                        string key=DisplayName(nativeItem,DesktopAbsoluteParsing),name=DisplayName(nativeItem,0);
                        if(key.Length is 0 or >4096||name.Length>512)throw new InvalidOperationException("A desktop icon has no supported Shell name.");
                        items.Add((pidl,new DesktopIconItem(key,name,new(point.X,point.Y))));
                        pidl=IntPtr.Zero;
                    }
                    finally{if(nativeItem!=IntPtr.Zero)Marshal.Release(nativeItem);if(pidl!=IntPtr.Zero)Marshal.FreeCoTaskMem(pidl);}
                }
                View=new(displays,items.Select(item=>item.Icon).ToArray(),(flags&AutoArrange)!=0,true,spacing);
            }
            catch{Dispose();throw;}
            finally{if(folder!=IntPtr.Zero)Marshal.Release(folder);}
        }
        internal IntPtr PidlFor(string key)=>items.Single(item=>item.Icon.Key.Equals(key,StringComparison.OrdinalIgnoreCase)).Pidl;
        public void Dispose(){foreach(var item in items)Marshal.FreeCoTaskMem(item.Pidl);items.Clear();}
    }

    private static string DisplayName(IntPtr item,uint kind)
    {
        Marshal.ThrowExceptionForHR(Method<GetDisplayName>(item,5)(item,kind,out var name));
        try{return Marshal.PtrToStringUni(name)??"";}
        finally{if(name!=IntPtr.Zero)Marshal.FreeCoTaskMem(name);}
    }
    private static T Method<T>(IntPtr instance,int slot) where T:Delegate
        =>Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance),slot*IntPtr.Size));

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int GetWindow(IntPtr self,out IntPtr window);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int GetFlags(IntPtr self,out uint flags);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int GetFolder(IntPtr self,in Guid id,out IntPtr folder);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int ItemCount(IntPtr self,uint selection,out int count);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int GetItem(IntPtr self,int index,out IntPtr pidl);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int GetPosition(IntPtr self,IntPtr pidl,out Native.Point position);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int GetSpacing(IntPtr self,out Native.Point spacing);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int GetDisplayName(IntPtr self,uint kind,out IntPtr name);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int PositionItems(IntPtr self,uint count,[In,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=1)]IntPtr[] pidls,[In,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=1)]Native.Point[] points,uint flags);
    [DllImport("shell32.dll",ExactSpelling=true)]private static extern int SHCreateItemWithParent(IntPtr parent,IntPtr folder,IntPtr child,in Guid id,out IntPtr item);
    [DllImport("user32.dll")]private static extern bool ClientToScreen(IntPtr window,ref Native.Point point);
    [DllImport("user32.dll")]private static extern bool ScreenToClient(IntPtr window,ref Native.Point point);
}

// Design/diagnostics use a separate adapter, never a partially disabled Shell backend.
internal sealed class SyntheticDesktopIconLayout:IDesktopIconLayoutBackend
{
    internal DesktopIconView Current {get;set;}=new([new("fixture","Synthetic display",new(0,0,1440,860),new(0,0,1440,900),1,true)],
        [new("fixture:plan","План",new(40,40)),new("fixture:docs","Материалы",new(40,148))],false,true,new Size(78,96));
    public DesktopIconView Read()=>Current;
    public DesktopIconApplyResult Apply(DesktopIconPlan plan)
    {
        if(!DesktopIconLayoutPolicy.SameView(plan.Current,Current))return new(true,0,0,0);
        var moves=plan.Rows.Where(row=>row.Status==DesktopIconPlanStatus.Move).ToDictionary(row=>row.Saved.Key,StringComparer.OrdinalIgnoreCase);
        Current=Current with{Icons=Current.Icons.Select(icon=>moves.TryGetValue(icon.Key,out var move)?icon with{Position=move.Target}:icon).ToArray()};
        return new(false,moves.Count,moves.Count,0);
    }
}

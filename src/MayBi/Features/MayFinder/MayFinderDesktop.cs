using System;
using System.Runtime.InteropServices;

namespace MayBi;

internal sealed record MayFinderDesktopState(bool Available,bool IconsVisible,string Status);
internal sealed class MayFinderDesktop
{
    internal interface IApi { bool IconsVisible(); void ShowIcons(bool visible); }
    private readonly bool diagnostics;
    private readonly IApi api;
    internal static T WithDesktopView<T>(Func<IntPtr,IntPtr,T> action)=>ShellApi.WithView(action);
    internal int NativeWriteCount {get;private set;}
    internal MayFinderDesktop(bool diagnostics,IApi? api=null){this.diagnostics=diagnostics;this.api=api??new ShellApi();}
    internal MayFinderDesktopState Read()
    {
        if(diagnostics)return new(true,true,"Значки рабочего стола видимы · пример");
        try{bool visible=api.IconsVisible();return new(true,visible,visible?"Значки рабочего стола видимы":"Значки рабочего стола скрыты");}
        catch(Exception ex) when(ex is COMException or InvalidCastException or MissingMethodException or System.Reflection.TargetInvocationException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {return new(false,false,"Не удалось получить рабочий стол Windows. Откройте панель заново.");}
    }
    internal MayFinderDesktopState ShowIcons(bool visible)
    {
        if(diagnostics)return new(true,true,"Диагностика: изменение рабочего стола отключено");
        try{NativeWriteCount++;api.ShowIcons(visible);var actual=Read();return actual.Available&&actual.IconsVisible==visible?actual:actual with{Status="Windows не изменила видимость значков. Откройте панель заново."};}
        catch(Exception ex) when(ex is COMException or InvalidCastException or MissingMethodException or System.Reflection.TargetInvocationException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {return new(false,false,"Windows не изменила видимость значков. Откройте панель заново.");}
    }
    // Use the live Shell folder view. FWF_NOICONS leaves Explorer's desktop
    // list, mouse handling and stored icon positions intact; never hide its HWND.
    // https://learn.microsoft.com/windows/win32/api/shobjidl_core/nf-shobjidl_core-ifolderview2-setcurrentfolderflags
    private sealed class ShellApi:IApi
    {
        private const uint NoIcons=0x1000;
        public bool IconsVisible()=>WithView(view=>{Marshal.ThrowExceptionForHR(Method<GetFlags>(view,25)(view,out uint flags));return (flags&NoIcons)==0;});
        public void ShowIcons(bool visible)=>WithView(view=>{Marshal.ThrowExceptionForHR(Method<SetFlags>(view,24)(view,NoIcons,visible?0:NoIcons));return true;});
        private static T WithView<T>(Func<IntPtr,T> action)=>WithView((folder,_)=>action(folder));
        internal static T WithView<T>(Func<IntPtr,IntPtr,T> action)
        {
            object? shell=null,desktop=null;IntPtr browser=IntPtr.Zero,view=IntPtr.Zero,folder=IntPtr.Zero;
            try
            {
                shell=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"),throwOnError:true)!)!;
                object location=0,root=0;desktop=((dynamic)shell).FindWindowSW(ref location,ref root,8,out int _,1);
                if(desktop==null)throw new COMException("Desktop Shell view unavailable.");
                Guid service=new("4C96BE40-915C-11CF-99D3-00AA004AE837"),browserId=new("000214E2-0000-0000-C000-000000000046"),folderId=new("1AF3A467-214F-4298-908E-06B03E0B39F9");
                Marshal.ThrowExceptionForHR(((IServiceProvider)desktop).QueryService(ref service,ref browserId,out browser));
                // IShellBrowser::QueryActiveShellView is slot 15, including IUnknown/IOleWindow.
                Marshal.ThrowExceptionForHR(Method<GetView>(browser,15)(browser,out view));
                Marshal.ThrowExceptionForHR(Marshal.QueryInterface(view,in folderId,out folder));return action(folder,view);
            }
            finally{if(folder!=IntPtr.Zero)Marshal.Release(folder);if(view!=IntPtr.Zero)Marshal.Release(view);if(browser!=IntPtr.Zero)Marshal.Release(browser);if(desktop!=null&&Marshal.IsComObject(desktop))Marshal.ReleaseComObject(desktop);if(shell!=null&&Marshal.IsComObject(shell))Marshal.ReleaseComObject(shell);}
        }
        private static T Method<T>(IntPtr instance,int slot) where T:Delegate=>Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance),slot*IntPtr.Size));
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int GetView(IntPtr self,out IntPtr view);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int GetFlags(IntPtr self,out uint flags);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int SetFlags(IntPtr self,uint mask,uint flags);
        [ComImport,Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IServiceProvider {[PreserveSig]int QueryService(ref Guid service,ref Guid id,out IntPtr result);}
    }
}

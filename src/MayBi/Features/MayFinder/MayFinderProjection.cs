using System;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;
internal enum MayFinderProjectionMode:uint { Internal=1,Clone=2,Extend=4,External=8 }

// Public CCD API, with an exact snapshot of every active path and mode for
// rollback. The target-mode union is preserved verbatim, never reconstructed.
// https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setdisplayconfig
internal sealed class MayFinderProjection:IDisposable
{
    internal const uint Apply=0x80,Validate=0x40,Supplied=0x20,Save=0x200;
    internal sealed record Configuration(Path[] Paths,Mode[] Modes);
    internal interface IApi
    {
        Configuration Read();
        int Topology(MayFinderProjectionMode mode,uint flags);
        int Configure(Configuration configuration,uint flags);
    }
    private readonly bool diagnostics;
    private readonly IApi api;
    private readonly TimeSpan delay;
    private readonly object gate=new();
    private Configuration? original,pending;
    private CancellationTokenSource? rollback;
    internal bool PreviewActive {get{lock(gate)return original!=null;}}
    internal bool CanConfirm {get{lock(gate)return pending!=null;}}
    internal int NativeWriteCount {get;private set;}
    internal string LastRestoreStatus {get;private set;}="Исходная проекция восстановлена";
    internal MayFinderProjection(bool diagnostics,IApi? api=null,TimeSpan? delay=null)
    {this.diagnostics=diagnostics;this.api=api??new NativeApi();this.delay=delay??TimeSpan.FromSeconds(15);}
    internal string Status()
    {
        if(diagnostics)return "Расширение · 2 активных экрана · пример";
        try
        {
            var current=api.Read();var sources=current.Paths.Select(p=>(p.Source.Adapter.Low,p.Source.Adapter.High,p.Source.Id)).Distinct().Count();
            return (current.Paths.Length>1?(sources==1?"Дублирование":"Расширение"):"Один активный экран")+" · экранов: "+current.Paths.Length;
        }
        catch(Exception ex)when(ex is Win32Exception or InvalidOperationException){return "Проекция недоступна: "+ex.Message;}
    }
    internal string Preview(MayFinderProjectionMode mode,Action restored)
    {
        if(diagnostics)return "Диагностика: изменение проекции отключено";
        if(!Enum.IsDefined(mode))return "Неизвестный режим проекции";
        lock(gate)
        {
            RevertCore();if(original!=null)return LastRestoreStatus;
            try
            {
                var before=api.Read();if(before.Paths.Length==0 || before.Modes.Length==0)return "Не удалось сохранить исходную проекцию";
                int test=api.Topology(mode,Validate);if(test!=0)return "Режим проекции недоступен · код "+test;
                original=before;NativeWriteCount++;int result=api.Topology(mode,Apply);
                if(result!=0){RevertCore();return "Windows не применила проекцию · код "+result;}
                pending=api.Read();rollback=new();_ = RollbackAfter(rollback.Token,restored);
                return "Сохранить проекцию? Через 15 секунд вернётся прежняя.";
            }
            catch(Exception ex)when(ex is Win32Exception or InvalidOperationException)
            {RevertCore();return "Не удалось изменить проекцию: "+ex.Message;}
        }
    }
    private async Task RollbackAfter(CancellationToken token,Action restored)
    {
        try
        {
            await Task.Delay(delay,token);
            lock(gate){if(token.IsCancellationRequested)return;RevertCore();}
            restored();
        }
        catch(OperationCanceledException){}
    }
    internal string Confirm()
    {
        if(diagnostics)return "Диагностика: сохранение проекции отключено";
        lock(gate)
        {
            if(pending==null)return "Нет проекции для сохранения";
            try
            {
                var current=api.Read();
                if(!SameConfiguration(current,pending))return "Состав экранов изменился. Верните прежнюю проекцию и повторите проверку.";
                NativeWriteCount++;int result=api.Configure(pending,Apply|Supplied|Save);
                if(result!=0)return "Не удалось сохранить проекцию · код "+result+". Откат остаётся включён.";
                Clear();return "Проекция сохранена";
            }
            catch(Exception ex)when(ex is Win32Exception or InvalidOperationException){return "Не удалось сохранить проекцию: "+ex.Message;}
        }
    }
    internal static bool SameConfiguration(Configuration left,Configuration right)=>left.Paths.SequenceEqual(right.Paths)&&left.Modes.SequenceEqual(right.Modes);
    internal void Revert(){lock(gate)RevertCore();}
    private void RevertCore()
    {
        rollback?.Cancel();rollback?.Dispose();rollback=null;
        if(original==null)return;
        try
        {
            NativeWriteCount++;int result=api.Configure(original,Apply|Supplied);
            LastRestoreStatus=result==0?"Исходная проекция восстановлена":"Не удалось восстановить проекцию · код "+result+". Повторите откат.";
            if(result==0)original=pending=null;
        }
        catch(Exception ex)when(ex is Win32Exception or InvalidOperationException){LastRestoreStatus="Не удалось восстановить проекцию: "+ex.Message;}
    }
    private void Clear(){rollback?.Cancel();rollback?.Dispose();rollback=null;original=pending=null;}
    public void Dispose()=>Revert();

    [StructLayout(LayoutKind.Sequential)]internal struct Luid{internal uint Low;internal int High;}
    [StructLayout(LayoutKind.Sequential)]internal struct Source{internal Luid Adapter;internal uint Id,ModeIndex,Status;}
    [StructLayout(LayoutKind.Sequential)]internal struct Target{internal Luid Adapter;internal uint Id,ModeIndex,Technology,Rotation,Scaling,Numerator,Denominator,Scanline;internal int Available;internal uint Status;}
    [StructLayout(LayoutKind.Sequential)]internal struct Path{internal Source Source;internal Target Target;internal uint Flags;}
    // DISPLAYCONFIG_MODE_INFO: 16-byte header plus the 48-byte native union.
    // ulong fields retain all target/source/desktop-image bytes and native alignment.
    [StructLayout(LayoutKind.Explicit,Size=64)]internal struct Mode
    {
        [FieldOffset(0)]internal uint Type;[FieldOffset(4)]internal uint Id;[FieldOffset(8)]internal Luid Adapter;
        [FieldOffset(16)]internal ulong Data0;[FieldOffset(24)]internal ulong Data1;[FieldOffset(32)]internal ulong Data2;
        [FieldOffset(40)]internal ulong Data3;[FieldOffset(48)]internal ulong Data4;[FieldOffset(56)]internal ulong Data5;
    }
    internal static bool InteropLayoutValid()=>Marshal.SizeOf<Path>()==72&&Marshal.SizeOf<Mode>()==64&&Marshal.OffsetOf<Mode>(nameof(Mode.Data0)).ToInt32()==16&&Marshal.OffsetOf<Path>(nameof(Path.Target)).ToInt32()==20;
    private sealed class NativeApi:IApi
    {
        public Configuration Read()
        {
            for(int attempt=0;attempt<3;attempt++)
            {
                int result=GetDisplayConfigBufferSizes(2,out uint pathsCount,out uint modesCount);if(result!=0)throw new Win32Exception(result);
                if(pathsCount>4096||modesCount>16384)throw new InvalidOperationException("Windows вернула слишком много экранов.");
                var paths=new Path[pathsCount];var modes=new Mode[modesCount];
                result=QueryDisplayConfig(2,ref pathsCount,paths,ref modesCount,modes,IntPtr.Zero);
                if(result==122)continue;if(result!=0)throw new Win32Exception(result);
                Array.Resize(ref paths,(int)pathsCount);Array.Resize(ref modes,(int)modesCount);return new(paths,modes);
            }
            throw new InvalidOperationException("Состав экранов меняется. Повторите обновление.");
        }
        public int Topology(MayFinderProjectionMode mode,uint flags)=>SetDisplayConfig(0,null,0,null,flags|(uint)mode);
        public int Configure(Configuration configuration,uint flags)=>SetDisplayConfig((uint)configuration.Paths.Length,configuration.Paths,(uint)configuration.Modes.Length,configuration.Modes,flags);
    }
    [DllImport("user32.dll")]private static extern int GetDisplayConfigBufferSizes(uint flags,out uint paths,out uint modes);
    [DllImport("user32.dll")]private static extern int QueryDisplayConfig(uint flags,ref uint pathsCount,[Out]Path[] paths,ref uint modesCount,[Out]Mode[] modes,IntPtr topology);
    [DllImport("user32.dll")]private static extern int SetDisplayConfig(uint pathsCount,[In]Path[]? paths,uint modesCount,[In]Mode[]? modes,uint flags);
}

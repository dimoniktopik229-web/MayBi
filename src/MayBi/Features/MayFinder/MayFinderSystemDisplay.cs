using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;
internal sealed record MayFinderDisplayMode(string Device,int Width,int Height,int Hertz,MayFinderDisplay.NativeMode Native)
{
    public override string ToString()=>$"{Width} × {Height} · {Hertz} Гц";
}
internal sealed record MayFinderDisplayMonitor(string Device,string Name,bool Primary,int X,int Y,int Width,int Height,double Scale)
{
    public override string ToString()=>Name+(Primary?" · основной":"");
}
internal enum MayFinderDisplaySide { Right,Left,Above,Below }

// Changes are temporary until explicitly confirmed. Leaving the panel or the
// confirmation timeout restores the original DEVMODE; only Confirm persists it.
internal sealed partial class MayFinderDisplay : IDisposable
{
    internal interface IModeApi
    {
        NativeMode? Read(string device);
        IEnumerable<NativeMode> Enumerate(string device);
        int Change(string device,NativeMode mode,int flags);
        // Null leaves the screen list and the colour state to Windows.
        MayFinderDisplayMonitor[]? Screens()=>null;
        MayFinderColorState? Color(string device)=>null;
        string? SetColor(string device,bool enabled)=>null;
    }
    private sealed class ModeApi : IModeApi
    {
        public NativeMode? Read(string device){var mode=NewMode();return EnumDisplaySettings(device,-1,ref mode)?mode:null;}
        public IEnumerable<NativeMode> Enumerate(string device)
        {for(int i=0;i<2048;i++){var mode=NewMode();if(!EnumDisplaySettings(device,i,ref mode))yield break;yield return mode;}}
        public int Change(string device,NativeMode mode,int flags)=>ChangeDisplaySettingsEx(device,ref mode,IntPtr.Zero,flags,IntPtr.Zero);
    }
    private const int PositionField=0x20,OrientationField=0x80,WidthField=0x80000,HeightField=0x100000,FrequencyField=0x400000;
    private readonly bool diagnostics;
    private readonly IModeApi api;
    internal int NativeWriteCount {get;private set;}
    internal bool PreviewActive=>original.HasValue;
    internal string LastRestoreStatus {get;private set;}="Исходный режим восстановлен";
    private CancellationTokenSource? rollback;
    private (string Device,NativeMode Mode)? original,pending;
    internal MayFinderDisplay(bool diagnostics,IModeApi? api=null){this.diagnostics=diagnostics;this.api=api??new ModeApi();}
    internal string[] Monitors()=>Snapshot().Select(s=>s.Device).ToArray();
    internal MayFinderDisplayMonitor[] Snapshot()
    {
        if(diagnostics)return [new("fixture-display-1","Экран 1",true,0,0,2560,1440,125),new("fixture-display-2","Экран 2",false,2560,0,1920,1080,100)];
        if(api.Screens() is {} screens)return screens;
        return System.Windows.Forms.Screen.AllScreens.Select((screen,index)=>
        {
            var mode=api.Read(screen.DeviceName);var bounds=screen.Bounds;
            return new MayFinderDisplayMonitor(screen.DeviceName,"Экран "+(index+1),screen.Primary,mode?.PositionX??bounds.X,mode?.PositionY??bounds.Y,mode?.PelsWidth??bounds.Width,mode?.PelsHeight??bounds.Height,Native.Scale(screen)*100);
        }).ToArray();
    }
    internal MayFinderDisplayMode[] Modes(string device)
    {
        if(diagnostics)return [FixtureMode(device,2560,1440,144),FixtureMode(device,1920,1080,60)];
        return api.Enumerate(device).Where(m=>m.BitsPerPel>=24 && m.PelsWidth>0 && m.PelsHeight>0 && m.DisplayFrequency>1)
            .Select(m=>new MayFinderDisplayMode(device,m.PelsWidth,m.PelsHeight,m.DisplayFrequency,m))
            .DistinctBy(m=>(m.Width,m.Height,m.Hertz)).OrderByDescending(m=>(long)m.Width*m.Height).ThenByDescending(m=>m.Hertz).ToArray();
    }
    internal MayFinderDisplayMode? CurrentMode(string device)
    {
        if(diagnostics)return device.EndsWith("2",StringComparison.Ordinal)?FixtureMode(device,1920,1080,60):FixtureMode(device,2560,1440,144);
        return api.Read(device) is {} mode?new(device,mode.PelsWidth,mode.PelsHeight,mode.DisplayFrequency,mode):null;
    }
    internal string Current(string device)=>CurrentMode(device)?.ToString()??"Режим недоступен";
    internal static MayFinderDisplayMode Oriented(MayFinderDisplayMode mode,int orientation)
    {
        if(orientation is <0 or >3)throw new ArgumentOutOfRangeException(nameof(orientation));
        var next=mode.Native;
        if((next.DisplayOrientation&1)!=(orientation&1))(next.PelsWidth,next.PelsHeight)=(next.PelsHeight,next.PelsWidth);
        next.DisplayOrientation=orientation;next.Fields|=OrientationField|WidthField|HeightField|FrequencyField;
        // Enumerated DEVMODE may contain a position; selecting a mode must not
        // accidentally move a monitor using that stale position.
        next.Fields&=~PositionField;
        return new(mode.Device,next.PelsWidth,next.PelsHeight,mode.Hertz,next);
    }
    internal static (int X,int Y) AdjacentPosition(MayFinderDisplayMonitor moving,MayFinderDisplayMonitor anchor,MayFinderDisplaySide side)=>side switch
    {
        MayFinderDisplaySide.Right=>(checked(anchor.X+anchor.Width),anchor.Y),
        MayFinderDisplaySide.Left=>(checked(anchor.X-moving.Width),anchor.Y),
        MayFinderDisplaySide.Above=>(anchor.X,checked(anchor.Y-moving.Height)),
        MayFinderDisplaySide.Below=>(anchor.X,checked(anchor.Y+anchor.Height)),
        _=>throw new ArgumentOutOfRangeException(nameof(side))
    };
    internal static bool Overlaps(int x,int y,MayFinderDisplayMonitor moving,MayFinderDisplayMonitor other)=>
        (long)x<((long)other.X+other.Width) && (long)x+moving.Width>other.X && (long)y<((long)other.Y+other.Height) && (long)y+moving.Height>other.Y;
    internal Task<string> PreviewPlacement(MayFinderDisplayMonitor moving,MayFinderDisplayMonitor anchor,MayFinderDisplaySide side,Action restored)
    {
        if(diagnostics)return Task.FromResult("Диагностика: изменение расположения отключено");
        if(moving.Primary)return Task.FromResult("Основной экран остаётся точкой отсчёта. Выберите другой экран для перемещения.");
        if(moving.Device==anchor.Device)return Task.FromResult("Выберите другой опорный экран.");
        Revert();if(PreviewActive)return Task.FromResult(LastRestoreStatus);
        var screens=Snapshot();var actualMoving=screens.FirstOrDefault(s=>s.Device==moving.Device);var actualAnchor=screens.FirstOrDefault(s=>s.Device==anchor.Device);
        if(actualMoving==null || actualAnchor==null)return Task.FromResult("Состав экранов изменился. Обновите список экранов.");
        var point=AdjacentPosition(actualMoving,actualAnchor,side);
        if(screens.Any(s=>s.Device!=moving.Device && Overlaps(point.X,point.Y,actualMoving,s)))return Task.FromResult("Это положение перекрывает другой экран. Выберите другую сторону.");
        if(api.Read(moving.Device) is not {} mode)return Task.FromResult("Не удалось прочитать положение экрана.");
        mode.PositionX=point.X;mode.PositionY=point.Y;mode.Fields=PositionField;
        return Preview(new(moving.Device,mode.PelsWidth,mode.PelsHeight,mode.DisplayFrequency,mode),restored);
    }
    internal Task<string> Preview(MayFinderDisplayMode mode,Action restored)
    {
        if(diagnostics)return Task.FromResult("Диагностика: изменение режима отключено");
        Revert();if(PreviewActive)return Task.FromResult(LastRestoreStatus);
        if(api.Read(mode.Device) is not {} old)return Task.FromResult("Не удалось сохранить исходный режим");
        var next=mode.Native;int test=api.Change(mode.Device,next,2);if(test!=0)return Task.FromResult("Режим не поддерживается: "+ModeError(test));
        NativeWriteCount++;int result=api.Change(mode.Device,next,0);if(result!=0)return Task.FromResult("Windows не применила режим: "+ModeError(result));
        original=(mode.Device,old);pending=(mode.Device,next);rollback=new();
        _=RollbackAfter(rollback.Token,restored);return Task.FromResult("Сохранить изменение? Через 15 секунд вернётся прежнее.");
    }
    private async Task RollbackAfter(CancellationToken token,Action restored)
    {try{await Task.Delay(TimeSpan.FromSeconds(15),token);Revert();restored();}catch(OperationCanceledException){}}
    internal string Confirm()
    {
        if(diagnostics)return "Диагностика: сохранение режима отключено";
        if(pending is not {} next)return "Нет изменения для сохранения";
        NativeWriteCount++;int result=api.Change(next.Device,next.Mode,1);
        // DISP_CHANGE_RESTART means the registry save succeeded even though a
        // restart is required. The user's explicit confirmation authorized it.
        if(result==1){ClearPending();return "Режим сохранён. Windows сообщает, что нужен перезапуск.";}
        if(result!=0)return "Не удалось сохранить режим: "+ModeError(result)+". Откат остаётся включён.";
        ClearPending();return "Изменение экрана сохранено";
    }
    private void ClearPending(){rollback?.Cancel();rollback?.Dispose();rollback=null;original=pending=null;}
    internal void Revert()
    {
        rollback?.Cancel();rollback?.Dispose();rollback=null;
        if(original is not {} old)return;
        NativeWriteCount++;int result=api.Change(old.Device,old.Mode,0);
        LastRestoreStatus=result==0?"Исходный режим восстановлен":"Не удалось восстановить экран: "+ModeError(result)+". Повторите откат.";
        if(result==0)original=pending=null;
    }
    internal static string ModeError(int code)=>code switch{1=>"нужен перезапуск Windows",-1=>"ошибка видеодрайвера",-2=>"режим не поддерживается",-3=>"не удалось сохранить параметры",-4=>"недопустимые флаги",-5=>"параметры изменились",-6=>"ограничение конфигурации экранов",_=>"код "+code};
    public void Dispose()=>Revert();
    private static MayFinderDisplayMode FixtureMode(string device,int width,int height,int hertz)
    {var mode=NewMode();mode.PelsWidth=width;mode.PelsHeight=height;mode.DisplayFrequency=hertz;mode.BitsPerPel=32;mode.Fields=WidthField|HeightField|FrequencyField|OrientationField;return new(device,width,height,hertz,mode);}
    private static NativeMode NewMode()=>new(){Size=(short)Marshal.SizeOf<NativeMode>(),DeviceName="",FormName=""};
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    internal struct NativeMode
    {
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string DeviceName;
        public short SpecVersion,DriverVersion,Size,DriverExtra;public int Fields;
        public int PositionX,PositionY,DisplayOrientation,DisplayFixedOutput;
        public short Color,Duplex,YResolution,TTOption,Collate;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string FormName;
        public short LogPixels;public int BitsPerPel,PelsWidth,PelsHeight,DisplayFlags,DisplayFrequency,IcmMethod,IcmIntent,MediaType,DitherType,Reserved1,Reserved2,PanningWidth,PanningHeight;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern bool EnumDisplaySettings(string device,int mode,ref NativeMode value);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int ChangeDisplaySettingsEx(string device,ref NativeMode value,IntPtr window,int flags,IntPtr parameter);
}

using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

namespace MayBi;
internal readonly record struct BluetoothClassicTarget(string Id,ulong Address,bool Classic,bool Connected);
internal interface IBluetoothClassicApi
{
    IntPtr First(out IntPtr radio,out int error);
    bool Next(IntPtr find,out IntPtr radio,out int error);
    (bool Connected,int Error) Connected(IntPtr radio,ulong address);
    int Control(IntPtr radio,uint code,byte[] input);
    void CloseRadio(IntPtr radio);
    void CloseFind(IntPtr find);
}
internal static class BluetoothClassicDisconnect
{
    // Microsoft bthioctl.h: BTH_CTL(3), FILE_DEVICE_BLUETOOTH=0x41,
    // METHOD_BUFFERED=0, FILE_ANY_ACCESS=0. Input is BTH_ADDR (ULONGLONG).
    internal const uint DisconnectControl=(0x41u<<16)|(3u<<2);
    internal static bool ValidAddress(ulong value)=>value is >0 and <0xffffffffffffUL;
    internal static ulong? Address(object? value)
    {
        if(value is ulong number)return ValidAddress(number)?number:null;
        if(value is not string text)return null;
        string hex=text.Replace(":","").Replace("-","");
        if(hex.Length!=12)return null;
        return ulong.TryParse(hex,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out ulong parsed)&&ValidAddress(parsed)?parsed:null;
    }
    internal static bool HasRadio(IBluetoothClassicApi api)
    {
        IntPtr find=IntPtr.Zero,radio=IntPtr.Zero;
        try{find=api.First(out radio,out _);return find!=IntPtr.Zero&&radio!=IntPtr.Zero&&radio!=new IntPtr(-1);}
        finally{if(radio!=IntPtr.Zero&&radio!=new IntPtr(-1))api.CloseRadio(radio);if(find!=IntPtr.Zero)api.CloseFind(find);}
    }
    internal static MayFinderOperationResult Execute(BluetoothClassicTarget target,bool diagnostics,CancellationToken cancellation,IBluetoothClassicApi api,Action writing)
    {
        if(diagnostics)return new(false,"Диагностика: отключения отключены");
        if(!target.Classic||!ValidAddress(target.Address))return new(false,"Отключение доступно только для Bluetooth Classic с известным адресом устройства.",true);
        if(!target.Connected)return new(true,"Устройство уже отключено");
        IntPtr find=IntPtr.Zero,radio=IntPtr.Zero;int lastError=1168;bool knownDisconnected=false;
        try
        {
            cancellation.ThrowIfCancellationRequested();find=api.First(out radio,out int error);
            if(find==IntPtr.Zero)return Error(error);
            for(int count=0;count<32&&radio!=IntPtr.Zero&&radio!=new IntPtr(-1);count++)
            {
                try
                {
                    cancellation.ThrowIfCancellationRequested();var state=api.Connected(radio,target.Address);
                    if(state.Error==5)return Error(5);
                    if(state.Error==0&&state.Connected)
                    {
                        cancellation.ThrowIfCancellationRequested();writing();
                        int result=api.Control(radio,DisconnectControl,BitConverter.GetBytes(target.Address));
                        return result==0?new(true,"Запрос отключения Bluetooth отправлен. Сопряжение сохранено."):Error(result);
                    }
                    if(state.Error==0)knownDisconnected=true;else lastError=state.Error;
                }
                finally{api.CloseRadio(radio);radio=IntPtr.Zero;}
                if(!api.Next(find,out radio,out error)){if(error!=259)lastError=error;break;}
            }
            return knownDisconnected?new(true,"Устройство уже отключено"):Error(lastError);
        }
        catch(OperationCanceledException){return new(false,"Отключение отменено. Проверь состояние устройства.");}
        finally{if(radio!=IntPtr.Zero&&radio!=new IntPtr(-1))api.CloseRadio(radio);if(find!=IntPtr.Zero)api.CloseFind(find);}
    }
    private static MayFinderOperationResult Error(int code)=>code switch
    {
        5=>new(false,"Windows запретила отключение Bluetooth. Права MayBi не изменялись."),
        1 or 50=>new(false,"Этот драйвер не поддерживает отключение Bluetooth Classic из приложения.",true),
        259=>new(false,"Доступный Bluetooth-адаптер не найден.",true),
        1167=>new(true,"Устройство уже отключено"),
        1168=>new(false,"Подключение устройства не найдено. Обнови список."),
        _=>new(false,"Windows не выполнила отключение Bluetooth (код "+code+"). Сопряжение сохранено.")
    };
}
internal sealed class BluetoothClassicNative:IBluetoothClassicApi
{
    [StructLayout(LayoutKind.Sequential)]private struct FindParams{internal uint Size;}
    [StructLayout(LayoutKind.Sequential)]private struct SystemTime{internal ushort Year,Month,DayOfWeek,Day,Hour,Minute,Second,Milliseconds;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]private struct DeviceInfo
    {
        internal uint Size;internal ulong Address;internal uint Class;
        internal int Connected,Remembered,Authenticated;
        internal SystemTime LastSeen,LastUsed;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=248)]internal string Name;
    }
    internal static bool LayoutValid=>Marshal.SizeOf<FindParams>()==4&&Marshal.SizeOf<DeviceInfo>()==560&&Marshal.OffsetOf<DeviceInfo>(nameof(DeviceInfo.Address)).ToInt32()==8&&Marshal.OffsetOf<DeviceInfo>(nameof(DeviceInfo.Connected)).ToInt32()==20;
    public IntPtr First(out IntPtr radio,out int error)
    {var args=new FindParams{Size=(uint)Marshal.SizeOf<FindParams>()};var find=BluetoothFindFirstRadio(ref args,out radio);error=find==IntPtr.Zero?Marshal.GetLastWin32Error():0;return find;}
    public bool Next(IntPtr find,out IntPtr radio,out int error)
    {bool found=BluetoothFindNextRadio(find,out radio);error=found?0:Marshal.GetLastWin32Error();return found;}
    public (bool Connected,int Error) Connected(IntPtr radio,ulong address)
    {var info=new DeviceInfo{Size=(uint)Marshal.SizeOf<DeviceInfo>(),Address=address,Name=""};int error=(int)BluetoothGetDeviceInfo(radio,ref info);return(info.Connected!=0,error);}
    public int Control(IntPtr radio,uint code,byte[] input)=>DeviceIoControl(radio,code,input,(uint)input.Length,IntPtr.Zero,0,out _,IntPtr.Zero)?0:Marshal.GetLastWin32Error();
    public void CloseRadio(IntPtr radio)=>CloseHandle(radio);
    public void CloseFind(IntPtr find)=>BluetoothFindRadioClose(find);
    [DllImport("bthprops.cpl",SetLastError=true)]private static extern IntPtr BluetoothFindFirstRadio(ref FindParams parameters,out IntPtr radio);
    [DllImport("bthprops.cpl",SetLastError=true)]private static extern bool BluetoothFindNextRadio(IntPtr find,out IntPtr radio);
    [DllImport("bthprops.cpl")]private static extern uint BluetoothGetDeviceInfo(IntPtr radio,ref DeviceInfo info);
    [DllImport("bthprops.cpl")]private static extern bool BluetoothFindRadioClose(IntPtr find);
    [DllImport("kernel32.dll",SetLastError=true)]private static extern bool DeviceIoControl(IntPtr device,uint code,[In]byte[] input,uint inputSize,IntPtr output,uint outputSize,out uint returned,IntPtr overlapped);
    [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
}

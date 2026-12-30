using System;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace MayBi;
internal sealed record MayFinderColorState(bool Readable,bool Supported,bool Enabled,bool CanChange,bool HdrSpecific,string Status);
internal sealed partial class MayFinderDisplay
{
    // Public CCD API only. The older API controls Advanced Color (HDR or WCG),
    // so it is deliberately not presented as a specific HDR switch.
    internal MayFinderColorState Color(string device)
    {
        if(diagnostics)return new(true,true,false,true,true,"HDR поддерживается · сейчас SDR · 8 бит на канал");
        if(api.Color(device) is {} given)return given;
        try
        {
            var target=ColorTarget(device);if(target==null)return new(false,false,false,false,true,"Экран не найден или используется дублирование. Обновите список экранов.");
            var info=new ColorInfo2{Header=Header<ColorInfo2>(15,target.Value)};
            if(DisplayConfigGetDeviceInfo(ref info)==0)
            {
                bool supported=(info.Flags&16)!=0,enabled=(info.Flags&32)!=0,limited=(info.Flags&8)!=0;
                string active=info.ActiveMode switch{2=>"HDR активен",1=>"активен широкий цветовой охват",_=>"сейчас SDR"};
                return new(true,supported,enabled,supported&&!limited,true,!supported?"Этот экран не поддерживает HDR":limited?"HDR ограничен политикой Windows · "+active:active+" · "+info.Bits+" бит на канал");
            }
            var legacy=new ColorInfo{Header=Header<ColorInfo>(9,target.Value)};int result=DisplayConfigGetDeviceInfo(ref legacy);
            if(result!=0)return new(false,false,false,false,false,"Состояние расширенного цвета недоступно · код "+result);
            bool available=(legacy.Flags&1)!=0,on=(legacy.Flags&2)!=0,forced=(legacy.Flags&8)!=0;
            return new(true,available,on,available&&!forced,false,!available?"Экран не сообщает о поддержке HDR / WCG":forced?"Расширенный цвет ограничен политикой Windows":(on?"Расширенный цвет включён":"Расширенный цвет выключен")+" · "+legacy.Bits+" бит на канал");
        }
        catch(Exception ex)when(ex is Win32Exception or ExternalException or InvalidOperationException)
        {return new(false,false,false,false,true,"Не удалось прочитать цветовой режим: "+ex.Message);}
    }
    internal string SetColor(string device,bool enabled)
    {
        if(diagnostics)return "Диагностика: изменение HDR отключено";
        Revert();if(PreviewActive)return LastRestoreStatus;
        var state=Color(device);if(!state.CanChange)return state.Status;
        if(api.SetColor(device,enabled) is {} answer)return answer;
        try
        {
            var target=ColorTarget(device);if(target==null)return "Состав экранов изменился. Обновите список экранов.";
            var value=new ColorSet{Header=Header<ColorSet>(state.HdrSpecific?16u:10u,target.Value),Flags=enabled?1u:0u};
            NativeWriteCount++;int result=DisplayConfigSetDeviceInfo(ref value);
            if(result!=0)return "Windows не изменила цветовой режим · код "+result;
            var actual=Color(device);
            return actual.Enabled==enabled?actual.Status:"Windows сохранила прежний цветовой режим. "+actual.Status;
        }
        catch(Exception ex)when(ex is Win32Exception or ExternalException or InvalidOperationException)
        {return "Не удалось изменить цветовой режим: "+ex.Message;}
    }
    internal string ThemeStatus()
    {
        if(diagnostics)return "Тема Windows: тёмная · приложения: тёмная";
        try
        {
            // Microsoft documents these values for reading settings status:
            // https://learn.microsoft.com/windows/apps/develop/settings/settings-common
            using var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            static string Name(object? value)=>value is int number?number==0?"тёмная":"светлая":"не определена";
            return "Тема Windows: "+Name(key?.GetValue("SystemUsesLightTheme"))+" · приложения: "+Name(key?.GetValue("AppsUseLightTheme"));
        }
        catch(Exception ex)when(ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {return "Тему Windows прочитать не удалось";}
    }
    private static ConfigTarget? ColorTarget(string device)
    {
        for(int retry=0;retry<3;retry++)
        {
            int result=GetDisplayConfigBufferSizes(2,out uint pathCount,out uint modeCount);
            if(result!=0)throw new Win32Exception(result);
            if(pathCount>4096 || modeCount>16384)throw new InvalidOperationException("Windows вернула слишком много путей дисплея.");
            var paths=new ConfigPath[pathCount];IntPtr modes=Marshal.AllocHGlobal(checked((int)Math.Max(1,modeCount)*64));
            try
            {
                result=QueryDisplayConfig(2,ref pathCount,paths,ref modeCount,modes,IntPtr.Zero);
                if(result==122)continue;if(result!=0)throw new Win32Exception(result);
                ConfigTarget? found=null;int matches=0;
                for(int i=0;i<pathCount;i++)
                {
                    var source=new SourceName{Header=new ConfigHeader{Type=1,Size=(uint)Marshal.SizeOf<SourceName>(),Adapter=paths[i].Source.Adapter,Id=paths[i].Source.Id},Name=""};
                    if(DisplayConfigGetDeviceInfo(ref source)==0 && string.Equals(source.Name,device,StringComparison.OrdinalIgnoreCase)){found=paths[i].Target;matches++;}
                }
                return matches==1?found:null;
            }
            finally{Marshal.FreeHGlobal(modes);}
        }
        throw new InvalidOperationException("Состав экранов меняется. Повторите обновление.");
    }
    private static ConfigHeader Header<T>(uint type,ConfigTarget target)=>new(){Type=type,Size=(uint)Marshal.SizeOf<T>(),Adapter=target.Adapter,Id=target.Id};
    [StructLayout(LayoutKind.Sequential)]internal struct DisplayLuid{internal uint Low;internal int High;}
    [StructLayout(LayoutKind.Sequential)]private struct ConfigSource{internal DisplayLuid Adapter;internal uint Id,ModeIndex,Status;}
    [StructLayout(LayoutKind.Sequential)]private struct ConfigTarget{internal DisplayLuid Adapter;internal uint Id,ModeIndex,Technology,Rotation,Scaling,Numerator,Denominator,Scanline;internal int Available;internal uint Status;}
    [StructLayout(LayoutKind.Sequential)]private struct ConfigPath{internal ConfigSource Source;internal ConfigTarget Target;internal uint Flags;}
    [StructLayout(LayoutKind.Sequential)]private struct ConfigHeader{internal uint Type,Size;internal DisplayLuid Adapter;internal uint Id;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]private struct SourceName{internal ConfigHeader Header;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]internal string Name;}
    [StructLayout(LayoutKind.Sequential)]private struct ColorInfo{internal ConfigHeader Header;internal uint Flags,Encoding,Bits;}
    [StructLayout(LayoutKind.Sequential)]private struct ColorInfo2{internal ConfigHeader Header;internal uint Flags,Encoding,Bits,ActiveMode;}
    [StructLayout(LayoutKind.Sequential)]private struct ColorSet{internal ConfigHeader Header;internal uint Flags;}
    internal static bool ColorInteropLayoutValid()=>Marshal.SizeOf<ConfigPath>()==72 && Marshal.SizeOf<ConfigHeader>()==20 && Marshal.SizeOf<SourceName>()==84 && Marshal.SizeOf<ColorInfo>()==32 && Marshal.SizeOf<ColorInfo2>()==36 && Marshal.SizeOf<ColorSet>()==24;
    [DllImport("user32.dll")]private static extern int GetDisplayConfigBufferSizes(uint flags,out uint pathCount,out uint modeCount);
    [DllImport("user32.dll")]private static extern int QueryDisplayConfig(uint flags,ref uint pathCount,[Out] ConfigPath[] paths,ref uint modeCount,IntPtr modes,IntPtr topology);
    [DllImport("user32.dll")]private static extern int DisplayConfigGetDeviceInfo(ref SourceName value);
    [DllImport("user32.dll")]private static extern int DisplayConfigGetDeviceInfo(ref ColorInfo value);
    [DllImport("user32.dll")]private static extern int DisplayConfigGetDeviceInfo(ref ColorInfo2 value);
    [DllImport("user32.dll")]private static extern int DisplayConfigSetDeviceInfo(ref ColorSet value);
}

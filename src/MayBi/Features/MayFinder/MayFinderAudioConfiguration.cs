using System;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using Windows.Devices.Enumeration;
using Windows.Media.Audio;

namespace MayBi;
internal sealed record MayFinderAudioDetails(string Format,string Spatial,string Access);
internal static class MayFinderAudioConfiguration
{
    // Reading the mix format does not open a capture/render stream or change the
    // Windows default format. Spatial setters are provider-owned, not a general
    // purpose Windows Sonic / Dolby selector for third-party utilities.
    internal static MayFinderAudioDetails Read(string endpoint,bool capture,bool diagnostics)
    {
        if(diagnostics)return new("48 000 Гц · 32 бит · 2 канала · float",capture?"":"Пространственный звук поддерживается · сейчас выключен",capture?"Доступ MayBi к микрофону разрешён · пример":"");
        string format;
        try
        {
            using var enumerator=new MMDeviceEnumerator();using var device=enumerator.GetDevice(endpoint);using var client=device.AudioClient;
            var mix=client.MixFormat;bool floating=mix.Encoding==WaveFormatEncoding.IeeeFloat || mix is WaveFormatExtensible extended && extended.SubFormat==new Guid("00000003-0000-0010-8000-00aa00389b71");
            format=FormatSummary(mix.SampleRate,mix.BitsPerSample,mix.Channels,floating);
        }
        catch(Exception ex){format="Формат микшера недоступен: "+ex.Message;}
        string spatial="",access="";
        if(capture)
        {
            try{access=AccessStatus(DeviceAccessInformation.CreateFromDeviceClass(DeviceClass.AudioCapture).CurrentStatus);}
            catch(Exception){access="Windows не сообщила статус доступа MayBi к микрофону";}
        }
        else
        {
            try
            {
                var configuration=SpatialAudioDeviceConfiguration.GetForDeviceId(endpoint);
                spatial=!configuration.IsSpatialAudioSupported?"Устройство не поддерживает пространственный звук":HasSpatialFormat(configuration.ActiveSpatialAudioFormat)?"Пространственный звук активен":HasSpatialFormat(configuration.DefaultSpatialAudioFormat)?"Пространственный формат выбран, но сейчас не активен":"Пространственный звук поддерживается · сейчас выключен";
            }
            catch(Exception){spatial="Windows не сообщила состояние пространственного звука";}
        }
        return new(format,spatial,access);
    }
    internal static bool HasSpatialFormat(string? value)=>!string.IsNullOrWhiteSpace(value) && (!Guid.TryParse(value,out var id) || id!=Guid.Empty);
    internal static string FormatSummary(int rate,int bits,int channels,bool floating)=>$"{rate:N0} Гц · {bits} бит · {channels} "+(channels==1?"канал":channels is >=2 and <=4?"канала":"каналов")+(floating?" · float":" · PCM");
    internal static string AccessStatus(DeviceAccessStatus status)=>status switch
    {
        DeviceAccessStatus.Allowed=>"Windows разрешает MayBi доступ к микрофону",
        DeviceAccessStatus.DeniedByUser=>"Доступ к микрофону запрещён пользователем",
        DeviceAccessStatus.DeniedBySystem=>"Доступ к микрофону запрещён системой или политикой",
        _=>"Разрешение доступа к микрофону ещё не определено"
    };
    internal static double BalancePosition(double left,double right)
    {double peak=Math.Max(left,right);return peak>0?Math.Clamp(50+50*(right-left)/peak,0,100):50;}
    internal static (float Left,float Right) BalanceLevels(double peak,double position)
    {
        peak=Math.Clamp(double.IsFinite(peak)?peak:0,0,1);position=Math.Clamp(double.IsFinite(position)?position:50,0,100);
        return ((float)(peak*Math.Min(1,(100-position)/50)),(float)(peak*Math.Min(1,position/50)));
    }
}

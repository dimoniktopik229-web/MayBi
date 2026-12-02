using System;

namespace MayBi;

public sealed partial class Settings
{
    public int CaptureQuality { get; set; } = 85;
    public int CaptureBitrateMbps { get; set; } // Zero uses quality-based variable bitrate.
    public string CaptureCodec { get; set; } = "H264";
    public string CaptureSystemEndpoint { get; set; } = "";
    public string CaptureMicrophoneEndpoint { get; set; } = "";
    public int CaptureMaximumHeight { get; set; } // Zero preserves selected source resolution.
    public int CaptureRecordingReserveMiB { get; set; } = 512;
    public int CaptureRecordingWarningMinutes { get; set; } = 2;
    public int CaptureMicrophoneProbeSeconds { get; set; } = 3;
    public bool CaptureEraseMicrophoneProbeOnClose { get; set; } = true;
    public void NormalizeCaptureExpansion()
    {
        CaptureQuality = Math.Clamp(CaptureQuality, 30, 100);
        CaptureBitrateMbps = Math.Clamp(CaptureBitrateMbps, 0, 50);
        if (CaptureCodec is not ("H264" or "H264Main")) CaptureCodec = "H264";
        CaptureSystemEndpoint ??= ""; CaptureMicrophoneEndpoint ??= "";
        if (CaptureMaximumHeight is not (0 or 1080 or 1440 or 2160)) CaptureMaximumHeight = 0;
        CaptureRecordingReserveMiB=Math.Clamp(CaptureRecordingReserveMiB,128,4096);
        CaptureRecordingWarningMinutes=Math.Clamp(CaptureRecordingWarningMinutes,1,15);
        if(CaptureMicrophoneProbeSeconds is not (3 or 5 or 8))CaptureMicrophoneProbeSeconds=3;
    }
}

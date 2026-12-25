using System;

namespace MayBi;

public sealed partial class Settings
{
    public int CaptureQuality { get; set; } = 85;
    public int CaptureBitrateMbps { get; set; } // Zero uses quality-based variable bitrate.
    public string CaptureCodec { get; set; } = "H264";
    // What a recording becomes: "Mp4" or "Gif". A GIF has its own rate: 10, 15 or 24.
    public string CaptureFormat { get; set; } = "Mp4";
    public int CaptureGifFps { get; set; } = 15;
    public string CaptureSystemEndpoint { get; set; } = "";
    public string CaptureMicrophoneEndpoint { get; set; } = "";
    public int CaptureMaximumHeight { get; set; } // Zero preserves selected source resolution.
    public int CaptureRecordingReserveMiB { get; set; } = 512;
    public int CaptureRecordingWarningMinutes { get; set; } = 2;
    public int CaptureMicrophoneProbeSeconds { get; set; } = 3;
    public bool CaptureEraseMicrophoneProbeOnClose { get; set; } = true;
    // The set chosen on the settings page; empty when the values are not tied to a set.
    public string CapturePreset { get; set; } = "";
    public System.Collections.Generic.List<CapturePreset> CapturePresets { get; set; } = new();
    public string CaptureSourceKind { get; set; } = "Display";
    // Shows the cursor and marks clicks with a dot.
    public bool CaptureRecordingPointer { get; set; } = true;
    public bool CaptureHotkeyEnabled { get; set; } = true;
    public string CaptureHotkeyModifiers { get; set; } = "Ctrl+Alt";
    public string CaptureHotkeyKey { get; set; } = "R";
    public string CaptureMicrophoneMode { get; set; } = "Manual"; // Auto keeps the voice even.
    public int CaptureMicrophoneVolume { get; set; } = 100;
    public void NormalizeCaptureExpansion()
    {
        CapturePresets = MayBi.CapturePresets.Normalize(CapturePresets);
        if (string.IsNullOrEmpty(CapturePreset) || MayBi.CapturePresets.Selected(this) == null) CapturePreset = "";
        if (CaptureSourceKind is not ("Display" or "Window" or "Area")) CaptureSourceKind = "Display";
        if (CaptureHotkeyModifiers is not ("Ctrl+Alt" or "Ctrl+Shift" or "Alt+Shift")) CaptureHotkeyModifiers = "Ctrl+Alt";
        if (CaptureHotkeyKey is not { Length: 1 } || CaptureHotkeyKey[0] < 'A' || CaptureHotkeyKey[0] > 'Z') CaptureHotkeyKey = "R";
        if (CaptureMicrophoneMode is not ("Auto" or "Manual")) CaptureMicrophoneMode = "Manual";
        CaptureMicrophoneVolume = Math.Clamp(CaptureMicrophoneVolume, 0, 100);
        CaptureQuality = Math.Clamp(CaptureQuality, 30, 100);
        CaptureBitrateMbps = Math.Clamp(CaptureBitrateMbps, 0, 50);
        if (CaptureCodec is not ("H264" or "H264Main" or "H265")) CaptureCodec = "H264";
        if (CaptureFormat != "Gif") CaptureFormat = "Mp4";
        CaptureGifFps = MayBi.CapturePresets.GifRate(CaptureGifFps);
        CaptureSystemEndpoint ??= ""; CaptureMicrophoneEndpoint ??= "";
        if (CaptureMaximumHeight is not (0 or 1080 or 1440 or 2160)) CaptureMaximumHeight = 0;
        CaptureRecordingReserveMiB=Math.Clamp(CaptureRecordingReserveMiB,128,4096);
        CaptureRecordingWarningMinutes=Math.Clamp(CaptureRecordingWarningMinutes,1,15);
        if(CaptureMicrophoneProbeSeconds is not (3 or 5 or 8))CaptureMicrophoneProbeSeconds=3;
    }
}

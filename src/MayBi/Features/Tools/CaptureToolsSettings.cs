using System;
namespace MayBi;

public sealed partial class Settings
{
    public string CaptureRecordingFolder { get; set; } = "";
    public bool CaptureRecordingAutoSave { get; set; }
    public bool CaptureRecording720p { get; set; }
    public int CaptureRecordingFps { get; set; } = 30;
    public int CaptureRecordingCountdown { get; set; } = 3;
    public bool CaptureRecordingSystemAudio { get; set; }
    public bool CaptureRecordingMicrophone { get; set; }
    public string CaptureOcrLanguage { get; set; } = "auto";
    // Seconds before a recording starts, 0 for at once.
    internal static int CountdownSeconds(int value) => Math.Clamp(value, 0, 10);
}

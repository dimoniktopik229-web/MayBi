using System.Windows;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    // The dock waveform only animates while Motion is enabled; say why when Windows keeps it still.
    private static string? AudioSignalBlocker()=>!SystemParameters.ClientAreaAnimation?Localization.Text("Windows animation effects are off · the dock waveform stays still"):!Motion.Enabled?Localization.Text("Animation duration is 0 ms · the dock waveform stays still"):null;
}

using System;
using System.Threading.Tasks;
using System.Windows;

namespace MayBi;

internal sealed partial class MayBiTools
{
    // The settings button: draw a frame, and the recognized text is already in the clipboard when the tool opens.
    internal async Task CopyScreenText()
    {
        if(IsDisposed||captureOcrBusy)return;
        captureOcrText="";
        await RecognizeRegion();
        if(IsDisposed||captureOcrBusy||string.IsNullOrWhiteSpace(captureOcrText))return;
        try{Clipboard.SetText(captureOcrText);captureOcrStatus="Text copied.";}
        catch(Exception error){captureOcrStatus=CaptureError(error);}
        captureUiChanged?.Invoke();
    }
}

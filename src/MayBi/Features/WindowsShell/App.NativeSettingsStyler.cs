namespace MayBi;

public sealed partial class App
{
    private NativeSettingsStylerController? nativeSettingsStyler;

    internal bool NativeSettingsStylerAvailable => nativeSettingsStyler != null;

    private void InitializeNativeSettingsStyler()
    {
        if (!DiagnosticMode && NativeSettingsStylerPayload.IsAvailable)
            nativeSettingsStyler = new NativeSettingsStylerController(this);
    }
}

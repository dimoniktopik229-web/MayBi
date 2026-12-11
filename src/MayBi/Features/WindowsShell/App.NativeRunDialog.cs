namespace MayBi;

public sealed partial class App
{
    private NativeRunDialogController? nativeRunDialog;

    internal bool NativeRunDialogAvailable => nativeRunDialog != null;

    private void InitializeNativeRunDialog()
    {
        if (!DiagnosticMode && NativeRunDialogPayload.IsAvailable)
            nativeRunDialog = new NativeRunDialogController(this);
    }

    internal void PreviewNativeRunDialog(Settings draft) => nativeRunDialog?.ShowPreview(draft);

    internal void UpdateNativeRunDialogPreview(Settings draft) => nativeRunDialog?.UpdatePreview(draft);

    internal void CancelNativeRunDialogPreview() => nativeRunDialog?.CancelPreview();
}

using System;
using System.IO;

namespace MayBi;

public partial class App
{
    private void ConfigureTaskbarAlign()
    {
        if (diagnosticMode) return;
        try { TaskbarAlign.Sync(Store, Settings.StartWindowsAlign); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException) { Store.Log(error); }
    }
}

using System;
namespace MayBi;
public sealed partial class App
{
    internal bool DesktopLibraryVisible {get;private set;}
    internal event Action? DesktopLibraryVisibilityChanged;
    internal void SetDesktopLibraryVisible(bool visible)
    {
        if(DesktopLibraryVisible==visible)return;
        DesktopLibraryVisible=visible;DesktopLibraryVisibilityChanged?.Invoke();
    }
}

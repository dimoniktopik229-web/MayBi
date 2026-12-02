namespace MayBi;
public sealed partial class OverlayWindow
{
    internal bool MayFinderActivitiesVisible=>IsVisible&&!userHidden&&!gameSuppressed&&!TuckRequested&&!expanded&&!peeking;
    internal event System.Action? ActivitiesVisibilityChanged;
    private bool lastActivitiesVisible;
    private void RefreshActivitiesVisibility(){bool visible=MayFinderActivitiesVisible;if(lastActivitiesVisible==visible)return;lastActivitiesVisible=visible;ActivitiesVisibilityChanged?.Invoke();}
}

using System;
using System.Windows;
namespace MayBi;
internal sealed partial class MayFinderWindow
{
    private ActivityCapsuleSurface? activitySurface;
    private bool activityFoldTools,activityFoldFlyout,activityFoldNotices;
    internal ActivityCapsuleSurface? Activities=>activitySurface;
    internal void AttachTools(MayBiTools hub){activitySurface=new(app,island,hub,ActivityReelChanged,()=>island.IsLoaded&&island.MayFinderActivitiesVisible&&!app.DesktopLibraryVisible);island.Loaded+=ActivityOwnerLoaded;island.ActivitiesVisibilityChanged+=ActivityVisibilityChanged;Position(null,EventArgs.Empty);}
    private void ActivityOwnerLoaded(object sender,RoutedEventArgs e)=>Position(null,EventArgs.Empty);
    private void ActivityVisibilityChanged(){activitySurface?.SetVisible(island.MayFinderActivitiesVisible&&!app.DesktopLibraryVisible);if(island.MayFinderActivitiesVisible&&!app.DesktopLibraryVisible)Position(null,EventArgs.Empty);}
    private void ActivityReelChanged(bool open)
    {
        if(open){activityFoldTools=tools.IsVisible;activityFoldFlyout=flyout.IsVisible;activityFoldNotices=notices?.IsVisible==true;tools.Hide();flyout.Hide();notices?.Hide();}
        else if(!disposed&&island.IsVisible&&!app.DesktopLibraryVisible){if(activityFoldTools)tools.Show();if(activityFoldFlyout&&page.Length>0)flyout.Show();if(activityFoldNotices&&page=="notifications")notices?.Show();}
    }
    private void PositionActivities(Rect anchor,Rect monitor)=>activitySurface?.Place(anchor,monitor,island.MayFinderActivitiesVisible&&!app.DesktopLibraryVisible);
    private void DisposeToolsSurface(){island.Loaded-=ActivityOwnerLoaded;island.ActivitiesVisibilityChanged-=ActivityVisibilityChanged;activitySurface?.Dispose();activitySurface=null;}
}

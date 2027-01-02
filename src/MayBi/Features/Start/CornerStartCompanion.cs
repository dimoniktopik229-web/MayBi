using System;
using System.Windows;
using System.Windows.Interop;

namespace MayBi;

internal sealed partial class CornerStartWindow
{
    private StartKeyHook? startKeys;
    private StartCompanionPanel? phone;
    internal bool PhoneOnlyCompanion=>phone?.PhoneOnly==true;
    private PhoneLinkPresence? phonePresence;
    private PhoneLinkState connectedPhone=PhoneLinkState.Offline;
    private bool companionRequested;
    private static readonly DependencyProperty CompanionProperty=DependencyProperty.Register("Companion",typeof(double),typeof(CornerStartWindow),new PropertyMetadata(0d,(d,_)=>((CornerStartWindow)d).PositionCompanion()));
    private double CompanionReveal=>(double)GetValue(CompanionProperty);
    internal void SetPhoneFixture(PhoneLinkState state){connectedPhone=state;phone?.SetPhone(state);SyncCompanion();}
    internal void OpenNotificationsPanel()=>app.OpenNotifications();
    // The companion is phone-only. The independent MayFinder notification panel
    // owns notification updates, which cannot affect this panel's reveal.
    private void EnsureCompanion()
    {
        if(phone!=null)return;
        phone=new StartCompanionPanel(app,page=>Run(()=>LaunchPhone(page)),Collapse,()=>{companionRequested=true;SyncCompanion();},diagnostic);
        phone.UsePhoneOnly();phone.SetPhone(connectedPhone);phone.Select(CompanionPage.Phone);phone.Deactivated+=CompanionDeactivated;
    }
    private void PhoneChanged()
    {
        if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(new Action(PhoneChanged));return;}
        if(disposed)return;connectedPhone=phonePresence?.State??PhoneLinkState.Offline;
        // Retain the latest state, but don't render/update the hidden companion
        // or trigger a corner animation for a background phone observation.
        if(opened)SyncCompanion();
    }
    private void SyncCompanion()
    {
        bool show=companionRequested || app.Settings.StartMenuPhonePanel && connectedPhone.Connected;
        if(show && opened)EnsureCompanion();if(opened)phone?.SetPhone(connectedPhone);Animate(CompanionProperty,show?1:0,220);PositionCompanion();
    }
    private double positionScale=1;
    private Rect workArea;
    private bool phoneFits;
    private Rect lastStartBounds=Rect.Empty;
    internal bool PhonePictureVisible=>phone?.PhonePictureVisible==true;
    internal CompanionPage? SelectedCompanion=>phone?.Selected;
    internal void MoveCompanion(int direction)=>phone?.Move(direction);
    internal void DiagnosticMirror()=>LaunchPhone("mirror");
    internal void DiagnosticClickPhonePicture()=>phone?.ClickPhonePicture();
    internal bool PhoneVisible=>phone?.IsVisible==true && phone.Selected==CompanionPage.Phone;
    internal string KeyboardStatus=>startKeys?.Active==true?"Win → MayBi · Ctrl+Win → Windows":"Windows key interception is off.";
    // A Win toggle while Start is auto-hidden must open at the corner, not at the slid-out offset.
    private void RestoreFromAutoHide()
    {
        if(environmentVisible!=false)return;
        visibilityGeneration++;VisibilityTransition.Cancel(visibilitySlide,System.Windows.Media.TranslateTransform.YProperty);visibilitySlide.Y=0;environmentVisible=true;
    }
    private void ConfigureStartKeys(VisibilitySnapshot? snapshot=null)
    {
        bool wanted=!disposed && !diagnostic && hwnd!=IntPtr.Zero && app.Settings.StartMenuEnabled && app.Settings.StartMenuWinKey && app.Settings.StartKind!="Windows";
        if(!wanted){startKeys?.Dispose();startKeys=null;return;}
        bool suspended=StartKeyPolicy.SuspendFor(snapshot??visibilityCoordinator.Current);
        if(startKeys==null)startKeys=new StartKeyHook(Dispatcher,()=>
        {
            if(disposed||StartKeyPolicy.SuspendFor(visibilityCoordinator.Current))return;
            if(opened)Collapse();else{RestoreFromAutoHide();if(!IsVisible)Show();Open();}
        },()=>{if(disposed||StartKeyPolicy.SuspendFor(visibilityCoordinator.Current))return;StartKeyHook.OpenWindowsStart();},initiallySuspended:suspended);
        else startKeys.SetSuspended(suspended);
    }
    private void PositionCompanion()
    {
        if(hwnd==IntPtr.Zero || positioning || disposed)return;
        positioning=true;
        try
        {
            var point=CornerStartLayout.Position(workArea,positionScale,WindowWidth,WindowHeight,app.Settings.StartMenuCorner);
            bool dock=FromIcon;var frame=dockFrame.Window;double windowWidth=dock?frame.Width:WindowWidth,windowHeight=dock?frame.Height:WindowHeight;
            if(dock)point=new(workArea.X+frame.X*positionScale,workArea.Y+frame.Y*positionScale);
            double reserve=phoneFits?(StartCompanionPanel.PanelWidth+StartCompanionPanel.Gap)*positionScale*CompanionReveal:0;
            // Over the dock both panes stay centred together, inside the screen.
            if(dock)point.X-=Math.Min(point.X-workArea.X,Math.Max(reserve/2,point.X+windowWidth*positionScale+reserve-workArea.Right)*(reserve>0?1:0))*Progress;
            else if(CornerStartLayout.Left(app.Settings.StartMenuCorner)==false)point.X-=reserve*Progress;
            var target=new Rect(Math.Round(point.X),(int)point.Y,Math.Ceiling(windowWidth*positionScale),Math.Ceiling(windowHeight*positionScale));
            if(target!=lastStartBounds){Native.SetWindowPos(hwnd,new IntPtr(-1),(int)target.X,(int)target.Y,(int)target.Width,(int)target.Height,0x10);lastStartBounds=target;}
            if(phoneFits && Progress>.65 && CompanionReveal>.02 && IsVisible)
            {
                EnsureCompanion();
                phone!.Place((int)Math.Round(point.X+Math.Ceiling((dock?content.Margin.Left+viewportWidth:WindowWidth)*positionScale)+StartCompanionPanel.Gap*positionScale),(int)(point.Y+content.Margin.Top*positionScale),positionScale,viewportHeight,Math.Min((Progress-.65)/.35,CompanionReveal));
            }
            else phone?.Hide();
        }
        finally{positioning=false;}
    }
    private void CompanionDeactivated(object? sender,EventArgs e)
    {
        if(diagnostic||startPinned||backgroundEditorActive||startBackgroundMenu?.IsOpen==true)return;Dispatcher.BeginInvoke(new Action(()=>{if(!disposed && !startPinned && !backgroundEditorActive && startBackgroundMenu?.IsOpen!=true && !IsActive && phone?.IsActive!=true && app.MayFinder?.OwnsActiveWindow!=true && searchPathMenu?.IsOpen!=true)Collapse(false);}));
    }
    private async void LaunchPhone(string page){try{if(page=="files"){app.Tools.OpenPage("tools-phone");return;}if(page=="settings"){System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:mobile-devices"){UseShellExecute=true});return;}if(page=="mirror" && connectedPhone.Mirroring && connectedPhone.Source!=IntPtr.Zero){ShowWindow(connectedPhone.Source,9);SetForegroundWindow(connectedPhone.Source);return;}await PhoneLinkBridge.Open(page);}catch(Exception ex){app.Store.Log(ex);app.Notify(Localization.Text("Phone Link"),Localization.Text("Open Phone Link and complete pairing in Windows."));}}
    [System.Runtime.InteropServices.DllImport("user32.dll")]private static extern bool ShowWindow(IntPtr window,int command);
    private bool AdditionalArea(Point point)=>phone?.ContainsScreenPoint(point)==true || app.MayFinder?.ContainsScreenPoint(point)==true || SearchPathMenuContains(point)
        // The icon Start grew from closes it itself; a press there must not close it first.
        || FromIcon&&dockIconPixels.Contains(point);
}

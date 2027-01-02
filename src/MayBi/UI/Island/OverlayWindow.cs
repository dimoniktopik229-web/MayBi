using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace MayBi;

public sealed partial class OverlayWindow : StableWindow
{
    private readonly App app;
    private readonly IslandSurface surface=new(){Liquid="Island"};
    private readonly SurfaceMotion motion=new();
    private readonly Grid root=new(),visuals=new(),dockHost=new();
    private readonly RectangleGeometry dockBoundary=new();
    private readonly Button compact;
    private readonly TextBlock summary=UI.Text(Localization.Text(""),12),compactClock=UI.Text(Localization.Text(""),12);
    private readonly StackPanel body=new();
    private readonly WrapPanel widgets=new();
    private readonly ScrollViewer scroll;
    private readonly TranslateTransform bodySlide=new(0,-8);
    private readonly TextBlock title=UI.Text(Localization.Text(""),20),artist=UI.Text(Localization.Text(""),12,UI.Muted),clock=UI.Text(Localization.Text(""),32),date=UI.Text(Localization.Text(""),11,UI.Muted);
    private readonly TextBlock cpu=UI.Text(Localization.Text(""),11),ram=UI.Text(Localization.Text(""),11),battery=UI.Text(Localization.Text("")),volumeText=UI.Text(Localization.Text(""),11,UI.Muted);
    private readonly Image artwork=new(){Width=64,Height=64,Stretch=Stretch.UniformToFill};
    private readonly ComboBox sessions=new();
    private readonly Slider volume=new(){Minimum=0,Maximum=100,Height=22};
    private readonly ProgressBar cpuBar=new(){Maximum=100,Height=4,Margin=new(0,7,0,12)},ramBar=new(){Maximum=100,Height=4,Margin=new(0,7,0,0)};
    private Button play=null!,next=null!,previous=null!,mute=null!;
    private Border? batteryCard;
    private OutsideClick? outside;
    private bool expanded,userHidden,environmentHidden,updating,positioning;
    private double expandedWidth=452,expandedHeight=634,bodyWidth=388;
    private string sessionKey="",playIcon="",muteIcon="";
    private IntPtr hwnd;
    internal double PaintedWidth=>surface.SurfaceWidth;
    // The open music panel is wide, so the side capsules step aside instead of lying under it.
    internal double MayFinderAnchorWidth=>expanded && ShowLyricsLayout?Math.Max(ClosedSurfaceWidth,expandedWidth):ClosedSurfaceWidth;
    internal double PaintedHeight=>surface.SurfaceHeight;
    internal bool IsAnimating=>motion.Active;
    internal bool IsExpanded=>expanded;
    internal Geometry Contour=>surface.Contour;
    internal TextBlock HeaderLabel=>summary;
    internal double PeekOpacity=>peekPanel.Opacity;
    internal bool ContentFits=>scroll.ExtentHeight<=scroll.ViewportHeight+1;
    internal bool DiagnosticRun {get;set;}
    public OverlayWindow(App app)
    {
        this.app=app;Title=Localization.Text("MayBi");WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;Topmost=true;ShowActivated=false;
        FontFamily=IslandMockupStyle.Font;FontSize=13;IslandControlStyles.Apply(this);UseLayoutRounding=false;SnapsToDevicePixels=false;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        var header=new Grid();header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});header.ColumnDefinitions.Add(new());header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        activity.Margin=new(0,0,9,0);header.Children.Add(activity);closedCover.Child=WrapArtwork(closedCoverImage);header.Children.Add(closedCover);
        header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        summary.TextWrapping=TextWrapping.NoWrap;summary.TextTrimming=TextTrimming.CharacterEllipsis;summary.FontWeight=FontWeights.Medium;
        closedSummaryHost.Child=summary;Grid.SetColumn(closedSummaryHost,1);header.Children.Add(closedSummaryHost);Grid.SetColumn(closedTitleWave,1);header.Children.Add(closedTitleWave);Grid.SetColumn(awakeMark,2);awakeMark.Margin=new(8,0,0,0);awakeMark.ToolTip=Localization.Text("Keep awake is active");UI.LocalizedName(awakeMark,"Keep awake is active");awakeMark.Visibility=Visibility.Collapsed;header.Children.Add(awakeMark);Grid.SetColumn(compactClock,4);compactClock.Margin=new(12,0,0,0);compactClock.FontWeight=FontWeights.SemiBold;header.Children.Add(compactClock);
        compact=new Button{Content=header,Padding=new(14,0,14,0),Margin=new(0),Background=Brushes.Transparent,BorderThickness=new(0),HorizontalContentAlignment=HorizontalAlignment.Stretch,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top};
UI.LocalizedName(compact,"Open or close island");compact.ToolTip=Localization.Text("Click to open · Esc to close");
        Motion.Button(compact);
        compact.Click+=(_,_)=> {if(app.Notifications.Current!=null && !expanded && !NoticeWindowOpen){OpenNotice();return;}if(expanded)Collapse();else{LeaveAssistantPanel();Reveal();}};
        scroll=UI.Scroll(body);scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Hidden;scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;scroll.VerticalAlignment=VerticalAlignment.Top;scroll.HorizontalAlignment=HorizontalAlignment.Center;scroll.Visibility=Visibility.Collapsed;scroll.Opacity=0;scroll.RenderTransform=bodySlide;
        root.RenderTransform=tuckSlide;root.MouseLeftButtonDown+=(_,e)=>{if(TuckRequested && !expanded && e.OriginalSource==surface){Reveal();e.Handled=true;}};root.Children.Add(surface);root.Children.Add(visuals);visuals.Children.Add(compact);visuals.Children.Add(scroll);dockHost.Children.Add(root);dockHost.Clip=dockBoundary;Content=dockHost;
        InitializeAssistantIsland(header);InitializeActionHints();InitializeProgressIsland(header);InitializePrivacyDot(header);Grid.SetColumnSpan(idleDate,header.ColumnDefinitions.Count);header.Children.Add(idleDate);idleDockReady=true;InitializeDockEditing();InitializeIslandSparkWalk();
        surface.ContourChanged+=()=>{visuals.Clip=surface.Contour;PositionCore(true);};
        LiquidGlass.Attach(app);
        foreach(var number in new[]{clock,compactClock,idleDate,cpu,ram})Typography.SetNumeralAlignment(number,FontNumeralAlignment.Tabular);
        title.FontWeight=FontWeights.SemiBold;clock.FontWeight=compactClock.FontWeight=FontWeights.Bold;
        Typography.SetNumeralAlignment(compactClock,FontNumeralAlignment.Tabular);
        SourceInitialized+=(_,_)=> {hwnd=new WindowInteropHelper(this).Handle;Native.SetWindowLong(hwnd,-20,Native.GetWindowLong(hwnd,-20)|0x80);HwndSource.FromHwnd(hwnd)?.AddHook(WindowMessage);ApplySettings();};
        SizeChanged+=(_,_)=>Position();
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)InvalidateSystemMonitor();SyncPowerCountdown();};
        LocationChanged+=(_,_)=>SyncPowerCountdown();
        PreviewKeyDown+=(_,e)=> {
            // Leave Escape to the open native menu/selector first. Closing the
            // quick-access route here would take its control away mid-selection.
            if(e.Key==Key.Escape && NativePopupOpen)return;
            if(e.Key==Key.Escape && mediaControls?.Close()==true){e.Handled=true;return;}if(e.Key==Key.Escape && BackFromQuickAccess()){e.Handled=true;return;}if(dockEditing){if(e.Key==Key.Escape){foreach(var grip in new[]{moveGrip,resizeLeft,resizeRight})if(grip.IsDragging)grip.CancelDrag();e.Handled=true;}return;}if(e.Key==Key.K && Keyboard.Modifiers==ModifierKeys.Control){ShowCommands();e.Handled=true;}else if(e.Key==Key.Escape){if(assistantOpen || assistantPeeking){app.Assistant.StopSession();CloseAssistant();}else if(commandOpen)CloseCommands();else Collapse();e.Handled=true;}};
        PreviewMouseDown+=(_,e)=>{if(mediaControls?.IsOpen==true && !mediaControls.ContainsControl(e.OriginalSource as DependencyObject))mediaControls.Close(false);};
        Closing+=(_,e)=> {if(!app.Quitting){e.Cancel=true;SetVisibility(false);}};
        Deactivated+=(_,_)=> {if((expanded || peeking) && !DiagnosticRun && !OwnedPopupOpen && quickAccessPickerDepth==0)FocusLeft();};
        app.SettingsChanged+=ApplySettings;app.Updated+=Update;Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplayChanged;
        volume.ValueChanged+=(_,_)=> {if(!updating){app.Audio.SetVolume(volume.Value/100);volumeText.Text=Localization.Format("{0:0}%", volume.Value);mediaControls?.Refresh(volume.Value,app.Audio.Muted,app.Audio.Available,false);}};
        sessions.SelectionChanged+=(_,_)=> {if(!updating && sessions.SelectedIndex>=0 && sessions.SelectedIndex<app.Media.Sessions.Count)app.Media.Select(app.Media.Sessions[sessions.SelectedIndex]);};
        InitializeAdaptiveSizing();InitializeDisplayFollow();InitializeEnvironmentWatch();InitializeCompactInteraction();InitializeLiveActivity();InitializeEnhancements();InitializeInteractionFeatures();InitializeIslandMaterial();ApplySettings();InitializePowerCountdown();
    }
    private IntPtr WindowMessage(IntPtr handle,int message,IntPtr wparam,IntPtr lparam,ref bool handled)
    {if(message is 0x18 or 0x47)IslandMaterialWindowMessage(message,lparam);if(message==0x84){var packed=lparam.ToInt64();var point=PointFromScreen(new Point((short)(packed & 0xffff),(short)((packed>>16)&0xffff)));if(!VisiblePoint(point)){handled=true;return new IntPtr(-1);}}if(message==0x20E && (peeking || expanded) && PointerInside()){int delta=(short)((wparam.ToInt64()>>16)&0xffff);if(peeking)RoutePeekWheel(delta,true,InputHitTest(Mouse.GetPosition(this)) as DependencyObject);else if(!RoutePanelWheel(delta,true,InputHitTest(Mouse.GetPosition(this)) as DependencyObject))return IntPtr.Zero;handled=true;return IntPtr.Zero;}if(message==0x312 && wparam.ToInt32()==TuckHotkeyId){if(!DiagnosticRun)ToggleTuck();handled=true;return IntPtr.Zero;}if(message==0x312 && wparam.ToInt32()==VisibilityHotkeyId){if(DiagnosticRun){handled=true;return IntPtr.Zero;}ToggleVisibility();handled=true;return IntPtr.Zero;}if(message==0x312 && wparam.ToInt32()==HotkeyId){if(DiagnosticRun){handled=true;return IntPtr.Zero;}if(expanded)Collapse();else Reveal();handled=true;}if(message==0x21 && !expanded){handled=true;return new IntPtr(3);}if(message==0x2E0)Dispatcher.BeginInvoke(ReflowDisplay);return IntPtr.Zero;}
    private bool displayRefreshQueued,displayRecoveryDisposed;
    private void DisplayChanged(object? sender,EventArgs e)=>Dispatcher.BeginInvoke(()=>
    {
        if(DiagnosticRun || displayRecoveryDisposed || displayRefreshQueued)return;displayRefreshQueued=true;
        Dispatcher.BeginInvoke(()=>{displayRefreshQueued=false;if(DiagnosticRun || displayRecoveryDisposed || app.Dispatcher.HasShutdownStarted)return;RefreshRuntimeDisplay();app.RuntimeDisplayChanged();});
    });
    internal void RefreshRuntimeDisplay(){if(DiagnosticRun || displayRecoveryDisposed)return;ApplySettings();ReflowDisplay();ConfigureDisplayFollow();CheckEnvironment();}
    private double PanelFramePadding=>ShowLyricsLayout?IslandMockupStyle.PanelFrame:IslandPanelPresentation.Frame(app.Settings.CompactLayout && !assistantOpen && !commandOpen);
    private bool VoiceRoomOpen=>app.Settings.CompactLayout && !assistantOpen && !commandOpen && activePage=="voice";
    private void ApplySettings()
    {
        RefreshNotificationAccent();
        var editorState=CaptureEditorState();
        if(ApplyIncrementalSettings(OverlaySettingsState.Capture(app.Settings))){RestoreEditorState(editorState);return;}
        classicMixerOpen=false;if(activePage=="mixer")activePage="media";
        if(app.Settings.CompactLayout&&!app.Settings.StatusTabEnabled&&activePage=="status")
            activePage=IslandPanelPresentation.Pages(PanelWidgets).FirstOrDefault()??"media";
        FlushNotes();ConfigureHotkey();var s=app.Settings;refreshHz=Native.RefreshRate(Native.ChooseScreen(s));Motion.Configure(s);Opacity=Accessibility.HighContrast?1:s.Opacity;surface.Fill=IslandMaterialFill;surface.SharedMaterial=true;surface.GlassStyle=s.GlassStyle && !Motion.SimplifyEffects;surface.GlassStrength=s.GlassStrength;surface.Notch=s.Preset=="Mac" && s.DockEdge=="Top";surface.Radius=s.Radius;
        hoverDelay.Interval=TimeSpan.FromMilliseconds(app.Settings.HoverDelayMs);detailDelay.Interval=TimeSpan.FromMilliseconds(app.Settings.HoverDetailDelayMs);
        HideNotice();EndPeekGesture();peeking=false;peekPanel.BeginAnimation(OpacityProperty,null);peekPanel.Opacity=0;peekPanel.Visibility=Visibility.Collapsed;compact.BeginAnimation(OpacityProperty,null);compact.Opacity=1;compact.IsHitTestVisible=true;StopHoverTimers();
        compact.Width=Math.Max(120,Math.Min(s.Width,expandedWidth)-(surface.Notch?32:12));compact.Height=s.Height;compact.MinHeight=s.Height;Dimensions();if(expanded)EnsureBody();Dimensions();motion.Dispose();Width=WindowHostWidth;Height=Math.Max(HostHeight,s.Height);
        scroll.BeginAnimation(OpacityProperty,null);scroll.Opacity=expanded?1:0;scroll.Visibility=expanded?Visibility.Visible:Visibility.Collapsed;
        bodySlide.BeginAnimation(TranslateTransform.YProperty,null);bodySlide.Y=expanded?0:-8;
        motion.Snap(surface,IslandSurface.SurfaceWidthProperty,expanded?expandedWidth:ClosedSurfaceWidth);motion.Snap(surface,IslandSurface.SurfaceHeightProperty,expanded?expandedHeight:s.Height);
        motion.Snap(surface,IslandSurface.GlassLiftProperty,expanded?1:0);
        surface.Refresh();ApplyEnvironmentTuck();Position();Update();ConfigureLiveActivity();RestoreEditorState(editorState);RefreshIslandMaterial();
    }
    private void BuildBody()
    {mediaControls?.Close(false);mediaControls=null;bodyInitialized=true;bodyDirty=false;bodyReflow.Clear();pendingCompactPages.Clear();BodyBuilds++;BuildBodyContent();ApplyHeadingTypography(body);}
    private void BuildBodyContent()
    {
        DisposeQuickAccess();
        if(assistantOpen){MountAssistantView();return;}
        InvalidateSystemMonitor();
        foreach(var control in new FrameworkElement[]{title,artist,clock,date,cpu,ram,battery,volumeText,artwork,sessions,volume,cpuBar,ramBar,timelinePanel})
        {if(control.Parent is Panel p)p.Children.Remove(control);else if(control.Parent is Decorator d)d.Child=null;else if(control.Parent is ContentControl c)c.Content=null;}
        IslandPages.ApplyGlass(body,app.Settings);
        body.Children.Clear();widgets.Children.Clear();compactPages.Clear();compactTabs.Clear();compactPageHost.Children.Clear();batteryCard=null;play=null!;mute=null!;

        if(commandOpen){body.Children.Add(BuildCommandPage());return;}
        if(app.Settings.CompactLayout){BuildCompactBody();return;}
        if(classicMixerOpen){var mixer=BuildMixerPage();body.Children.Add(mixer);return;}
        if(hoverPanelWidget!=null){if(Settings.ToolNames.ContainsKey(hoverPanelWidget)){toolsMode=hoverPanelWidget;body.Children.Add(UI.CaptionButton("Back to widgets",()=>{hoverPanelWidget=null;BuildBody();ResizeToolPanel();}));body.Children.Add(BuildToolsPage());}else body.Children.Add(BuildCompactPage(PageFor(hoverPanelWidget)));return;}
        body.Children.Add(IslandPanelPresentation.ClassicHeading(NotificationBell(32),IslandPanelPresentation.SettingsButton(app.ShowSettings,false)));
        body.Children.Add(widgets);
        widgets.Width=bodyWidth+10;
        foreach(var widget in IslandPanelPresentation.Widgets(app.Settings))
        {
            Border card;
            switch(widget.Id)
            {
                case "media":
                    title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;artist.TextWrapping=TextWrapping.NoWrap;artist.TextTrimming=TextTrimming.CharacterEllipsis;artist.Margin=new(0,4,0,0);
                    var art=new Border{CornerRadius=new(13),Child=WrapArtwork(artwork),ClipToBounds=true,Margin=new(0,0,14,0)};art.SizeChanged+=(_,_)=>art.Clip=new RectangleGeometry(new Rect(0,0,art.ActualWidth,art.ActualHeight),13,13);
                    var mediaGrid=IslandMediaPresentation.Track(art,WrapTitle(title),WrapTitle(artist));
                    (previous,play,next)=IslandMediaPresentation.Transport("play",false,()=>_=app.Media.Command("previous"),()=>_=app.Media.Command("toggle"),()=>_=app.Media.Command("next"));playIcon="";
                    var transport=UI.Row(previous,play,next);transport.HorizontalAlignment=HorizontalAlignment.Center;transport.Margin=new(0,10,0,2);UI.LocalizedName(sessions,"Media session");sessions.ToolTip=Localization.Text("Choose a media app");sessions.Margin=new(0,6,0,0);
                    card=UI.Card(Localization.Text("Now playing"),mediaGrid,transport,sessions);break;
                case "volume":
UI.LocalizedName(volume,"Windows volume");volume.Margin=new(12,0,10,0);mute=Icons.Button("volume","Mute or unmute",()=> {app.Audio.ToggleMute();Update();},false,30);mute.Background=Brushes.Transparent;mute.Padding=new(4);mute.Margin=new(0);muteIcon="";
                    var audioOutput=UI.CaptionButton("",OpenAudioMenu);audioOutput.Content=volumeText;audioOutput.MinHeight=28;audioOutput.Padding=new(5);UI.LocalizedName(audioOutput,"Audio devices and microphone");var audioRow=new DockPanel();DockPanel.SetDock(mute,Dock.Left);audioRow.Children.Add(mute);DockPanel.SetDock(audioOutput,Dock.Right);audioRow.Children.Add(audioOutput);audioRow.Children.Add(volume);card=UI.Card(Localization.Text("Volume"),audioRow);break;
                case "voice":card=UI.Card(Localization.Text("Voice companion"),new AssistantVoiceView(app));break;
                case "stopwatch":card=UI.Card(Localization.Text("Stopwatch"),new StopwatchView(app));break;
                case "timer":card=UI.Card(Localization.Text("Timer"),new CountdownView(app,false,false));break;
                case "focus":card=UI.Card(Localization.Text("Focus"),new CountdownView(app,true,false));break;
                case "clock":date.Margin=new(0,6,0,2);card=UI.Card(Localization.Text("Local time"),clock,date);break;
                case "system":cpuBar.Foreground=ramBar.Foreground=Brushes.White;cpuBar.Background=ramBar.Background=UI.Brush("#3A3A3C");card=UI.Card(Localization.Text("System"),cpu,cpuBar,ram,ramBar);break;
                case "battery":card=UI.Card(Localization.Text("Battery"),battery);batteryCard=card;break;
                case "shortcuts":
                    var shortcuts=new WrapPanel();foreach(var shortcut in app.Settings.Shortcuts){var button=LaunchButton(shortcut);shortcuts.Children.Add(button);}card=UI.Card(Localization.Text("Quick launch"),UI.CaptionButton("Search commands  ·  Ctrl+K",()=>ShowCommands()),shortcuts);break;
                case "tools":card=UI.Card(Localization.Text("Tools"),BuildToolsPage());break;
                case "quick-access":card=UI.Card(null,BuildQuickAccessPage(false));break;
                default:if(Settings.ToolNames.ContainsKey(widget.Id)){string toolId=widget.Id;card=UI.Card(Localization.Text(Settings.ToolNames[toolId]),UI.Button(Localization.Text("Open ")+Localization.Text(Settings.ToolNames[toolId]),()=>ShowTools(toolId)));}else continue;break;
            }
            IslandPanelPresentation.SizeClassicCard(card,widget.Id,bodyWidth);
            widgets.Children.Add(card);
            bodyReflow.Add(()=>{IslandPanelPresentation.SizeClassicCard(card,widget.Id,bodyWidth);widgets.Width=bodyWidth+10;});
        }
    }
    public void Reveal(bool activate=true)
    {
        if(gameSuppressed)return;
        mediaControls?.Close(false);assistantPendingReply=null;HideAssistantPeek();
        EnsureBody();Dimensions();
        HideNotice();EndPeekGesture();StopHoverTimers();automaticPreview=false;activityDismiss.Stop();previewKind=activityTitle=activityDetail="";userHidden=false;app.Previews?.SetHidden(false);RememberExternalForeground();visibilityOverride=lastExternalForeground;revealOverride=visibilityOverride!=IntPtr.Zero;environmentHidden=false;SetTucked(false);Show();Position();if(expanded){if(activate)Activate();return;}expanded=true;peeking=false;SyncLyrics();RefreshNoticeEdge();peekPanel.Visibility=Visibility.Collapsed;compact.IsHitTestVisible=true;Motion.Fade(compact,1,120);Dimensions();
        // The layered HWND stays fixed across all three states; only its alpha contour changes.
        scroll.Visibility=Visibility.Visible;scroll.IsHitTestVisible=true;
        ConfigurePerformance();motion.Go(surface,IslandSurface.SurfaceWidthProperty,expandedWidth,OpenCloseSpeed.Open(app.Settings));motion.Go(surface,IslandSurface.SurfaceHeightProperty,expandedHeight,OpenCloseSpeed.Open(app.Settings));motion.OnComplete(()=>{});
        motion.Go(surface,IslandSurface.GlassLiftProperty,1,OpenCloseSpeed.Open(app.Settings));WakeLiveRendering();
        Motion.Fade(scroll,1,Math.Min(260,app.Settings.AnimationMs));Motion.To(bodySlide,TranslateTransform.YProperty,0,320);
        if(activate){Activate();if(app.Settings.CompactLayout && compactTabs.TryGetValue(activePage,out var focusTab))focusTab.Focus();else scroll.Focus();}ArmExpandedOutsideClick();Update();QueueModeContrastSample();
    }
    private void ArmExpandedOutsideClick(bool isolatedSynthetic=false)
    {
        outside?.Dispose();outside=null;
        if(quickAccessPickerDepth>0 || !IsVisible || !expanded || DiagnosticRun && !isolatedSynthetic)return;
        outside=new OutsideClick(this,()=>{if(quickAccessPickerDepth==0)DismissMediaOrCollapse();},p=>VisiblePoint(p) || OwnedPopupOpen,WakeLiveRendering,isolatedSynthetic:isolatedSynthetic);
        outside.SetPointerWakeEnabled(OutsidePointerNeedsWake);
    }
    public void Collapse()
    {
        ResetQuickAccess();StopLyricsProbe();
        mediaControls?.Close(false);HideAssistantPeek();ReleaseRevealOverride();
        shelfDropBrowsing=false;
        if(hoverPanelWidget!=null){hoverPanelWidget=null;bodyDirty=true;}
        InvalidateSystemMonitor();
        HideNotice();EndPeekGesture();StopHoverTimers();FlushNotes();automaticPreview=false;activityDismiss.Stop();previewKind=activityTitle=activityDetail="";foreach(var label in marqueeLabels.Values)label.Reset();if(!expanded && !peeking){ApplyEnvironmentTuck();return;}expanded=false;peeking=false;UpdateAmbientMotion();UpdateClosedMediaIcon();outside?.Dispose();outside=null;peekPanel.IsHitTestVisible=false;Motion.Fade(peekPanel,0,90);compact.IsHitTestVisible=true;Motion.Fade(compact,1,120);scroll.IsHitTestVisible=false;Motion.Fade(scroll,0,100);Motion.To(bodySlide,TranslateTransform.YProperty,-8,150);
        motion.Go(surface,IslandSurface.SurfaceWidthProperty,ClosedSurfaceWidth,OpenCloseSpeed.Close(app.Settings));motion.Go(surface,IslandSurface.SurfaceHeightProperty,app.Settings.Height,OpenCloseSpeed.Close(app.Settings));
        motion.Go(surface,IslandSurface.GlassLiftProperty,0,OpenCloseSpeed.Close(app.Settings));
        CloseMixer();
        RefreshAssistantCharacter();
        RefreshNoticeEdge();QueueNoticeBanner();
        if(TuckRequested){ApplyEnvironmentTuck();return;}
        motion.OnComplete(()=> {if(expanded || peeking)return;peekPanel.Visibility=Visibility.Collapsed;assistantPeek.Visibility=Visibility.Collapsed;scroll.Visibility=Visibility.Collapsed;SyncAssistantVisibility();});
    }
    public void ToggleVisibility()=>SetVisibility(userHidden || !IsVisible);
    private void SetVisibility(bool show)
    {
        FinishFileDrop(false);
        RememberExternalForeground();
        Collapse();userHidden=!show;
        visibilityOverride=show?lastExternalForeground:IntPtr.Zero;revealOverride=false;
        environmentHidden=false;SetTucked(false);
        app.Previews?.SetHidden(!show);if(!show){app.HideAssistant();HideVolumeFeedback();noticeWindow?.Dismiss();}if(show&&!gameSuppressed){Show();Position();}else Hide();
    }
    private IntPtr visibilityOverride,lastExternalForeground;
    private IntPtr RememberExternalForeground()
    {
        var foreground=ExternalForegroundForRules();
        lastExternalForeground=VisibilityPolicy.LatestExternalForeground(foreground,lastExternalForeground,Native.IsExternalWindow(lastExternalForeground));
        return foreground;
    }
    internal bool EnvironmentHidden=>TuckRequested;
    internal bool UserHidden=>userHidden;
    internal IntPtr VisibilityOverride=>visibilityOverride;
    private void UpdateDockBoundary()
    {
        double inset=Math.Max(0,(ActualWidth-PaintedWidth)/2),width=Math.Max(0,ActualWidth),height=Math.Max(0,ActualHeight);
        var rect=app.Settings.DockEdge switch
        {
            "Bottom"=>new Rect(0,0,width,Math.Max(0,PaintedHeight)),
            "Left"=>new Rect(inset,0,Math.Max(0,width-inset),height),
            "Right"=>new Rect(0,0,Math.Min(width,inset+PaintedWidth),height),
            _=>new Rect(0,0,width,height)
        };
        if(dockBoundary.Rect!=rect)dockBoundary.Rect=rect;
    }
    private double positionScale=1;
    private System.Drawing.Rectangle positionBounds;
    private bool positionContextReady;
    private void Position()=>PositionCore(false);
    private void PositionCore(bool contourOnly)
    {
        if(hwnd==IntPtr.Zero || positioning)return;UpdateDockBoundary();positioning=true;
        try{var s=app.Settings;
            // Contour animation changes only painted geometry. Monitor/DPI discovery
            // belongs to placement, display, settings and follow events, not each frame.
            if(!contourOnly || !positionContextReady){var screen=Native.ChooseScreen(s);positionScale=Native.Scale(screen);positionBounds=s.DockEdge=="Top"?screen.Bounds:screen.WorkingArea;positionContextReady=true;}
            var scale=positionScale;var b=positionBounds;Native.GetWindowRect(hwnd,out var current);
            // A new scale of Windows can leave the window its old pixels while Width is right already: the open island was cut off.
            bool stale=!contourOnly && VisualTreeHelper.GetDpi(this).DpiScaleX==scale && (Math.Abs(current.Right-current.Left-Width*scale)>2 || Math.Abs(current.Bottom-current.Top-Height*scale)>2);
            var width=(int)Math.Ceiling((stale?Width:ActualWidth)*scale);var height=(int)Math.Ceiling((stale?Height:ActualHeight)*scale);if(width<1 || height<1)return;
            var point=MonitorFollowPolicy.Place(s,b,scale,width,Math.Min(height,(int)Math.Ceiling(PaintedHeight*scale)),TuckRequested,(int)Math.Ceiling(PaintedWidth*scale));if(followMoving){followTarget=point;return;}if(stale || current.Left!=point.X || current.Top!=point.Y)Native.SetWindowPos(hwnd,new IntPtr(-1),point.X,point.Y,width,height,stale?0x0010u:0x0010|0x0001);
        }finally{positioning=false;SyncPowerCountdown();}
    }
    public void CheckEnvironment()
    {
        if(dockEditing||gameSuppressed)return;
        if(DiagnosticRun && (environmentVisibility?.Current.Sequence??0)==0 && !diagnosticForeground.HasValue && !manualTuck && !app.Settings.AlwaysTucked){Position();return;}
        VisibilitySnapshot? shared=null;
        if(!DiagnosticRun||(environmentVisibility?.Current.Sequence??0)>0)
        {
            var visibility=environmentVisibility??VisibilityCoordinator.For(app);
            if(!DiagnosticRun&&!visibility.IsDispatching){visibility.Request();return;}shared=visibility.Current;
        }
        var foreground=shared?.ExternalForeground??RememberExternalForeground();
        if(shared!=null)lastExternalForeground=shared.RuleWindow;
        if(userHidden)return;
        visibilityOverride=VisibilityPolicy.RetainOverride(visibilityOverride,foreground);
        // Every automatic surface evaluates the same retained foreground sample.
        var ruleWindow=DiagnosticRun?foreground:shared?.RuleWindow??VisibilityPolicy.RuleWindow(foreground,lastExternalForeground,Native.ForegroundIsTransientShellOrOwn());
        bool hide=visibilityOverride==IntPtr.Zero && (shared?.Covers(Native.ChooseScreen(app.Settings),app.Settings.HideFullscreen,app.Settings.HideMaximized)??Native.ShouldHideOn(Native.ChooseScreen(app.Settings),ruleWindow,app.Settings.HideFullscreen,app.Settings.HideMaximized));
        if(!hide&&visibilityOverride==IntPtr.Zero&&app.Settings.HideOverApps.Count>0&&ruleWindow!=IntPtr.Zero)
            hide=ForcedHidePolicy.ListedApp(app.Settings.HideOverApps,WindowProcess.Executable(ruleWindow))&&
                Forms.Screen.FromHandle(ruleWindow).DeviceName==Native.ChooseScreen(app.Settings).DeviceName;
        hide|=visibilityOverride==IntPtr.Zero&&shared is {ForcedTuck:true}&&shared.Monitor==Native.ChooseScreen(app.Settings).DeviceName;
        environmentHidden=hide;
        if(TuckRequested)
        {
            bool engaged=DiagnosticRun&&DiagnosticVisibilityEngaged.HasValue?DiagnosticVisibilityEngaged.Value:fileDragActive || forcedAway&&noticeShowing || PointerInside() || PeekInteractionActive || IsMouseCaptureWithin || (expanded && IsKeyboardFocusWithin);
            if(AutoTuckPolicy.ShouldTuck(TuckRequested,userHidden,expanded,peeking,engaged)){Collapse();ApplyEnvironmentTuck();}
        }
        else SetTucked(false);
        Position();
    }
    private void Update()
    {
        if(!IsVisible || userHidden || IsTucked)
        {
            if(FeedbackAudioChanged())UpdateAudioFeedback();
            return;
        }
        var change=app.CurrentUpdate;
        if(change is RuntimeChange.Productivity or RuntimeChange.Calendar)
        {
            if(peeking && OverlayUpdatePolicy.Peek(change,peekId))UpdatePeek();
            if(change==RuntimeChange.Calendar)SyncAssistantVisibility();
            return;
        }
        var now=DateTimeOffset.Now;bool mediaChanged=OverlayUpdatePolicy.Media(change),clockChanged=OverlayUpdatePolicy.Clock(change),audioChanged=OverlayUpdatePolicy.Audio(change)||FeedbackAudioChanged();
        if((change&(RuntimeChange.Media|RuntimeChange.Countdown|RuntimeChange.Settings))!=0)CheckSmartActivities();
        if(OverlayUpdatePolicy.Power(change)||mediaChanged)ConfigurePerformance();
        // UpdateAlbumTint already refreshes ambient motion.
        if(mediaChanged)UpdateAlbumTint();else UpdateAmbientMotion();
        if(audioChanged)UpdateAudioFeedback();if(clockChanged)RefreshIdleDock();
        bool On(string id)=>app.Settings.Widgets.Any(w=>w.Id==id && w.Enabled);
        var countdown=IslandCountdownPolicy.Select(app.Session.Focus,IslandClock("focus"),app.Session.Timer,IslandClock("timer"),now);bool feedbackVisible=FeedbackVisible;
        SyncAssistantVisibility();UpdateClosedMediaIcon();if(mediaChanged)RefreshAssistantVisuals();
        if(clockChanged){Motion.Text(compactClock,now.ToString(app.Settings.Clock24Hour?"HH:mm":"h:mm tt"));UpdateRoadmapStatus(now);}
        SetClosedSummary(feedbackVisible?feedbackText:app.Notifications.Current is InternalNotice notice?"● "+notice.Title:RecordingOnIsland?"":countdown!=null?IslandCountdownPolicy.ClosedSummary(countdown,countdown==app.Session.Focus,now):ClosedProgressActive?ClosedProgressText:ClosedContent is {} content?ClosedContentText(content):ClosedVoiceActivity?ClosedVoiceLabel:ClosedMediaActive?ClosedMediaText:"");
        if(!liveRendering && !AudioVisualDemand){var session=ActiveCountdown();activity.Sample(0,1,session?.Progress(now)??0,session!=null,session==app.Session.Focus,false,0);}
        UpdateProgressStrip();WakeLiveRendering();ApplyTitleTypography(!feedbackVisible && countdown==null && On("media") && app.Media.Available);
        if(peeking && OverlayUpdatePolicy.Peek(change,peekId))UpdatePeek(false);
        if(OverlayUpdatePolicy.Mixer(change))UpdateMixer();
        if(OverlayUpdatePolicy.Monitor(change))UpdateSystemMonitor();
        if(!expanded)return;updating=true;
        try{
            if(mediaChanged)
            {
            SyncLyrics();SwapText(title,app.Media.Title);SwapText(artist,app.Media.Artist);SwapArtwork(artwork,app.Media.Artwork);artwork.Visibility=app.Media.Artwork==null?Visibility.Collapsed:Visibility.Visible;
            if(play!=null){var icon=app.Media.Playing?"pause":"play";if(playIcon!=icon){playIcon=icon;play.Content=Icons.Create(icon,20,play.Foreground);}play.IsEnabled=app.Media.CanToggle;next.IsEnabled=app.Media.CanNext;previous.IsEnabled=app.Media.CanPrevious;}
            var key=string.Join("|",app.Media.Sessions.Select(s=>s.SourceAppUserModelId));bool sessionsChanged=key!=sessionKey;if(sessionsChanged){sessionKey=key;sessions.Items.Clear();foreach(var session in app.Media.Sessions)sessions.Items.Add(MediaService.SessionName(session));}sessions.SelectedIndex=app.Media.Sessions.FindIndex(s=>s.SourceAppUserModelId==app.Media.Selected?.SourceAppUserModelId);var sessionVisibility=app.Media.Sessions.Count>1?Visibility.Visible:Visibility.Collapsed;bool sessionLayoutChanged=sessions.Visibility!=sessionVisibility;sessions.Visibility=sessionVisibility;
            if((sessionsChanged || sessionLayoutChanged) && app.Settings.CompactLayout){Dimensions();motion.Go(surface,IslandSurface.SurfaceHeightProperty,expandedHeight,Math.Min(300,app.Settings.AnimationMs));motion.OnComplete(()=>{});}
            }
            if(clockChanged){Motion.Text(clock,now.ToString(app.Settings.Clock24Hour?(app.Settings.ClockSeconds?"HH:mm:ss":"HH:mm"):(app.Settings.ClockSeconds?"h:mm:ss tt":"h:mm tt"),Localization.DisplayCulture));date.Visibility=app.Settings.ShowDate?Visibility.Visible:Visibility.Collapsed;Motion.Text(date,now.ToString("ddd, dd MMM",Localization.DisplayCulture));}
            if((change&(RuntimeChange.System|RuntimeChange.Settings))!=0){cpu.Text=Localization.Format("CPU  {0:0}%", app.Usage.cpu);ram.Text=Localization.Format("RAM  {0:0.0}/{1:0.0} GB", app.Usage.used, app.Usage.total);Motion.Progress(cpuBar,app.Usage.cpu);Motion.Progress(ramBar,app.Usage.total>0?app.Usage.used/app.Usage.total*100:0);}
            if(audioChanged)
            {
                if(!volume.IsMouseCaptureWithin && !volume.IsKeyboardFocusWithin)volume.Value=app.Audio.Volume*100;volume.IsEnabled=app.Audio.Available;Motion.Text(volumeText,app.Audio.Available?Localization.Format("{0:0}%", app.Audio.Volume*100):Localization.Text("—"));volume.ToolTip=app.Audio.Device;
                var currentMute=app.Audio.Muted?"muted":"volume";if(mute!=null && muteIcon!=currentMute){muteIcon=currentMute;mute.Content=Icons.Create(currentMute,18);}
            }
            if(OverlayUpdatePolicy.Power(change))
            {
                var power=Forms.SystemInformation.PowerStatus;bool hasBattery=(power.BatteryChargeStatus & Forms.BatteryChargeStatus.NoSystemBattery)==0 && power.BatteryChargeStatus!=Forms.BatteryChargeStatus.Unknown;if(batteryCard!=null)batteryCard.Visibility=hasBattery?Visibility.Visible:Visibility.Collapsed;Motion.Text(battery,Localization.Format("{0:0}% · ", power.BatteryLifePercent*100)+(power.PowerLineStatus==Forms.PowerLineStatus.Online?Localization.Text("Charging"):Localization.Text("Battery")));
            }
            if(audioChanged || mediaChanged)RefreshMediaControls(mediaChanged);
            if(OverlayUpdatePolicy.Timeline(change))UpdateTimeline();
        }finally{updating=false;}
    }
    public void Cleanup(){CleanupIslandMaterial();CleanupPowerCountdown();StopEnvironmentWatch();app.SettingsChanged-=ConfigureEnvironmentWatch;StopClosedLyrics();displayRecoveryDisposed=true;StopFollowSlide();app.SettingsChanged-=InvalidateHoverDeck;CleanupAssistantIsland();pointerCheck.Stop();app.SettingsChanged-=ConfigureDisplayFollow;app.SettingsChanged-=RefreshDockHandles;shelfThumbnails.Clear();CleanupInteractionFeatures();StopFeedback();StopSystemMonitor();FlushNotes();app.Productivity.Changed-=ProductivityChanged;app.Calendar.Changed-=CalendarChanged;app.Awake.Changed-=AwakeChanged;activityDismiss.Stop();if(hotkeyRegistered)UnregisterHotKey(hwnd,HotkeyId);if(visibilityHotkeyRegistered)UnregisterHotKey(hwnd,VisibilityHotkeyId);if(tuckHotkeyRegistered)UnregisterHotKey(hwnd,TuckHotkeyId);hotkeyRegistered=visibilityHotkeyRegistered=tuckHotkeyRegistered=false;StopHoverTimers();liveTick.Stop();StopLiveRendering();seekDelay.Stop();tuckMotion.Dispose();motion.Dispose();outside?.Dispose();app.SettingsChanged-=ApplySettings;app.Updated-=Update;Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplayChanged;}
}

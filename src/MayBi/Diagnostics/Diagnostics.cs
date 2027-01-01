using System;

using System.Collections.Generic;

using System.Diagnostics;

using System.IO;

using System.Linq;

using System.Threading.Tasks;

using System.Windows;

using System.Windows.Automation;

using System.Windows.Controls;

using System.Windows.Interop;

using System.Windows.Media;

using System.Windows.Media.Imaging;



namespace MayBi;



internal static class Diagnostics

{

    public static async Task Run(App app,OverlayWindow overlay,string directory)

    {

        Directory.CreateDirectory(directory);var report=new List<string>();int failures=0;

        // Integration checks reach every Settings control; the gallery covers the essentials view.
        app.Settings.SettingsShowAll=!Environment.GetCommandLineArgs().Contains("--settings-gallery-only");

        // Ignore physical input only inside this temporary diagnostic application's UI.

        // Programmatic RaiseEvent/Focus and native geometry checks remain available.

        var diagnosticArguments=Environment.GetCommandLineArgs();
        bool stageFixture=diagnosticArguments.Contains("--isolated-diagnostics")&&diagnosticArguments.Contains("--may-dock-only")&&
            diagnosticArguments.Contains("--interactive-stage-test");
        bool libraryInputFixture=diagnosticArguments.Contains("--library-live-input-only")&&
            MayFinderCompositionDiagnostics.CanRunVisibleFixture(diagnosticArguments);

        void IsolateInput(object sender,System.Windows.Input.PreProcessInputEventArgs e)
        {
            var input=e.StagingItem.Input;
            if(stageFixture&&input is System.Windows.Input.MouseEventArgs&&MayDockDiagnostics.StageInputPrompt is {IsActive:true,IsVisible:true} prompt&&
                new Rect(prompt.RenderSize).Contains(System.Windows.Input.Mouse.GetPosition(prompt)))return;
            if(libraryInputFixture&&(input is System.Windows.Input.KeyEventArgs or System.Windows.Input.TextCompositionEventArgs)&&
                LibraryLiveInputDiagnostics.InputWindow is {IsActive:true,IsVisible:true} library&&
                Native.GetForegroundWindow()==new WindowInteropHelper(library).Handle)return;
            if(input is System.Windows.Input.MouseEventArgs or System.Windows.Input.KeyEventArgs or System.Windows.Input.TextCompositionEventArgs)e.Cancel();
        }
        bool keyboardFixture=diagnosticArguments.Contains("--isolated-diagnostics")&&diagnosticArguments.Contains("--native-settings-uia-only")&&
            diagnosticArguments.Contains("--settings-uia-keyboard");
        if(!keyboardFixture)System.Windows.Input.InputManager.Current.PreProcessInput+=IsolateInput;

        void Check(string name,bool result) {string line=(result?"PASS  ":"FAIL  ")+name;report.Add(line);File.AppendAllText(Path.Combine(directory,"checks-progress.txt"),line+Environment.NewLine);if(!result)failures++;}

        Button ActionButton(string name)

        {

            var matches=Descendants(overlay).OfType<Button>().Where(b=>AutomationProperties.GetName(b)==name).ToArray();

            var tabs=(Dictionary<string,Button>)typeof(OverlayWindow).GetField("compactTabs",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(overlay)!;

            var actions=matches.Where(b=>!tabs.Values.Contains(b)).ToArray();return actions.Length==1?actions[0]:matches.Single();

        }

        TextBox Entry(string name)=>Descendants(overlay).OfType<TextBox>().Single(t=>UI.Identity(t)==name);

        void Click(string name)

        {

            if(name.StartsWith("Delete event "))

            {

                var more=ActionButton("Event actions · "+name[13..]);more.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));var menu=more.ContextMenu!;menu.Items.OfType<MenuItem>().Single(i=>AutomationProperties.GetName(i)==name).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));menu.IsOpen=false;return;

            }

            ActionButton(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        }

        async Task<bool> WaitUntil(Func<bool> condition,int timeoutMs=3000)

        {var wait=Stopwatch.StartNew();while(!condition() && wait.ElapsedMilliseconds<timeoutMs)await Task.Delay(50);return condition();}

        ScrollViewer OuterScroll(DependencyObject child)

        {for(var parent=VisualTreeHelper.GetParent(child);parent!=null;parent=VisualTreeHelper.GetParent(parent))if(parent is ScrollViewer viewer)return viewer;throw new InvalidOperationException("Missing island scroll viewer.");}

        void Capture(FrameworkElement element,string name)

        {

            element.UpdateLayout();var bmp=new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth),(int)Math.Ceiling(element.ActualHeight),96,96,PixelFormats.Pbgra32);bmp.Render(element);

            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));using var stream=File.Create(Path.Combine(directory,name+".png"));encoder.Save(stream);

        }

        void CaptureContour(string name)

        {

            overlay.UpdateLayout();var full=new RenderTargetBitmap((int)Math.Ceiling(overlay.ActualWidth),(int)Math.Ceiling(overlay.ActualHeight),96,96,PixelFormats.Pbgra32);full.Render(overlay);

            int width=Math.Min(full.PixelWidth,(int)Math.Ceiling(overlay.PaintedWidth)),height=Math.Min(full.PixelHeight,(int)Math.Ceiling(overlay.PaintedHeight));

            var cropped=new CroppedBitmap(full,new Int32Rect(Math.Max(0,(full.PixelWidth-width)/2),0,width,height));

            var drawingVisual=new DrawingVisual();using(var drawing=drawingVisual.RenderOpen()){drawing.DrawRectangle(UI.Brush("#3C4250"),null,new Rect(0,0,width+32,height+20));drawing.DrawImage(cropped,new Rect(16,0,width,height));}

            var bitmap=new RenderTargetBitmap(width+32,height+20,96,96,PixelFormats.Pbgra32);bitmap.Render(drawingVisual);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var file=File.Create(Path.Combine(directory,name+".png"));encoder.Save(file);

        }

        try

        {

            overlay.DiagnosticRun=true;app.Settings.SmartActivities=false;
            // The older fixtures describe the theme-colored tiles; the dark squares have a preview of their own.
            app.Settings.MiniWidgetLook="Classic";app.Settings.MiniWidgetValuesBelow=false;
            if(Environment.GetCommandLineArgs().Contains("--panel-navigation-only")){await PanelNavigationDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--expanded-features-only")){await ExpandedFeatureDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--capture-expansion-only")){var args=Environment.GetCommandLineArgs();int at=Array.IndexOf(args,"--capture-expansion-video");await CaptureExpansionDiagnostics.Run(app,directory,at>=0&&at+1<args.Length?args[at+1]:null,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--mode-features-only")){await ModeFeaturesDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--organization-features-only")){await OrganizationFeatureDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--profile-preview-only")){await ProfilePreviewDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--remaining-preview-only")){await RemainingPreviewDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--adaptive-island-only")){await AdaptiveIslandDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--quick-access-inline-only")){await QuickAccessInlineDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--quick-access-picker-only")){await QuickAccessPickerDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--quick-access-operations-only")){await QuickAccessOperationsDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--workspace-audio-only")){await NativeWorkspaceAudioDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--quick-access-only")){await QuickAccessDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--closed-clock-only")){await ClosedClockDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--karaoke-preview-only")){await KaraokeDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--volume-indicators-only")){await VolumeIndicatorDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--desktop-context-menu-only")){await DesktopContextMenuDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--desktop-effects-only")){await DesktopEffectsDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--library-wallpaper-motion-only")){await LibraryWallpaperMotionDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--library-live-input-only")){await LibraryLiveInputDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--library-shared-icons-only")){await SharedLibraryIconsDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--appearance-port-only")){await AppearancePortDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--activity-carousel-only")){await ActivityCarouselDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--capsule-repair-only")){await CapsuleRepairDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--capsule-glass-recovery-only")){await CapsuleGlassRecoveryDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--media-look-only")){await MediaLookDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--spark-look-only")){await SparkLookDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--pet-characters-only")){await PetCharactersDiagnostics.Run(app,Path.Combine(directory,"pet-characters"),Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--quick-setup-only")){await QuickSetupDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--right-capsule-only")){await MayFinderRightCapsuleDiagnostics.Run(app,overlay,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--start-icons-only")){await StartIconDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--new-tools-only")){await NewToolsDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--mayfinder-tray-only")){await MayFinderTrayViewDiagnostics.Run(Check,directory);return;}
            if(Environment.GetCommandLineArgs().Contains("--pin-hide-only")){await MayFinderPinHideDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--visibility-sync-only")){await VisibilitySyncDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--panel-motion-only")){await PanelMotionDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--capsule-sizing-only")){await MayFinderCapsuleSizingDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--settings-dropdowns-only")){await SettingsDropdownDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--monitoring-placement-only")){await MayFinderMonitoringPlacementDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--disk-monitoring-only")){await MayFinderDiskDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--disk-activity-repair-only")){await DiskActivityRepairDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--edge-monitoring-only")){await MayFinderEdgeDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--mayfinder-reading-native-only")){await MayFinderReadingCompositionDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--island-native-material-only")){await MayFinderCompositionDiagnostics.VerifyNativeIslandMaterial(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--mayfinder-island-material-only")){await MayFinderCompositionDiagnostics.VerifyIslandMaterial(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--mayfinder-composition-only")){await MayFinderCompositionDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--attention-preview-only")){await Task.Delay(800);await AttentionPreviewDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--widget-look-preview-only")){await Task.Delay(800);await WidgetLookPreviewDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--notice-preview-only")){await Task.Delay(800);await NoticePreviewDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--glass-preview-only")){await GlassPreviewDiagnostics.Run(app.Settings,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--weather-preview-only")){await WeatherPreviewDiagnostics.Run(directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--live-lock-preview-only")){await LiveLockPreviewDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--frame-glow-preview-only")){await FrameGlowPreviewDiagnostics.Run(app.Settings,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--liquid-glass-preview-only")){await LiquidGlassPreviewDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--monitoring-panels-preview-only")){await Task.Delay(800);await MonitoringPanelPreviewDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--mayfinder-only")){await MayFinderDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--phone-link-routes-live")){await PhoneLinkLiveRouteDiagnostics.Run(app,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--may-finder-multimonitor-only")){await MayFinderMultimonitorDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--stage-monitors-native-only"))
            {
                MayDockDisplayProfileDiagnostics.Run(app,Check);
                await MayStageMonitorNativeDiagnostics.Run(app,directory,Check);
                return;
            }
            if(Environment.GetCommandLineArgs().Contains("--may-dock-only")){await MayDockDiagnostics.Run(app,directory,Check);MayDockDisplayProfileDiagnostics.Run(app,Check);await DockAppGroupDiagnostics.Run(app,directory,Check);NativeDockDragDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--native-dock-drag-only")){NativeDockDragDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--stage-real-press-only")){await StageRealPressDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--stage-collections-only")){await MayStageCollectionsDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--stage-edges-only")){await MayStageEdgeDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--context-menu-material-only")){await ContextMenuMaterialDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--dock-menu-only")){await MayDockMenuDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--dock-cards-only")){await DockCardsDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--strip-only")){await MayFinderStripDiagnostics.Run(app,overlay,directory,Check);await QuickFindDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--start-previews-only")){await StartPreviewDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--quick-menu-only")){await QuickMenuDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--corner-start-only")){await CornerStartDiagnostics.Run(app,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--russian-ui-only")){await RussianUiDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--lyrics-language-live-only")){await LyricsPopoverDiagnostics.RunLanguageLive(app,directory);return;}
            if(Environment.GetCommandLineArgs().Contains("--lyrics-automatic-live-only")){await LyricsPopoverDiagnostics.RunAutomaticLive(app,directory);return;}
            if(Environment.GetCommandLineArgs().Contains("--lyrics-provider-live-only")){await LyricsPopoverDiagnostics.RunLive(app,directory);return;}
            if(Environment.GetCommandLineArgs().Contains("--lyrics-popover-only")){await LyricsPopoverDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--lyrics-power-ui-only")){await LyricsPowerDiagnostics.Run(app,overlay,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--closed-lyrics-fallback-only")){await ClosedLyricsFallbackDiagnostics.Run(app,overlay,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--removed-activities-only")){await RemovedActivitiesDiagnostics.Run(app,overlay,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--assistant-transform-only")){await AssistantTransformDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--hover-responsiveness-only")){await HoverResponsivenessDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--recent-ux-only")){await RecentUxDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--welcome-only")){await WelcomeDiagnostics.Run(app,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--quiet-ambient-only")){await QuietAmbientDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--ux-completion-only")){await UxCompletionDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--speech-storage-only")){await SpeechStorageDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--voice-layout-only")){await VoiceLayoutDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--stability-only")){await StabilityDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--production-ui-only")){await ProductionUiDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--production-weather-only")){await ProductionUiDiagnostics.Run(app,overlay,directory,Check,weatherOnly:true);return;}
            if(Environment.GetCommandLineArgs().Contains("--island-weather-only")){await IslandWeatherDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--assistant-presentation-only")){await AssistantPresentationDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--media-session-only")){await MediaFixture.Verify(app,directory,Check,line=>report.Add(line));return;}

            if(Environment.GetCommandLineArgs().Contains("--media-footer-only")){await MediaFooterDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--minimal-widgets-only")){await MinimalWidgetsDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--compact-edge-pins-only")){CompactEdgePinsDiagnostics.Run(directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--mini-widget-settings-only")){await MiniWidgetSettingsDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--compact-widget-styles-only")){await CompactWidgetStylesDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--island-status-only")){await StatusTabDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--reactive-ambient-only")){await ReactiveAmbientDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--premium-experience-only")){await PremiumExperienceDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--premium-notifications-only")){await Stage4Diagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--countdown-panel-only")){await CountdownPanelDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--visual-polish-only")){await VisualPolishDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--visual-polish-matrix")){await IntegrationSettingsDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--scroll-lyrics-only")){await ScrollLyricsDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--closed-waveform-only")){await ClosedWaveformDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--media-ux-only")){await MediaExperienceDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--media-workspace-only")){await MediaWorkspaceDiagnostics.Run(app,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--assistant-character-only")){await AssistantCharacterDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--assistant-history-only")){await AssistantIslandDiagnostics.RunHistory(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--assistant-island-only")){await AssistantIslandDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--interaction-classic-mixer-only")){await InteractionHotfixDiagnostics.RunClassicMixer(app,overlay,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--interaction-tuck-hide-only")){await InteractionHotfixDiagnostics.RunTuckHide(app,overlay,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--interaction-hotfix-only")){await InteractionHotfixDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--start-splash-only")){StartSplashDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--setup-look-only")){await SetupLookDiagnostics.Run(directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--showcase")){await ShowcaseDiagnostics.Run(app,overlay,directory);return;}

            if(Environment.GetCommandLineArgs().Contains("--island-pages-only")){await Task.Delay(500);await IslandPagesDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--caption-preview-only")){await Task.Delay(500);await CaptionPreviewDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--progress-preview-only")){await Task.Delay(500);await ProgressPreviewDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--stage6-only")){await Task.Delay(500);await Stage6Diagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--start-perf-only")){await StartPerformanceDiagnostics.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--start-design-only")){await StartVisualDiagnostics.Run(app,directory,Check);return;}
            if(diagnosticArguments.Contains("--assistant-look-only")){await AssistantLookDiagnostics.Run(app,directory,Check);return;}
            if(diagnosticArguments.Contains("--selected-text-look-only")){await SelectedTextLookDiagnostics.Run(app,directory,Check);return;}
            if(diagnosticArguments.Contains("--run-dialog-only")){await RunDialogDiagnostics.Run(app,directory,Check);return;}
            if(diagnosticArguments.Contains("--spark-rim-native-only")){await StartSparkRimNativeDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--start-expedition-only")){await StartExpeditionDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--island-spark-walk-only")){await IslandSparkWalkDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--pet-animation-preview-only")){await PetAnimationPreviewDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--power-drop-only")){await PowerCountdownDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--start-accessibility-stress")){await StartAccessibilityStress.Run(app,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--notification-center-only")){await Task.Delay(400);await NotificationCenterDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--wallpaper-only")){await WallpaperDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--web-wallpaper-only")){await WebWallpaperDiagnostics.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--link-wallpaper-only")){await LinkWallpaperDiagnostics.Run(overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--scene-wallpaper-only")){await SceneWallpaperDiagnostics.Run(overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--shell-content-only")){await ShellContentDiagnostics.Run(app,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--monitoring-performance-only")){await MonitoringPerformanceDiagnostics.Run(app,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--settings-controls-audit")){await SettingsControlsAudit.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--settings-shots")){await SettingsControlsAudit.Shots(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--settings-input-probe")){await SettingsInputProbe.Run(app,overlay,directory,Check);return;}
            if(Environment.GetCommandLineArgs().Contains("--game-mode-preview-only")){await GameModeDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--settings-gallery-only")){await SettingsGalleryDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--native-settings-uia-only")){await NativeSettingsAutomationFixture.Run(app,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--native-library-uia-only")){await NativeSettingsAutomationFixture.RunLibrary(app,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--integration-settings-only")){await IntegrationSettingsDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--integration-regressions-only")){await IntegrationRegressionDiagnostics.Run(app,overlay,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--stage5-only")){await Task.Delay(500);await Stage5Diagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--stage4-only")){await Task.Delay(500);await Stage4Diagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--stage3-only")){await Task.Delay(500);await Stage3Diagnostics.Run(app,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--stage2-only")){await Task.Delay(500);await Stage2Diagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--stage1-only")){await Task.Delay(500);await Stage1Diagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--performance-checks-only")){await PerformanceChecks.Run(app,overlay,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--performance-benchmark")){await PerformanceDiagnostics.Run(app,overlay,directory);return;}

            if(Environment.GetCommandLineArgs().Contains("--tools240-only")){await Task.Delay(500);await Tools240Diagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--focus-only"))

            {

                overlay.Reveal();overlay.SelectPage("media",false);await Task.Delay(350);

                var header=(Button)typeof(OverlayWindow).GetField("compact",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(overlay)!;

                Check("Expanded panel hides duplicate header",!header.IsVisible);

                foreach(var button in new[]{ActionButton("Media")})

                {

                    button.Focus();await Task.Delay(60);button.ApplyTemplate();

                    var focusFrame=(Border)button.Template.FindName("Frame",button);

                    Check("Click/programmatic focus leaves button outline unchanged: "+AutomationProperties.GetName(button),button.IsKeyboardFocused && focusFrame.BorderThickness==button.BorderThickness);

                    Check("Native keyboard focus visual remains available: "+AutomationProperties.GetName(button),button.FocusVisualStyle!=null);

                }

                CaptureContour("mouse-focus-without-stroke");return;

            }

            if(Environment.GetCommandLineArgs().Contains("--awake-only"))

            {

                overlay.Reveal(false);overlay.ShowTools("awake",false);await Task.Delay(200);var awakeWatch=Stopwatch.StartNew();

                try

                {

                    app.Awake.Start(TimeSpan.FromSeconds(2),false,DateTimeOffset.UtcNow);

                    Check("Keep awake starts with a stop action",app.Awake.Active && Descendants(overlay).OfType<Button>().Any(b=>AutomationProperties.GetName(b)=="Stop keep awake"));

                    Check("Keep awake expires and restores Start",await WaitUntil(()=>!app.Awake.Active && Descendants(overlay).OfType<Button>().Any(b=>AutomationProperties.GetName(b)=="Start keep awake"),6000));

                    report.Add($"INFO  Keep awake checked after {awakeWatch.Elapsed.TotalSeconds:0.00}s; active: {app.Awake.Active}; until: {app.Awake.Until:O}; commands: {overlay.CommandsOpen}");

                }

                finally{app.Awake.Stop();}return;

            }

            if(Environment.GetCommandLineArgs().Contains("--premium-only")){await Task.Delay(500);await PremiumDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--audio-only"))

            {

                await Task.Delay(1500);var samples=new List<float>();var outputs=new List<float>();

                for(int i=0;i<120;i++){samples.Add(app.Audio.MediaPeak(app.Media.Selected?.SourceAppUserModelId));outputs.Add(app.Audio.Peak());await Task.Delay(33);}

                report.Add($"INFO  Media source: {app.Media.Selected?.SourceAppUserModelId}; playing: {app.Media.Playing}; sessions: {app.Audio.MediaMeterSessions}; audible: {app.Audio.MediaAudibleSessions}; muted: {app.Audio.MediaMeterMuted}");

                report.Add($"INFO  Selected app peaks: {samples.Min():0.00000}..{samples.Max():0.00000}; distinct: {samples.Distinct().Count()}; all outputs: {outputs.Min():0.00000}..{outputs.Max():0.00000}");

                Check("Read-only meter samples are finite and bounded",samples.All(v=>float.IsFinite(v) && v>=0 && v<=1));return;

            }

            if(Environment.GetCommandLineArgs().Contains("--interactions-only"))

            {await Task.Delay(500);await InteractionDiagnostics.Run(app,overlay,directory,Check);await RefinementDiagnostics.Run(app,overlay,directory,Check);await PremiumDiagnostics.Run(app,overlay,directory,Check);return;}

            if(Environment.GetCommandLineArgs().Contains("--review-regressions"))

            {await Task.Delay(500);await InteractionDiagnostics.RunReviewRegressions(app,overlay,directory,Check);return;}

            // The assistant isolation flag must not shadow a targeted suite.

            if(Environment.GetCommandLineArgs().Contains("--assistant-only")){await AssistantDiagnostics.Run(app,overlay,directory,Check);return;}
            // Renders the MayDock right-click menus in every theme for review.
            await MayDockMenuDiagnostics.Run(app,directory,Check);
            await QuickMenuDiagnostics.Run(app,directory,Check);

            await Task.Delay(2500);

            // Exercise the deliberately configured six-page deck independently of the

            // default follow-active-widgets mode (covered by policy and widget fixtures).

            app.Settings.HoverFollowsWidgets=false;

            foreach(var page in app.Settings.HoverViews)page.Enabled=page.Id is "media" or "timer" or "focus" or "calendar" or "notes" or "files";

            // The manual geometry below deliberately uses a fixed size. The
            // adaptive panel gets its own check against the monitor bounds.
            app.Settings.PanelAutoHeight=false;
            app.Settings.PanelWidth=384;
            app.Settings.PanelMaxHeight=408;
            app.ChangeSettings();

            Check("Overlay starts without taking focus",Native.GetForegroundWindow()!=new WindowInteropHelper(overlay).Handle);

            Check("Collapsed painted contour matches configured dimensions",Math.Abs(overlay.PaintedWidth-app.Settings.Width)<1 && Math.Abs(overlay.PaintedHeight-app.Settings.Height)<1);

            double hostWidth=overlay.ActualWidth,hostHeight=overlay.ActualHeight;

            report.Add($"INFO  Selected monitor refresh rate reported by Windows: {Native.RefreshRate(Native.ChooseScreen(app.Settings))} Hz. No display setting was changed.");

            string originalHeader=overlay.HeaderLabel.Text;Motion.Text(overlay.HeaderLabel,"01:59");Motion.Text(overlay.HeaderLabel,"01:58");

            Check("Live text updates never reset opacity or translate the header",overlay.HeaderLabel.Opacity==1 && overlay.HeaderLabel.RenderTransform.Value.IsIdentity);

            Motion.Text(overlay.HeaderLabel,originalHeader);

            var signal=new ActivityVisual();signal.Sample(.5,.033,0,false,false,true,0);double attack=signal.Envelope;signal.Sample(0,.033,0,false,false,true,0);

            Check("Output envelope responds to amplitude and decays smoothly",attack>0 && signal.Envelope>0 && signal.Envelope<attack);

            signal.Sample(.8,.033,0,false,false,false,0);Check("Reduced motion immediately silences the waveform",signal.Envelope==0);

            Check("CoreAudio output meter returns a bounded sample",app.Audio.Peak() is >=0 and <=1);

            Capture(overlay,"island-compact");

            CaptureContour("compact-closed");

            // A neutral background makes the alpha contour reviewable without changing the actual surface.

            var notchFull=new RenderTargetBitmap((int)overlay.ActualWidth,(int)overlay.ActualHeight,96,96,PixelFormats.Pbgra32);notchFull.Render(overlay);

            BitmapSource notchBitmap=new CroppedBitmap(notchFull,new Int32Rect(((int)overlay.ActualWidth-(int)overlay.PaintedWidth)/2,0,(int)overlay.PaintedWidth,(int)overlay.PaintedHeight));

            var pixels=new byte[(int)notchBitmap.Width*(int)notchBitmap.Height*4];notchBitmap.CopyPixels(pixels,(int)notchBitmap.Width*4,0);

            int center=(((int)notchBitmap.Height-3)*(int)notchBitmap.Width+(int)notchBitmap.Width/2)*4;

            Check("Collapsed surface paints its center and keeps the outside corners transparent",
                pixels[center+3]>0&&pixels[((int)notchBitmap.Height-1)*(int)notchBitmap.Width*4+3]==0);

            var proofVisual=new DrawingVisual();using(var drawing=proofVisual.RenderOpen()){drawing.DrawRectangle(UI.Brush("#3C4250"),null,new Rect(0,0,420,100));drawing.DrawImage(notchBitmap,new Rect((420-notchBitmap.Width)/2,0,notchBitmap.Width,notchBitmap.Height));}

            var proof=new RenderTargetBitmap(420,100,96,96,PixelFormats.Pbgra32);proof.Render(proofVisual);var proofEncoder=new PngBitmapEncoder();proofEncoder.Frames.Add(BitmapFrame.Create(proof));using(var proofFile=File.Create(Path.Combine(directory,"notch-contour-proof.png")))proofEncoder.Save(proofFile);

            var intervals=new List<double>();TimeSpan? lastFrame=null;

            EventHandler frame=(_,args)=>{var time=((RenderingEventArgs)args).RenderingTime;if(lastFrame.HasValue && time>lastFrame.Value)intervals.Add((time-lastFrame.Value).TotalMilliseconds);lastFrame=time;};

            overlay.PreviewActivity();await Task.Delay(300);

            Check("First hover stage shows a light preview",overlay.PaintedHeight<=105 && overlay.PaintedHeight>75);

            bool hoverSettled=await WaitUntil(()=>overlay.IsPeeking && Math.Abs(overlay.PaintedHeight-192)<.1 && overlay.PaintedWidth<=350.1);

            Check("Roomier hover stays at 350 x 192 DIP without stealing focus",hoverSettled && Native.GetForegroundWindow()!=new WindowInteropHelper(overlay).Handle);

            int framesBefore=overlay.LiveFrames;var frameWatch=Stopwatch.StartNew();await Task.Delay(700);frameWatch.Stop();

            Check("Hover activity renders at compositor cadence above 30 FPS",overlay.DisplaySynchronized && overlay.LiveFrames-framesBefore>25);

            report.Add($"INFO  Hover render callbacks: {(overlay.LiveFrames-framesBefore)/frameWatch.Elapsed.TotalSeconds:0.0}/s over {frameWatch.Elapsed.TotalSeconds:0.00}s; WPF tier: {RenderCapability.Tier>>16}. This is callback cadence, not a GPU present trace.");

            double peekOpacity=overlay.PeekOpacity;overlay.PreviewActivity();

            Check("Repeated hover does not restart the preview fade",overlay.PeekOpacity==peekOpacity && peekOpacity>.99);

            Check("Hover keeps the same native backing surface",overlay.ActualWidth==hostWidth && overlay.ActualHeight==hostHeight);

            Capture(overlay,"island-hover");CaptureContour("compact-hover");

            overlay.SelectPeek("media");overlay.DragPeek(-92);overlay.FinishPeekSwipe(-92);await Task.Delay(350);

            Check("Dragging left advances to Timer while keeping the hover compact",overlay.PeekPage=="timer" && overlay.IsPeeking && !overlay.IsExpanded && overlay.PaintedHeight<=192.1);CaptureContour("hover-timer");

            overlay.DragPeek(20);overlay.FinishPeekSwipe(20);await Task.Delay(350);Check("A short swipe settles back on the same page",overlay.PeekPage=="timer");Check("Keyboard navigation excludes off-screen hover views",overlay.PeekTabSafe);

            Click("Start or pause preview timer");Check("Preview starts a five-minute timer",app.Session.Timer.Running && app.Session.Timer.Remaining(DateTimeOffset.UtcNow)>295);

            Click("Start or pause preview timer");var pausedRemaining=app.Session.Timer.Remaining(DateTimeOffset.UtcNow);Click("Add five minutes to preview timer");Check("Extending a paused preview timer adds five minutes without resuming",!app.Session.Timer.Running && Math.Abs(app.Session.Timer.Remaining(DateTimeOffset.UtcNow)-pausedRemaining-300)<1);

            Click("Reset preview timer");Check("Preview timer reset clears its saved deadline",app.Session.Timer.Remaining(DateTimeOffset.UtcNow)==0 && app.Store.Load<SessionState>("session").Timer.RemainingSeconds==0);

            overlay.NavigatePeek(1);await Task.Delay(350);Check("Preview arrow advances to Focus",overlay.PeekPage=="focus");Click("Start or pause preview focus");Check("Preview focus uses the configured work duration",app.Session.Focus.Running && app.Session.Focus.Phase=="work" && app.Session.Focus.Remaining(DateTimeOffset.UtcNow)>app.Settings.FocusMinutes*60-5);Click("Reset preview focus");CaptureContour("hover-focus");

            var previewEvent=app.Calendar.Add("Design review",DateTimeOffset.UtcNow.AddMinutes(15),DateTimeOffset.UtcNow.AddMinutes(45),"https://example.com/meeting");overlay.SelectPeek("calendar");await Task.Delay(350);Check("Calendar preview shows the upcoming local event and meeting action",Descendants(overlay).OfType<TextBlock>().Any(t=>t.Text=="Design review") && ActionButton("Join preview meeting").IsVisible);CaptureContour("hover-calendar");app.Calendar.Remove(previewEvent.Id);

            overlay.SelectPeek("notes");await Task.Delay(350);Entry("Preview note draft").Text="Draft stays while swiping";Check("Swipe recognition leaves buttons, sliders and writing fields to native controls",OverlayWindow.PeekGestureBlocked(Entry("Preview note draft")) && OverlayWindow.PeekGestureBlocked(ActionButton("Next preview")) && OverlayWindow.PeekGestureBlocked(Descendants(overlay).OfType<Slider>().Single(s=>UI.Identity(s)=="Preview volume")) && !OverlayWindow.PeekGestureBlocked(new TextBlock()));overlay.SelectPeek("files");overlay.SelectPeek("notes");Check("Swiping away from quick capture preserves its draft",Entry("Preview note draft").Text=="Draft stays while swiping");Click("Save preview note");Check("Shared preview notes save locally without clearing the document",app.Store.Load<ProductivityData>("productivity").Note.Contains("Draft stays while swiping") && Entry("Preview note draft").Text==app.Productivity.Note);CaptureContour("hover-note");

            overlay.SelectPeek("files");await Task.Delay(350);Check("Empty shelf preview provides a drop target and full-shelf action",ActionButton("Open full file shelf").IsVisible && Descendants(overlay).OfType<TextBlock>().Any(t=>t.Text=="Drop files onto the notch"));CaptureContour("hover-shelf");

            overlay.DragPeek(-120);overlay.FinishPeekSwipe(-26.4);Check("Swiping beyond the last preview stays within the deck",overlay.PeekPage=="files");

            overlay.SelectPeek("media");overlay.DragPeek(120);overlay.FinishPeekSwipe(26.4);Check("Swiping beyond the first preview stays within the deck",overlay.PeekPage=="media");

            Check("Preview media exposes volume, output, and transport controls",Descendants(overlay).OfType<Slider>().Any(s=>AutomationProperties.GetName(s)=="Preview volume") && ActionButton("Choose preview audio output")!=null && ActionButton("Next track in preview")!=null);

            foreach(string wheelTarget in new[]{"header","footer","slider","button"})

            {

                overlay.Collapse();app.ChangeSettings();overlay.PreviewActivity();overlay.SelectPeek("media");overlay.DiagnosticPeekWheel(-30,wheelTarget);overlay.DiagnosticPeekWheel(-30,wheelTarget);overlay.DiagnosticPeekWheel(-40,wheelTarget);

                Check("Wheel browses without opening over "+wheelTarget,overlay.PeekPage=="timer" && overlay.IsPeeking && !overlay.IsExpanded);overlay.DiagnosticPeekWheel(-120,wheelTarget);Check("One wheel burst advances only once over "+wheelTarget,overlay.PeekPage=="timer");await Task.Delay(330);

            }

            double hoverWidth=app.Settings.HoverWidth,hoverHeight=app.Settings.HoverHeight,panelZoom=app.Settings.PanelScale;

            foreach(var size in new[]{(300d,184d,1.25),(350d,192d,1d),(300d,280d,.85)})

            {

                overlay.Collapse();app.Settings.HoverWidth=size.Item1;app.Settings.HoverHeight=size.Item2;app.Settings.PanelScale=size.Item3;app.ChangeSettings();overlay.PreviewActivity();

                foreach(string page in overlay.HoverDeckIds){overlay.SelectPeek(page);await WaitUntil(()=>overlay.HoverSettled,5000);overlay.DiagnosticLongPreview();overlay.UpdateLayout();string overflow=overlay.HoverOverflow();Check($"Hover bounds {page} at {size.Item1}/{size.Item2}/{size.Item3}",overflow.Length==0);if(overflow.Length>0)report.Add("INFO  Hover overflow: "+overflow);CaptureContour($"hover-{page}-{size.Item1}-{size.Item2}");}

            }

            string hoverPreset=app.Settings.Preset;overlay.Collapse();app.Settings.Preset="iPhone";app.Settings.HoverWidth=300;app.Settings.HoverHeight=184;app.ChangeSettings();overlay.PreviewActivity();

            foreach(string page in overlay.HoverDeckIds){overlay.SelectPeek(page);await WaitUntil(()=>overlay.HoverSettled,5000);overlay.DiagnosticLongPreview();Check("Pill hover bounds with long content: "+page,overlay.HoverOverflow().Length==0);CaptureContour("hover-pill-"+page);}

            overlay.Collapse();app.Settings.Preset=hoverPreset;app.Settings.HoverWidth=hoverWidth;app.Settings.HoverHeight=hoverHeight;app.Settings.PanelScale=panelZoom;app.ChangeSettings();

            app.Settings.ReduceMotion=true;app.ChangeSettings();overlay.PreviewActivity();overlay.SelectPeek("calendar");Check("Reduce Motion switches preview pages without animated translations",overlay.PeekPage=="calendar" && !overlay.PeekMoving);overlay.Collapse();app.Settings.ReduceMotion=false;app.ChangeSettings();

            overlay.Collapse();await Task.Delay(800);

            CompositionTarget.Rendering+=frame;

            double fixedHost=overlay.ActualWidth;double firstPaint=overlay.PaintedHeight;

            overlay.Reveal(false);bool morphStarted=overlay.IsAnimating;

            bool morphAdvanced=await WaitUntil(()=>overlay.PaintedHeight>firstPaint+.5);

            Check("Morph progresses inside a fixed native host",morphStarted && morphAdvanced && Math.Abs(overlay.ActualWidth-fixedHost)<.01);

            await Task.Delay(750);CompositionTarget.Rendering-=frame;

            overlay.UpdateLayout();

            Check("Morph settles and releases its frame subscription",!overlay.IsAnimating);

            if(intervals.Count>0){var samples=intervals.OrderBy(v=>v).ToArray();report.Add($"INFO  Morph rendering intervals: median {samples[samples.Length/2]:0.0}ms, p95 {samples[Math.Min(samples.Length-1,(int)(samples.Length*.95))]:0.0}ms, {samples.Length} samples.");}

            Check("Expanded panel remains within 384 x 408 DIP",overlay.PaintedWidth<=384.1 && overlay.PaintedHeight<=408.1 && overlay.PaintedHeight>150);

            var prev=Descendants(overlay).OfType<Button>().First(b=>AutomationProperties.GetName(b)=="Previous track");var playButton=Descendants(overlay).OfType<Button>().First(b=>AutomationProperties.GetName(b)=="Play or pause");

            var nextButton=ActionButton("Next track");double previousLeft=prev.TranslatePoint(new Point(),overlay).X,nextRight=nextButton.TranslatePoint(new Point(nextButton.ActualWidth,0),overlay).X;

            Check("Playback controls stay centered without overlapping",Math.Abs((previousLeft+nextRight)/2-overlay.ActualWidth/2)<1 && playButton.TranslatePoint(new Point(),overlay).X-prev.TranslatePoint(new Point(prev.ActualWidth,0),overlay).X>=1.9);

            var volumeControl=ActionButton("Volume controls");

            Check("Music content fits without clipping its volume footer",overlay.ContentFits && volumeControl.IsVisible && volumeControl.ActualWidth>=28 && volumeControl.TranslatePoint(new Point(0,volumeControl.ActualHeight),overlay).Y<overlay.PaintedHeight-12);

            overlay.SelectPage("focus",false);bool timerControls=Descendants(overlay).OfType<Button>().Any(b=>b.IsVisible && AutomationProperties.GetName(b)=="Start");overlay.SelectPage("media",false);

            Check("Timer and media controls remain available on their selected pages",timerControls && Descendants(overlay).OfType<Button>().Any(b=>b.IsVisible && AutomationProperties.GetName(b)=="Next track"));

            Capture(overlay,"island-expanded");

            foreach(var page in new[]{"focus","status","access","media"}){overlay.SelectPage(page);await Task.Delay(650);Check("Compact tab remains bounded: "+page,overlay.ActivePage==page && overlay.PaintedHeight<=408.1);Capture(overlay,"tab-"+page);CaptureContour("compact-"+page);}

            double reversalHostWidth=overlay.ActualWidth,reversalHostHeight=overlay.ActualHeight;
            overlay.Collapse();await Task.Delay(75);overlay.Reveal(false);await Task.Delay(75);overlay.Collapse();await Task.Delay(900);

            Check("Rapid open-close reversals settle without resizing the native surface",
                !overlay.IsExpanded && !overlay.IsAnimating
                && Math.Abs(overlay.PaintedWidth-overlay.MayFinderAnchorWidth)<.1
                && Math.Abs(overlay.PaintedHeight-app.Settings.Height)<.1
                && overlay.ActualWidth==reversalHostWidth && overlay.ActualHeight==reversalHostHeight);

            for(int i=0;i<18;i++){if(i%3==0)overlay.PreviewActivity();else if(i%3==1)overlay.Reveal(false);else overlay.Collapse();await Task.Delay(35);}overlay.Collapse();await Task.Delay(1100);

            Check("Mixed hover/open/close stress settles without opacity loss",!overlay.IsAnimating && !overlay.IsExpanded && !overlay.IsPeeking && overlay.HeaderLabel.Opacity==1 && Math.Abs(overlay.PaintedHeight-app.Settings.Height)<.1);

            app.Settings.ReduceMotion=true;app.ChangeSettings();overlay.Reveal(false);

            Check("Reduce Motion uses immediate final geometry",
                !overlay.IsAnimating && Math.Abs(overlay.PaintedWidth-app.Settings.PanelWidth)<.1
                && Math.Abs(overlay.PaintedHeight-app.Settings.PanelMaxHeight)<.1);

            Check("Reduce Motion stops continuous activity sampling",!overlay.LiveRunning);

            overlay.Collapse();app.Settings.ReduceMotion=false;
            app.Settings.PanelAutoHeight=true;app.ChangeSettings();
            overlay.Reveal(false);overlay.SelectPage("focus");
            await WaitUntil(()=>!overlay.IsAnimating);
            var panelScreen=Native.ChooseScreen(app.Settings);
            double panelScale=Native.Scale(panelScreen);
            Check("Adaptive panel follows the active page and fits the working area",
                overlay.ActivePage=="focus" && !overlay.IsAnimating && overlay.PaintedHeight>app.Settings.Height
                && overlay.PaintedWidth<=panelScreen.WorkingArea.Width/panelScale
                && overlay.PaintedHeight<=panelScreen.WorkingArea.Height/panelScale);
            overlay.Collapse();app.Settings.PanelAutoHeight=false;app.ChangeSettings();

            var originalGlass=(app.Settings.GlassStyle,app.Settings.CollapsedSameColor,app.Settings.Background,app.Settings.Opacity);
            app.Settings.CollapsedSameColor=true;app.Settings.Background="#000000";app.Settings.Opacity=1;
            app.Settings.GlassStyle=false;app.ChangeSettings();overlay.UpdateLayout();

            var solid=new RenderTargetBitmap((int)overlay.ActualWidth,(int)overlay.ActualHeight,96,96,PixelFormats.Pbgra32);solid.Render(overlay);var solidPixel=new byte[4];solid.CopyPixels(new Int32Rect((int)overlay.ActualWidth/2,(int)overlay.PaintedHeight-3,1,1),solidPixel,4,0);

            Check("Glass can be disabled to restore solid pure black",solidPixel[0]==0 && solidPixel[1]==0 && solidPixel[2]==0 && solidPixel[3]==255);

            (app.Settings.GlassStyle,app.Settings.CollapsedSameColor,app.Settings.Background,app.Settings.Opacity)=originalGlass;
            app.Settings.PanelAutoHeight=true;
            app.ChangeSettings();

            var fixtureFile=Path.Combine(directory,"shelf-fixture.txt");File.WriteAllText(fixtureFile,"MayBi local shelf fixture");app.Productivity.AddFiles(new[]{fixtureFile});overlay.ShowTools("files",false);await Task.Delay(400);overlay.UpdateLayout();

            Check("File shelf exposes the staged local file",Descendants(overlay).OfType<TextBlock>().Any(t=>t.Text=="shelf-fixture.txt"));CaptureContour("tools-files");

            overlay.ShowTools("notes",false);await Task.Delay(200);var noteBox=Descendants(overlay).OfType<TextBox>().First(t=>AutomationProperties.GetName(t)=="Quick notes");noteBox.Text="Local diagnostic note";

            Check("Notes editor saves through its debounce",await WaitUntil(()=>app.Store.Load<ProductivityData>("productivity").Note=="Local diagnostic note"));app.Productivity.AddTask("Diagnostic task");overlay.ShowTools("notes",false);await Task.Delay(150);CaptureContour("tools-notes");

            Check("Notes editor excludes checklist controls",!Descendants(overlay).OfType<TextBox>().Any(t=>AutomationProperties.GetName(t)=="New task"));

            overlay.ShowTools("files",false);await Task.Delay(200); // The same selector used by file DragEnter; no cross-app drag is performed.

            Check("File drag-in routes directly to shelf content",Descendants(overlay).OfType<TextBlock>().Any(t=>t.Text=="shelf-fixture.txt"));

            typeof(OverlayWindow).GetMethod("NavigateTool",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(overlay,new object[]{"home"});await Task.Delay(350);overlay.UpdateLayout();CaptureContour("tools-home");

            var launcherScroll=OuterScroll(ActionButton("File shelf"));report.Add($"INFO  Launcher content {launcherScroll.ExtentHeight:0.0} DIP; viewport {launcherScroll.ViewportHeight:0.0} DIP.");Check("All launcher tiles fit without scrolling",launcherScroll.ScrollableHeight<1);

            Check("Tool launcher retains bounded compact rows without marketing copy",new[]{"File shelf","Notes","Clipboard","Calendar","Keep awake","Clean links"}.All(name=>ActionButton(name).ActualWidth>=300 && ActionButton(name).ActualHeight==32) && !Descendants(overlay).OfType<TextBlock>().Any(t=>t.Text.Contains("everyday essentials") || t.Text.Contains("Drop & collect")));

            Check("Launcher exposes tools without a dropdown",new[]{"File shelf","Notes","Clipboard","Calendar","Keep awake","Clean links"}.All(name=>Descendants(overlay).OfType<Button>().Any(b=>AutomationProperties.GetName(b)==name)) && !Descendants(overlay).OfType<ComboBox>().Any(c=>AutomationProperties.GetName(c)=="Choose a tool"));

            Click("Notes");Check("Launcher returns to the writing editor",Entry("Quick notes").IsVisible);

            overlay.ShowTools("tasks",false);Check("Tasks view separates the checklist from writing",!Descendants(overlay).OfType<TextBox>().Any(t=>AutomationProperties.GetName(t)=="Quick notes") && Entry("New task").IsVisible);

            Entry("New task").Text="Unsubmitted task draft";overlay.ShowTools("notes",false);overlay.ShowTools("tasks",false);Check("Switching tools preserves an unsubmitted task",Entry("New task").Text=="Unsubmitted task draft");

            overlay.UpdateLayout();
            var taskCheck=Descendants(overlay).OfType<CheckBox>().Single(c=>UI.Identity(c)=="Diagnostic task");
            taskCheck.IsChecked=true;taskCheck.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

            Check("Completing a task preserves its control and checklist view",app.Productivity.Tasks.Any(t=>t.Text=="Diagnostic task" && t.Done) && Descendants(overlay).Contains(taskCheck) && Entry("New task").IsVisible);

            CaptureContour("tools-tasks");

            app.Settings.PanelAutoHeight=false;app.ChangeSettings();
            for(int i=0;i<12;i++)app.Productivity.AddTask("Scroll fixture "+i);
            overlay.ShowTools("tasks",false);await Task.Delay(250);overlay.UpdateLayout();
            var taskComposer=Entry("New task");
            var outerScroll=OuterScroll(taskComposer);
            var taskScroll=Descendants(overlay).OfType<ScrollViewer>().Single(s=>UI.Identity(s)=="Task list");
            taskScroll.ScrollToEnd();await Task.Delay(100);

            Check("Long task list scrolls independently of its composer",
                taskScroll.ScrollableHeight>0 && taskScroll.VerticalOffset>0 && taskComposer.IsVisible && outerScroll.VerticalOffset==0);

            var chrome=outerScroll.Template.FindName("PART_VerticalScrollBar",outerScroll) as System.Windows.Controls.Primitives.ScrollBar;

            Check("Task list shows its own scrollbar while outer tools preserve hidden chrome",
                chrome!=null && outerScroll.VerticalScrollBarVisibility==ScrollBarVisibility.Hidden
                && taskScroll.ComputedVerticalScrollBarVisibility==Visibility.Visible
                && taskScroll.HorizontalScrollBarVisibility==ScrollBarVisibility.Disabled
                && Descendants(outerScroll).OfType<ScrollContentPresenter>().First().ActualWidth<=outerScroll.ActualWidth+.5);

            overlay.ShowTools("clips",false);await Task.Delay(150);Check("Clipboard remains opt-in with an explicit enable action",!app.Productivity.ClipboardEnabled && Descendants(overlay).OfType<Button>().Any(b=>b.Content?.ToString()=="Enable history"));CaptureContour("tools-clips");

            Check("Switching tools returns the outer viewport to the top",OuterScroll(ActionButton("Enable history")).VerticalOffset==0);
            overlay.ShowTools("tasks",false);await Task.Delay(150);
            Check("Returning to the tasks resets the list viewport",
                Descendants(overlay).OfType<ScrollViewer>().Single(s=>UI.Identity(s)=="Task list").VerticalOffset==0);
            app.Settings.PanelAutoHeight=true;app.ChangeSettings();

            // Exercise real Commit/Changed notifications with native clipboard APIs disabled by App.

            string clipboardFixture="Diagnostic refresh "+Guid.NewGuid().ToString("N");int productivityChanges=0;

            void CountProductivityChange()=>productivityChanges++;

            app.Productivity.Changed+=CountProductivityChange;

            try

            {

                app.Productivity.SetClipboardEnabled(true);

                overlay.ShowTools("calendar",false);Click("Add local event");

                var draft=new[]{("Event title","Unsaved meeting draft"),("Event start date","2031-06-14"),("Event start time","14:15"),("Event end date","2031-06-15"),("Event end time","15:45"),("Meeting URL","https://example.com/draft-meeting")}.Select(field=>(name:field.Item1,value:field.Item2,control:Entry(field.Item1))).ToArray();

                foreach(var field in draft)field.control.Text=field.value;

                int changesBefore=productivityChanges;

                Check("Calendar refresh fixture emits a real productivity change",app.Productivity.IngestText(clipboardFixture+" calendar") && productivityChanges==changesBefore+1);

                Check("Calendar draft controls and all entered values survive productivity changes",draft.All(field=>ReferenceEquals(Entry(field.name),field.control) && Entry(field.name).Text==field.value));

                overlay.ShowTools("links",false);var draftLink=Entry("Link to clean");var draftResult=Entry("Cleaned link");draftLink.Text="https://example.com/draft?sku=42&utm_source=diagnostic#details";

                const string previewStatus="Tracking parameters removed · check the result below";var draftStatus=Descendants(overlay).OfType<TextBlock>().Single(t=>t.Text==previewStatus);var draftCopy=ActionButton("Copy cleaned link");

                bool CleanerRetained()=>ReferenceEquals(Entry("Link to clean"),draftLink) && draftLink.Text=="https://example.com/draft?sku=42&utm_source=diagnostic#details" && ReferenceEquals(Entry("Cleaned link"),draftResult) && draftResult.Text=="https://example.com/draft?sku=42#details" && Descendants(overlay).Contains(draftStatus) && draftStatus.Text==previewStatus && ReferenceEquals(ActionButton("Copy cleaned link"),draftCopy) && draftCopy.IsEnabled;

                changesBefore=productivityChanges;

                Check("Clean-link refresh fixture emits a real productivity change",app.Productivity.IngestText(clipboardFixture+" links") && productivityChanges==changesBefore+1);

                Check("Clean-link live input, result, status and copy choice survive productivity changes",CleanerRetained());

                int clipCount=app.Productivity.Clips.Count;changesBefore=productivityChanges;

                Check("Duplicate clean-link fixture exercises Touch and emits Changed",!app.Productivity.IngestText(clipboardFixture+" links") && app.Productivity.Clips.Count==clipCount && productivityChanges==changesBefore+1);

                Check("Clean-link live preview also survives duplicate clipboard changes",CleanerRetained());

                overlay.ShowTools("awake",false);var draftDuration=Descendants(overlay).OfType<ComboBox>().Single(c=>AutomationProperties.GetName(c)=="Keep awake duration");var draftDisplay=Descendants(overlay).OfType<CheckBox>().Single(c=>c.Content?.ToString()=="Keep the display on too");draftDuration.SelectedIndex=2;draftDisplay.IsChecked=true;

                changesBefore=productivityChanges;

                Check("Keep-awake refresh fixture emits a real productivity change",app.Productivity.IngestText(clipboardFixture+" awake") && productivityChanges==changesBefore+1);

                Check("Keep-awake live duration and display choices survive productivity changes",Descendants(overlay).Contains(draftDuration) && draftDuration.SelectedIndex==2 && Descendants(overlay).Contains(draftDisplay) && draftDisplay.IsChecked==true && !app.Awake.Active);

                overlay.ShowTools("clips",false);changesBefore=productivityChanges;

                Check("Clips refresh fixture emits a real productivity change",app.Productivity.IngestText(clipboardFixture+" visible clip") && productivityChanges==changesBefore+1);

                Check("Clips page still refreshes to show newly ingested text",Descendants(overlay).OfType<TextBlock>().Any(t=>t.Text==clipboardFixture+" visible clip"));

            }

            finally{app.Productivity.Changed-=CountProductivityChange;app.Productivity.SetClipboardEnabled(false);}

            Check("Refresh regressions leave clipboard history off and fixtures cleared",!app.Settings.ClipboardHistory && !app.Productivity.ClipboardEnabled && app.Productivity.Clips.Count==0 && app.Store.Load<ProductivityData>("productivity").Clips.Count==0);

            overlay.ShowTools("notes",false);await Task.Delay(200);outerScroll.ScrollToEnd();await Task.Delay(100);

            overlay.ShowCommands(false);await Task.Delay(400);var search=Descendants(overlay).OfType<TextBox>().Single(t=>AutomationProperties.GetName(t)=="Search commands");search.Text="clean links";await Task.Delay(200);

            Check("Opening commands resets a long tool's scroll offset",outerScroll.VerticalOffset==0);

            Check("Command bar filters existing actions inside compact bounds",overlay.CommandsOpen && Descendants(overlay).OfType<Button>().Any(b=>AutomationProperties.GetName(b)=="Clean links") && !Descendants(overlay).OfType<Button>().Any(b=>AutomationProperties.GetName(b)=="Open Settings") && overlay.PaintedHeight<=408.1);CaptureContour("command-bar");

            search.Text="";await WaitUntil(()=>!overlay.IsAnimating);overlay.UpdateLayout();

            bool CommandsFit()

            {

                overlay.UpdateLayout();var host=OuterScroll(Entry("Search commands"));

                var controls=Descendants(host).OfType<FrameworkElement>().Where(e=>e is TextBox || e is Button b && (b.Content?.ToString()=="Back" || b.Content is StackPanel));

                return controls.All(e=>{var bounds=e.TransformToAncestor(host).TransformBounds(new Rect(e.RenderSize));bool fits=bounds.Left>=-0.5 && bounds.Right<=host.ActualWidth-.5;if(!fits)report.Add($"INFO  Command overflow: {e.GetType().Name} {bounds.Left:0.##}..{bounds.Right:0.##}, viewport {host.ActualWidth:0.##}");return fits;});

            }

            Check("Unfiltered command controls leave a scrollbar gutter",CommandsFit());CaptureContour("command-bar-unfiltered");

            double commandWidth=app.Settings.PanelWidth,commandScale=app.Settings.PanelScale;

            var longCommand=new Shortcut{Name="Diagnostic long shortcut",Target="https://example.com/"+new string('w',240)};

            try

            {

                app.Settings.Shortcuts.Add(longCommand);app.Settings.PanelWidth=340;app.Settings.PanelScale=1.25;app.ChangeSettings();await WaitUntil(()=>!overlay.IsAnimating);

                Check("Long command details remain bounded at narrow width and large content scale",CommandsFit());CaptureContour("command-bar-narrow");

                var commandScroll=OuterScroll(Entry("Search commands"));commandScroll.ScrollToEnd();

                var lastCommand=ActionButton(longCommand.Name);

                Check("Last command can scroll fully into view",await WaitUntil(()=>{overlay.UpdateLayout();var lastBounds=lastCommand.TransformToAncestor(commandScroll).TransformBounds(new Rect(lastCommand.RenderSize));return lastBounds.Top>=-.5 && lastBounds.Bottom<=commandScroll.ActualHeight+.5;}));

                app.Settings.PanelWidth=640;app.Settings.PanelScale=1.25;app.ChangeSettings();await WaitUntil(()=>!overlay.IsAnimating);Check("Wide enlarged command controls retain scrollbar clearance",CommandsFit());CaptureContour("command-bar-wide-scaled");

            }

            finally{app.Settings.Shortcuts.Remove(longCommand);app.Settings.PanelWidth=commandWidth;app.Settings.PanelScale=commandScale;app.ChangeSettings();}

            search=Entry("Search commands");search.Text="clean links";

            var shortcutWidget=app.Settings.Widgets.Single(w=>w.Id=="shortcuts");var toolWidgets=app.Settings.Widgets.Where(w=>Settings.ToolNames.ContainsKey(w.Id)).Select(w=>(widget:w,enabled:w.Enabled)).ToArray();bool shortcutsEnabled=shortcutWidget.Enabled;var sentinel=new Shortcut{Name="Diagnostic shortcut sentinel",Target="https://example.com/never-open"};

            try

            {

                app.Settings.Shortcuts.Add(sentinel);search.Text="Diagnostic shortcut sentinel";Check("Enabled saved shortcuts remain searchable",Descendants(overlay).OfType<Button>().Any(b=>AutomationProperties.GetName(b)==sentinel.Name));

                shortcutWidget.Enabled=false;foreach(var item in toolWidgets)item.widget.Enabled=false;app.ChangeSettings();Entry("Search commands").Text="Diagnostic shortcut sentinel";

                Check("Disabled shortcuts omit saved launch commands",!Descendants(overlay).OfType<Button>().Any(b=>AutomationProperties.GetName(b)==sentinel.Name));

                Entry("Search commands").Text="clean links";Check("Disabled tools omit their commands",!Descendants(overlay).OfType<Button>().Any(b=>AutomationProperties.GetName(b)=="Clean links"));

                Entry("Search commands").Text="Open Settings";Check("Settings remains searchable with shortcuts and tools disabled",Descendants(overlay).OfType<Button>().Any(b=>AutomationProperties.GetName(b)=="Open Settings"));

            }

            finally{app.Settings.Shortcuts.Remove(sentinel);shortcutWidget.Enabled=shortcutsEnabled;foreach(var item in toolWidgets)item.widget.Enabled=item.enabled;app.ChangeSettings();Entry("Search commands").Text="clean links";}

            Descendants(overlay).OfType<Button>().Single(b=>AutomationProperties.GetName(b)=="Clean links").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(350);

            Check("Command selection opens the requested tool",!overlay.CommandsOpen && overlay.ActivePage=="links" && Descendants(overlay).OfType<TextBox>().Any(t=>AutomationProperties.GetName(t)=="Link to clean"));

            var linkInput=Descendants(overlay).OfType<TextBox>().Single(t=>AutomationProperties.GetName(t)=="Link to clean");linkInput.Text="https://example.com/product?sku=42&utm_source=MayBi#info";

            Check("Clean links previews preserved functional query and fragment without copying",Descendants(overlay).OfType<TextBox>().Single(t=>AutomationProperties.GetName(t)=="Cleaned link").Text=="https://example.com/product?sku=42#info");CaptureContour("tools-links");

            await Task.Delay(350);overlay.UpdateLayout();var copyLink=ActionButton("Copy cleaned link");Check("Clean-link copy action fits the compact viewport",copyLink.TranslatePoint(new Point(0,copyLink.ActualHeight),overlay).Y<overlay.PaintedHeight-12);

            var textHost=(ScrollViewer)linkInput.Template.FindName("PART_ContentHost",linkInput);var glyphs=new FormattedText(linkInput.Text,System.Globalization.CultureInfo.CurrentCulture,linkInput.FlowDirection,new Typeface(linkInput.FontFamily,linkInput.FontStyle,linkInput.FontWeight,linkInput.FontStretch),linkInput.FontSize,linkInput.Foreground,VisualTreeHelper.GetDpi(linkInput).PixelsPerDip);

            Check("Clean-link input viewport fits its rendered text height",textHost.ViewportHeight>=glyphs.Height && linkInput.GetRectFromCharacterIndex(0).Height<=textHost.ViewportHeight);report.Add($"INFO  Clean-link text viewport {textHost.ViewportHeight:0.00} DIP; formatted text {glyphs.Height:0.00} DIP.");CaptureContour("tools-links-text-viewport");

            foreach(var state in new[]{("invalid","not a URL",false),("empty","",false),("unchanged","https://example.com/product?sku=42#info",true)})

            {linkInput.Text=state.Item2;await Task.Delay(350);overlay.UpdateLayout();double copyBottom=copyLink.TranslatePoint(new Point(0,copyLink.ActualHeight),overlay).Y;Check("Clean-link "+state.Item1+" state recalculates the compact copy viewport",copyLink.IsEnabled==state.Item3 && copyBottom<overlay.PaintedHeight-12 && copyLink.TranslatePoint(new Point(0,copyLink.ActualHeight),outerScroll).Y<=outerScroll.ActualHeight && overlay.PaintedHeight<=408.1 && outerScroll.VerticalOffset==0);report.Add($"INFO  Clean-link {state.Item1}: Copy bottom {copyBottom:0.00}, contour {overlay.PaintedHeight:0.00}, scroll offset {outerScroll.VerticalOffset:0.00} DIP.");CaptureContour("tools-links-"+state.Item1);}

            overlay.ShowTools("calendar",false);await Task.Delay(300);Check("Calendar exposes a local event action and remains compact",Descendants(overlay).OfType<Button>().Any(b=>AutomationProperties.GetName(b)=="Add local event") && overlay.PaintedHeight<=408.1);CaptureContour("tools-calendar");

            Descendants(overlay).OfType<Button>().Single(b=>AutomationProperties.GetName(b)=="Toggle calendar month").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(350);Check("Month grid reveals dates within the same compact panel",Descendants(overlay).OfType<Button>().Any(b=>AutomationProperties.GetName(b)==DateTime.Today.ToString("dddd, MMMM d, yyyy")) && overlay.PaintedHeight<=408.1);CaptureContour("calendar-month");Descendants(overlay).OfType<Button>().Single(b=>AutomationProperties.GetName(b)=="Toggle calendar month").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Descendants(overlay).OfType<Button>().Single(b=>AutomationProperties.GetName(b)=="Add local event").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Descendants(overlay).OfType<TextBox>().Single(t=>AutomationProperties.GetName(t)=="Event title").Text="Local calendar fixture";Descendants(overlay).OfType<TextBox>().Single(t=>AutomationProperties.GetName(t)=="Meeting URL").Text="https://example.com/meeting";

            Descendants(overlay).OfType<Button>().Single(b=>AutomationProperties.GetName(b)=="Save event").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(250);

            Check("Calendar editor persists a local event and exposes a manual meeting action",app.Store.Load<List<CalendarEvent>>("calendar").Single().Title=="Local calendar fixture" && Descendants(overlay).OfType<Button>().Any(b=>AutomationProperties.GetName(b)=="Open meeting"));CaptureContour("calendar-event");

            Click("Delete event Local calendar fixture");Check("Calendar delete persists without retaining the fixture",app.Calendar.Events.Count==0 && app.Store.Load<List<CalendarEvent>>("calendar").Count==0);

            foreach(var boundary in new[]{("High date fixture","9999-12-30","9999-12-31","Next calendar month"),("Low date fixture","0001-01-01","0001-01-02","Previous calendar month")})

            {

                Click("Add local event");Entry("Event title").Text=boundary.Item1;Entry("Event start date").Text=boundary.Item2;Entry("Event end date").Text=boundary.Item3;Click("Save event");await Task.Delay(250);overlay.UpdateLayout();

                Check("Calendar accepts UI date boundary and retains manual delete: "+boundary.Item2,app.Calendar.Events.Any(e=>e.Title==boundary.Item1) && ActionButton("Event actions · "+boundary.Item1).IsEnabled && !ActionButton(boundary.Item4).IsEnabled);

                Click("Toggle calendar month");await Task.Delay(250);Check("Calendar boundary month grid renders without overflow: "+boundary.Item2,overlay.PaintedHeight<=408.1 && Descendants(overlay).OfType<Button>().Any(b=>AutomationProperties.GetName(b)==DateTime.ParseExact(boundary.Item3,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture).ToString("dddd, MMMM d, yyyy")));CaptureContour(boundary.Item1.StartsWith("High")?"calendar-high-date":"calendar-low-date");

                if(boundary.Item1.StartsWith("High")){Click(new DateTime(9999,12,31).ToString("dddd, MMMM d, yyyy"));Check("Last supported calendar day renders its overlapping agenda",ActionButton("Event actions · "+boundary.Item1).IsEnabled);}else Click("Toggle calendar month");

                Click("Delete event "+boundary.Item1);Click("Today");

            }

            Check("Calendar boundary fixtures are deleted and Today restores current month",app.Calendar.Events.Count==0 && ActionButton("Previous calendar month").IsEnabled && ActionButton("Next calendar month").IsEnabled);

            overlay.ShowTools("awake",false);await Task.Delay(300);Check("Keep awake is off until explicitly started",!app.Awake.Active && Descendants(overlay).OfType<Button>().Any(b=>AutomationProperties.GetName(b)=="Start keep awake"));CaptureContour("tools-awake");

            try{app.Awake.Start(TimeSpan.FromSeconds(2),false,DateTimeOffset.UtcNow);Check("Native keep-awake request succeeds and provides a stop action",app.Awake.Active && Descendants(overlay).OfType<Button>().Any(b=>AutomationProperties.GetName(b)=="Stop keep awake"));Check("Keep-awake expiry releases the request and restores Start",await WaitUntil(()=>!app.Awake.Active && Descendants(overlay).OfType<Button>().Any(b=>AutomationProperties.GetName(b)=="Start keep awake"),6000));}finally{app.Awake.Stop();}

            overlay.Collapse();await Task.Delay(800);app.Settings.SmartActivities=true;var beforeAutomatic=Native.GetForegroundWindow();overlay.TestAutomaticActivity();await Task.Delay(800);

            Check("Automatic activity preview does not take focus",overlay.IsPeeking && !overlay.IsExpanded && (Native.GetForegroundWindow()!=new WindowInteropHelper(overlay).Handle || beforeAutomatic==new WindowInteropHelper(overlay).Handle));overlay.Reveal(false);overlay.TestAutomaticActivity();Check("Automatic activities do not replace an open panel",overlay.IsExpanded);overlay.Collapse();app.Settings.SmartActivities=false;

            app.Settings.Performance="Hemat";app.ChangeSettings();overlay.Reveal(false);await Task.Delay(300);Check("Economy profile caps interactive animation at 60",Motion.FrameLimit<=60);overlay.Collapse();app.Settings.Performance="Auto";app.ChangeSettings();

            Check("Isolated fixture keeps global hotkeys disabled",!app.Settings.HotkeyEnabled && !overlay.HasGlobalHotkey);

            app.Session.Timer.Start(2,DateTimeOffset.UtcNow);app.SaveSession();overlay.Collapse();await Task.Delay(3100);

            Check("Timer completes with panel closed",await WaitUntil(()=>!app.Session.Timer.Running && app.Session.Timer.RemainingSeconds==0));

            app.Session.Focus.Start(1,DateTimeOffset.UtcNow.AddSeconds(-2),"work");app.CheckCountdowns();

            Check("Work automatically enters remaining break",app.Session.Focus.Running && app.Session.Focus.Phase=="break");

            app.Session.Focus.Start(1,DateTimeOffset.UtcNow.AddHours(-2),"work");app.CheckCountdowns();

            Check("Sleep beyond work and break completes focus",!app.Session.Focus.Running && app.Session.Focus.Phase=="");

            app.Session.Focus.Start(1,DateTimeOffset.UtcNow.AddSeconds(-2),"break");app.CheckCountdowns();

            Check("Break completion returns to ready state",!app.Session.Focus.Running && app.Session.Focus.Phase=="");

            app.Settings.DisplayMode="Selected";app.Settings.Monitor="nonexistent-monitor";app.ChangeSettings();

            Check("Missing monitor falls back to primary",Native.ChooseScreen(app.Settings).Primary);

            app.Settings.Preset="Mac";app.Settings.Top=0;app.ChangeSettings();await Task.Delay(250);Capture(overlay,"island-mac");

            Native.GetWindowRect(new WindowInteropHelper(overlay).Handle,out var bounds);

            Check("Mac notch attaches to top edge",Math.Abs(bounds.Top-Native.ChooseScreen(app.Settings).Bounds.Top)<=1);

            app.Settings.Preset="iPhone";app.Settings.Top=12;app.Settings.Monitor="";app.Settings.DisplayMode="Primary";app.ChangeSettings();

            app.ShowSettings();await Task.Delay(400);

            var settings=Application.Current.Windows.OfType<SettingsWindow>().Single();

            T SettingsControl<T>(string identity,DependencyObject? scope=null) where T:FrameworkElement
                =>LogicalDescendants(scope??settings).OfType<T>().SingleOrDefault(element=>UI.Identity(element)==identity)
                    ??throw new InvalidOperationException($"Missing Settings {typeof(T).Name}: {identity}");
            void InvokeSettingsButton(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Expander OpenSettingsSection(string section)
            {
                var disclosure=SettingsControl<Expander>("section:"+section);
                ExpandSettingsAncestors(disclosure);
                settings.UpdateLayout();
                return disclosure;
            }
            async Task SettingsProbe(string name,Func<Task> action)
            {
                try { await action(); }
                catch(InvalidOperationException error) { Check($"Settings {name}: {error.Message}",false); }
            }
            async Task<bool> ApplySettings(Func<Settings,bool> expected)
            {
                var apply=SettingsControl<Button>("Apply changes");
                if(!apply.IsEnabled)return false;
                InvokeSettingsButton(apply);
                return await WaitUntil(()=>expected(app.Store.Load<Settings>("settings")));
            }
            bool SettingsControlsFit(FrameworkElement requiredControl)
            {
                settings.UpdateLayout();
                var editor=SettingsControl<ScrollViewer>("settings-editor-viewport");
                var viewport=editor.IsVisible?editor:SettingsControl<ScrollViewer>("Settings form viewport");
                var presenter=Descendants(viewport).OfType<ScrollContentPresenter>().First();
                var controls=Descendants(presenter).OfType<FrameworkElement>().Where(e=>e.IsVisible && e.ActualWidth>0 &&
                    e is Button or Slider or ColorField or CheckBox or ComboBox or TextBox).ToArray();
                return controls.Contains(requiredControl) && controls.All(control=>
                {
                    var bounds=control.TransformToAncestor(presenter).TransformBounds(new Rect(control.RenderSize));
                    bool fits=bounds.Left>=-.5 && bounds.Right<=presenter.ActualWidth+.5;
                    if(!fits)report.Add($"INFO  Settings overflow {UI.Identity(control)} {bounds} versus {presenter.RenderSize}");
                    return fits;
                });
            }

            await SettingsProbe("navigation and Appearance",async ()=>
            {
                var toolbar=SettingsControl<StackPanel>("Settings navigation");
                var catalogueButton=SettingsControl<Button>("All sections",toolbar);
                var catalogue=SettingsControl<ScrollViewer>("Settings category viewport");
                Check("Settings shows the current localized catalogue and home toolbar",
                    settings.Title==Localization.Text("MayBi · Settings") &&
                    toolbar.Children.OfType<Button>().Select(AutomationProperties.GetName)
                        .SequenceEqual(new[]{"All sections","Start here"}.Select(Localization.Text)));
                bool routed=true;
                foreach(string category in new[]{"Controls","Appearance","Controls","System","Appearance"})
                {
                    InvokeSettingsButton(catalogueButton);
                    settings.UpdateLayout();
                    string caption=Localization.Text(SettingsWindow.AuditCategories.Single(item=>item.Id==category).Title);
                    var entry=LogicalDescendants(catalogue).OfType<Button>().SingleOrDefault(button=>AutomationProperties.GetName(button)==caption)
                        ??throw new InvalidOperationException($"Missing Settings catalogue entry: {caption}");
                    routed&=catalogue.IsVisible && entry.IsVisible;
                    InvokeSettingsButton(entry);
                    settings.UpdateLayout();
                    routed&=CurrentSettingsCategory(settings)==category && !catalogue.IsVisible &&
                        AutomationProperties.GetItemStatus(entry)==Localization.Text("Current section");
                }
                Check("Settings catalogue routes repeated visits and marks the active category",routed);
                Capture(settings,"settings-appearance");

                OpenSettingsSection("Color & material");
                bool shapeFits=SettingsControlsFit(SettingsControl<FrameworkElement>("illustrated-control:islandStyle"));
                var blackGlass=SettingsControl<Button>("appearance-row:blackGlass");
                string help=AutomationProperties.GetHelpText(blackGlass);
                Check("Appearance switches have visible concrete explanations",
                    blackGlass.IsVisible && help==Localization.Text("Adjust the dark glass treatment on the island.") &&
                    Descendants(blackGlass).OfType<TextBlock>().Any(label=>label.IsVisible && label.Text==help));

                var pickerControl=SettingsControl<ColorPicker>("illustrated-control:islandColor");
                var pickerButton=LogicalDescendants(pickerControl).OfType<Button>()
                    .Single(button=>AutomationProperties.GetName(button).EndsWith(Localization.Text(" color picker"),StringComparison.Ordinal));
                InvokeSettingsButton(pickerButton);
                LogicalDescendants(pickerControl).OfType<Expander>().Single().IsExpanded=true;
                settings.UpdateLayout();
                var islandHex=LogicalDescendants(pickerControl).OfType<TextBox>()
                    .Single(field=>AutomationProperties.GetName(field).EndsWith(Localization.Text(" hex"),StringComparison.Ordinal));
                Check("Settings shape and color controls stay inside their reserved viewport",shapeFits && SettingsControlsFit(islandHex));
                Check("Color picker exposes hue and keyboard RGB controls",
                    LogicalDescendants(pickerControl).OfType<Slider>().Any(slider=>slider.IsVisible &&
                        AutomationProperties.GetName(slider).EndsWith(Localization.Text(" hue"),StringComparison.Ordinal)) &&
                    LogicalDescendants(pickerControl).OfType<TextBox>().Count(field=>field.IsVisible && field!=islandHex)==3);
                string originalColor=app.Store.Load<Settings>("settings").Background;
                string testColor=originalColor=="#182028"?"#25221E":"#182028";
                islandHex.Text=testColor;
                Check("Integrated color picker stages a valid hex color until Apply",
                    pickerControl.Value==testColor && app.Store.Load<Settings>("settings").Background==originalColor);
                Capture(settings,"settings-color-picker");
                bool savedColor=await ApplySettings(saved=>saved.Background==testColor);
                Check("Integrated color picker persists a valid hex color after Apply",savedColor);
                if(savedColor)
                {
                    OpenSettingsSection("Color & material");
                    var restoredPicker=SettingsControl<ColorPicker>("illustrated-control:islandColor");
                    LogicalDescendants(restoredPicker).OfType<TextBox>()
                        .Single(field=>AutomationProperties.GetName(field).EndsWith(Localization.Text(" hex"),StringComparison.Ordinal)).Text=originalColor;
                    Check("Color picker restores the previous surface color",await ApplySettings(saved=>saved.Background==originalColor));
                }
            });

            await SettingsProbe("Motion",async ()=>
            {
                settings.OpenCategory("Motion");
                var profiles=SettingsControl<Button>("Save the battery¦frames");
                var choices=LogicalDescendants((System.Windows.Controls.Primitives.UniformGrid)profiles.Parent).OfType<Button>().ToArray();
                Check("Performance choices show localized labels with the saved Auto selection",
                    profiles.IsVisible && choices.Select(AutomationProperties.GetName).SequenceEqual(
                        new[]{"Auto¦frames","Save the battery¦frames","Smoother¦frames"}.Select(Localization.Text)) && choices[0].BorderThickness.Left==2);
                profiles.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check("Save power choice persists the existing profile ID after Apply",await ApplySettings(saved=>saved.Performance=="Hemat"));
                SettingsControl<Button>("Auto¦frames").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check("Switching back restores the saved Auto profile",await ApplySettings(saved=>saved.Performance=="Auto"));
            });

            await SettingsProbe("Widgets and tools",async ()=>
            {
                settings.OpenCategory("Content");
                var hover=OpenSettingsSection("Hover pages");
                var follows=SettingsControl<CheckBox>("Show all active widgets in hover",hover);
                bool wasFollowing=follows.IsChecked==true;
                follows.IsChecked=false;
                var hoverGrip=LogicalDescendants(hover).OfType<Button>().First(button=>
                    AutomationProperties.GetName(button).StartsWith(Localization.Text("Drag to reorder "),StringComparison.Ordinal));
                Check("Hover page toggles and reorder controls remain inside Settings",SettingsControlsFit(follows) && hoverGrip.IsVisible);
                follows.IsChecked=wasFollowing;
                Capture(settings,"settings-interaction");

                var widgets=OpenSettingsSection("Enabled widgets & order");
                var toggles=LogicalDescendants(widgets).OfType<CheckBox>()
                    .Where(box=>UI.Identity(box).StartsWith(SettingsWindow.WidgetOrderPrefix+"widgets:",StringComparison.Ordinal)).ToArray();
                string WidgetToggle(string id)=>SettingsWindow.WidgetOrderPrefix+"widgets:"+id;
                Check("All widget switches are available",app.Settings.Widgets.GroupBy(item=>IslandPanelPresentation.PageFor(item.Id)).Where(group=>group.Count()==1).
                    All(group=>toggles.Any(toggle=>toggle.IsVisible && UI.Identity(toggle)==WidgetToggle(group.Single().Id))));
                var grips=LogicalDescendants(widgets).OfType<Button>().Where(button=>button.Content as string=="⠿").ToArray();
                Check("Every island tab has a card with a grip",grips.Length==app.Settings.Widgets.Select(item=>IslandPanelPresentation.PageFor(item.Id)).Distinct().Count());
                Capture(settings,"settings-widgets");

                var originalOrder=app.Settings.Widgets.Select(item=>item.Id).ToArray();
                var movingWidget=app.Settings.Widgets[^1];
                var card=(Border)((StackPanel)((DockPanel)grips[0].Parent).Parent).Parent;
                card.BringIntoView();
                settings.UpdateLayout();
                var data=new DataObject("MayBi.Order.widgets",IslandPanelPresentation.PageFor(movingWidget.Id));
                var drop=(DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs),
                    System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic,
                    null,new object[]{data,DragDropKeyStates.None,DragDropEffects.Move,card,
                        card.TranslatePoint(new Point(2,2),(UIElement)PresentationSource.FromVisual(card).RootVisual)},null)!;
                int reorderedIndex=0;
                drop.RoutedEvent=DragDrop.DropEvent;
                card.RaiseEvent(drop);
                Check("Widget reorder stages changes while preserving the committed order",
                    drop.Handled && app.Store.Load<Settings>("settings").Widgets.Select(item=>item.Id).SequenceEqual(originalOrder));
                Check("Widget reorder is persisted after Apply",await ApplySettings(saved=>saved.Widgets[reorderedIndex].Id==movingWidget.Id));
            });

            await SettingsProbe("installed app picker",async ()=>
            {
                var pickedApps=new List<Shortcut>();
                var picker=new AppPicker(settings,item=>pickedApps.Add(item),new FakeAppCatalog(
                    new InstalledApp("Fixture Mail","shell:AppsFolder\\Diagnostic.Mail_abc!App","Diagnostic.Mail_abc!App"),
                    new InstalledApp("Fixture Editor",@"C:\Fixtures\Editor.lnk")));
                picker.Show();
                try
                {
                    var results=SettingsControl<ListBox>("Installed applications",picker);
                    bool loaded=await WaitUntil(()=>results.Items.Count==2);
                    SettingsControl<TextBox>("Search installed apps",picker).Text="mail";
                    Check("Installed-app picker searches injected entries without launching",loaded && results.Items.Count==1);
                    Capture(picker,"app-picker-fixture");
                    InvokeSettingsButton(SettingsControl<Button>("Add selected app",picker));
                    Check("Installed picker returns the selected persistent app identity",
                        pickedApps.Count==1 && pickedApps[0].AppId=="Diagnostic.Mail_abc!App");
                }
                finally { if(picker.IsVisible)picker.Close(); }

                var explorerIcon=await AppIconCache.GetAsync(new Shortcut{Name="Explorer",
                    Target=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")});
                Check("Native application icons load as frozen bitmaps",explorerIcon!=null && explorerIcon.IsFrozen);
                var discoveredApps=await new WindowsAppCatalog().DiscoverAsync(System.Threading.CancellationToken.None);
                report.Add($"INFO  Read-only installed app discovery: {discoveredApps.Count} entries. No apps launched.");
                Check("Native installed catalog has safe distinct identities",
                    discoveredApps.Select(item=>item.Identity).Distinct(StringComparer.OrdinalIgnoreCase).Count()==discoveredApps.Count);
                var nativePicker=new AppPicker(settings,_=>{},new FakeAppCatalog(discoveredApps.Take(30).ToArray()));
                nativePicker.Show();
                try
                {
                    await WaitUntil(()=>SettingsControl<ListBox>("Installed applications",nativePicker).Items.Count>0);
                    Capture(nativePicker,"app-picker");
                }
                finally { nativePicker.Close(); }
            });

            await SettingsProbe("Position and size",async ()=>
            {
                settings.OpenCategory("Layout");
                var autoPanel=SettingsControl<CheckBox>("layout-control:auto");
                ExpandSettingsAncestors(autoPanel);
                autoPanel.IsChecked=false;
                var panelWidth=SettingsControl<Slider>("layout-control:panelWidth");
                var contentSize=SettingsControl<Slider>("layout-control:scale");
                panelWidth.Value=460;
                contentSize.Value=110;
                settings.UpdateLayout();
                Check("Settings provides editable numeric values beside layout sliders",
                    LogicalDescendants((DependencyObject)panelWidth.Parent).OfType<TextBox>()
                        .Any(control=>control.IsVisible && !control.IsReadOnly && control.Text=="460"));
                Check("Panel width and content scale are persisted",await ApplySettings(saved=>
                    !saved.PanelAutoHeight && saved.PanelWidth==460 && Math.Abs(saved.PanelScale-1.1)<.001));
                bool previewReady=await WaitUntil(()=>Descendants(settings).OfType<System.Windows.Controls.Primitives.ToggleButton>()
                    .Any(button=>UI.Identity(button)=="GeometryPreviewOpen" && button.IsVisible));
                Check("Layout live preview loads its open-panel control",previewReady);
                if(previewReady)Descendants(settings).OfType<System.Windows.Controls.Primitives.ToggleButton>()
                    .Single(button=>UI.Identity(button)=="GeometryPreviewOpen").IsChecked=true;
                Capture(settings,"settings-layout");
                // Reveal schedules the opening transition only from the closed state.
                // Use the ordinary Focus page so media lyrics or the assistant cannot select a wider contour.
                overlay.Collapse();
                await WaitUntil(()=>!overlay.IsAnimating);
                overlay.SelectPage("focus",false);
                overlay.Reveal(false);
                var layoutScreen=Native.ChooseScreen(app.Settings);
                double layoutDpi=Native.Scale(layoutScreen);
                double expectedWidth=AdaptiveIslandLayout.FitWidth(460,Math.Max(1,layoutScreen.WorkingArea.Width/layoutDpi-24));
                double expectedHeight=Math.Min(app.Settings.PanelMaxHeight,Math.Max(1,layoutScreen.WorkingArea.Height/layoutDpi-16));
                bool nativeSize=await WaitUntil(()=>overlay.IsExpanded && overlay.ActivePage=="focus" && !overlay.IsAnimating &&
                    Math.Abs(overlay.PaintedWidth-expectedWidth)<.1 && Math.Abs(overlay.PaintedHeight-expectedHeight)<.1);
                Check("Custom panel size reaches the native overlay",nativeSize);
                if(!nativeSize)report.Add($"INFO  Layout panel: {overlay.ActivePage}, expanded {overlay.IsExpanded}, automatic {app.Settings.PanelAutoHeight}, " +
                    $"painted {overlay.PaintedWidth:0.##} × {overlay.PaintedHeight:0.##}, expected {expectedWidth:0.##} × {expectedHeight:0.##} DIP.");
            });

            app.Settings.PanelWidth=384;app.Settings.PanelScale=1;app.ChangeSettings();

            await SettingsProbe("launch and typography",async ()=>
            {
                foreach(string mode in new[]{"IconsLabels","Icons","Text"})
                {
                    app.Settings.CategoryStyle=mode;app.Settings.LaunchStyle=mode;app.ChangeSettings();
                    overlay.Reveal(false);
                    overlay.SelectPage("access");
                    await Task.Delay(400);
                    CaptureContour("launch-"+mode);
                    string media=Localization.Text("Media");
                    var mediaCategory=ActionButton(media);
                    Check("Legacy category style becomes accessible dot navigation: "+mode,app.Settings.CategoryStyle=="Dots" &&
                        mediaCategory.ToolTip?.ToString()==media && AutomationProperties.GetName(mediaCategory)==media &&
                        mediaCategory.Content is System.Windows.Shapes.Rectangle dot && dot.Height==5 && dot.RadiusX>0 &&
                        !Descendants(mediaCategory).OfType<TextBlock>().Any());
                    var firstShortcut=ActionButton(app.Settings.Shortcuts[0].Name);
                    Check("Launch presentation respects its label style: "+mode,Descendants(firstShortcut).OfType<TextBlock>().Any(t=>t.IsVisible)
                        ==(mode!="Icons" || !Descendants(firstShortcut).OfType<Image>().Any(i=>i.Source!=null)));
                }
                app.Settings.BoldMediaTitle=false;app.Settings.BoldHeadings=true;app.ChangeSettings();overlay.ShowCommands(false);
                await Task.Delay(100);
                Check("Bold heading option affects tool titles independently",Descendants(overlay).OfType<TextBlock>().Any(text=>
                    text.Text==Localization.Text("Command bar") && text.FontWeight==FontWeights.SemiBold));
                Click(Localization.Text("Back"));
            });
            app.Settings.CategoryStyle="Dots";app.Settings.LaunchStyle="IconsLabels";
            app.Settings.BoldMediaTitle=true;app.Settings.BoldHeadings=false;app.ChangeSettings();overlay.SelectPage("media");



            await SettingsProbe("Clock and system",()=>
            {
                settings.OpenCategory("System");
                var monitor=OpenSettingsSection("Monitor details");
                bool monitorOptions=new[]{"Network transfer rates","Storage capacity","Processes by memory"}
                    .All(label=>SettingsControl<CheckBox>(label,monitor).IsVisible);
                var clock=OpenSettingsSection("Clock");
                Check("Monitor and clock options are available",monitorOptions &&
                    new[]{"24-hour clock","Show seconds in Status","Show date"}.All(label=>SettingsControl<CheckBox>(label,clock).IsVisible));
                Capture(settings,"settings-system");
                return Task.CompletedTask;
            });

            await SettingsProbe("Music and sound",()=>
            {
                settings.OpenCategory("Audio");
                InvokeSettingsButton(SettingsControl<Button>("music-tab:3"));
                settings.UpdateLayout();
                var mixer=SettingsControl<Button>("Open volume mixer");
                Check("Settings has a direct mixer action",mixer.IsEnabled && mixer.IsVisible);
                Capture(settings,"settings-audio");
                return Task.CompletedTask;
            });

            await SettingsProbe("responsive window",async ()=>
            {
                settings.OpenCategory("Application");
                settings.UpdateLayout();
                Capture(settings,"settings-application");
                var settingsScreen=Native.ChooseScreen(app.Settings);
                var workArea=settingsScreen.WorkingArea;
                double workScale=Native.Scale(settingsScreen);
                Check("Settings window fits its work area",settings.ActualWidth<=workArea.Width/workScale+1 &&
                    settings.ActualHeight<=workArea.Height/workScale+1);

                settings.OpenCategory("Audio");
                settings.Width=settings.MinWidth;settings.Height=640;
                await Task.Delay(180);
                settings.UpdateLayout();
                var form=SettingsControl<ScrollViewer>("Settings form viewport");
                var preview=SettingsControl<Expander>("Settings live preview");
                var catalogueButton=SettingsControl<Button>("All sections");
                var catalogue=SettingsControl<ScrollViewer>("Settings category viewport");
                Check("Narrow Settings collapses the audio preview and keeps the form usable",
                    !preview.IsExpanded && form.IsVisible && form.ActualWidth>300 && catalogueButton.IsVisible);
                Capture(settings,"settings-narrow");

                settings.Height=420;
                await Task.Delay(180);
                settings.UpdateLayout();
                Check("Short Settings preserves a usable form viewport",form.ActualHeight>=80 && form.ActualWidth>=300);
                InvokeSettingsButton(catalogueButton);
                settings.UpdateLayout();
                Check("Short Settings keeps the category catalogue scrollable",catalogue.IsVisible && catalogue.ScrollableHeight>0);
                Capture(settings,"settings-short");
                InvokeSettingsButton(catalogueButton);
            });

            settings.Close();

            var savedWidgets=app.Settings.Widgets.Select(w=>(w.Id,w.Enabled)).ToArray();

            app.Settings.CompactLayout=false;app.Settings.PanelAutoHeight=false;
            app.Settings.PanelWidth=520;app.Settings.PanelMaxHeight=320;app.ChangeSettings();

            overlay.OpenMixer();await Task.Delay(500);overlay.UpdateLayout();

            bool ClassicWidgetsVisible(OverlayWindow window)=>Descendants(window).OfType<TextBlock>().Any(t=>t.Text=="Activity" && t.IsVisible);

            Check("Compact to classic mixer attaches a visible mixer without changing widget preferences",!app.Settings.CompactLayout && overlay.ActivePage=="mixer" && ActionButton("Back to widgets").IsVisible && savedWidgets.SequenceEqual(app.Settings.Widgets.Select(w=>(w.Id,w.Enabled))));

            Check("Classic mixer honors custom panel geometry",Math.Abs(overlay.PaintedWidth-520)<.1 && Math.Abs(overlay.PaintedHeight-320)<.1);CaptureContour("classic-mixer");

            Click("Back to widgets");await Task.Delay(500);overlay.UpdateLayout();

            Check("Mixer Back returns to classic scrolling widgets",ClassicWidgetsVisible(overlay) && overlay.ActivePage!="mixer" && Math.Abs(overlay.PaintedWidth-520)<.1 && Math.Abs(overlay.PaintedHeight-320)<.1);

            var classicScroll=(ScrollViewer)typeof(OverlayWindow).GetField("scroll",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(overlay)!;classicScroll.ScrollToEnd();await Task.Delay(100);

            Check("Classic widgets remain scrollable at a custom height",classicScroll.ScrollableHeight>0 && classicScroll.VerticalOffset>0);

            overlay.OpenMixer();overlay.Collapse();overlay.Reveal(false);await Task.Delay(500);overlay.UpdateLayout();

            Check("Collapsing the mixer restores classic content on reopen",ClassicWidgetsVisible(overlay) && overlay.ActivePage!="mixer");

            overlay.OpenMixer();app.ChangeSettings();await Task.Delay(150);overlay.UpdateLayout();

            Check("Applying settings clears the transient classic mixer",ClassicWidgetsVisible(overlay) && overlay.ActivePage!="mixer");

            var freshClassic=new OverlayWindow(app){DiagnosticRun=true};

            try

            {

                freshClassic.Show();freshClassic.OpenMixer();await Task.Delay(500);freshClassic.UpdateLayout();

                var freshBack=Descendants(freshClassic).OfType<Button>().Single(b=>AutomationProperties.GetName(b)=="Back to widgets");

                Check("A fresh classic overlay opens its attached mixer",freshClassic.ActivePage=="mixer" && freshBack.IsVisible && !app.Settings.CompactLayout);

                freshBack.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(350);freshClassic.UpdateLayout();

                Check("A fresh classic mixer returns to widgets",ClassicWidgetsVisible(freshClassic));freshClassic.Collapse();await Task.Delay(350);

            }

            finally{freshClassic.Cleanup();freshClassic.Hide();}

            app.Settings.CompactLayout=true;app.Settings.PanelWidth=384;app.Settings.PanelMaxHeight=408;app.ChangeSettings();

            overlay.OpenMixer();await Task.Delay(300);Check("Mixer opening animation settles before capture",await WaitUntil(()=>!overlay.IsAnimating));overlay.UpdateLayout();CaptureContour("audio-mixer");

            var nativeMixer=new AudioMixer().Snapshot();

            Check("Mixer renders app rows when native sessions are available",nativeMixer.Apps.Count==0 || Descendants(overlay).OfType<Slider>().Any(control=>AutomationProperties.GetName(control).StartsWith("App ")));

            Click("Show output volumes");await Task.Delay(200);Check("Mixer output animation settles before capture",await WaitUntil(()=>!overlay.IsAnimating));overlay.UpdateLayout();CaptureContour("audio-outputs");

            Check("Mixer renders output rows when native endpoints are available",nativeMixer.Outputs.Count==0 || Descendants(overlay).OfType<Slider>().Any(control=>AutomationProperties.GetName(control).StartsWith("Output ")));Click("Show app volumes");

            Check("Mixer omits bulk step controls",!Descendants(overlay).OfType<Button>().Any(b=>AutomationProperties.GetName(b).StartsWith("All apps ") || AutomationProperties.GetName(b).StartsWith("All outputs ")));

            Check("Mixer opens without a live audio write",overlay.ActivePage=="mixer" && Descendants(overlay).OfType<Button>().Any(b=>AutomationProperties.GetName(b)=="Back to media"));

            overlay.SelectPage("media");overlay.OpenAudioMenu();await Task.Delay(150);if(overlay.AudioPopup is ContextMenu audioPopup && audioPopup.ActualWidth>0){Capture(audioPopup,"audio-popup");Check("Audio popup uses the custom dark border without a native gutter",audioPopup.Template.FindName("PART_Popup",audioPopup)==null && audioPopup.Background is SolidColorBrush brush && brush.Color.R<50);audioPopup.IsOpen=false;}

            // Detailed monitoring now lives in MayFinder. The island retains
            // Status for the date and other widgets without sampling this card.
            overlay.SelectPage("status");await Task.Delay(350);overlay.UpdateLayout();
            string statusDate=DateTime.Now.ToString("ddd, dd MMM",Localization.DisplayCulture);
            Check("Compact Status keeps the date and leaves detailed monitoring to MayFinder",
                overlay.ActivePage=="status" && Descendants(overlay).OfType<TextBlock>().Any(t=>t.IsVisible && t.Text==statusDate)
                && !Descendants(overlay).OfType<TextBlock>().Any(t=>t.IsVisible && t.Text==Localization.Text("System uptime"))
                && !overlay.MonitorPolling && !overlay.MonitorBusy);
            CaptureContour("system-status");
            app.Settings.CompactLayout=false;app.ChangeSettings();overlay.Reveal(false);overlay.UpdateLayout();
            Check("Classic island does not attach or poll the retired system monitor widget",
                IslandPanelPresentation.Widgets(app.Settings).All(widget=>widget.Id!="system")
                && !overlay.MonitorPolling && !overlay.MonitorBusy);
            app.Settings.CompactLayout=true;app.ChangeSettings();overlay.Collapse();

            // These checks are about the separate volume indicator, so the island leaves the volume to it.
            app.Settings.VolumeInIsland=false;double feedbackWidth=app.Settings.Width;bool feedbackClockFormat=app.Settings.Clock24Hour;

            app.Settings.Width=180;app.Settings.Clock24Hour=false;app.ChangeSettings();await Task.Delay(100);

            overlay.DiagnosticFeedFeedback(false,100);await Task.Delay(250);Check("Minimum-width island keeps its layout while volume shows 100%",overlay.DiagnosticVolumeIndicators is {VisibleCount:>0,Label:"100%"});

            overlay.DiagnosticFeedFeedback(false,0,true);await Task.Delay(1100);Check("Ordinary status updates keep the floating mute feedback visible",overlay.DiagnosticVolumeIndicators is {VisibleCount:>0,Label:"0%"});

            await Task.Delay(1200);bool feedbackExpired=await WaitUntil(()=>overlay.FeedbackHasExpired,4000);Check("Closed feedback expires and restores configured clock",feedbackExpired);if(!feedbackExpired)report.Add("INFO  "+overlay.FeedbackDiagnosticState);

            app.Settings.Width=feedbackWidth;app.Settings.Clock24Hour=feedbackClockFormat;app.ChangeSettings();

            overlay.DiagnosticFeedFeedback(false,42);await Task.Delay(200);Check("Volume feedback does not open the island panel",!overlay.IsExpanded && !overlay.IsPeeking && overlay.DiagnosticVolumeIndicators is {VisibleCount:>0,Label:"42%"});

            await Task.Delay(1200);overlay.DiagnosticFeedFeedback(false,43);await Task.Delay(1100);Check("Repeated volume updates renew the same indicators",overlay.DiagnosticVolumeIndicators is {VisibleCount:>0,Label:"43%"} && !overlay.IsExpanded);

            overlay.DiagnosticFeedFeedback(true,70);await Task.Delay(200);CaptureContour("closed-brightness");Check("Brightness feedback uses injected real-value path without device writes",overlay.HeaderLabel.Text=="70%" && !overlay.IsExpanded);

            overlay.ToggleVisibility();overlay.DiagnosticFeedFeedback(false,99);Check("Manual hiding suppresses floating feedback",overlay.UserHidden && !overlay.IsVisible && (overlay.DiagnosticVolumeIndicators?.VisibleCount ?? 0)==0);overlay.ToggleVisibility();

            Check("Isolated fixture leaves visibility hotkey disabled",!app.Settings.VisibilityHotkeyEnabled && !overlay.HasVisibilityHotkey);

            bool originalFollowsWidgets=app.Settings.HoverFollowsWidgets;app.Settings.HoverFollowsWidgets=false;var originalViews=app.Settings.HoverViews.Select(view=>new WidgetSetting{Id=view.Id,Enabled=view.Enabled}).ToList();

            app.Settings.HoverViews=originalViews.OrderByDescending(view=>view.Id=="notes").ToList();app.ChangeSettings();overlay.PreviewActivity();overlay.SelectPeek("notes");overlay.NavigatePeek(1);Check("Custom hover ordering is used by navigation",overlay.HoverDeckIds[0]=="notes" && overlay.PeekPage=="media");overlay.Collapse();app.Settings.HoverViews=originalViews;app.Settings.HoverFollowsWidgets=originalFollowsWidgets;app.ChangeSettings();



            overlay.Collapse();System.Windows.Input.Keyboard.ClearFocus();
            foreach(string fixtureKind in new[]{"fullscreen","maximized"})

            {

                var fixtureScreen=Native.ChooseScreen(app.Settings);double fixtureScale=Native.Scale(fixtureScreen);var fixtureBounds=fixtureScreen.Bounds;

                var start=new ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=false,CreateNoWindow=true};

                foreach(string arg in new[]{"--window-fixture",fixtureKind,(fixtureBounds.Left/fixtureScale).ToString(System.Globalization.CultureInfo.InvariantCulture),(fixtureBounds.Top/fixtureScale).ToString(System.Globalization.CultureInfo.InvariantCulture),(fixtureBounds.Width/fixtureScale).ToString(System.Globalization.CultureInfo.InvariantCulture),(fixtureBounds.Height/fixtureScale).ToString(System.Globalization.CultureInfo.InvariantCulture)})start.ArgumentList.Add(arg);

                using var external=Process.Start(start)!;

                try

                {

                    bool ready=await WaitUntil(()=>{external.Refresh();return external.MainWindowHandle!=IntPtr.Zero;},5000);Check("External "+fixtureKind+" fixture starts",ready);

                    if(ready){await Task.Delay(200);external.Refresh();var handle=external.MainWindowHandle;Check("Automatic hide detects external "+fixtureKind+" on its display",Native.ShouldHideOn(fixtureScreen,handle,true,true));Check("Disabled automatic rules leave external "+fixtureKind+" visible",!Native.ShouldHideOn(fixtureScreen,handle,false,false));

                        bool savedMaximized=app.Settings.HideMaximized;bool savedFullscreen=app.Settings.HideFullscreen;app.Settings.HideMaximized=app.Settings.HideFullscreen=true;overlay.DiagnosticPointerPresent=false;typeof(OverlayWindow).GetField("visibilityOverride",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.SetValue(overlay,IntPtr.Zero);overlay.DiagnosticEnvironment(handle);overlay.CheckEnvironment();await WaitUntil(()=>overlay.IsTucked && !overlay.TuckMoving && !overlay.IsAnimating);Check("Injected external "+fixtureKind+" tucks the island at the edge",overlay.EnvironmentHidden && overlay.IsVisible && overlay.IsTucked && overlay.VisibleBounds.Height<=app.Settings.TuckEdge+.1 && !overlay.LiveRunning);CaptureContour("auto-tucked-"+fixtureKind);

                        overlay.DiagnosticPointerPresent=true;overlay.RevealTuckedPreview();await Task.Delay(700);overlay.CheckEnvironment();Check("Tucked edge reveals a hover without opening the panel "+fixtureKind,overlay.IsVisible && overlay.IsPeeking && !overlay.IsExpanded && !overlay.IsTucked);CaptureContour("auto-revealed-"+fixtureKind);overlay.DiagnosticPointerPresent=false;overlay.Collapse();await WaitUntil(()=>overlay.IsTucked && !overlay.TuckMoving && !overlay.IsAnimating);Check("Collapsing the automatic preview re-tucks "+fixtureKind,overlay.IsTucked && overlay.VisibleBounds.Height<=app.Settings.TuckEdge+.1);

                        overlay.ToggleVisibility();Check("Manual hide fully removes a tucked island "+fixtureKind,!overlay.IsVisible && overlay.UserHidden);overlay.ToggleVisibility();await Task.Delay(2100);overlay.CheckEnvironment();Check("Manual show overrides the current external "+fixtureKind,overlay.IsVisible && !overlay.IsExpanded && !overlay.IsTucked && overlay.VisibilityOverride==handle);app.Settings.HideMaximized=savedMaximized;app.Settings.HideFullscreen=savedFullscreen;foreach(var other in System.Windows.Forms.Screen.AllScreens.Where(d=>d.DeviceName!=fixtureScreen.DeviceName))Check("External "+fixtureKind+" does not hide another display",!Native.ShouldHideOn(other,handle,true,true));}

                }

                finally{overlay.DiagnosticPointerPresent=false;overlay.DiagnosticEnvironment(null);if(!external.HasExited){external.CloseMainWindow();if(!await Task.Run(()=>external.WaitForExit(1500)))external.Kill();}}

            }

            // A normal borderless app window provides a deterministic fullscreen target on the current monitor.

            var screen=Native.ChooseScreen(app.Settings);double scale=Native.Scale(screen);

            var full=new Window{Title="MayBi fullscreen test fixture",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Left=screen.Bounds.Left/scale,Top=screen.Bounds.Top/scale,Width=screen.Bounds.Width/scale,Height=screen.Bounds.Height/scale,Background=Brushes.DimGray};

            full.Show();full.Activate();await Task.Delay(350);

            var fixtureHandle=new WindowInteropHelper(full).Handle;

            Check("Fullscreen rules exclude MayBi process windows",!Native.IsFullscreenWindow(screen,fixtureHandle,new WindowInteropHelper(overlay).Handle));

            if(Native.GetForegroundWindow()==fixtureHandle)

            { overlay.CheckEnvironment();Check("Own fullscreen fixture does not hide MayBi",overlay.IsVisible); }

            else report.Add("MANUAL  Fullscreen auto-hide UI: fixture could not acquire foreground; detection was checked directly.");

            full.Close();await Task.Delay(150);overlay.CheckEnvironment();Check("Overlay returns after fullscreen",overlay.IsVisible);

            foreach(var monitor in System.Windows.Forms.Screen.AllScreens)

            {

                app.Settings.DisplayMode="Selected";app.Settings.Monitor=monitor.DeviceName;app.ChangeSettings();await Task.Delay(300);

                Native.GetWindowRect(new WindowInteropHelper(overlay).Handle,out var monitorRect);

                Check("Overlay remains inside selected monitor "+monitor.DeviceName,monitorRect.Left>=monitor.Bounds.Left && monitorRect.Right<=monitor.Bounds.Right && monitorRect.Top>=monitor.Bounds.Top && monitorRect.Bottom<=monitor.Bounds.Bottom);

            }

            app.Settings.Monitor="";app.Settings.DisplayMode="Primary";app.ChangeSettings();

            await MediaFixture.Verify(app,directory,Check,line=>report.Add(line),async()=>

            {

                string originalIcon=app.Settings.ClosedMediaIcon,originalContent=app.Settings.ClosedMediaContent;var originalTimer=app.Session.Timer;var originalFocus=app.Session.Focus;var selected=app.Media.Selected;

                try

                {

                    app.Session.Timer=new();app.Session.Focus=new();app.Settings.ClosedMediaIcon="Artwork";app.ChangeSettings();overlay.Collapse();await Task.Delay(700);

                    Check("Closed island shows native session artwork without opening",overlay.ClosedCoverVisible && !overlay.IsExpanded && !overlay.IsPeeking);CaptureContour("closed-album-cover");

                    app.Settings.ClosedMediaContent="Waveform";app.ChangeSettings();await Task.Delay(700);overlay.UpdateLayout();Check("Compact waveform replaces the title while keeping album artwork",overlay.ClosedTitleWaveVisible && overlay.ClosedCoverVisible && overlay.ClosedTitleWaveWidth>40 && overlay.ClosedTitleWaveWidth<=104.1 && !overlay.IsExpanded);CaptureContour("closed-cover-waveform");

                    double savedWidth=app.Settings.Width;bool savedFormat=app.Settings.Clock24Hour;app.Settings.Width=180;app.Settings.Clock24Hour=false;app.ChangeSettings();await Task.Delay(120);overlay.UpdateLayout();Check("Closed title waveform stays usable at minimum width with a long clock",overlay.ClosedTitleWaveVisible && overlay.ClosedTitleWaveWidth>8);CaptureContour("closed-cover-waveform-narrow");app.Settings.Width=400;app.ChangeSettings();await Task.Delay(120);overlay.UpdateLayout();Check("Large closed islands do not stretch the compact waveform",overlay.ClosedTitleWaveVisible && overlay.ClosedTitleWaveWidth<=104.1);CaptureContour("closed-cover-waveform-wide");app.Settings.Width=savedWidth;app.Settings.Clock24Hour=savedFormat;

                    bool savedReduce=app.Settings.ReduceMotion;app.Settings.ReduceMotion=true;app.ChangeSettings();Check("Reduced motion keeps the selected waveform at a quiet baseline",overlay.ClosedTitleWaveVisible && overlay.ClosedTitleWaveLevel==0);app.Settings.ReduceMotion=savedReduce;app.ChangeSettings();

                    overlay.DiagnosticFeedFeedback(false,42);Check("Floating volume feedback leaves the album artwork and waveform visible",overlay.ClosedCoverVisible && overlay.ClosedTitleWaveVisible && overlay.DiagnosticVolumeIndicators is {VisibleCount:>0,Label:"42%"});await WaitUntil(()=>overlay.FeedbackHasExpired,4500);Check("Album artwork and waveform remain visible after volume feedback expires",overlay.ClosedCoverVisible && overlay.ClosedTitleWaveVisible);

                    app.Session.Timer.Start(60,DateTimeOffset.UtcNow);app.SaveSession();await Task.Delay(150);Check("Concurrent timer takes the closed dock while music keeps playing",!overlay.ClosedCoverVisible && !overlay.ClosedTitleWaveVisible && overlay.HeaderLabel.Text.StartsWith("Timer",StringComparison.Ordinal) && app.Media.Playing);app.Session.Timer=new();app.SaveSession();

                    app.Settings.ClosedMediaContent="Title";app.Settings.ClosedMediaIcon="Waveform";app.ChangeSettings();Check("Song title and waveform icon remain selectable independently",!overlay.ClosedCoverVisible && !overlay.ClosedTitleWaveVisible);

                    app.Settings.ClosedMediaIcon="Artwork";app.Media.Select(null);await app.Media.Refresh();app.ChangeSettings();Check("Missing media falls back without a stale cover",!overlay.ClosedCoverVisible);

                }

                finally{app.Session.Timer=originalTimer;app.Session.Focus=originalFocus;app.Media.Select(selected);await app.Media.Refresh();app.Settings.ClosedMediaIcon=originalIcon;app.Settings.ClosedMediaContent=originalContent;app.ChangeSettings();}

            });

            if(app.Media.Sessions.Count==0)report.Add("MANUAL  Playback commands and session switching: no active media session during diagnostics.");

            else report.Add("INFO  Windows media sessions detected: "+app.Media.Sessions.Count+"; playback not altered.");

            report.Add("INFO  Audio endpoint: "+app.Audio.Device+"; volume="+Math.Round(app.Audio.Volume*100)+"%, mute="+app.Audio.Muted);

            await InteractionDiagnostics.Run(app,overlay,directory,Check);await RefinementDiagnostics.Run(app,overlay,directory,Check);await PremiumDiagnostics.Run(app,overlay,directory,Check);await MayFinderStripDiagnostics.Run(app,overlay,directory,Check);await QuickFindDiagnostics.Run(app,directory,Check);

            report.Add("INFO  Monitors attached: "+System.Windows.Forms.Screen.AllScreens.Length);

            report.Add("MANUAL  Physical monitor disconnect, alternate DPI, battery charging, and audio device hot-plug require hardware checks.");

            overlay.Collapse();

            await Task.Delay(3000); // Allow fullscreen/display transitions to settle before measuring steady idle.

            // Use a longer window to reduce sensitivity to transient post-fixture work.

            // Keep the same 2% budget and retain failed samples in the release history.

            var process=Process.GetCurrentProcess();var before=process.TotalProcessorTime;var watch=Stopwatch.StartNew();await Task.Delay(12000);process.Refresh();

            var percent=(process.TotalProcessorTime-before).TotalMilliseconds/watch.Elapsed.TotalMilliseconds/Environment.ProcessorCount*100;

            report.Add($"INFO  Idle CPU over {watch.Elapsed.TotalSeconds:0.0}s: {percent:0.00}% of total machine; working set: {process.WorkingSet64/1048576.0:0.0} MiB.");

            Check("Idle CPU below 2% of total machine",percent<2);

            overlay.ToggleVisibility();process.Refresh();before=process.TotalProcessorTime;watch.Restart();await Task.Delay(6000);process.Refresh();

            Check("Hidden overlay stops its activity timer",!overlay.LiveRunning);

            percent=(process.TotalProcessorTime-before).TotalMilliseconds/watch.Elapsed.TotalMilliseconds/Environment.ProcessorCount*100;

            report.Add($"INFO  Hidden CPU over {watch.Elapsed.TotalSeconds:0.0}s: {percent:0.00}% of total machine.");

        }

        catch(Exception ex) { failures++;report.Add("FAIL  Diagnostics exception: "+ex);app.Store.Log(ex); }

        finally

        {

            System.Windows.Input.InputManager.Current.PreProcessInput-=IsolateInput;

            report.Add("RESULT: "+failures+" failures");File.WriteAllLines(Path.Combine(directory,"integration-report.txt"),report);

            app.Quit();Environment.ExitCode=failures==0?0:1;

        }

    }

    internal static System.Collections.Generic.IEnumerable<DependencyObject> Descendants(DependencyObject parent)

    {

        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)

        {var child=VisualTreeHelper.GetChild(parent,i);yield return child;foreach(var nested in Descendants(child))yield return nested;}

    }

    internal static System.Collections.Generic.IEnumerable<DependencyObject> LogicalDescendants(DependencyObject parent)

    {

        foreach(var child in SettingsWindow.SettingTree(parent).Distinct())yield return child;

    }

    internal static SettingsScene[] SettingsExamples(SettingsWindow window)

        =>((System.Collections.Generic.List<SettingsScene>)typeof(SettingsWindow).GetField("settingExamples",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(window)!).ToArray();

    internal static void ExpandSettingsExamples(SettingsWindow window,params string[] sections)

    {

        foreach(var expander in LogicalDescendants(window).OfType<Expander>().ToArray())

            if(expander.Content is SettingsScene scene && sections.Contains(scene.Section))expander.IsExpanded=true;

        window.UpdateLayout();

    }

    internal static void ExpandSettingsAncestors(FrameworkElement target)
    {
        var groups=new System.Collections.Generic.Stack<Expander>();
        for(DependencyObject? parent=target;parent!=null;parent=SettingsWindow.SettingsParent(parent))
            if(parent is Expander expander)groups.Push(expander);
        while(groups.TryPop(out var group))group.IsExpanded=true;
        target.BringIntoView();
        target.UpdateLayout();
    }

    internal static string CurrentSettingsCategory(SettingsWindow window)=>(string)typeof(SettingsWindow).GetField("current",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(window)!;

    internal static void NavigateSettings(SettingsWindow window,string id)

        =>typeof(SettingsWindow).GetMethod("Navigate",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(window,new object[]{id});

}

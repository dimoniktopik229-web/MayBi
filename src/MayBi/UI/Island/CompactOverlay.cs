using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class OverlayWindow
{
    private bool peeking;
    private string activePage="media";
    private readonly Dictionary<string,FrameworkElement> compactPages=new();
    private readonly Dictionary<string,Button> compactTabs=new();
    private readonly Grid compactPageHost=new(),peekPanel=new(),timelinePanel=new();
    private readonly TextBlock peekTitle=UI.Caption("",13),peekSubtitle=UI.Caption("",11,UI.Muted);
    private readonly Image peekArt=new(){Width=56,Height=56,Stretch=Stretch.UniformToFill};
    private readonly ProgressBar peekProgress=new(){Minimum=0,Maximum=1,Height=3,Background=UI.Brush("#34363D"),Foreground=Brushes.White,BorderThickness=new(0)};
    private readonly TextBlock peekElapsed=UI.Caption("",11,UI.Muted),peekDuration=UI.Caption("",11,UI.Muted);
    private readonly TranslateTransform peekArtSlide=new();
    private readonly System.Windows.Controls.Grid peekCoverContent=new();
    private FrameworkElement peekFallback=null!;
    private readonly ActivityVisual peekWave=new(){Width=58,Height=16,WaveOnly=true};
    private Button? peekPlay;
    private Border? peekCover;
    private readonly Slider seekSlider=new(){Minimum=0,Maximum=1,TickFrequency=.001,SmallChange=.01,LargeChange=.05,IsMoveToPointEnabled=true,Height=24,Margin=new(0)};
    private readonly TextBlock elapsed=UI.Caption("0:00",11,UI.Muted),duration=UI.Caption("0:00",11,UI.Muted);
    private readonly DispatcherTimer hoverDelay=new(){Interval=TimeSpan.FromMilliseconds(180)},leaveDelay=new(){Interval=TimeSpan.FromMilliseconds(300)},seekDelay=new(){Interval=TimeSpan.FromMilliseconds(140)};
    // Keep enough transparent host space for every contour state, including
    // pages that grow beyond the saved manual panel height.
    private double HostHeight=>Math.Max(expandedHeight,Math.Max(Math.Max(PeekExpandedHeight,MediaPeekHeight),AssistantPeekHeight));
    internal bool IsPeeking=>peeking;
    internal string ActivePage=>activePage;
    private static string PageFor(string widget)=>IslandPanelPresentation.PageFor(widget);
    private static string PageName(string page)=>IslandPanelPresentation.PageName(page);
    private string? hoverPanelWidget;
    private bool WidgetOn(string id)=>id==hoverPanelWidget || app.Settings.Widgets.Any(w=>w.Enabled && w.Id==id);
    private IEnumerable<WidgetSetting> PanelWidgets=>IslandPanelPresentation.Widgets(app.Settings,hoverPanelWidget);
    private void OpenHoverPanel(string widget,bool activate=true)
    {
        LeaveAssistantPanel();
        string page=PageFor(widget);
        bool hidden=!app.Settings.Widgets.Any(w=>w.Enabled && w.Id==widget) || !app.Settings.CompactLayout && Settings.ToolNames.ContainsKey(widget);
        bool leavingMixer=classicMixerOpen;classicMixerOpen=false;
        if(leavingMixer || hoverPanelWidget!=(hidden?widget:null))
        {FlushNotes();hoverPanelWidget=hidden?widget:null;activePage=page;BuildBody();}
        Reveal(activate);
        if(app.Settings.CompactLayout)SelectPage(page,false);
        scroll.ScrollToTop();UpdateSystemMonitor();
    }
    private void InitializeCompactInteraction()
    {
        ContentRendered+=(_,_)=>Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>
        {
            // Prepare only the lightweight preview shell after startup has painted.
            // Editors and other widget pages remain lazy. Pointer entry starts its
            // delay immediately, without constructing controls on the input path.
            if(!DiagnosticRun && !app.Quitting && app.Settings.HoverPeek && app.Settings.CompactLayout)EnsurePeekDeck();
        }));
        root.MouseEnter+=(_,_)=>{if(DiagnosticRun)return;if(IsTucked){RevealTuckedPreview();return;}leaveDelay.Stop();if(peeking){automaticPreview=false;activityDismiss.Stop();}else{previewKind=activityTitle=activityDetail="";}if(!coverGesture.Pressed && !expanded && !peeking && app.Settings.HoverPeek && app.Settings.CompactLayout && !userHidden && !TuckRequested)hoverDelay.Start();};
        root.MouseLeave+=(_,_)=>{if(DiagnosticRun)return;hoverDelay.Stop();if(peeking || TuckRequested)leaveDelay.Start();};
        hoverDelay.Tick+=(_,_)=>{hoverDelay.Stop();if(assistantCharacterButton.IsMouseOver){if(!SparkHoverHints())PreviewAssistant();return;}if(PointerInside() && !expanded && !userHidden && !TuckRequested)PreviewActivity();};
        leaveDelay.Tick+=(_,_)=>
        {
            leaveDelay.Stop();if(!(peeking || TuckRequested) || AssistantReplyVisible || hintShown || PointerInside() || fileDragActive)return;
            // A drop-down hanging outside the panel keeps it open; collapse once it closes with the pointer outside.
            if(OwnedPopupOpen){leaveDelay.Start();return;}
            if(!PeekInteractionActive)Collapse();
        };
        peekMedia.HorizontalAlignment=HorizontalAlignment.Center;peekMedia.VerticalAlignment=VerticalAlignment.Top;peekMedia.Width=286;peekMedia.Height=100;peekMedia.Margin=new(0);
        peekMedia.RowDefinitions.Add(new(){Height=new GridLength(56)});peekMedia.RowDefinitions.Add(new(){Height=new GridLength(18)});peekMedia.RowDefinitions.Add(new(){Height=new GridLength(18)});
        peekMedia.ColumnDefinitions.Add(new(){Width=GridLength.Auto});peekMedia.ColumnDefinitions.Add(new());peekMedia.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        peekArt.RenderTransform=peekArtSlide;
        peekCoverContent.Children.Add(WrapArtwork(peekArt));peekFallback=Icons.Create("activity",28);peekCoverContent.Children.Add(peekFallback);
        // A rounded-square cover: small in the brief peek, larger in the full mini player.
        var cover=new Border{CornerRadius=new(14),Child=peekCoverContent,Background=UI.Brush("#16FFFFFF"),Width=56,Height=56,Margin=new(0,0,16,0),VerticalAlignment=VerticalAlignment.Center};
        peekCover=cover;cover.Clip=new RectangleGeometry(new Rect(0,0,56,56),14,14);peekMedia.Children.Add(cover);
        peekTitle.FontSize=15;peekSubtitle.FontSize=12;peekSubtitle.Margin=new(0,6,0,0);
        peekTitle.TextWrapping=TextWrapping.NoWrap;peekTitle.TextTrimming=TextTrimming.CharacterEllipsis;peekTitle.FontWeight=FontWeights.SemiBold;
        peekSubtitle.TextWrapping=TextWrapping.NoWrap;peekSubtitle.TextTrimming=TextTrimming.CharacterEllipsis;
        var info=new StackPanel{VerticalAlignment=VerticalAlignment.Center};peekInfo=info;peekTitleFull=IslandMockupStyle.TwoLineTitle(peekTitle,16,21);peekTitleFull.Visibility=Visibility.Collapsed;info.Children.Add(peekTitleFull);info.Children.Add(WrapTitle(peekTitle));info.Children.Add(WrapTitle(peekSubtitle));Grid.SetColumn(info,1);peekMedia.Children.Add(info);
        peekPlay=Icons.Button("play","Play or pause from preview",()=>_=app.Media.Command("toggle"),true,38);peekPlay.Margin=new(16,0,0,0);Grid.SetColumn(peekPlay,2);peekMedia.Children.Add(peekPlay);
        Grid.SetRow(peekProgress,1);Grid.SetColumnSpan(peekProgress,3);peekProgress.Margin=new(0,12,0,0);peekProgress.Height=4;peekMedia.Children.Add(peekProgress);
        var peekTimes=new DockPanel{Margin=new(0,6,0,0)};peekTimeRow=peekTimes;DockPanel.SetDock(peekDuration,Dock.Right);peekTimes.Children.Add(peekDuration);peekTimes.Children.Add(peekElapsed);Grid.SetRow(peekTimes,2);Grid.SetColumnSpan(peekTimes,3);peekMedia.Children.Add(peekTimes);
        Grid.SetRow(peekWave,2);Grid.SetColumn(peekWave,1);peekWave.HorizontalAlignment=HorizontalAlignment.Center;peekWave.Margin=new(0,6,0,0);peekMedia.Children.Add(peekWave);

        timelinePanel.RowDefinitions.Add(new(){Height=GridLength.Auto});timelinePanel.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var labels=new DockPanel();DockPanel.SetDock(duration,Dock.Right);labels.Children.Add(duration);labels.Children.Add(elapsed);timelinePanel.Children.Add(labels);
        Grid.SetRow(labels,1);timelinePanel.Children.Add(seekSlider);seekSlider.Height=22;seekSlider.Template=IslandMockupStyle.Slider(5,12,"IslandFill");
        foreach(var time in new[]{elapsed,duration}){time.FontSize=11;time.FontWeight=FontWeights.Medium;time.Foreground=UI.Muted;}
        IslandMockupStyle.ApplyColors(null);UI.LocalizedName(seekSlider,"Playback position");
        InitializeMediaTimeline();
        seekSlider.PreviewMouseLeftButtonDown+=(_,e)=>
        {
            if(!seekSlider.IsEnabled || !seekSlider.IsHitTestVisible || updating)return;
            seekSlider.ApplyTemplate();
            if(seekSlider.Template.FindName("PART_Track",seekSlider) is not System.Windows.Controls.Primitives.Track track)return;
            // Thumb gestures keep native dragging. Track clicks seek without depending
            // on whether WPF has assigned keyboard focus before ValueChanged fires.
            if(track.Thumb?.IsMouseOver==true)return;
            double target=track.ValueFromPoint(e.GetPosition(track));if(!double.IsFinite(target))return;
            seekSlider.Focus();seekSlider.SetCurrentValue(System.Windows.Controls.Primitives.RangeBase.ValueProperty,Math.Clamp(target,seekSlider.Minimum,seekSlider.Maximum));
            seekDelay.Stop();seekDelay.Start();e.Handled=true;
        };
        seekSlider.ValueChanged+=(_,_)=>{if(!updating && (seekSlider.IsMouseCaptureWithin || seekSlider.IsKeyboardFocusWithin)){seekDelay.Stop();seekDelay.Start();}};
        seekDelay.Tick+=async(_,_)=>{seekDelay.Stop();await CommitSeek(seekSlider.Value);};
    }
    private void StopHoverTimers(){hoverDelay.Stop();leaveDelay.Stop();detailDelay.Stop();assistantHover.Stop();}
    internal void PreviewActivity()
    {
        if(app.Notifications.Current!=null && !expanded && !peeking && !fileDragActive && !userHidden){OpenNotice();return;}
        if(PeekPages().Length==0 || (!app.Settings.CompactLayout && !tuckPreview && !fileDragActive) || (!app.Settings.HoverPeek && !automaticPreview && !tuckPreview && !fileDragActive) || expanded || peeking || userHidden || (TuckRequested && !tuckPreview && !fileDragActive))return;
        peeking=true;RefreshNoticeEdge();SyncAssistantVisibility();Show();Dimensions();ConfigurePerformance();peekDetailed=!app.Settings.TwoStageHover || automaticPreview;detailDelay.Stop();if(!peekDetailed)detailDelay.Start();
        scroll.Visibility=Visibility.Collapsed;compact.IsHitTestVisible=false;Motion.Fade(compact,0,80);
        PreparePeekDeck();
        peekPanel.Visibility=Visibility.Visible;peekPanel.IsHitTestVisible=true;Motion.Fade(peekPanel,1,160);
        motion.Go(surface,IslandSurface.SurfaceWidthProperty,PeekSurfaceWidth,OpenCloseSpeed.Open(app.Settings));
        motion.Go(surface,IslandSurface.SurfaceHeightProperty,PeekTargetHeight,OpenCloseSpeed.Open(app.Settings));motion.Go(surface,IslandSurface.GlassLiftProperty,1,OpenCloseSpeed.Open(app.Settings));motion.OnComplete(()=>{});UpdatePeek();WakeLiveRendering();
    }
    private void UpdatePeek(bool refreshAmbient=true)
    {
        if(!peeking || noticeShowing || assistantPeeking)return;
        UpdatePeekDeck(refreshAmbient);
        bool media=app.Media.Available;ApplyMediaTypography(peekTitle,media && app.Settings.BoldMediaTitle);
        peekArt.Visibility=media && app.Media.Artwork!=null?Visibility.Visible:Visibility.Collapsed;SwapArtwork(peekArt,media?app.Media.Artwork:null);
        peekFallback.Visibility=peekArt.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
        var now=DateTimeOffset.Now;var countdown=ActiveCountdownAt(now);
        string caption=media?app.Media.Title:countdown!=null?IslandCountdownPolicy.Name(countdown,countdown==app.Session.Focus)+" · "+countdown.Display(now):now.ToString("HH:mm");
        if(activityDetail=="Ending soon"){var ending=previewKind=="timer"?app.Session.Timer:app.Session.Focus;caption=IslandCountdownPolicy.Name(ending,ending==app.Session.Focus)+" · "+ending.Display(now);}
        if(media)SwapText(peekTitle,caption);else Motion.Text(peekTitle,caption);
        string detail=media?app.Media.Artist:countdown!=null?Localization.Text(countdown.Running?"Session running · click for controls":"Session paused"):now.ToString("dddd, d MMMM",Localization.DisplayCulture);
        if(media)SwapText(peekSubtitle,detail);else Motion.Text(peekSubtitle,detail);
        if(peekPlay!=null){peekPlay.Visibility=media?Visibility.Visible:Visibility.Collapsed;peekPlay.IsEnabled=app.Media.CanToggle;Motion.Icon(peekPlay,app.Media.Playing?"pause":"play",18,peekMockup?Brushes.White:ThemeInk.OnAccent);}
        var position=media?app.Media.Timeline():(countdown!=null?(countdown.DurationSeconds-countdown.Remaining(now),countdown.DurationSeconds):(0d,0d));
        peekProgress.Visibility=position.Item2>0?Visibility.Visible:Visibility.Collapsed;
        peekElapsed.Visibility=peekDuration.Visibility=Visibility.Visible;
        if(!peekSeeking)peekProgress.Value=position.Item2>0?Math.Clamp(position.Item1/position.Item2,0,1):0;
        ApplyPeekSeek(media,position.Item2);
        peekElapsed.Text=MediaTimelinePolicy.FormatPosition(position.Item1,position.Item2);peekDuration.Text=MediaTimelinePolicy.FormatPosition(position.Item2,position.Item2);
        if(position.Item2<=0){peekElapsed.Text=media?"":Localization.Text("No active session");peekDuration.Text=media?"":Localization.Text("Open →");}
        if(media){timelineAt=DateTimeOffset.UtcNow;timelineElapsed=position.Item1;timelineDuration=position.Item2;}
        peekWave.Visibility=peekId=="media" && media && app.Settings.LiveActivity?Visibility.Visible:Visibility.Collapsed;
        UpdateClosedLyricsDemand();
        // Full-height geometry is updated on reveal, page creation, reflow or
        // settings changes, not the media/clock data ticks. The first stage
        // still maintains hidden secondary controls as timeline data changes.
        if(!peekDetailed)ApplyPeekGeometry();
    }
    private void BuildCompactBody()
    {
        if(timelinePanel.Parent is Panel old)old.Children.Remove(timelinePanel);
        title.FontSize=18;artist.FontSize=12;artwork.Width=artwork.Height=88;clock.FontSize=26;
        var(navigation,tabRow,navScroll)=IslandPanelPresentation.Navigation(app.Settings.SectionGap,AssistantLauncher(),
            NotificationBell(28),IslandPanelPresentation.SettingsButton(app.ShowSettings,true));
        var pages=IslandPanelPresentation.Pages(PanelWidgets);
        KeyboardNavigation.SetDirectionalNavigation(tabRow,KeyboardNavigationMode.Cycle);KeyboardNavigation.SetTabNavigation(tabRow,KeyboardNavigationMode.Continue);
        void RevealCurrentTab()
        {
            string current=activePage=="mixer"?"media":activePage;
            if(compactTabs.TryGetValue(current,out var selected))PanelNavigationPresentation.RevealSelection(navScroll,selected);
        }
        navScroll.Loaded+=(_,_)=>RevealCurrentTab();
        navScroll.ScrollChanged+=(_,e)=>
        {
            if(ReferenceEquals(e.OriginalSource,navScroll)&&(e.ExtentWidthChange!=0||e.ViewportWidthChange!=0))
                RevealCurrentTab();
        };
        navScroll.PanningMode=PanningMode.HorizontalOnly;navScroll.ToolTip=Localization.Text("Panel navigation · scroll for more panels");
        navScroll.PreviewMouseWheel+=(_,e)=>{if(navScroll.ScrollableWidth>0){navScroll.ScrollToHorizontalOffset(navScroll.HorizontalOffset-e.Delta*.5);e.Handled=true;}};
        tabRow.PreviewKeyDown+=(_,e)=>
        {
            if(e.Key is not (Key.Left or Key.Right or Key.Home or Key.End) || pages.Length==0)return;
            int index=Array.FindIndex(pages,page=>compactTabs.TryGetValue(page,out var tab) && tab.IsKeyboardFocusWithin);if(index<0)return;
            int next=e.Key==Key.Home?0:e.Key==Key.End?pages.Length-1:(index+(e.Key==Key.Right?1:pages.Length-1))%pages.Length;
            SelectPage(pages[next]);compactTabs[pages[next]].Focus();compactTabs[pages[next]].BringIntoView();e.Handled=true;
        };
        body.Children.Add(navigation);body.Children.Add(compactPageHost);
        bodyReflow.Add(()=>
        {
            navigation.Margin=new(0,0,0,app.Settings.SectionGap);
        });
        foreach(string page in pages)
        {
            FrameworkElement view;if(page==activePage)view=BuildCompactPage(page);else{view=new Border();pendingCompactPages.Add(page);}view.Visibility=Visibility.Collapsed;compactPages[page]=view;compactPageHost.Children.Add(view);
            var tab=UI.Button(PageName(page),()=>SelectPage(page));StyleCategory(tab,page);AutomationProperties.SetPositionInSet(tab,tabRow.Children.Count+1);AutomationProperties.SetSizeOfSet(tab,pages.Length);compactTabs[page]=tab;tabRow.Children.Add(tab);
        }
        if(compactPages.Count==0){var empty=UI.Caption("Enable widgets in Settings.",12,UI.Muted);compactPages["media"]=empty;compactPageHost.Children.Add(empty);}
        var mixer=new Border{Visibility=Visibility.Collapsed};pendingCompactPages.Add("mixer");compactPages["mixer"]=mixer;compactPageHost.Children.Add(mixer);
        if(!compactPages.ContainsKey(activePage))activePage=compactPages.Keys.FirstOrDefault()??"media";
        SelectPage(activePage,false);
    }
    internal void SelectPage(string page,bool animate=true)
    {
        LeaveAssistantPanel();
        mediaControls?.Close(false);EnsureBody();

        if(!app.Settings.CompactLayout || commandOpen || !compactPages.ContainsKey(page))return;
        if(animate && activePage==page && compactPages[page].Visibility==Visibility.Visible)return;
        if(activePage==QuickAccessCatalog.PageId && page!=activePage)ResetQuickAccess();
        FlushNotes();EnsureCompactPage(page);InvalidateSystemMonitor();activePage=page;
        if(Settings.ToolNames.ContainsKey(page))
        {
            toolsMode=page;calendarEditing=false;
            if(toolsContent.Parent is Panel owner)owner.Children.Remove(toolsContent);
            ((Panel)compactPages[page]).Children.Add(toolsContent);RefreshTools();
        }
        scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Hidden;
        foreach(var entry in compactPages){entry.Value.Visibility=entry.Key==page?Visibility.Visible:Visibility.Collapsed;}
        UpdateSystemMonitor();
        foreach(var entry in compactTabs){entry.Value.Background=entry.Key==(page=="mixer"?"media":page)?UI.Brush(app.Settings.SelectionFill):Brushes.Transparent;entry.Value.Foreground=entry.Key==(page=="mixer"?"media":page)?UI.ContrastText(app.Settings.SelectionFill):UI.Muted;StyleCategory(entry.Value,entry.Key,entry.Key==(page=="mixer"?"media":page));}
        if(compactTabs.TryGetValue(page=="mixer"?"media":page,out var selectedTab) &&
            selectedTab.Parent is StackPanel {Parent:ScrollViewer strip})
        {
            PanelNavigationPresentation.RevealSelection(strip,selectedTab);
            _=Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>
            {
                if(activePage==page&&selectedTab.IsLoaded)PanelNavigationPresentation.RevealSelection(strip,selectedTab);
            });
        }
        if(animate)Motion.Enter(compactPages[page],4);
        scroll.ScrollToTop();Dimensions(true);
        if(expanded){motion.Go(surface,IslandSurface.SurfaceWidthProperty,expandedWidth,Math.Min(300,app.Settings.AnimationMs));motion.Go(surface,IslandSurface.SurfaceHeightProperty,expandedHeight,Math.Min(300,app.Settings.AnimationMs));motion.OnComplete(()=>{});}
    }
    private FrameworkElement BuildCompactPage(string page)
    {
        if(page==QuickAccessCatalog.PageId)return BuildQuickAccessPage();
        if(Settings.ToolNames.ContainsKey(page))return new StackPanel();
        if(page=="tools")return BuildToolsPage();
        if(page=="media")
        {
            mediaLyricsLayout=null;lyricsAside=null;mediaLyrics=null;lyricsButton=null;
            var panel=new StackPanel();
            if(WidgetOn("media"))
            {
                title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;artist.TextWrapping=TextWrapping.NoWrap;artist.TextTrimming=TextTrimming.CharacterEllipsis;artist.Margin=new(0,4,0,0);
                // The big-cover player: a large rounded-square cover, a bigger title and a calm, centred transport.
                var cover=new Border{Child=WrapArtwork(artwork),Width=112,Height=112,Margin=new(0,0,18,0),Clip=new RectangleGeometry(new Rect(0,0,112,112),22,22)};
                var marquee=WrapTitle(title);marquee.Visibility=Visibility.Collapsed;var heading=new StackPanel{Children={IslandMockupStyle.TwoLineTitle(title,17,23),marquee}};
                artist.FontWeight=FontWeights.Medium;artist.SetResourceReference(TextBlock.ForegroundProperty,"IslandArtist");artist.Margin=new(0,6,0,0);
                var row=IslandMediaPresentation.Track(cover,heading,WrapTitle(artist));row.Margin=new(0,4,0,0);var labelStack=(FrameworkElement)row.Children[1];labelStack.VerticalAlignment=VerticalAlignment.Top;labelStack.Margin=new(0,8,0,0);
                (previous,play,next)=IslandMediaPresentation.Transport("play",true,()=>_=app.Media.Command("previous"),()=>_=app.Media.Command("toggle"),()=>_=app.Media.Command("next"));playIcon="";
                previous.Margin=new(0,0,8,0);play.Margin=new(0);next.Margin=new(8,0,0,0);
                lyricsButton=Icons.Button("lyrics","Show or hide synced lyrics",ToggleLyrics,false,34);lyricsButton.Tag=new CornerRadius(17);
                var buttons=UI.Row(previous,play,next);buttons.HorizontalAlignment=HorizontalAlignment.Center;var playbackRow=new Grid{Margin=new(0,8,0,0)};playbackRow.Children.Add(buttons);lyricsButton.HorizontalAlignment=HorizontalAlignment.Right;lyricsButton.VerticalAlignment=VerticalAlignment.Center;lyricsButton.Margin=new(0);playbackRow.Children.Add(lyricsButton);
                panel.Children.Add(row);row.Loaded+=(_,_)=>QueueMediaLayout();row.IsVisibleChanged+=(_,_)=>{if(row.IsVisible)QueueMediaLayout();};
                row.SizeChanged+=(_,_)=>{bool narrow=row.ActualWidth<310;double size=narrow?64:112,corner=narrow?12:22;cover.Width=cover.Height=artwork.Width=artwork.Height=size;cover.Margin=new(0,0,narrow?14:18,0);if(previousArtwork.TryGetValue(artwork,out var outgoing))outgoing.Width=outgoing.Height=size;musicWave.Width=narrow?112:164;cover.Clip=new RectangleGeometry(new Rect(0,0,size,size),corner,corner);previous.Width=previous.Height=next.Width=next.Height=narrow?30:40;play.Width=play.Height=narrow?40:50;play.Tag=new CornerRadius(play.Width/2);title.FontSize=narrow?15:17;artist.FontSize=narrow?12:13;if(previousText.TryGetValue(title,out var oldTitle))oldTitle.FontSize=title.FontSize;if(previousText.TryGetValue(artist,out var oldArtist))oldArtist.FontSize=artist.FontSize;previous.Margin=new(0,0,narrow?4:23,0);next.Margin=new(narrow?4:23,0,0,0);};
                mediaLyrics=new LyricsView(app,sources:false);SyncLyrics();timelinePanel.Margin=new(0,15,0,0);
                play.SetResourceReference(Control.BackgroundProperty,"IslandPlayFill");play.SetResourceReference(Control.BorderBrushProperty,"IslandPlayStroke");play.BorderThickness=new(1.4);play.Foreground=Brushes.White;play.Tag=new CornerRadius(25);panel.Children.Add(timelinePanel);panel.Children.Add(playbackRow);
            }
            var controls=BuildMediaControls(panel);
            return WidgetOn("media")?WrapMediaLyrics(controls):controls;
        }
        if(page=="voice")return new AssistantVoiceView(app);
        if(page=="stopwatch")return new StopwatchView(app,expandedIsland:true);
        if(page=="focus")
        {
            var row=new Grid();
            foreach(var widget in PanelWidgets.Where(w=>PageFor(w.Id)=="focus"))
            {
                var module=new Border{Child=new CountdownView(app,widget.Id=="focus")};
                module.SetResourceReference(Border.BorderBrushProperty,"ControlBorder");
                row.Children.Add(module);
            }
            IslandPanelPresentation.LayoutCountdowns(row,bodyWidth<310);
            bodyReflow.Add(()=>IslandPanelPresentation.LayoutCountdowns(row,bodyWidth<310));
            return row;
        }
        if(page=="status")
        {
            var panel=new StackPanel();panel.Children.Add(IslandPages.Header(Localization.Text("Status"),Localization.Text("Device overview")));
            foreach(var widget in PanelWidgets.Where(w=>PageFor(w.Id)=="status"))
            {
                FrameworkElement? block=null;
                switch(widget.Id)
                {
                    case "clock":date.Margin=new(0,3,0,0);block=IslandPages.Tile(new StackPanel{Children={clock,date}});break;
                    case "system":block=BuildSystemMonitor();break;
                    case "battery":block=batteryCard=IslandPages.Tile(battery);break;
                }
                if(block!=null){if(panel.Children.Count>1)block.Margin=new(0,8,0,0);panel.Children.Add(block);}
            }
            // The sensor tiles belong right under the clock.
            if(IslandSensors.Any(app.Settings)&&app.Tools is {} tools)
            {
                islandSensors=new(tools.Sensors,app.Settings){Margin=new(0,10,0,0)};
                panel.Children.Insert(Math.Min(PanelWidgets.Any(w=>w.Id=="clock")?2:1,panel.Children.Count),islandSensors);
            }
            return panel;
        }
        var launch=new StackPanel();launch.Children.Add(IslandPages.Header(Localization.Text("Launch"),Localization.Text("Open apps, folders, and links.")));
        var search=UI.CaptionButton("Search commands  ·  Ctrl+K",()=>ShowCommands());
        search.SetResourceReference(Control.BackgroundProperty,"ControlFill");search.SetResourceReference(Control.BorderBrushProperty,"ControlBorder");
        search.BorderThickness=new(1);search.Padding=new(10,6,10,6);search.Margin=new(0,0,0,8);search.HorizontalAlignment=HorizontalAlignment.Left;
        var searchRow=new Grid();searchRow.ColumnDefinitions.Add(new(){Width=GridLength.Auto});searchRow.ColumnDefinitions.Add(new());searchRow.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var searchIcon=Icons.Create("search",15,UI.Muted);searchIcon.Margin=new(0,0,8,0);searchRow.Children.Add(searchIcon);
        var searchLabel=UI.Caption("Search commands",12);searchLabel.SetResourceReference(TextBlock.ForegroundProperty,"ControlText");Grid.SetColumn(searchLabel,1);searchRow.Children.Add(searchLabel);
        var keys=UI.Caption("Ctrl+K",11,UI.Muted);keys.Margin=new(8,0,0,0);Grid.SetColumn(keys,2);searchRow.Children.Add(keys);search.Content=searchRow;launch.Children.Add(search);
        var shortcuts=new WrapPanel();KeyboardNavigation.SetDirectionalNavigation(shortcuts,KeyboardNavigationMode.Cycle);launch.Children.Add(shortcuts);
        foreach(var shortcut in app.Settings.Shortcuts)
        {
            var button=LaunchButton(shortcut);button.Margin=new(0,0,8,8);button.BorderThickness=new(1);
            button.SetResourceReference(Control.BackgroundProperty,"ControlFill");button.SetResourceReference(Control.BorderBrushProperty,"ControlBorder");
            shortcuts.Children.Add(button);
        }
        if(app.Settings.Shortcuts.Count==0){var empty=IslandPages.Empty("nav-launch",Localization.Text("Add shortcuts in Settings."));empty.Margin=new(0);launch.Children.Add(empty);}
        return launch;
    }
    private void UpdateTimeline()
    {
        if(!app.Settings.CompactLayout || !WidgetOn("media"))return;
        var position=app.Media.Timeline();elapsed.Text=MediaTimelinePolicy.FormatPosition(position.elapsed,position.duration);duration.Text=MediaTimelinePolicy.FormatPosition(position.duration,position.duration);
        timelineAt=DateTimeOffset.UtcNow;timelineElapsed=position.elapsed;timelineDuration=position.duration;
        ApplyTimelineState(app.Media.TimelineState,app.Media.Available);
        if(MediaTimelinePolicy.ShouldFollowPosition(seekSlider.IsMouseCaptureWithin,seekDelay.IsEnabled))seekSlider.Value=position.duration>0?position.elapsed/position.duration:0;
        readOnlyTimeline.Value=seekSlider.Value;
    }
    private bool mediaLayoutPending;
    private void QueueMediaLayout()
    {
        if(mediaLayoutPending)return;mediaLayoutPending=true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,()=>{mediaLayoutPending=false;if(expanded && app.Settings.CompactLayout && activePage=="media" && !assistantOpen && !commandOpen)ResizeToolPanel();});
    }
}

using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
namespace MayBi;
internal sealed partial class MayFinderWindow:IDisposable
{
 private readonly App app;private readonly OverlayWindow island;private readonly bool diagnostics;
 private readonly StableWindow traffic=Shell("MayFinder traffic"),tools=Shell("MayFinder controls"),flyout=Shell("MayFinder");
 private readonly MayFinderPanels panels;private readonly PeripheralBatteryReminder peripheralBattery;internal MayFinderWidgets Widgets {get;}
 private TextBlock rates=new(),language=new();private OutsideClick? outside;private StartCompanionPanel? notices;private MayFinderTrayView? trayView;private IntPtr lastExternal;private string page="";private bool disposed;private int panelGeneration;
 private FrameworkElement? popupSurface,panelInvoker;private Window? sourceHost;private Rect sourceBounds=Rect.Empty,ownerBounds=Rect.Empty,sourceLocal=Rect.Empty;private bool besideSource;private Point popupOrigin;private ScrollViewer? panelScroll;
 private readonly Dictionary<string,FrameworkElement> sources=new();
 private static readonly Dictionary<int,string> layoutCodes=new(){{0x419,"RU"},{0x409,"EN"}};
 internal bool OwnsActiveWindow=>activitySurface?.ReelWindow.IsActive==true||panels.PairingInProgress || flyout.IsActive || notices?.IsActive==true || MayFinderNeighbourPane.OwnsActiveWindow;
 internal void HideStartPanel(){if(sourceHost is CornerStartWindow)HidePanel();}
 internal bool ContainsScreenPoint(Point point)=>activitySurface?.ContainsScreenPoint(point)==true||EdgeContainsScreenPoint(point)||panels.PairingInProgress||Contains(flyout,point)||notices?.ContainsScreenPoint(point)==true||MayFinderDevicePicker.ContainsScreenPoint(point)||MayFinderNeighbourPane.ContainsScreenPoint(point);
 private static bool Contains(Window window,Point point){if(!window.IsVisible)return false;Native.GetWindowRect(new WindowInteropHelper(window).Handle,out var rect);return point.X>=rect.Left&&point.X<rect.Right&&point.Y>=rect.Top&&point.Y<rect.Bottom;}
 internal Window? NotificationWindow=>notices;
 internal bool Diagnostics=>diagnostics;
 internal Window TrafficWindow=>traffic;internal Window ToolsWindow=>tools;internal Window FlyoutWindow=>flyout;
 internal int PanelBuildCount {get;private set;}internal int PanelRevealCount {get;private set;}
 private bool PanelTriggerContains(Point point)
 {
  // Button.Click follows mouse-up, while the global outside watcher sees
  // mouse-down. The opener belongs to its panel for that whole gesture.
  if(activitySurface?.ContainsScreenPoint(point)==true)return true;
  foreach(var capsule in new[]{traffic,tools}.Concat(screens.SelectMany(screen=>new[]{screen.Left,screen.Right})))
   if(capsule.IsVisible&&MayFinderGlass.Contains(capsule,capsule.PointFromScreen(point)))return true;
  var bounds=panelInvoker==null?Rect.Empty:ScreenBounds(panelInvoker);
  return !bounds.IsEmpty&&bounds.Contains(point);
 }
 internal OutsideClick WatchPanelOutside(Window owner)
 {
  int generation=panelGeneration;
  return new OutsideClick(owner,()=>{if(generation==panelGeneration)HidePanel();},additionalScreenArea:point=>PanelTriggerContains(point)||trayContext?.Contains(point)==true||panels.PairingInProgress||MayFinderDevicePicker.ContainsScreenPoint(point)||MayFinderNeighbourPane.ContainsScreenPoint(point),isolatedSynthetic:diagnostics);
 }
 private static StableWindow Shell(string title)=>new(){Title=title,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,Topmost=true,SizeToContent=SizeToContent.WidthAndHeight};
 private readonly CapsuleDrag leftDrag,rightDrag;
 internal MayFinderWindow(App app,OverlayWindow island,bool diagnostics)
 {
  TrayCaptureHost.Start(diagnostics);
  this.app=app;this.island=island;this.diagnostics=diagnostics;MayFinderGlass.Attach(traffic,18,()=>CapsuleContour(traffic));MayFinderGlass.Attach(tools,18,()=>CapsuleContour(tools));MayFinderGlass.Attach(flyout,22,PopupContour);peripheralBattery=new(app,diagnostics);panels=new(app,diagnostics,id=>ShowPanel(id),peripheralBattery,()=>lastExternal);Widgets=new(app,diagnostics,ShowPanel);InitializeEdgeMonitoring();
  Widgets.Updated+=RefreshWidgets;app.SettingsChanged+=Rebuild;app.DesktopLibraryVisibilityChanged+=LibraryVisibilityChanged;app.Updated+=RefreshRuntime;app.Notifications.Changed+=QueueNotificationHistoryRefresh;island.LocationChanged+=Position;island.SizeChanged+=Position;island.IsVisibleChanged+=IslandVisibilityChanged;
  leftDrag=new(app,traffic,"left",PositionPopup);rightDrag=new(app,tools,"right",PositionPopup);
  leftDrag.Attach();rightDrag.Attach();InitializeCapsuleQuickMenu();InitializeStrip();
  traffic.SizeChanged+=Position;tools.SizeChanged+=Position;
  foreach(var capsule in new[]{traffic,tools})capsule.SourceInitialized+=(_,_)=>{var h=new WindowInteropHelper(capsule).Handle;Native.SetWindowLong(h,-20,Native.GetWindowLong(h,-20)|0x08000080);};
  flyout.SizeChanged+=(_,_)=>PositionPopup();flyout.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape)HidePanel();};Rebuild();traffic.Show();if(!SlotVisible)traffic.Hide();UpdateRightCapsuleVisibility();Position(null,EventArgs.Empty);InitializeSmartHide();
 }
 private static Geometry CapsuleContour(Window window)=>SmartContour(window);
 private (string Style,string EffectiveStyle,bool HighContrast,bool Motion,bool Simplified,Brush Ink,Brush Fill,Brush Line)? capsuleAppearance;
 private Size? rightCapsuleSize;private string? rightCapsuleIcons;
 private void Rebuild()
 {
  if(!RightShown&&sourceHost==tools)CloseRightCapsulePanel();
  MayFinderGlass.Apply(traffic);MayFinderGlass.Apply(tools);MayFinderGlass.Apply(flyout);
  var appearance=(app.Settings.MayFinderStyle,MayFinderAppearance.EffectiveStyle,Accessibility.HighContrast,Motion.Enabled,Motion.SimplifyEffects,MayFinderAppearance.Ink,MayFinderAppearance.Capsule,MayFinderAppearance.Line);
  bool appearanceChanged=capsuleAppearance!=appearance;capsuleAppearance=appearance;
  if(Strip)
  {
   var before=stripLeft;var asked=stripContent;RebuildStrip(appearanceChanged);FinishRebuild(before!=stripLeft||asked!=stripContent,before!=stripLeft||asked!=stripContent);return;
  }
  if(stripLeft!=null){LeaveStrip();appearanceChanged=true;capsuleAppearance=appearance;}
  leftDrag.Off=rightDrag.Off=false;
  bool replacedLeft=BuildSlot(appearanceChanged);
  var rightSize=new Size(app.Settings.MayFinderRightCapsuleWidth,app.Settings.MayFinderRightCapsuleHeight);
  bool replacedRight=appearanceChanged||rightCapsuleSize!=rightSize||rightCapsuleIcons!=app.Settings.MayFinderRightIcons||tools.Content==null;
  if(replacedRight)
  {
   rightCapsuleSize=rightSize;rightCapsuleIcons=app.Settings.MayFinderRightIcons;
   var controls=MayFinderCapsuleVisual.Right(app.Settings,rightInk.Main,
       b=>ShowPanel("language",b),b=>OpenTray(b),b=>ShowPanel("notifications",b),b=>ShowPanel("control",b));
   language=controls.Language;controlsSizer=controls.Body as Viewbox;
   sources["language"]=controls.LanguageButton;sources["tray"]=controls.Tray;sources["notifications"]=controls.Bell;sources["control"]=controls.Control;
   tools.Content=MayFinderAppearance.Card(controls.Body,18,true);
  }
  ApplyStripClear();FinishRebuild(replacedLeft,replacedRight);
 }
 private void FinishRebuild(bool replacedLeft,bool replacedRight)
 {
  var visible=SlotVisible&&!app.DesktopLibraryVisible?Visibility.Visible:Visibility.Hidden;if(traffic.Visibility!=visible)traffic.Visibility=visible;UpdateRightCapsuleVisibility();Refresh();
  // Settings repaint the retained page. Reopening here also reloaded Explorer's
  // tray registrations, cancelled device operations and replayed the entrance.
  if(page.Length>0){if(popupSurface!=null){MayFinderAppearance.Apply(popupSurface);if((page.StartsWith("tools",StringComparison.Ordinal)||page is "widget-network" or "widget-disk-activity" or MayFinderWidgets.SafeRemovalPage)&&!Accessibility.HighContrast&&app.Settings.MayFinderStyle=="Glass"&&popupSurface is Border readingSurface)readingSurface.Background=GlassTransparency.Apply(UI.Brush("#E0141519"),app.Settings,.45);}if(!besideSource&&(sourceHost==traffic&&replacedLeft||sourceHost==tools&&replacedRight))AttachSource(DefaultSource(page));}
  foreach(var host in new[]{traffic,tools})if(host.Content is SurfaceBorder card)card.SetCapsuleLight(app,!Strip);
  Position(null,EventArgs.Empty);
 }
 internal int DiagnosticSlotRefreshes {get;private set;}internal int DiagnosticKeyboardRefreshes {get;private set;}
 private bool CanRefresh()
 {
  if(disposed)return false;
  if(island.GameSuppressed||app.DesktopLibraryVisible){activitySurface?.SetVisible(false);traffic.Hide();tools.Hide();return false;}
  return true;
 }
 private void Refresh(){if(!CanRefresh())return;RefreshShell();if(SlotVisible)RefreshSlot();}
 private void RefreshRuntime()
 {
  if(!CanRefresh())return;
  var change=app.CurrentUpdate;
  if(MayFinderRuntimeRefreshPolicy.Shell(change))RefreshShell();
  if(traffic.IsVisible&&MayFinderRuntimeRefreshPolicy.Slot(slotSource,change))RefreshSlot();
 }
 // A monitoring observation only changes the network rate in this capsule;
 // it need not query foreground HWNDs, keyboard layouts or notification history.
 private void RefreshWidgets(){if(!disposed&&!island.GameSuppressed&&traffic.IsVisible&&MayFinderRuntimeRefreshPolicy.Monitoring(slotSource))RefreshSlot();}
 private void RefreshShell()
 {
  activitySurface?.SetVisible(island.MayFinderActivitiesVisible);UpdateSmartHide();if(notices?.IsVisible==true)notices.PollNotifications();
  if(diagnostics)DiagnosticKeyboardRefreshes++;
  var foreground=GetForegroundWindow();uint thread=GetWindowThreadProcessId(foreground,out _);
  if(trayContext?.OwnsForeground(foreground)!=true&&trayContext?.PendingForeground(foreground)!=true&&Native.IsExternalWindow(foreground)&&!Native.ForegroundIsTransientShellOrOwn(foreground))lastExternal=foreground;
  else if(lastExternal!=IntPtr.Zero)thread=GetWindowThreadProcessId(lastExternal,out _);
  int l=(int)((long)GetKeyboardLayout(thread)&0xffff);string code=LayoutCode(l);if(language.Text!=code)language.Text=code;
  MarkRightCapsule();
  // The wallpaper under a clear strip can change by itself.
  QueueBehind();
 }
 // The unread dot on the bell, and a soft plate under the button whose panel is open.
 private void MarkRightCapsule()
 {
  if(Strip){MarkStrip();return;}
  if(sources.TryGetValue("notifications",out var bell)&&bell is Button{Content:Grid face}&&face.Children.Count>1)
  {var dot=app.Notifications.Unread>0&&page!="notifications"?Visibility.Visible:Visibility.Collapsed;if(face.Children[1].Visibility!=dot)face.Children[1].Visibility=dot;}
  foreach(var (key,open) in new[]{("language",page=="language"),("notifications",page=="notifications"),("control",page=="control"),("tray",trayView!=null)})
   if(sources.TryGetValue(key,out var source)&&source is Button button)
   {var plate=open?UI.Brush("#2EFFFFFF"):System.Windows.Media.Brushes.Transparent;if(!ReferenceEquals(button.Background,plate))button.Background=plate;}
 }
 internal static string LayoutCode(int layout)
 {
  if(layoutCodes.TryGetValue(layout,out string? code))return code;
  code="…";
  foreach(var culture in System.Globalization.CultureInfo.GetCultures(System.Globalization.CultureTypes.SpecificCultures))
   if(culture.KeyboardLayoutId==layout){code=culture.TwoLetterISOLanguageName.ToUpperInvariant();break;}
  layoutCodes[layout]=code;return code;
 }
 private static string Rate(double? value)=>MayFinderRateText.Format(value);
 internal void ShowPanel(string id,FrameworkElement? invoker=null)
 {
  if(disposed||island.GameSuppressed||app.DesktopLibraryVisible||!RightShown&&IsRightCapsuleSource(invoker))return;
  if(id is "tools-activities" or "tools-warnings"){HidePanel();app.ShowSettings(id=="tools-activities"?"ActivityCapsules":"SmartWarnings");return;}
  if(page==id && (id=="notifications"?notices?.IsVisible==true:flyout.IsVisible))
  {if(invoker!=null&&!ReferenceEquals(panelInvoker,invoker)){AttachSource(invoker);PositionPopup();}if(id=="control")panels.Activate();return;}
  if(page.Length==0){var foreground=Native.GetForegroundWindow();openedOver=Native.IsExternalWindow(foreground)?foreground:lastExternal;}
  if(invoker!=null || page.Length==0 || Family(page)!=Family(id))
  {
   AttachSource(invoker??DefaultSource(id));
  }
  UpdateSource();
  // Navigation changes content once. A pending reverse-close must never hide a newer page.
  panelGeneration++;traySwitchDelay.Stop();pendingTrayForeground=IntPtr.Zero;trayContext?.Dispose();trayContext=null;outside?.Dispose();outside=null;notices?.Hide();trayView?.Dispose();trayView=null;panels.Deactivate();page=id;UpdateSmartHide();MarkRightCapsule();
  if(id=="notifications")
  {flyout.Hide();ReleasePopupContent();if(notices==null){notices=new(app,_=>{},HidePanel,()=>{},diagnostics);notices.NotificationSizeChanged+=PositionNotices;}notices.UseNotificationsOnly();notices.Select(CompanionPage.Notifications);PositionNotices();outside=diagnostics?null:WatchPanelOutside(notices);return;}
  if(diagnostics)PanelBuildCount++;FrameworkElement body;
  if(id=="tools"||id.StartsWith("tools-",StringComparison.Ordinal))body=app.Tools.Page(id);else if(id=="window")body=WindowPlacesPanel();else if(id=="language")body=Languages();else if(id=="tray")body=trayView=new MayFinderTrayView(diagnostics,HidePanel,(target,point)=>flyout.Dispatcher.Invoke(()=>BeginTrayContext(target,point)),ShowWindowsTrayFallback);else body=id.StartsWith("widget",StringComparison.Ordinal)?Widgets.Build(id):panels.Build(id);
  var stack=new StackPanel{Margin=new(14),Width=286};var header=new Grid{Margin=new(0,0,0,12)};header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});header.ColumnDefinitions.Add(new());header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
  string? parent=id==MayFinderWidgets.SafeRemovalPage?"widget-disk-activity":id.StartsWith("widget-",StringComparison.Ordinal)?"widgets":id is "wifi" or "bluetooth" or "display" or "microphone" or "sound" or "focus" or "windows" or "mirror" or "desktop"?"control":null;
  Button HeaderIcon(string caption,string geometry,Action action){var button=UI.CaptionButton(caption,action);button.Width=28;button.Height=28;button.MinHeight=0;button.Margin=new(0);button.Padding=new(6);button.Background=Brushes.Transparent;button.Content=new System.Windows.Shapes.Path{Data=Geometry.Parse(geometry),Stroke=MayFinderAppearance.Ink,StrokeThickness=1.5,Width=13,Height=13,Stretch=Stretch.Uniform};return button;}
  if(parent!=null){var back=HeaderIcon("Back","M9,1 L3,7 L9,13",()=>ShowPanel(parent));back.Background=MayFinderAppearance.Tile;back.Tag=new CornerRadius(14);header.Children.Add(back);}
  var title=UI.Caption(PanelTitle(id),15);title.FontWeight=FontWeights.SemiBold;title.VerticalAlignment=VerticalAlignment.Center;title.Margin=new(parent==null?0:6,0,6,0);Grid.SetColumn(title,1);header.Children.Add(title);var close=HeaderIcon("Close","M2,2 L12,12 M12,2 L2,12",HidePanel);Grid.SetColumn(close,2);header.Children.Add(close);stack.Children.Add(header);panelScroll=UI.Scroll(body);panelScroll.Margin=new(0,0,-StartCards.ScrollGutter,0);panelScroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;panelScroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;stack.Children.Add(panelScroll);popupSurface=MayFinderAppearance.Card(stack,22);if(PanelHangs&&popupSurface is SurfaceBorder hanging){hanging.Hanging=true;hanging.CornerRadius=new(MayFinderStripShape.PanelRadius);hanging.Padding=new(SurfaceBorder.CapsuleShoulderPadding,0,SurfaceBorder.CapsuleShoulderPadding,0);}if((id.StartsWith("tools",StringComparison.Ordinal)||id is "widget-network" or "widget-disk-activity" or MayFinderWidgets.SafeRemovalPage)&&!Accessibility.HighContrast&&app.Settings.MayFinderStyle=="Glass")((Border)popupSurface).Background=GlassTransparency.Apply(UI.Brush(id.StartsWith("tools",StringComparison.Ordinal)?"#D2172D3D":"#CC172D3D"),app.Settings,.45);MayFinderPopupMotion.Prepare(popupSurface);flyout.Content=popupSurface;MayFinderAppearance.Apply(stack);flyout.Show();Position(null,EventArgs.Empty);PanelRevealCount++;MayFinderPopupMotion.Open(popupSurface,popupOrigin,()=>MayFinderGlass.QueueShape(flyout));outside=diagnostics?null:WatchPanelOutside(flyout);
 }
 private static string PanelTitle(string id)=>MayFinderDrivePins.FromPanel(id) is {} drive?MayFinderDrivePins.Caption(drive):id switch{"tools"=>"MayBi tools","tools-event"=>"Until an event","tools-warnings"=>"Smart warnings","tools-activities"=>"Activity capsules","tools-workspaces"=>"Workspaces","tools-note"=>"Floating note","tools-ducking"=>"Quieter while speaking","tools-phone"=>"Send to phone","tools-record"=>"Screen recording","tools-ocr"=>"Text from screen","control"=>"Control center","wifi"=>"Wi-Fi","bluetooth"=>"Bluetooth","display"=>"Display","microphone"=>"Microphone","sound"=>"Audio devices","focus"=>"Focus","desktop"=>"Desktop","window"=>"Where to put the window¦finder","windows"=>"Windows","mirror"=>"Screen mirroring","language"=>"Input language","tray"=>"System tray","widgets"=>"Monitoring","widget-cpu"=>"CPU","widget-ram"=>"Memory","widget-gpu"=>"GPU","widget-network"=>"Internet","widget-disk"=>"Disk C:","widget-disk-activity"=>"Disk activity",MayFinderWidgets.SafeRemovalPage=>MayFinderWidgets.SafeRemovalTitle,_=>MayBiTools.Entries.FirstOrDefault(entry=>entry.Id==id).Title??"MayFinder"};
 private FrameworkElement Languages()
 {
  var stack=new StackPanel();var list=new StackPanel();stack.Children.Add(new Border{Background=MayFinderAppearance.Tile,CornerRadius=new(16),Padding=new(6),Child=list});int count=GetKeyboardLayoutList(0,null);var layouts=new IntPtr[Math.Max(0,count)];int installed=GetKeyboardLayoutList(layouts.Length,layouts);layouts=layouts.Take(Math.Clamp(installed,0,layouts.Length)).Distinct().ToArray();var target=lastExternal!=IntPtr.Zero?lastExternal:GetForegroundWindow();uint thread=GetWindowThreadProcessId(target,out _);
  if(diagnostics)layouts=[new IntPtr(0x419),new IntPtr(0x409)];
  var selected=diagnostics?new IntPtr(0x419):GetKeyboardLayout(thread);
  foreach(var layout in layouts)
  {
   int id=(int)((long)layout&0xffff);string code,name;
   try{var culture=new System.Globalization.CultureInfo(id);code=culture.TwoLetterISOLanguageName.ToUpperInvariant();name=code switch{"RU"=>"Русский","EN"=>"English","UK"=>"Українська",_=>culture.NativeName};}catch(System.Globalization.CultureNotFoundException){code=$"{id:X4}";name=LayoutName(id);}
   var saved=layout;bool active=layout==selected;var button=UI.Button(code+" "+name,()=>{if(!diagnostics)PostMessage(target,0x50,IntPtr.Zero,saved);HidePanel();Refresh();});System.Windows.Automation.AutomationProperties.SetAutomationId(button,"KeyboardLayout:"+layout.ToInt64().ToString("X"));button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.MinHeight=36;button.Padding=new(8,7,8,7);button.Margin=new(0,1,0,1);button.Background=active?(MayFinderAppearance.Light?Brushes.White:UI.Brush("#24FFFFFF")):Brushes.Transparent;button.ToolTip=LayoutName(id);
   var row=new Grid();row.ColumnDefinitions.Add(new(){Width=new GridLength(28)});row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=new GridLength(18)});
   var tag=UI.Text(code,12,MayFinderAppearance.Ink);tag.FontWeight=FontWeights.Medium;row.Children.Add(tag);var caption=UI.Text(name,12,MayFinderAppearance.Ink);caption.TextWrapping=TextWrapping.NoWrap;caption.TextTrimming=TextTrimming.CharacterEllipsis;Grid.SetColumn(caption,1);row.Children.Add(caption);
   if(active){var mark=new System.Windows.Shapes.Path{Data=Geometry.Parse("M1,5 L5,9 L13,1"),Stroke=MayFinderAppearance.Ink,StrokeThickness=1.5,Width=13,Height=10,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(mark,2);row.Children.Add(mark);}button.Content=row;System.Windows.Automation.AutomationProperties.SetItemStatus(button,Localization.Text(active?"Selected":"Not selected"));list.Children.Add(button);
  }
  var hint=UI.Caption("Win + Space · keyboard language",11,MayFinderAppearance.Muted);hint.Margin=new(3,9,0,1);stack.Children.Add(hint);return stack;
 }
 internal static string LayoutName(int id)
 {
  try
  {
   // DisplayName consults CurrentUICulture. Scope only this read and preserve CurrentCulture
   // (numeric input parsing), the OS input layout, and the caller's UI culture.
   var previous=System.Globalization.CultureInfo.CurrentUICulture;try{System.Globalization.CultureInfo.CurrentUICulture=Localization.DisplayCulture;return new System.Globalization.CultureInfo(id).DisplayName;}finally{System.Globalization.CultureInfo.CurrentUICulture=previous;}
  }
  catch(System.Globalization.CultureNotFoundException){return $"{id:X4}";}
 }
 private void OpenTray(FrameworkElement? invoker=null)=>ShowPanel("tray",invoker??DefaultSource("tray"));
 private bool ShowWindowsTrayFallback()
 {
  if(diagnostics||disposed)return false;
  app.WindowsShell?.Restore();
  bool shown=new NativeTaskbarWindows().Capture().Any(window=>window.Visible);
  if(shown)app.Inform(Localization.Text("System tray"),Localization.Text("Open the icon menu in Windows notification area. Hidden icons are under its arrow."));
  else app.Notify(Localization.Text("System tray"),Localization.Text("Windows taskbar could not be shown. Use your taskbar recovery shortcut."));
  return shown;
 }
 private static string Family(string id)=>id.StartsWith("widget",StringComparison.Ordinal)?"widgets":id is "wifi" or "bluetooth" or "display" or "microphone" or "sound" or "focus" or "windows" or "mirror" or "desktop"?"control":id;
 private FrameworkElement DefaultSource(string id)
 {
  var source=sources.TryGetValue(id,out var exact)?exact:sources.TryGetValue(Family(id),out var family)?family:sources.GetValueOrDefault("control",tools);
  // Programmatic and Start tool launches remain available when the adjacent controls are off.
  return !RightShown&&IsRightCapsuleSource(source)?island:source;
 }
 internal static Rect ScreenBounds(FrameworkElement element)
 {
  if(!element.IsLoaded||element.ActualWidth<=0||element.ActualHeight<=0||PresentationSource.FromVisual(element)==null)return Rect.Empty;
  try{var first=element.PointToScreen(new Point());var last=element.PointToScreen(new Point(element.ActualWidth,element.ActualHeight));return new Rect(first,last);}catch(InvalidOperationException){return Rect.Empty;}
 }
 // Moving both capsule HWNDs raises the source's LocationChanged synchronously.
 // Position() places its popup once after the two final coordinates are known.
 private void SourceMoved(object? sender,EventArgs e){if(!positioningCapsules)PositionPopup();}
 private void AttachSource(FrameworkElement invoker)
 {
  DetachSource();panelInvoker=invoker;sourceHost=Window.GetWindow(invoker);besideSource=sourceHost is CornerStartWindow or MayFinderEdgeMonitoring or MayFinderFloatingPin;sourceBounds=Rect.Empty;ownerBounds=Rect.Empty;sourceLocal=Rect.Empty;
  if(sourceHost!=null){sourceHost.LocationChanged+=SourceMoved;sourceHost.SizeChanged+=SourceMoved;}if(!invoker.IsLoaded)invoker.Loaded+=SourceMoved;
 }
 private void DetachSource(){if(panelInvoker!=null)panelInvoker.Loaded-=SourceMoved;if(sourceHost!=null){sourceHost.LocationChanged-=SourceMoved;sourceHost.SizeChanged-=SourceMoved;}sourceHost=null;panelInvoker=null;}
 private void UpdateSource()
 {
  // Widget refresh replaces its button. Keep its last real screen rectangle after it
  // leaves the visual tree instead of jumping back to the top capsule.
  if(panelInvoker is {IsVisible:true,IsLoaded:true} && PresentationSource.FromVisual(panelInvoker)!=null)
  {var current=ScreenBounds(panelInvoker);if(!current.IsEmpty){if(sourceHost==null&&Window.GetWindow(panelInvoker) is Window attached){sourceHost=attached;besideSource=attached is CornerStartWindow or MayFinderEdgeMonitoring or MayFinderFloatingPin;attached.LocationChanged+=SourceMoved;attached.SizeChanged+=SourceMoved;}sourceBounds=current;ownerBounds=sourceBounds;if(sourceHost!=null){sourceLocal=new Rect(sourceHost.PointFromScreen(sourceBounds.TopLeft),sourceHost.PointFromScreen(sourceBounds.BottomRight));ownerBounds=besideSource?ScreenBounds(sourceHost):sourceBounds;}}}
  else if(sourceHost is {IsVisible:true,IsLoaded:true} && PresentationSource.FromVisual(sourceHost)!=null && !sourceLocal.IsEmpty){sourceBounds=new Rect(sourceHost.PointToScreen(sourceLocal.TopLeft),sourceHost.PointToScreen(sourceLocal.BottomRight));ownerBounds=besideSource?ScreenBounds(sourceHost):sourceBounds;}
  if(sourceBounds.IsEmpty && island.IsLoaded){sourceBounds=ScreenBounds(DefaultSource(page));ownerBounds=sourceBounds;}
 }
 private (Rect Work,double Scale,Rect Monitor) PlacementArea()
 {
  var center=sourceBounds.IsEmpty?island.PointToScreen(new Point()):new Point(sourceBounds.X+sourceBounds.Width/2,sourceBounds.Y+sourceBounds.Height/2);
  var screen=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)center.X,(int)center.Y));double scale=Native.Scale(screen);var work=screen.WorkingArea;
  return (new Rect(work.X/scale+8,work.Y/scale+8,Math.Max(1,work.Width/scale-16),Math.Max(1,work.Height/scale-16)),scale,Dips(new(screen.Bounds.X,screen.Bounds.Y,screen.Bounds.Width,screen.Bounds.Height),scale));
 }
 private static Rect Dips(Rect pixels,double scale)=>new(pixels.X/scale,pixels.Y/scale,pixels.Width/scale,pixels.Height/scale);
 private bool positioningPopup,popupPlacementQueued;
 private void DeferPopupPlacement()
 {
  if(popupPlacementQueued||disposed||page.Length==0)return;popupPlacementQueued=true;
  flyout.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle,()=>{popupPlacementQueued=false;if(disposed||page.Length==0)return;UpdateSource();if(!sourceBounds.IsEmpty)PositionPopup();});
 }
 private void PositionPopup()
 {
  if(positioningPopup || disposed || page.Length==0)return;UpdateSource();if(sourceBounds.IsEmpty){DeferPopupPlacement();return;}
  positioningPopup=true;
  try
  {
   if(page=="notifications"){PositionNotices();return;}
   var area=PlacementArea();if(panelScroll!=null)panelScroll.MaxHeight=Math.Max(1,area.Work.Height-68);
   flyout.MaxWidth=area.Work.Width;flyout.MaxHeight=area.Work.Height;
   if(popupSurface is Border {Child:StackPanel stack})stack.Width=Math.Min(286,Math.Max(1,area.Work.Width-28));
   // A source translation alone does not change the panel's measured size.
   // Force layout only on a genuine constraint or content invalidation.
   if(!flyout.IsMeasureValid||!flyout.IsArrangeValid||popupSurface?.IsMeasureValid==false||popupSurface?.IsArrangeValid==false||flyout.ActualWidth<=0||flyout.ActualHeight<=0)
   {if(diagnostics)DiagnosticPopupLayouts++;flyout.UpdateLayout();}
   var source=Dips(sourceBounds,area.Scale);var owner=Dips(ownerBounds,area.Scale);
   var placement=MayFinderPopupPlacement.Place(source,owner,area.Work,new Size(Math.Max(1,flyout.ActualWidth),Math.Max(1,flyout.ActualHeight)),besideSource);
   if(PanelHangs)placement=HangPanel(source,area.Monitor,new Size(Math.Max(1,flyout.ActualWidth),Math.Max(1,flyout.ActualHeight)));
   // Native screen coordinates avoid WPF's previous-monitor scale influencing a
   // popup opened from Start on another monitor. SizeToContent still owns sizing.
   var handle=new WindowInteropHelper(flyout).Handle;int left=(int)Math.Round(placement.Left*area.Scale),top=(int)Math.Round(placement.Top*area.Scale);
   if(!Native.GetWindowRect(handle,out var current)||current.Left!=left||current.Top!=top)Native.SetWindowPos(handle,IntPtr.Zero,left,top,0,0,0x15);popupOrigin=MayFinderPopupPlacement.Origin(source,placement);
  }
  finally{positioningPopup=false;}
 }
 private Geometry PopupContour()
 {
  var rect=new Rect(0,0,Math.Max(1,flyout.ActualWidth),Math.Max(1,flyout.ActualHeight));double radius=22;
  if(popupSurface?.RenderTransform is TransformGroup group && group.Children[0] is ScaleTransform scale && group.Children[1] is TranslateTransform move)
  {rect=new Rect(rect.Width*popupSurface.RenderTransformOrigin.X*(1-scale.ScaleX),rect.Height*popupSurface.RenderTransformOrigin.Y*(1-scale.ScaleY)+move.Y,Math.Max(1,rect.Width*scale.ScaleX),Math.Max(1,rect.Height*scale.ScaleY));radius*=Math.Min(scale.ScaleX,scale.ScaleY);}
  if(popupSurface is SurfaceBorder {Hanging:true} hung)
  {
   var shape=hung.Contour;if(popupSurface.RenderTransform is not TransformGroup)return shape;
   var placed=shape.Clone();placed.Transform=new MatrixTransform(rect.Width/Math.Max(1,flyout.ActualWidth),0,0,rect.Height/Math.Max(1,flyout.ActualHeight),rect.X,rect.Y);placed.Freeze();return placed;
  }
  return new RectangleGeometry(rect,radius,radius);
 }
 // Only the currently open page owns its WPF controls. A subsequent visit builds
 // a fresh page anyway, so retain the old tree only until the reverse animation ends.
 private void ReleasePopupContent(){popupSurface=null;panelScroll=null;flyout.Content=null;}
 internal void HidePanel()
 {
  if(page.Length==0)return;traySwitchDelay.Stop();pendingTrayForeground=IntPtr.Zero;trayContext?.Dispose();trayContext=null;outside?.Dispose();outside=null;notices?.Hide();trayView?.Dispose();trayView=null;panels.Deactivate();page="";MarkRightCapsule();QueueSmartHide();DetachSource();int generation=++panelGeneration;
  void Finish(){if(disposed||generation!=panelGeneration)return;if(flyout.IsVisible)flyout.Hide();ReleasePopupContent();}
  if(flyout.IsVisible&&popupSurface!=null)MayFinderPopupMotion.Close(popupSurface,Finish);else Finish();
 }
 private void LibraryVisibilityChanged(){if(disposed)return;if(app.DesktopLibraryVisible){HidePanel();activitySurface?.SetVisible(false);traffic.Hide();tools.Hide();}else if(island.IsVisible&&!island.GameSuppressed){if(SlotVisible)traffic.Show();UpdateRightCapsuleVisibility();Position(null,EventArgs.Empty);Refresh();}}
 private void IslandVisibilityChanged(object? s,DependencyPropertyChangedEventArgs e){capsulePlacementKey=null;lastPositionExpanded=false;lastCapsuleVisibility=null;if(island.IsVisible&&!app.DesktopLibraryVisible){traffic.Show();if(!SlotVisible)traffic.Hide();UpdateRightCapsuleVisibility();Position(null,EventArgs.Empty);}else{activitySurface?.Hide();traffic.Hide();tools.Hide();HidePanel();}}
 private (Rect Anchor,Rect Monitor,Size Traffic,Size Tools)? capsulePlacementKey;
 private (Point Traffic,Point Tools) capsulePlacement;
 private bool positioningCapsules,lastPositionExpanded,capsulePositionQueued;
 private (bool Left,bool Right)? lastCapsuleVisibility;
 internal int DiagnosticPlacementComputations {get;private set;}
 internal int DiagnosticPopupLayouts {get;private set;}
 internal void DiagnosticPositionCapsules(){if(!diagnostics)throw new InvalidOperationException("Capsule placement fixtures require isolated diagnostics.");Position(null,EventArgs.Empty);}
 internal void FollowIsland()=>Position(null,EventArgs.Empty);
 private void QueueCapsulePosition()
 {
  if(disposed||capsulePositionQueued)return;capsulePositionQueued=true;
  island.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>{capsulePositionQueued=false;Position(null,EventArgs.Empty);}));
 }
 private void Position(object? s,EventArgs e)
 {
  if(disposed||!island.IsVisible||!island.IsLoaded)return;if(positioningCapsules){QueueCapsulePosition();return;}positioningCapsules=true;
  try{
  var source=PresentationSource.FromVisual(island);var matrix=source?.CompositionTarget?.TransformFromDevice??Matrix.Identity;var point=matrix.Transform(island.PointToScreen(new Point((island.ActualWidth-island.MayFinderAnchorWidth)/2,0)));double width=island.MayFinderAnchorWidth;
  var screenPoint=island.PointToScreen(new Point(island.ActualWidth/2,0));var monitor=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)screenPoint.X,(int)screenPoint.Y));var area=monitor.Bounds;var topLeft=matrix.Transform(new Point(area.Left,area.Top));var bottomRight=matrix.Transform(new Point(area.Right,area.Bottom));
  var monitorBounds=new Rect(topLeft,bottomRight);FitCapsulesToMonitor(monitorBounds);
  var anchor=new Rect(point.X,point.Y,width,app.Settings.Height);
  var key=(anchor,monitorBounds,new Size(traffic.ActualWidth,traffic.ActualHeight),new Size(tools.ActualWidth,tools.ActualHeight));
  bool changed=capsulePlacementKey!=key;
  if(Strip&&stripLeft!=null)
  {
   // The island that follows the pointer takes the main strip along; the other monitors change places with it.
   if(app.Settings.DisplayMode=="Follow"&&StripScreen().DeviceName!=screensHome)RebuildScreens(false);
   var strip=PlaceStrip(anchor,monitorBounds,source?.CompositionTarget?.TransformToDevice.M11??1);capsulePlacement=(strip.Left,strip.Right);capsulePlacementKey=key;
  }
  else
  if(changed){capsulePlacement=MayFinderCapsulePlacement.Place(key.Item1,key.Item2,key.Item3,key.Item4);capsulePlacementKey=key;if(diagnostics)DiagnosticPlacementComputations++;}
  var layout=capsulePlacement;
  bool moved=false;
  void Move(Window window,Point target){if(window.Left!=target.X){window.Left=target.X;moved=true;}if(window.Top!=target.Y){window.Top=target.Y;moved=true;}}
  var usable=new Rect(matrix.Transform(new Point(monitor.WorkingArea.Left,monitor.WorkingArea.Top)),matrix.Transform(new Point(monitor.WorkingArea.Right,monitor.WorkingArea.Bottom)));
  if(Strip){Move(traffic,layout.Traffic);Move(tools,layout.Tools);PositionActivities(StripAnchor(anchor),new Rect(new Point(usable.X,monitorBounds.Y),usable.BottomRight));}
  else
  {
   Move(traffic,leftDrag.Place(layout.Traffic,usable));Move(tools,rightDrag.Place(layout.Tools,usable));
   PositionActivities(anchor,usable);
  }
  PositionPopup();
  // The original island owns its expanded drawing and must cover the adjacent traffic capsule.
  bool expansionChanged=lastPositionExpanded!=island.IsExpanded;lastPositionExpanded=island.IsExpanded;
  var visibility=(traffic.IsVisible,tools.IsVisible);bool visibilityChanged=lastCapsuleVisibility!=visibility;lastCapsuleVisibility=visibility;
  if(island.IsExpanded&&(changed||moved||expansionChanged||visibilityChanged))Native.SetWindowPos(new WindowInteropHelper(island).Handle,new IntPtr(-1),0,0,0,0,0x13);
  if(changed||moved||expansionChanged||visibilityChanged)QueueSmartHide();
  }finally{positioningCapsules=false;}
 }
 private bool positioningNotices;
 private bool notificationHistoryQueued;
 internal bool NotificationHistoryQueued=>notificationHistoryQueued;
 private bool NotificationHistoryVisible=>page=="notifications"&&notices?.IsVisible==true;
 private void QueueNotificationHistoryRefresh()
 {
  if(disposed)return;
  if(!tools.Dispatcher.CheckAccess()){tools.Dispatcher.BeginInvoke(new Action(QueueNotificationHistoryRefresh));return;}
  // The bell's dot answers at once instead of waiting for the next clock tick.
  MarkRightCapsule();
  // UseNotificationsOnly compares local history again on open, so a closed
  // center need not queue or scan history for unrelated notification changes.
  if(!NotificationHistoryVisible||notificationHistoryQueued)return;notificationHistoryQueued=true;
  tools.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>
  {
   notificationHistoryQueued=false;if(!disposed&&NotificationHistoryVisible)notices?.RefreshLocalHistory();
  }));
 }
 private void PositionNotices()
 {
  if(notices==null||page!="notifications"||positioningNotices)return;positioningNotices=true;try{UpdateSource();if(sourceBounds.IsEmpty){DeferPopupPlacement();return;}var area=PlacementArea();double height=notices.PreferredHeight(Math.Min(536,area.Work.Height));
  var placement=MayFinderPopupPlacement.Place(Dips(sourceBounds,area.Scale),Dips(ownerBounds,area.Scale),area.Work,new Size(notices.DesiredPanelWidth,height),besideSource);
  notices.Place((int)Math.Round(placement.Left*area.Scale),(int)Math.Round(placement.Top*area.Scale),area.Scale,height,1);
  }finally{positioningNotices=false;}
 }
 public void Dispose(){if(disposed)return;disposed=true;DisposeStrip();DisposeToolsSurface();StopSmartHide();trayContext?.Dispose();TrayCaptureHost.Stop();DetachSource();app.SettingsChanged-=Rebuild;app.DesktopLibraryVisibilityChanged-=LibraryVisibilityChanged;app.Updated-=RefreshRuntime;app.Notifications.Changed-=QueueNotificationHistoryRefresh;Widgets.Updated-=RefreshWidgets;island.LocationChanged-=Position;island.SizeChanged-=Position;island.IsVisibleChanged-=IslandVisibilityChanged;outside?.Dispose();trayView?.Dispose();panels.Dispose();peripheralBattery.Dispose();DisposeEdgeMonitoring();Widgets.Dispose();traffic.Close();tools.Close();flyout.Close();notices?.Close();}
 [DllImport("user32.dll")]private static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint process);
 [DllImport("user32.dll")]private static extern IntPtr GetKeyboardLayout(uint thread);
 [DllImport("user32.dll")]private static extern int GetKeyboardLayoutList(int count,[Out] IntPtr[]? layouts);
 [DllImport("user32.dll")]private static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr w,IntPtr l);
}

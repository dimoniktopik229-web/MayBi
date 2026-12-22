using System;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;

namespace MayBi;

internal enum CompanionPage { Phone,Notifications }
internal sealed partial class StartCompanionPanel:StableWindow
{
    internal const double PanelWidth=248,Gap=4;
    private readonly App app;
    private readonly Action<string> openPhone;
    private readonly Action changed,close;
    private Grid page=new();
    private readonly Grid pageHost=new(){ClipToBounds=true};
    private readonly TextBlock title=UI.Caption("Notifications",15);
    private readonly Grid heading=new();
    private readonly Button phoneTab,noticeTab;
    private readonly Border tabStrip;
    private readonly Border phoneHeader;
    private readonly Button headerClose;
    private string notificationActionStatus="";
    private readonly NativePhonePreview preview=new();
    private PhoneLinkState phone=PhoneLinkState.Offline;
    private FrameworkElement? pictureHost;
    private Button? phonePicture;
    private bool devicePictureLoaded;
    private Image? phoneScreen;
    internal bool PhonePictureVisible=>phoneScreen is {IsVisible:true,Source:not null,ActualWidth:>0,ActualHeight:>0};
    private BitmapSource? cachedPicture;
    private string? cachedPictureData;
    private bool dirty;
    private (string Style,bool HighContrast,bool Simplified,double GlassOpacity,string GlassPalette,double StartBackdropBlur,bool Solid)? appliedTheme;
    private bool phoneOnly,notificationsOnly;
    private (NoticeEntry Entry,InternalNotice Notice,DateTimeOffset At,DateTimeOffset? SnoozedUntil,int RepeatCount)[]? renderedLocalHistory;
    private TextBox? notificationSearchField;
    private ScrollViewer? notificationListScroll;
    private readonly bool synthetic;
    internal bool PhoneOnly=>phoneOnly && noticeTab.Visibility==Visibility.Collapsed;
    internal bool NotificationsOnly=>notificationsOnly && phoneTab.Visibility==Visibility.Collapsed && noticeTab.Visibility==Visibility.Collapsed && tabStrip.Visibility==Visibility.Collapsed;
    internal double DesiredPanelWidth=>notificationsOnly?314:PanelWidth;
    internal int NotificationRenderCount {get;private set;}
    private double notificationContentHeight=180,notificationMaximumHeight=536;
    internal event Action? NotificationSizeChanged;
    internal double PreferredHeight(double maximum)
    {
        if(!notificationsOnly)return maximum;notificationMaximumHeight=maximum;if(dirty)Render();return Math.Min(maximum,Math.Max(160,notificationContentHeight));
    }
    private void MeasureNotificationHeight()
    {
        if(!notificationsOnly||Content is not FrameworkElement content)return;
        // ScrollViewer updates its extent during layout. Measuring before that
        // pass returns the previous disclosure state (and reverses grow/shrink).
        content.UpdateLayout();content.InvalidateMeasure();
        // Use the same upward whole-DIP rounding as Place's native dimensions,
        // so WPF and SetWindowPos do not alternate between 239 and 240 on reopen.
        content.Measure(new Size(DesiredPanelWidth,double.PositiveInfinity));double measured=Math.Ceiling(Math.Max(160,content.DesiredSize.Height));
        if(Math.Abs(measured-notificationContentHeight)<.5)return;notificationContentHeight=measured;
        if(IsVisible){Height=Math.Min(notificationMaximumHeight,notificationContentHeight);NotificationSizeChanged?.Invoke();}
    }
    private void ApplyCompanionHeader()
    {
        Title=Localization.Text(phoneOnly?"Phone":"MayBi panels");
        title.Text=Localization.Text(notificationsOnly?"Notifications":"MayBi panels");
        title.FontSize=notificationsOnly?13:11;
        title.FontWeight=notificationsOnly?FontWeights.SemiBold:FontWeights.Normal;
        title.Foreground=notificationsOnly?MayFinderAppearance.Ink:UI.Muted;
        title.Margin=new(3,0,0,notificationsOnly?0:12);
        headerClose.Visibility=notificationsOnly?Visibility.Visible:Visibility.Collapsed;
        heading.Visibility=phoneOnly?Visibility.Collapsed:Visibility.Visible;
        phoneHeader.Visibility=phoneOnly?Visibility.Visible:Visibility.Collapsed;
        Width=DesiredPanelWidth;
        if(Content is SurfaceBorder surface)
        {
            bool phoneSurface=selected==CompanionPage.Phone&&!notificationsOnly;
            // Next to Start the panel is rounded like Start; the notification window keeps its own.
            double radius=notificationsOnly?30:CornerStartLayout.OpenRadius;
            surface.CornerRadius=new(radius);MayFinderGlass.Radius(this,radius);
            surface.InsideStroke=phoneSurface;surface.UseLayoutRounding=phoneSurface;surface.SnapsToDevicePixels=phoneSurface;
            surface.InvalidateVisual();
        }
    }
    internal void UseNotificationsOnly()
    {
        if(notificationsOnly)
        {
            // Reopening unchanged history is a visibility operation. Retain its
            // measured controls instead of clearing and rebuilding a visible list.
            RefreshLocalHistory();return;
        }
        notificationsOnly=true;phoneOnly=false;phoneTab.Visibility=noticeTab.Visibility=tabStrip.Visibility=Visibility.Collapsed;ApplyCompanionHeader();selected=CompanionPage.Notifications;dirty=true;if(IsVisible)Render();
    }
    internal void UsePhoneOnly(){phoneOnly=true;notificationsOnly=false;tabStrip.Visibility=noticeTab.Visibility=Visibility.Collapsed;ApplyCompanionHeader();selected=CompanionPage.Phone;dirty=true;if(IsVisible)Render();}
    // The shown buttons follow the settings.
    internal void Invalidate(){dirty=true;if(IsVisible)Render();}
    internal void ClickPhonePicture()=>phonePicture?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private IntPtr handle;
    private CompanionPage selected=CompanionPage.Notifications;
    private Point? dragStart;
    private bool dragging;
    private int lastX=int.MinValue,lastY,lastW,lastH;
    private string noticeSignature="";
    private NoticeEntry[]? windowsNotices;
    private bool readingWindows;
    private DateTimeOffset lastWindowsRead;
    internal CompanionPage Selected=>selected;
    internal bool PhoneAvailable=>phone.Connected;
    internal bool PreviewAvailable {get;private set;}
    internal StartCompanionPanel(App app,Action<string> openPhone,Action close,Action changed,bool synthetic=false)
    {
        this.synthetic=synthetic;this.app=app;this.openPhone=openPhone;this.close=close;this.changed=changed;MayFinderGlass.Attach(this,30);
        Title=Localization.Text("MayBi panels");Width=PanelWidth;Height=536;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;
        var body=new Grid{Margin=new(17)};body.RowDefinitions.Add(new(){Height=GridLength.Auto});body.RowDefinitions.Add(new());body.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var header=new StackPanel{Margin=new(0,0,0,14)};title.FontSize=11;title.Foreground=UI.Muted;title.Text=Localization.Text("MayBi panels");title.Margin=new(3,0,0,12);
        heading.ColumnDefinitions.Add(new());heading.ColumnDefinitions.Add(new(){Width=GridLength.Auto});heading.Children.Add(title);
        headerClose=UI.CaptionButton("Close",close);headerClose.Width=24;headerClose.Height=24;headerClose.MinHeight=0;headerClose.Padding=new(5);headerClose.Margin=new(0);headerClose.Background=Brushes.Transparent;headerClose.Visibility=Visibility.Collapsed;headerClose.Content=new System.Windows.Shapes.Path{Data=Geometry.Parse("M1,1 L11,11 M11,1 L1,11"),Stroke=MayFinderAppearance.Ink,StrokeThickness=1.4,Width=11,Height=11,Stretch=Stretch.Uniform};Grid.SetColumn(headerClose,1);heading.Children.Add(headerClose);header.Children.Add(heading);
        var tabs=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        Button Tab(string icon,string text,CompanionPage target){var button=UI.CaptionButton(text,()=>Switch(target, target==CompanionPage.Phone?-1:1));button.MinHeight=32;button.Padding=new(5);button.Margin=new(2);button.Tag=new CornerRadius(10);var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};row.Children.Add(Icons.Create(icon,13));var caption=UI.Caption(text,11);caption.Margin=new(6,0,0,0);row.Children.Add(caption);button.Content=row;return button;}
        phoneTab=Tab("phone","Phone",CompanionPage.Phone);noticeTab=Tab("bell","Notifications",CompanionPage.Notifications);tabs.Children.Add(phoneTab);tabs.Children.Add(noticeTab);
        tabStrip=new Border{Background=UI.Brush("#101113"),CornerRadius=new(12),Padding=new(3),Child=tabs};header.Children.Add(tabStrip);
        phoneHeader=PhoneHeader(MayFinderAppearance.Live);phoneHeader.Visibility=Visibility.Collapsed;header.Children.Add(phoneHeader);body.Children.Add(header);
        pageHost.Children.Add(page);Grid.SetRow(pageHost,1);body.Children.Add(pageHost);Content=MayFinderAppearance.Card(body,30);
        SourceInitialized+=(_,_)=>{handle=new WindowInteropHelper(this).Handle;Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)|0x80);HwndSource.FromHwnd(handle)?.AddHook(Message);};
        PreviewMouseLeftButtonDown+=(_,e)=>{dragStart=e.GetPosition(this);dragging=false;};
        PreviewMouseMove+=(_,e)=>{if(dragStart is Point start && e.LeftButton==MouseButtonState.Pressed){var delta=e.GetPosition(this)-start;if(!dragging&&Math.Abs(delta.X)>10&&Math.Abs(delta.X)>Math.Abs(delta.Y)*1.4){dragging=true;Mouse.Capture(this,CaptureMode.SubTree);}if(dragging){var slide=new TranslateTransform(Math.Clamp(delta.X,-PanelWidth,PanelWidth)*.7,0);page.RenderTransform=slide;e.Handled=true;}}};
        PreviewMouseLeftButtonUp+=(_,e)=>{if(dragging&&dragStart is Point start){Mouse.Capture(null);double delta=e.GetPosition(this).X-start.X;if(Math.Abs(delta)>40)Move(delta<0?1:-1);else Settle();e.Handled=true;}dragStart=null;dragging=false;};
        PreviewTouchDown+=(_,e)=>dragStart=e.GetTouchPoint(this).Position;
        PreviewTouchMove+=(_,e)=>{if(dragStart is Point start){var delta=e.GetTouchPoint(this).Position-start;if(Math.Abs(delta.X)>10&&Math.Abs(delta.X)>Math.Abs(delta.Y)*1.4){dragging=true;page.RenderTransform=new TranslateTransform(Math.Clamp(delta.X,-PanelWidth,PanelWidth)*.7,0);e.Handled=true;}}};
        PreviewTouchUp+=(_,e)=>{if(dragging&&dragStart is Point start){double delta=e.GetTouchPoint(this).Position.X-start.X;if(Math.Abs(delta)>35)Move(delta<0?1:-1);else Settle();e.Handled=true;}dragStart=null;dragging=false;};
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){close();e.Handled=true;}else if(Keyboard.Modifiers==ModifierKeys.Alt && e.Key is Key.Left or Key.Right){Move(e.Key==Key.Right?1:-1);e.Handled=true;}};
        PreviewMouseWheel+=(_,e)=>{if(Keyboard.Modifiers==ModifierKeys.Shift){Move(e.Delta<0?1:-1);e.Handled=true;}};
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)preview.Hide();};Closed+=(_,_)=>preview.Dispose();
        DpiChanged+=(_,_)=>QueuePreviewUpdate();
        if(IsVisible)Render();else dirty=true;
    }
    internal void SetPhone(PhoneLinkState state)
    {
        if(phone==state)return;bool wasAvailable=phone.Connected;phone=state;
        if(!phone.Connected){cachedPicture=null;cachedPictureData=null;}
        if(!phoneOnly && !phone.Connected && selected==CompanionPage.Phone)selected=CompanionPage.Notifications;
        else if(!notificationsOnly && phone.Connected && !wasAvailable)selected=CompanionPage.Phone;
        if(IsVisible)Render();else dirty=true;
    }
    internal void Select(CompanionPage value)
    {
        Switch(value,value==CompanionPage.Phone?-1:1);
    }
    internal void Move(int direction)
    {
        if(phoneOnly || notificationsOnly || !phone.Connected){Settle();return;}Switch(selected==CompanionPage.Phone?CompanionPage.Notifications:CompanionPage.Phone,direction);
    }
    private void Settle(){if(page.RenderTransform is TranslateTransform transform)StartMotion.To(transform,TranslateTransform.XProperty,0,180);}
    private void Switch(CompanionPage value,int direction)
    {
        value=notificationsOnly?CompanionPage.Notifications:phoneOnly?CompanionPage.Phone:value==CompanionPage.Phone&&!phone.Connected?CompanionPage.Notifications:value;
        if(value==selected){Settle();return;}
        var old=page;pageHost.Children.Clear();pageHost.Children.Add(old);page=new Grid();pageHost.Children.Add(page);selected=value;Render();
        if(Motion.Enabled&&IsVisible)
        {
            var incoming=new TranslateTransform(direction*PanelWidth,0);page.RenderTransform=incoming;
            var outgoing=old.RenderTransform as TranslateTransform??new TranslateTransform();old.RenderTransform=outgoing;old.IsHitTestVisible=false;
            page.CacheMode=new BitmapCache();old.CacheMode=new BitmapCache();var currentPage=page;
            StartMotion.To(incoming,TranslateTransform.XProperty,0,260);
            var animation=new DoubleAnimation(outgoing.X,-direction*PanelWidth,TimeSpan.FromMilliseconds(260)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};StartMotion.Pace(animation);animation.Completed+=(_,_)=>{currentPage.CacheMode=null;old.CacheMode=null;pageHost.Children.Remove(old);};outgoing.BeginAnimation(TranslateTransform.XProperty,animation);
        }
        else pageHost.Children.Remove(old);
        changed();
    }
    internal void RefreshNotifications(){lastWindowsRead=DateTimeOffset.MinValue;if(selected==CompanionPage.Notifications){if(IsVisible)RenderNotificationsPreservingView();else dirty=true;}}
    internal void RefreshLocalHistory()
    {
        if(!notificationsOnly||selected!=CompanionPage.Notifications)return;
        var history=app.Notifications.History;
        if(renderedLocalHistory==null||renderedLocalHistory.Length!=history.Count)dirty=true;
        else for(int i=0;i<history.Count;i++)if(renderedLocalHistory[i]!=(history[i],history[i].Notice,history[i].At,history[i].SnoozedUntil,history[i].RepeatCount)){dirty=true;break;}
        if(!dirty||!IsVisible)return;
        RenderNotificationsPreservingView();
    }
    private void RenderNotificationsPreservingView()
    {
        double offset=notificationListScroll?.VerticalOffset??0;
        bool editing=notificationSearchField?.IsKeyboardFocusWithin==true;
        int selectionStart=notificationSearchField?.SelectionStart??0,selectionLength=notificationSearchField?.SelectionLength??0;
        Render();
        var field=notificationSearchField;var scroll=notificationListScroll;
        if(offset>0||editing)Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>
        {
            if(!IsVisible||selected!=CompanionPage.Notifications||!ReferenceEquals(field,notificationSearchField)||!ReferenceEquals(scroll,notificationListScroll))return;
            scroll?.ScrollToVerticalOffset(offset);
            if(editing&&field!=null&&IsActive)
            {
                field.Focus();int start=Math.Min(selectionStart,field.Text.Length);
                field.Select(start,Math.Min(selectionLength,field.Text.Length-start));
            }
        }));
    }
    internal void PollNotifications(){if(IsVisible && selected==CompanionPage.Notifications)_=ReadWindowsNotifications();}
    private void Render()
    {
        if(synthetic&&notificationsOnly)NotificationRenderCount++;
        dirty=false;notificationSearchField=null;notificationListScroll=null;
        ApplyCompanionHeader();
        preview.Hide();pictureHost=null;phonePicture=null;phoneScreen=null;devicePictureLoaded=false;PreviewAvailable=false;page.Children.Clear();phoneTab.Visibility=!notificationsOnly && !phoneOnly && phone.Connected?Visibility.Visible:Visibility.Collapsed;phoneTab.Background=selected==CompanionPage.Phone?MayFinderAppearance.Tile:Brushes.Transparent;noticeTab.Background=selected==CompanionPage.Notifications?MayFinderAppearance.Tile:Brushes.Transparent;
        if(selected==CompanionPage.Phone)RenderPhone();else RenderNotifications();
        ApplyCompanionTheme(true);
        MeasureNotificationHeight();
    }
    // Position and opacity follow animation frames, but the theme does not.
    private void ApplyCompanionTheme(bool force=false)
    {
        var theme=(MayFinderAppearance.EffectiveStyle,Accessibility.HighContrast,Motion.SimplifyEffects,GlassTransparency.Level(),GlassTransparency.PaletteKey(),app.Settings.StartBackdropBlur,app.Settings.StartBackgroundSolid);
        if(!force&&appliedTheme==theme)return;
        if(Content is SurfaceBorder surface)
        {
            // Keep the root material local while applying the live palette to
            // its controls. The shared Loaded theme pass must not turn the
            // phone back into the lighter general-purpose glass card.
            surface.Tag=phoneOnly?"MayFinderPreserve":"MayFinderSurface";
            surface.Reflections=!phoneOnly;
            if(phoneOnly)
            {
                if(surface.Child is FrameworkElement body)MayFinderAppearance.Apply(body);
                CornerStartVisual.PhoneSurface(surface,MayFinderAppearance.Live);
            }
            else
            {
                surface.ClearValue(TextOptions.TextFormattingModeProperty);
                surface.ClearValue(TextOptions.TextRenderingModeProperty);
                MayFinderGlass.Opacity(this,1);
                MayFinderAppearance.Apply(surface);surface.InvalidateVisual();
            }
            MayFinderGlass.ScaleBackdropWithThemeOpacity(this,!phoneOnly);
            MayFinderGlass.Blur(this,phoneOnly?app.Settings.StartBackdropBlur:1);
            appliedTheme=theme;
        }
    }
    private void RenderPhone()
    {
        var (body,area,screen,hero)=PhoneBody(phone.Name,phone.Connected,MayFinderAppearance.Live,openPhone,QueuePreviewUpdate,app.Settings);
        phonePicture=hero;phoneScreen=screen;
        if(phone.PictureData is string data)
        {
            try
            {
                if(cachedPicture==null||cachedPictureData!=data)
                {
                    using var stream=new MemoryStream(Convert.FromBase64String(data[(data.IndexOf(',')+1)..]));
                    // Phone Link can supply a 60x128 thumbnail. Keep its native
                    // dimensions so the display gate never mistakes it for a screen.
                    cachedPicture=DisplayThumbnail.Decode(stream,1024,allowUpscale:false);cachedPictureData=data;
                }
            }
            catch(FormatException){}catch(IOException){}catch(NotSupportedException){}
        }
        pictureHost=area;page.Children.Add(body);QueuePreviewUpdate();
    }
    private void QueuePreviewUpdate()=>Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(UpdatePreview));
    private static Border PhoneHeader(MayFinderAppearance.Palette palette)
    {
        var label=UI.Caption("Phone",14,palette.Ink);
        label.FontWeight=FontWeights.SemiBold;
        label.Margin=new(7,0,0,0);
        return new Border
        {
            BorderBrush=palette.Line,BorderThickness=new(0,0,0,1),Padding=new(0,0,0,10),
            Child=UI.Row(Icons.Create("phone",16,palette.Ink),label)
        };
    }
    private static (Grid Body,Grid Picture,Image Screen,Button Hero) PhoneBody(string device,bool connected,MayFinderAppearance.Palette palette,Action<string>? open,Action? resized=null,Settings? settings=null)
    {
        var body=new Grid{UseLayoutRounding=true,SnapsToDevicePixels=true};
        body.RowDefinitions.Add(new(){Height=GridLength.Auto});
        body.RowDefinitions.Add(new());
        body.RowDefinitions.Add(new(){Height=GridLength.Auto});

        var name=UI.Text(device,14,palette.Ink);
        name.FontWeight=FontWeights.SemiBold;
        name.TextAlignment=TextAlignment.Center;
        name.TextTrimming=TextTrimming.CharacterEllipsis;
        name.MaxHeight=name.FontSize*3;
        var connection=UI.Caption("Connected to this PC",11,palette.Muted);
        connection.TextAlignment=TextAlignment.Center;
        connection.Margin=new(0,4,0,0);
        var identity=new StackPanel{Margin=new(0,4,0,0),Visibility=connected?Visibility.Visible:Visibility.Collapsed};
        identity.Children.Add(name);
        identity.Children.Add(connection);
        body.Children.Add(identity);

        var screenSize=new Size(106,234);
        var area=new Grid
        {
            Width=screenSize.Width,Height=screenSize.Height,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Clip=new RectangleGeometry(new Rect(screenSize),13,13)
        };
        var wallpaper=new Image{Source=PreviewArtwork.StartPhoneScreen,Stretch=Stretch.UniformToFill,IsHitTestVisible=false};
        RenderOptions.SetBitmapScalingMode(wallpaper,BitmapScalingMode.HighQuality);
        area.Children.Add(wallpaper);
        var frame=new Grid{Width=135,Height=270,UseLayoutRounding=true,SnapsToDevicePixels=true};
        // Preserve the approved silhouette, but draw its transparent outside and
        // rounded housing at the destination DPI instead of scaling a PNG rim.
        var housing=new Border
        {
            Width=116,Height=244,CornerRadius=new(18),
            Background=UI.Brush("#111214"),BorderBrush=UI.Brush("#787B7D"),BorderThickness=new(.8),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            IsHitTestVisible=false
        };
        MayFinderAppearance.Preserve(housing);
        frame.Children.Add(housing);frame.Children.Add(area);
        var hero=UI.CaptionButton("Open phone screen",()=>open?.Invoke("mirror"));
        hero.Background=Brushes.Transparent;
        hero.BorderThickness=new(0);
        hero.Padding=new(0);
        hero.Margin=new(0);
        hero.Content=frame;
        hero.ToolTip=Localization.Text("Open phone screen");
        var deviceView=new Viewbox{Child=hero,StretchDirection=StretchDirection.DownOnly,Margin=new(0,8,0,8)};
        if(resized!=null)deviceView.SizeChanged+=(_,_)=>resized();
        Grid.SetRow(deviceView,1);
        body.Children.Add(deviceView);

        var shown=new System.Collections.Generic.List<(string Key,string Caption,string Icon)>
        {
            ("messages","Messages","phone-messages"),("calls","Calls","phone-calls"),("photos","Photos","phone-photos"),("files","Send files","phone-files")
        };
        if(settings?.StartPhoneOpenApp!=false)shown.Add(("home","Open Phone Link","phone"));
        if(settings?.StartPhoneWindowsSettings!=false)shown.Add(("settings","Windows phone settings","windows-settings"));
        var actions=new System.Windows.Controls.Primitives.UniformGrid{Columns=shown.Count,Margin=new(-2,0,-2,0)};
        foreach(var (key,caption,glyph) in shown)
        {
            var button=UI.CaptionButton(caption,()=>open?.Invoke(key));
            button.Background=palette.Tile;
            button.Foreground=palette.Ink;
            button.BorderBrush=palette.Line;
            button.BorderThickness=new(1);
            button.Tag=new CornerRadius(9);
            button.Height=32;button.MinHeight=0;button.MinWidth=0;
            button.Padding=new(3);
            button.Margin=new(2,0,2,0);
            button.ToolTip=Localization.Text(caption);
            var icon=Icons.Create(glyph,17,palette.Ink);
            if(icon is Viewbox {Child:Canvas canvas})
                foreach(var stroke in canvas.Children.OfType<System.Windows.Shapes.Path>())
                    stroke.SetBinding(System.Windows.Shapes.Shape.StrokeProperty,new System.Windows.Data.Binding(nameof(Control.Foreground)){Source=button});
            MayFinderAppearance.Preserve(icon);
            button.Content=icon;
            actions.Children.Add(button);
        }
        Grid.SetRow(actions,2);
        body.Children.Add(actions);
        return(body,area,wallpaper,hero);
    }
    internal static FrameworkElement PhonePreview(string device,MayFinderAppearance.Palette palette,double height,Settings? settings=null)
    {
        var column=new DockPanel{Margin=new(17)};
        var header=PhoneHeader(palette);
        header.Margin=new(0,0,0,14);
        DockPanel.SetDock(header,Dock.Top);
        column.Children.Add(header);
        column.Children.Add(PhoneBody(device,true,palette,null,null,settings).Body);
        var card=palette.Card(column,CornerStartLayout.OpenRadius);card.Width=PanelWidth;card.Height=height;card.ClipToBounds=true;
        if(card is SurfaceBorder surface)
        {
            surface.Tag="MayFinderPreserve";
            CornerStartVisual.PhoneSurface(surface,palette,settings);
        }
        card.UseLayoutRounding=true;card.SnapsToDevicePixels=true;return card;
    }
    private string notificationSearchText="",notificationSource="",notificationKind=NotificationKindFilter.All;
    private void RenderNotifications()
    {
        app.Notifications.RefreshHistoryRetention();
        int mergeMinutes=ExternalRepeatPolicy.Minutes(app.Settings.ExternalNotificationMergeMinutes);
        var history=ExternalRepeatPolicy.DisplayHistory(app.Notifications.History,windowsNotices,mergeMinutes)
            .OrderBy(e=>e.SnoozedUntil??DateTimeOffset.MaxValue).ThenByDescending(e=>e.At).Take(InternalNotifications.HistoryLimit).ToArray();
        var container=new Grid();container.RowDefinitions.Add(new(){Height=GridLength.Auto});container.RowDefinitions.Add(new(){Height=GridLength.Auto});container.RowDefinitions.Add(new());
        // Keep the two independent filters in a single compact toolbar.
        var controls=new Grid{Margin=new(0,0,0,8)};
        controls.ColumnDefinitions.Add(new());controls.ColumnDefinitions.Add(new(){Width=new GridLength(156)});
        var searchHost=new Grid{Margin=new(0,0,6,0)};
        var input=UI.Input("Search notifications",notificationSearchText);notificationSearchField=input;input.MaxLength=200;input.MinHeight=32;
        searchHost.Children.Add(input);
        var hint=UI.Caption("Search",11,MayFinderAppearance.Muted);hint.IsHitTestVisible=false;hint.Margin=new(10,0,8,0);hint.VerticalAlignment=VerticalAlignment.Center;searchHost.Children.Add(hint);
        void RefreshHint()=>hint.Visibility=input.Text.Length==0&&!input.IsKeyboardFocusWithin?Visibility.Visible:Visibility.Collapsed;
        input.GotKeyboardFocus+=(_,_)=>RefreshHint();input.LostKeyboardFocus+=(_,_)=>RefreshHint();RefreshHint();controls.Children.Add(searchHost);
        var sources=history.Select(e=>InternalNotifications.SourceName(e.Notice)).Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy(s=>s).ToArray();
        int sourceIndex=notificationSource.Length==0?-1:Array.FindIndex(sources,s=>string.Equals(s,notificationSource,StringComparison.CurrentCultureIgnoreCase));
        notificationSource=sourceIndex<0?"":sources[sourceIndex];
        var filter=new ComboBox{MinHeight=32,Margin=new(0),VerticalContentAlignment=VerticalAlignment.Center};filter.Items.Add(Localization.Text("All sources"));foreach(string source in sources)filter.Items.Add(source);filter.SelectedIndex=sourceIndex+1;UI.LocalizedName(filter,"Notification source");filter.ToolTip=filter.SelectedItem;Grid.SetColumn(filter,1);controls.Children.Add(filter);container.Children.Add(controls);
        var list=new StackPanel();var scroll=UI.Scroll(list);notificationListScroll=scroll;UI.LocalizedName(scroll,"Notification list");scroll.Padding=new(0,0,0,38);Grid.SetRow(scroll,2);container.Children.Add(scroll);page.Children.Add(container);
        var chips=NotificationKindChips(history,()=>{Fill();ApplyCompanionTheme(true);});Grid.SetRow(chips,1);container.Children.Add(chips);
        void Fill()
        {
            list.Children.Clear();var filtered=NotificationKindFilter.Apply(InternalNotifications.Filter(history,notificationSearchText,notificationSource),notificationKind).ToArray();
            if(filtered.Length==0)
            {
                var empty=UI.Caption(history.Length==0?"All quiet for now.":"No matching notifications",12,UI.Muted);empty.Margin=new(0,14,0,14);list.Children.Add(empty);
                if(history.Length==0&&!app.Settings.ExternalNotifications){var connect=UI.CaptionButton("Connect Windows notifications",()=>{app.Settings.ExternalNotifications=true;app.ChangeSettings();});connect.FontSize=11;list.Children.Add(connect);}
            }
            DateTime? lastDay=null;
            foreach(var entry in filtered)
            {
                var day=entry.SnoozedUntil.HasValue?DateTime.MinValue:entry.At.LocalDateTime.Date;
                if(day!=lastDay)
                {
                    var group=new Grid{Margin=new(1,lastDay==null?0:10,1,9)};group.ColumnDefinitions.Add(new());group.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
                    string dayName=day==DateTime.MinValue?Localization.Text("Deferred notifications"):day==DateTime.Today?Localization.Text("Today"):day==DateTime.Today.AddDays(-1)?Localization.Text("Yesterday"):day.ToString("d MMMM",Localization.DisplayCulture);group.Children.Add(UI.Text(dayName,11,MayFinderAppearance.Muted));
                    if(lastDay==null&&history.Any(e=>!e.Read)){var read=UI.CaptionButton("Mark all as read",()=>{app.Notifications.MarkAllRead();RenderNotificationsPreservingView();});read.FontSize=10;read.Background=Brushes.Transparent;read.Margin=new(0);read.Padding=new(3,1,3,1);read.MinHeight=18;Grid.SetColumn(read,1);group.Children.Add(read);}list.Children.Add(group);lastDay=day;
                }
                list.Children.Add(NotificationDisclosure(entry));
            }
            scroll.ScrollToTop();Dispatcher.BeginInvoke(new Action(MeasureNotificationHeight));
        }
        input.TextChanged+=(_,_)=>{notificationSearchText=input.Text;RefreshHint();Fill();ApplyCompanionTheme(true);};filter.SelectionChanged+=(_,_)=>{notificationSource=filter.SelectedIndex<=0?"":sources[filter.SelectedIndex-1];filter.ToolTip=filter.SelectedItem;Fill();ApplyCompanionTheme(true);};Fill();
        var settings=Icons.Button("settings","Notification settings",()=>app.ShowSettings("OrganizationTools"),false,26);settings.VerticalAlignment=VerticalAlignment.Bottom;settings.HorizontalAlignment=HorizontalAlignment.Right;page.Children.Add(settings);
        if(notificationActionStatus.Length>0){var status=UI.Text(notificationActionStatus,10,MayFinderAppearance.Muted);status.VerticalAlignment=VerticalAlignment.Bottom;status.Margin=new(0,0,32,0);page.Children.Add(status);}
        if(IsVisible){_=ReadWindowsNotifications();_=LoadHistoryIcons(history);}
        if(notificationsOnly)renderedLocalHistory=app.Notifications.History.Select(entry=>(entry,entry.Notice,entry.At,entry.SnoozedUntil,entry.RepeatCount)).ToArray();
    }
    private void ClearNotificationHistory()
    {
        notificationActionStatus="";
        if(!synthetic&&app.Settings.ExternalNotifications)
        {
            try{var listener=Windows.UI.Notifications.Management.UserNotificationListener.Current;if(listener.GetAccessStatus()==Windows.UI.Notifications.Management.UserNotificationListenerAccessStatus.Allowed)listener.ClearNotifications();}
            catch(Exception error){notificationActionStatus=Localization.Text("Windows notifications could not be cleared.");app.Store.Log(error);}
        }
        expandedNotices.Clear();app.Notifications.Clear();app.Notifications.ClearHistory();windowsNotices=Array.Empty<NoticeEntry>();noticeSignature="";lastWindowsRead=DateTimeOffset.UtcNow;Render();
    }
    private bool loadingIcons;
    private async System.Threading.Tasks.Task LoadHistoryIcons(NoticeEntry[] entries)
    {
        if(synthetic||loadingIcons)return;loadingIcons=true;bool changed=false;
        try{foreach(var entry in entries.Take(50).Where(e=>e.Notice.Kind=="external"))changed|=await ExternalAppIcons.LoadByIdAsync(entry.Notice.AppId);}
        finally{loadingIcons=false;}
        if(changed&&IsLoaded&&IsVisible&&selected==CompanionPage.Notifications)RenderNotificationsPreservingView();
    }
    private async System.Threading.Tasks.Task ReadWindowsNotifications()
    {
        if(synthetic)return;
        if(readingWindows || !app.Settings.ExternalNotifications || DateTimeOffset.UtcNow-lastWindowsRead<TimeSpan.FromSeconds(3))return;
        readingWindows=true;lastWindowsRead=DateTimeOffset.UtcNow;
        try
        {
            var listener=Windows.UI.Notifications.Management.UserNotificationListener.Current;
            if(listener.GetAccessStatus()!=Windows.UI.Notifications.Management.UserNotificationListenerAccessStatus.Allowed)return;
            var items=await listener.GetNotificationsAsync(Windows.UI.Notifications.NotificationKinds.Toast);
            var notices=new System.Collections.Generic.List<NoticeEntry>();
            foreach(var item in items.OrderByDescending(i=>i.CreationTime).Take(50))
            {
                var toast=ExternalNotificationWatcher.Read(item);if(toast==null || ExternalNotificationPolicy.IsOwn(toast.App,toast.AppId) || !ExternalNotificationPolicy.Allowed(app.Settings,toast.App))continue;
                await ExternalAppIcons.LoadAsync(item);
                notices.Add(new(new("external",toast.Title,app.Settings.ExternalNotificationText?toast.Body:"",null,toast.App,toast.AppId,toast.Identity),item.CreationTime){UnmaskedExternalBody=toast.Body});
            }
            string signature=app.Settings.ExternalNotificationText+"/"+string.Join("|",notices.Select(n=>n.Notice.ExternalIdentity?.Id+":"+n.At.ToUnixTimeMilliseconds()+":"+n.Notice.AppId+":"+n.Notice.Title+":"+n.UnmaskedExternalBody));
            windowsNotices=notices.ToArray();if(signature!=noticeSignature){noticeSignature=signature;if(IsVisible && selected==CompanionPage.Notifications)RenderNotificationsPreservingView();}
        }
        catch { /* Keep the MayBi history if Windows access is unavailable. */ }
        finally{readingWindows=false;}
    }
    private void UpdatePreview()
    {
        if(pictureHost==null || handle==IntPtr.Zero || !IsVisible || selected!=CompanionPage.Phone)return;
        if(pictureHost.ActualWidth<1||pictureHost.ActualHeight<1)return;
        var r=pictureHost.TransformToAncestor(this).TransformBounds(new Rect(pictureHost.RenderSize));
        if(r.Width<1||r.Height<1){preview.Hide();PreviewAvailable=false;return;}
        var dpi=VisualTreeHelper.GetDpi(this);r.Scale(dpi.DpiScaleX,dpi.DpiScaleY);
        // UniformToFill needs enough pixels on BOTH axes, including any crop.
        // Never turn a small device thumbnail into an apparently live screen.
        devicePictureLoaded=cachedPicture!=null&&phone.PictureData==cachedPictureData&&
            cachedPicture.PixelWidth>=Math.Ceiling(r.Width)&&cachedPicture.PixelHeight>=Math.Ceiling(r.Height);
        if(phoneScreen!=null)
        {
            var source=devicePictureLoaded?cachedPicture:PreviewArtwork.StartPhoneScreen;
            if(!ReferenceEquals(phoneScreen.Source,source))phoneScreen.Source=source;
        }
        if(devicePictureLoaded){preview.Hide();PreviewAvailable=true;}
        else PreviewAvailable=preview.Update(handle,phone,r,true);
    }
    internal bool ContainsScreenPoint(Point p){if(!IsVisible || handle==IntPtr.Zero)return false;Native.GetWindowRect(handle,out var r);return p.X>=r.Left && p.X<r.Right && p.Y>=r.Top && p.Y<r.Bottom;}
    internal void Place(int x,int y,double scale,double height,double opacity)
    {
        if(notificationsOnly){PlaceNotifications(x,y,scale,height,opacity);return;}
        if(dirty)Render();ApplyCompanionTheme();Height=height;Opacity=1;if(Content is FrameworkElement animatedContent)animatedContent.Opacity=Math.Clamp(opacity,0,1);
        MayFinderGlass.Opacity(this,phoneOnly?opacity:1);MayFinderGlass.Reveal(this,opacity);
        new WindowInteropHelper(this).EnsureHandle();int w=(int)Math.Ceiling(DesiredPanelWidth*scale),h=(int)Math.Ceiling(height*scale);
        if(x!=lastX||y!=lastY||w!=lastW||h!=lastH){Native.SetWindowPos(handle,new IntPtr(-1),x,y,w,h,0x10);lastX=x;lastY=y;lastW=w;lastH=h;}
        MayFinderGlass.Apply(this);if(!IsVisible)Show();MayFinderGlass.Shape(this);
        if(selected==CompanionPage.Phone&&phone.Source!=IntPtr.Zero)UpdatePreview();
    }
    private void PlaceNotifications(int x,int y,double scale,double height,double opacity)
    {
        if(dirty)Render();height=Math.Min(height,Math.Max(160,notificationContentHeight));
        Height=height;Opacity=1;ApplyCompanionTheme();if(Content is FrameworkElement content)content.Opacity=Math.Clamp(opacity,0,1);
        // Show must be the final step. A visible HWND at its previous/default
        // coordinates followed by SetWindowPos looks like a second opening.
        new WindowInteropHelper(this).EnsureHandle();int w=(int)Math.Ceiling(DesiredPanelWidth*scale),h=(int)Math.Ceiling(height*scale);
        if(x!=lastX||y!=lastY||w!=lastW||h!=lastH){Native.SetWindowPos(handle,new IntPtr(-1),x,y,w,h,0x10);lastX=x;lastY=y;lastW=w;lastH=h;}
        MayFinderGlass.Apply(this);MayFinderGlass.Reveal(this,opacity);if(!IsVisible)Show();MayFinderGlass.Shape(this);
    }
    private IntPtr Message(IntPtr window,int message,IntPtr wp,IntPtr lp,ref bool handled){if(message==0x20E){Move((short)((wp.ToInt64()>>16)&0xffff)<0?1:-1);handled=true;}return IntPtr.Zero;}
}

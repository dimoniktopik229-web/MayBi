using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// Only the visible page owns DWM relationships. All windows of the app share
// one glass panel (approved mockup dk-prev): logo and title above a large live
// picture, a close cross on the card under the pointer.
internal sealed class MayDockPreviewWindow:StableWindow,IDisposable
{
    private const double Gap=3,Ring=2,NavigationHeight=24,PanelPadding=7,PanelRadius=20,CardPadding=8,HeaderHeight=22,HeaderGap=7;
    // The picture keeps the shape of its window: one height for all cards, the width follows.
    internal const double PictureHeight=145,PictureWidth=240,NarrowPicture=150;
    private readonly MayDockCoordinator coordinator;
    private readonly Action dismissed;
    private readonly Action<DockWindow> activate;
    private readonly StackPanel root=new();
    private readonly Border panel=new(){CornerRadius=new(PanelRadius),BorderThickness=new(.8),Padding=new(PanelPadding-.8)};
    private readonly StackPanel tiles=new(){Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
    private readonly Border navigation;
    private readonly TextBlock pageNumber;
    private readonly Button previous,next;
    private sealed record PreviewCard(DockWindow Window,Border Preview,FrameworkElement Placeholder,Border Outline,Border Card,TextBlock Title,Border Close,FrameworkElement Sound,Button Button);
    private readonly List<PreviewCard> visible=[];
    private readonly Dictionary<IntPtr,NativeDockThumbnail> thumbnails=[];
    private readonly Dictionary<IntPtr,(DockWindow Window,Size Size)> sourceSizes=[];
    private DockWindow[] windows=[];
    private Geometry contour=Geometry.Empty;
    private string contentKey="";
    private Rect work,dock,anchor,lastPlaced=Rect.Empty;
    private string edge="Bottom";
    private double scale=1,pictureHeight=PictureHeight,pictureWidth=PictureWidth;
    private MayDockMenuLook.MediaView? media;
    private int capacity=3,page;
    private bool queued,disposed;
    internal string EntryId {get;private set;}="";
    internal int ThumbnailCount=>thumbnails.Values.Count(t=>t.Rendered);
    internal int VisibleCardCount=>visible.Count;
    internal Point? DiagnosticThumbnailPoint(IntPtr source)
    {
        if(!coordinator.Fixture||!thumbnails.TryGetValue(source,out var native)||!native.Rendered)return null;
        var rect=native.LastFit;var dpi=VisualTreeHelper.GetDpi(this);
        return PointToScreen(new((rect.X+rect.Width*.88)/dpi.DpiScaleX,(rect.Y+rect.Height*.79)/dpi.DpiScaleY));
    }
    internal bool DiagnosticSharedPanel()
    {
        if(!coordinator.Fixture||visible.Count<2)return false;
        var first=visible[0].Button;var origin=first.TranslatePoint(new(0,0),this);
        return MayFinderGlass.Contains(this,new(origin.X+first.ActualWidth+Gap/2,origin.Y+first.ActualHeight/2));
    }
    internal void DiagnosticHover(int index){if(coordinator.Fixture&&index<visible.Count)Highlight(visible[index],true);}
    internal void DiagnosticMedia(MayDockMenuLook.MediaView? view){if(coordinator.Fixture){WatchMedia(view);}}
    internal event Action? Entered,Exited;
    private static Brush Material=>Accessibility.HighContrast?SystemColors.WindowBrush:MayFinderAppearance.Light?UI.Brush("#F0F4F6"):GlassTransparency.Apply(UI.Brush("#EE20272F"),minimumAlpha:.65);
    private static Brush PreviewMaterial=>Accessibility.HighContrast?SystemColors.WindowBrush:MayFinderAppearance.Light?UI.Brush("#DDE5EA"):GlassTransparency.Apply(UI.Brush("#151B21"),minimumAlpha:.65);
    internal MayDockPreviewWindow(MayDockCoordinator coordinator,Action dismissed,Action<DockWindow>? activate=null)
    {
        this.coordinator=coordinator;this.dismissed=dismissed;this.activate=activate??(window=>coordinator.SelectWindow(window));Title="MayDock previews";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=false;Background=Brushes.Transparent;Topmost=true;ShowActivated=false;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.Manual;
        panel.Child=root;Content=panel;MayFinderGlass.Attach(this,PanelRadius,()=>contour);
        previous=Icons.Button("back","Previous page",()=>Page(-1),false,24);next=Icons.Button("chevron-right","Next page",()=>Page(1),false,24);
        var controls=new DockPanel{LastChildFill=true};DockPanel.SetDock(previous,Dock.Left);DockPanel.SetDock(next,Dock.Right);controls.Children.Add(previous);controls.Children.Add(next);
        pageNumber=UI.Text("",11,MayFinderAppearance.Ink);pageNumber.TextAlignment=TextAlignment.Center;pageNumber.VerticalAlignment=VerticalAlignment.Center;controls.Children.Add(pageNumber);
        navigation=new Border{Width=104,Height=NavigationHeight,HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,Gap,0,0),Child=controls,Visibility=Visibility.Collapsed};
        root.Children.Add(tiles);root.Children.Add(navigation);
        SourceInitialized+=(_,_)=>{var h=new WindowInteropHelper(this).Handle;Native.SetWindowLong(h,-20,Native.GetWindowLong(h,-20)|0x80);Place();QueueNative();};
        IsVisibleChanged+=(_,_)=>{if(IsVisible){MayFinderGlass.QueueShape(this);QueueNative();}else Release();};
        SizeChanged+=(_,_)=>QueueNative();
        MouseEnter+=(_,_)=>Entered?.Invoke();MouseLeave+=(_,_)=>Exited?.Invoke();
        PreviewMouseWheel+=(_,e)=>{Page(e.Delta<0?1:-1);e.Handled=true;};
        PreviewKeyDown+=(_,e)=>
        {
            if(e.Key==Key.Escape){dismissed();e.Handled=true;}
            else if(e.Key is Key.Left or Key.Right){Page(e.Key==Key.Left?-1:1);e.Handled=true;}
        };
    }
    internal void Present(DockEntry entry,Rect available,Rect dockBounds,Rect tileBounds,string side,double dpi,bool show=true)
    {
        if(disposed)return;
        bool changed=EntryId!=entry.Id;EntryId=entry.Id;
        // Foreground changes must not reorder a group under the pointer.
        var byHandle=entry.Windows.ToDictionary(w=>w.Handle);
        windows=changed?entry.Windows:windows.Where(w=>byHandle.ContainsKey(w.Handle)).Select(w=>byHandle[w.Handle]).Concat(entry.Windows.Where(w=>!windows.Any(old=>old.Handle==w.Handle))).ToArray();
        if(changed){page=0;WatchMedia(coordinator.Fixture?null:MayDockMenuLook.MediaFor(entry.Shortcut,entry.Windows,MayDockMenuLook.BrowserFor(entry.Windows.FirstOrDefault()?.Path)!=null));}
        work=available;dock=dockBounds;anchor=tileBounds;edge=side;scale=Math.Max(.5,dpi);
        double availableWidth=Math.Max(1,work.Width/scale-16);
        double sides=(CardPadding+Ring)*2,frame=sides+HeaderHeight+HeaderGap+PanelPadding*2+NavigationHeight+Gap+16;
        pictureWidth=Math.Min(PictureWidth,Math.Max(1,availableWidth-PanelPadding*2-sides));
        capacity=Math.Clamp((int)Math.Floor((availableWidth-PanelPadding*2+Gap)/(pictureWidth+sides+Gap)),1,4);
        pictureHeight=Math.Min(PictureHeight,Math.Max(1,work.Height/scale-frame));
        foreach(var stale in sourceSizes.Keys.Where(h=>!windows.Any(w=>w.Handle==h)).ToArray())sourceSizes.Remove(stale);
        Rebuild();
        if(show&&!IsVisible){Show();MayFinderGlass.Apply(this);}
        if(show){Place();QueueNative();}
    }
    private void Page(int step)
    {int count=Math.Max(1,(windows.Length+capacity-1)/capacity);int nextPage=Math.Clamp(page+step,0,count-1);if(nextPage!=page){page=nextPage;Rebuild();Place();}}
    private void Rebuild()
    {
        int pages=Math.Max(1,(windows.Length+capacity-1)/capacity);page=Math.Clamp(page,0,pages-1);
        var shown=windows.Skip(page*capacity).Take(capacity).ToArray();
        var layouts=shown.Select(w=>
        {
            var size=sourceSizes.TryGetValue(w.Handle,out var known)&&SameSource(known.Window,w)?known.Size:new Size(w.SourceWidth,w.SourceHeight);
            return Picture(size.Width,size.Height,pictureWidth,pictureHeight);
        }).ToArray();
        string key=string.Join("|",shown.Select((w,i)=>$"{w.Handle}:{w.Pid}:{layouts[i].Width:R}:{layouts[i].Height:R}"))+$"/{pages>1}/{MayFinderAppearance.EffectiveStyle}/{Accessibility.HighContrast}/{GlassTransparency.PaletteKey(coordinator.Settings)}/{coordinator.Settings.GlassOpacity}";
        previous.IsEnabled=page>0;next.IsEnabled=page+1<pages;pageNumber.Text=$"{page+1}/{pages}";panel.Background=Material;panel.BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:MayFinderAppearance.Line;
        navigation.Visibility=pages>1?Visibility.Visible:Visibility.Collapsed;
        if(key==contentKey)
        {
            for(int i=0;i<shown.Length;i++){visible[i]=visible[i] with{Window=shown[i]};UpdateLabel(visible[i]);}
            QueueNative();return;
        }
        contentKey=key;
        foreach(var stale in thumbnails.Keys.Where(h=>!shown.Any(w=>w.Handle==h)||visible.Any(c=>c.Window.Handle==h&&shown.Any(w=>w.Handle==h&&w.Pid!=c.Window.Pid))).ToArray()){thumbnails[stale].Dispose();thumbnails.Remove(stale);}
        tiles.Children.Clear();visible.Clear();
        double tallest=layouts.Select(l=>l.Height).DefaultIfEmpty(1).Max(),cardsWidth=Math.Max(0,shown.Length-1)*Gap;
        for(int i=0;i<shown.Length;i++)
        {
            var card=CreateCard(shown[i],layouts[i],tallest);visible.Add(card);card.Button.Margin=new(0,0,i+1<shown.Length?Gap:0,0);tiles.Children.Add(card.Button);
            cardsWidth+=card.Button.Width;
        }
        double cardsHeight=visible.Select(c=>c.Button.Height).DefaultIfEmpty(1).Max();
        Width=Math.Max(pages>1?104:1,cardsWidth)+PanelPadding*2;Height=cardsHeight+PanelPadding*2+(pages>1?Gap+NavigationHeight:0);
        var shape=new RectangleGeometry(new Rect(0,0,Width,Height),PanelRadius,PanelRadius);
        shape.Freeze();contour=shape;UpdateSound();MayFinderGlass.QueueShape(this);QueueNative();
    }
    internal static Size Picture(double sourceWidth,double sourceHeight,double width,double height)
    {
        if(sourceWidth<=0||sourceHeight<=0){sourceWidth=16;sourceHeight=10;}
        double factor=Math.Min(width/sourceWidth,height/sourceHeight);
        return new(Math.Max(1,sourceWidth*factor),Math.Max(1,sourceHeight*factor));
    }
    // A speaker marks the window that plays: the only one, or the one whose
    // title carries the name of what plays. Windows does not tell more.
    private void WatchMedia(MayDockMenuLook.MediaView? view)
    {
        if(media!=null){media.Changed-=UpdateSound;media.Detach?.Invoke();}
        media=view;
        if(media!=null){media.Changed+=UpdateSound;media.Attach?.Invoke();}
        UpdateSound();
    }
    internal static bool Plays(MayDockMenuLook.MediaView? media,DockWindow window,int windows)
        =>media?.Playing==true&&(windows==1||media.Title.Length>2&&window.Title.Contains(media.Title,StringComparison.OrdinalIgnoreCase));
    private void UpdateSound(){foreach(var card in visible)card.Sound.Visibility=Plays(media,card.Window,windows.Length)?Visibility.Visible:Visibility.Collapsed;}
    private static PreviewCard CreateCardVisual(DockWindow window,Size picture,double tallest,FrameworkElement? sampleBody,ImageSource? sampleIcon,out Grid icon)
    {
        var fallback=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
        fallback.Children.Add(Icons.Create("screen",23,MayFinderAppearance.Muted));
        var unavailable=UI.Caption("Preview unavailable",11,MayFinderAppearance.Muted);unavailable.Margin=new(0,5,0,0);fallback.Children.Add(unavailable);
        // Live pictures come from Windows with square corners, so the ring stays outside of them.
        var preview=new Border{Width=picture.Width,Height=picture.Height,Background=PreviewMaterial,Child=sampleBody??fallback,ClipToBounds=true};
        var outline=new Border{Width=picture.Width+Ring*2,Height=picture.Height+Ring*2,Padding=new(Ring),CornerRadius=new(Ring+1),Background=Brushes.Transparent,Child=preview,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        icon=new Grid{Width=16,Height=16,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,7,0)};
        icon.Children.Add(sampleIcon==null?Icons.Create("screen",15,MayFinderAppearance.Ink):
            new Image{Source=sampleIcon,Width=icon.Width,Height=icon.Height});
        double width=Math.Max(NarrowPicture,picture.Width)+(CardPadding+Ring)*2,height=CardPadding*2+HeaderHeight+HeaderGap+tallest+Ring*2;
        var title=UI.Text("",12,MayFinderAppearance.Ink);title.FontFamily=MayDockMenuLook.CardFont;title.FontWeight=FontWeights.SemiBold;title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
        // The cross takes its room only on the card under the pointer.
        var close=new Border{Width=20,Height=20,CornerRadius=new(10),Background=Accessibility.HighContrast?SystemColors.WindowBrush:MayFinderAppearance.Tile,Margin=new(6,0,0,0),VerticalAlignment=VerticalAlignment.Center,
            Visibility=Visibility.Collapsed,Cursor=Cursors.Hand,Child=Icons.Create("x",10,MayFinderAppearance.Ink)};
        var sound=new Viewbox{Width=16,Height=16,Margin=new(6,0,0,0),Visibility=Visibility.Collapsed,IsHitTestVisible=false,Child=MayDockMenuLook.Glyph("menu-sound",16,"PreviewAccent")};
        sound.Resources["PreviewAccent"]=Accent;
        var header=new DockPanel{Height=HeaderHeight,Margin=new(Ring,0,Ring,HeaderGap)};
        DockPanel.SetDock(icon,Dock.Left);DockPanel.SetDock(close,Dock.Right);DockPanel.SetDock(sound,Dock.Right);
        header.Children.Add(icon);header.Children.Add(close);header.Children.Add(sound);header.Children.Add(title);
        var column=new StackPanel();column.Children.Add(header);column.Children.Add(new Grid{Height=tallest+Ring*2,Children={outline}});
        var card=new Border{Width=width,Height=height,Padding=new(CardPadding),CornerRadius=new(PanelRadius-PanelPadding),Background=Brushes.Transparent,Child=column};
        var button=new Button{Content=card,Padding=new(0),Background=Brushes.Transparent,BorderThickness=new(0),Width=width,Height=height,VerticalAlignment=VerticalAlignment.Top,Cursor=Cursors.Hand,HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch};
        button.Template=new ControlTemplate(typeof(Button)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))};
        return new(window,preview,fallback,outline,card,title,close,sound,button);
    }
    private static Brush Accent
    {
        get
        {
            if(Accessibility.HighContrast)return SystemColors.HighlightBrush;
            var accent=ThemePalette.LiveAccentBrush(ThemeSurface.Dock);
            // A pale accent (white) can't be seen on the light panel: it becomes ink, as elsewhere.
            return MayFinderAppearance.Light&&ThemeInk.Luminance(accent.Color)>.7?UI.Brush("#1B1D22"):accent;
        }
    }
    private static void Highlight(PreviewCard card,bool lit)
    {
        card.Outline.Background=lit?Accent:Brushes.Transparent;card.Card.Background=lit?MayFinderAppearance.Tile:Brushes.Transparent;
        card.Close.Visibility=lit?Visibility.Visible:Visibility.Collapsed;
    }
    internal static FrameworkElement CreateSampleCard(DockWindow sample,MayStageWindow.CardLayout dimensions,FrameworkElement body,ImageSource icon)
    {
        var picture=new Size(dimensions.PreviewWidth,dimensions.PreviewHeight);
        var card=CreateCardVisual(sample,picture,picture.Height,body,icon,out _);
        card.Button.Focusable=false;
        UpdateLabel(card);
        return new Border{Width=card.Button.Width+PanelPadding*2,Height=card.Button.Height+PanelPadding*2,CornerRadius=new(PanelRadius),BorderThickness=new(.8),Padding=new(PanelPadding-.8),
            Background=Material,BorderBrush=MayFinderAppearance.Line,Child=card.Button};
    }
    private PreviewCard CreateCard(DockWindow window,Size picture,double tallest)
    {
        var result=CreateCardVisual(window,picture,tallest,null,null,out var icon);
        var button=result.Button;var preview=result.Preview;
        void Light()=>Highlight(result,button.IsMouseOver||button.IsKeyboardFocused);
        button.MouseEnter+=(_,_)=>Light();button.MouseLeave+=(_,_)=>Light();button.GotKeyboardFocus+=(_,_)=>Light();button.LostKeyboardFocus+=(_,_)=>Light();
        void CloseWindow(){if(visible.FirstOrDefault(c=>ReferenceEquals(c.Button,button)) is {} current)coordinator.CloseWindow(current.Window);}
        UI.Named(result.Close,Localization.Text("Close window"));
        result.Close.MouseLeftButtonDown+=(_,e)=>e.Handled=true;result.Close.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;CloseWindow();};
        button.KeyDown+=(_,e)=>{if(e.Key==Key.Delete){e.Handled=true;CloseWindow();}};
        button.MouseDown+=(_,e)=>{if(e.ChangedButton==MouseButton.Middle){e.Handled=true;CloseWindow();}};
        button.Click+=(_,_)=>{var current=visible.FirstOrDefault(c=>ReferenceEquals(c.Button,button));if(current!=null)activate(current.Window);dismissed();};
        button.Loaded+=async(_,_)=>{try{var image=await AppIconCache.GetAsync(window.Shortcut,64);if(image!=null&&button.IsLoaded){icon.Children.Clear();icon.Children.Add(new Image{Source=image,Width=icon.Width,Height=icon.Height});}}catch{}};
        if(coordinator.Headless)
        {
            var mock=new StackPanel{Margin=new(10)};mock.Children.Add(UI.Caption("Synthetic preview",11,MayFinderAppearance.Ink));
            foreach(double fraction in new[]{.6,.85,.45})mock.Children.Add(new Border{Height=6,Width=picture.Width*fraction,HorizontalAlignment=HorizontalAlignment.Left,Background=MayFinderAppearance.Muted,CornerRadius=new(3),Margin=new(0,9,0,0)});
            preview.Child=mock;
        }
        UpdateLabel(result);return result;
    }
    private static void UpdateLabel(PreviewCard card)
    {
        var w=card.Window;string state=Localization.Text(w.Minimized?"Minimized window state":"Opened window state");
        card.Title.Text=string.IsNullOrWhiteSpace(w.Title)?w.Name:w.Title;
        card.Button.ToolTip=$"{w.Name}\n{w.Title}\n{state}";UI.Named(card.Button,$"{(string.IsNullOrWhiteSpace(w.Title)?w.Name:w.Title)} · {state}");
    }
    private static bool SameSource(DockWindow a,DockWindow b)=>a.Pid==b.Pid&&a.SourceWidth==b.SourceWidth&&a.SourceHeight==b.SourceHeight&&a.Minimized==b.Minimized;
    private void Place()
    {
        if(work.IsEmpty)return;var bounds=DockPlacement.Preview(work,dock,anchor,Width*scale,Height*scale,edge,8*scale);
        var h=new WindowInteropHelper(this).Handle;if(h==IntPtr.Zero)return;
        bounds=new(Math.Round(bounds.X),Math.Round(bounds.Y),Math.Round(bounds.Width),Math.Round(bounds.Height));
        if(bounds==lastPlaced)return;
        uint flags=0x10|0x200;
        if(!lastPlaced.IsEmpty){flags|=4;if(lastPlaced.Size==bounds.Size)flags|=1;}
        if(Native.SetWindowPos(h,new(-1),(int)bounds.X,(int)bounds.Y,(int)bounds.Width,(int)bounds.Height,flags))lastPlaced=bounds;
    }
    private void QueueNative()
    {
        if(queued||disposed||!IsVisible)return;queued=true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{queued=false;if(IsVisible&&!disposed)UpdateNative();}));
    }
    private void UpdateNative()
    {
        var destination=new WindowInteropHelper(this).Handle;if(destination==IntPtr.Zero)return;
        var dpi=VisualTreeHelper.GetDpi(this);bool resize=false;
        foreach(var card in visible)
        {
            if(!DockWindowCatalog.Valid(card.Window)){if(thumbnails.Remove(card.Window.Handle,out var stale))stale.Dispose();card.Placeholder.Visibility=Visibility.Visible;card.Preview.Background=PreviewMaterial;continue;}
            if(!thumbnails.TryGetValue(card.Window.Handle,out var native))
            {native=new(destination,card.Window.Handle);if(!native.Active){native.Dispose();continue;}thumbnails[card.Window.Handle]=native;}
            var point=card.Preview.TranslatePoint(new(0,0),this);
            bool rendered=native.Update(new(point.X*dpi.DpiScaleX,point.Y*dpi.DpiScaleY,card.Preview.ActualWidth*dpi.DpiScaleX,card.Preview.ActualHeight*dpi.DpiScaleY));
            card.Placeholder.Visibility=rendered?Visibility.Hidden:Visibility.Visible;card.Preview.Background=rendered?Brushes.Transparent:PreviewMaterial;
            if(native.SourceSize.Width>0&&native.SourceSize.Height>0&&(!sourceSizes.TryGetValue(card.Window.Handle,out var known)||!SameSource(known.Window,card.Window)||known.Size!=native.SourceSize))
            {sourceSizes[card.Window.Handle]=(card.Window,native.SourceSize);resize=true;}
        }
        if(resize){Rebuild();Place();}
    }
    internal void Conceal(){WatchMedia(null);Release();if(IsVisible)Hide();EntryId="";lastPlaced=Rect.Empty;}
    private void Release(){foreach(var thumbnail in thumbnails.Values)thumbnail.Dispose();thumbnails.Clear();foreach(var card in visible){card.Placeholder.Visibility=Visibility.Visible;card.Preview.Background=PreviewMaterial;}}
    public void Dispose(){if(disposed)return;disposed=true;WatchMedia(null);Release();Close();}
}

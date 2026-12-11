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

// Only the visible page owns DWM relationships. Individual image and badge
// contours leave the surrounding desktop and inter-card gaps click-through.
internal sealed class MayDockPreviewWindow:StableWindow,IDisposable
{
    private const double Gap=12,Inset=2,NavigationHeight=28;
    private readonly MayDockCoordinator coordinator;
    private readonly Action dismissed;
    private readonly Action<DockWindow> activate;
    private readonly StackPanel root=new();
    private readonly StackPanel tiles=new(){Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
    private readonly Border navigation;
    private readonly TextBlock pageNumber;
    private readonly Button previous,next;
    private sealed record PreviewCard(DockWindow Window,Border Preview,FrameworkElement Placeholder,Border Outline,Border Badge,Button Button);
    private readonly List<PreviewCard> visible=[];
    private readonly Dictionary<IntPtr,NativeDockThumbnail> thumbnails=[];
    private readonly Dictionary<IntPtr,(DockWindow Window,Size Size)> sourceSizes=[];
    private DockWindow[] windows=[];
    private Geometry contour=Geometry.Empty;
    private string contentKey="";
    private Rect work,dock,anchor,lastPlaced=Rect.Empty;
    private string edge="Bottom";
    private double scale=1,previewSize=200,availableHeight=400;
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
    internal bool DiagnosticTransparentGap()
    {
        if(!coordinator.Fixture||visible.Count<2)return false;
        var first=visible[0].Button;var origin=first.TranslatePoint(new(0,0),this);
        return !MayFinderGlass.Contains(this,new(origin.X+first.ActualWidth+Gap/2,origin.Y+visible[0].Preview.ActualHeight/2));
    }
    internal event Action? Entered,Exited;
    private static Brush Material=>Accessibility.HighContrast?SystemColors.WindowBrush:MayFinderAppearance.Light?UI.Brush("#F0F4F6"):GlassTransparency.Apply(UI.Brush("#EE20272F"),minimumAlpha:.65);
    private static Brush PreviewMaterial=>Accessibility.HighContrast?SystemColors.WindowBrush:MayFinderAppearance.Light?UI.Brush("#DDE5EA"):GlassTransparency.Apply(UI.Brush("#151B21"),minimumAlpha:.65);
    internal MayDockPreviewWindow(MayDockCoordinator coordinator,Action dismissed,Action<DockWindow>? activate=null)
    {
        this.coordinator=coordinator;this.dismissed=dismissed;this.activate=activate??(window=>coordinator.SelectWindow(window));Title="MayDock previews";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=false;Background=Brushes.Transparent;Topmost=true;ShowActivated=false;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.Manual;
        Content=root;MayFinderGlass.Attach(this,5,()=>contour,false);
        previous=Icons.Button("back","Previous page",()=>Page(-1),false,24);next=Icons.Button("chevron-right","Next page",()=>Page(1),false,24);
        var controls=new DockPanel{LastChildFill=true};DockPanel.SetDock(previous,Dock.Left);DockPanel.SetDock(next,Dock.Right);controls.Children.Add(previous);controls.Children.Add(next);
        pageNumber=UI.Text("",11,MayFinderAppearance.Ink);pageNumber.TextAlignment=TextAlignment.Center;pageNumber.VerticalAlignment=VerticalAlignment.Center;controls.Children.Add(pageNumber);
        navigation=new Border{Width=104,Height=NavigationHeight,Background=Material,CornerRadius=new(9),HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,Gap,0,0),Child=controls,Visibility=Visibility.Collapsed};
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
        if(changed)page=0;
        work=available;dock=dockBounds;anchor=tileBounds;edge=side;scale=Math.Max(.5,dpi);
        double availableWidth=Math.Max(1,work.Width/scale-16);
        previewSize=Math.Min(200,Math.Max(1,availableWidth-Inset*2));
        capacity=Math.Clamp((int)Math.Floor((availableWidth+Gap)/(previewSize+Inset*2+Gap)),1,4);
        availableHeight=Math.Max(1,work.Height/scale-NavigationHeight-Gap-16-Inset*2);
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
            return MayStageWindow.CardLayout.Create(previewSize,true,size.Width,size.Height,availableHeight);
        }).ToArray();
        string key=string.Join("|",shown.Select((w,i)=>$"{w.Handle}:{w.Pid}:{layouts[i].PreviewWidth:R}:{layouts[i].PreviewHeight:R}"))+$"/{pages>1}/{MayFinderAppearance.EffectiveStyle}/{Accessibility.HighContrast}/{GlassTransparency.PaletteKey(coordinator.Settings)}/{coordinator.Settings.GlassOpacity}";
        previous.IsEnabled=page>0;next.IsEnabled=page+1<pages;pageNumber.Text=$"{page+1}/{pages}";navigation.Background=Material;
        navigation.Visibility=pages>1?Visibility.Visible:Visibility.Collapsed;
        if(key==contentKey)
        {
            for(int i=0;i<shown.Length;i++){visible[i]=visible[i] with{Window=shown[i]};UpdateLabel(visible[i]);}
            QueueNative();return;
        }
        contentKey=key;
        foreach(var stale in thumbnails.Keys.Where(h=>!shown.Any(w=>w.Handle==h)||visible.Any(c=>c.Window.Handle==h&&shown.Any(w=>w.Handle==h&&w.Pid!=c.Window.Pid))).ToArray()){thumbnails[stale].Dispose();thumbnails.Remove(stale);}
        tiles.Children.Clear();visible.Clear();
        double cardsWidth=layouts.Sum(l=>l.Width+Inset*2)+Math.Max(0,shown.Length-1)*Gap;
        double cardsHeight=layouts.Select(l=>l.Height+Inset*2).DefaultIfEmpty(1).Max();
        Width=Math.Max(pages>1?104:1,cardsWidth);Height=cardsHeight+(pages>1?Gap+NavigationHeight:0);root.Width=Width;
        var shape=new GeometryGroup{FillRule=FillRule.Nonzero};double x=(Width-cardsWidth)/2;
        for(int i=0;i<shown.Length;i++)
        {
            var card=CreateCard(shown[i],layouts[i]);visible.Add(card);card.Button.Margin=new(0,0,i+1<shown.Length?Gap:0,0);tiles.Children.Add(card.Button);
            var frame=layouts[i].Frame;shape.Children.Add(new RectangleGeometry(new Rect(x+frame.X,frame.Y,frame.Width+Inset*2,frame.Height+Inset*2),6,6));
            var badge=layouts[i].Badge;shape.Children.Add(new RectangleGeometry(new Rect(x+Inset+badge.X,Inset+badge.Y,badge.Width,badge.Height),9,9));
            x+=layouts[i].Width+Inset*2+Gap;
        }
        if(pages>1)shape.Children.Add(new RectangleGeometry(new Rect((Width-104)/2,cardsHeight+Gap,104,NavigationHeight),9,9));
        shape.Freeze();contour=shape;MayFinderGlass.QueueShape(this);QueueNative();
    }
    private static PreviewCard CreateCardVisual(DockWindow window,MayStageWindow.CardLayout dimensions,FrameworkElement? sampleBody,ImageSource? sampleIcon,out Grid icon)
    {
        var canvas=new Canvas{Width=dimensions.Width+Inset*2,Height=dimensions.Height+Inset*2};
        var fallback=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
        fallback.Children.Add(Icons.Create("screen",23,MayFinderAppearance.Muted));
        var unavailable=UI.Caption("Preview unavailable",10,MayFinderAppearance.Muted);unavailable.Margin=new(0,5,0,0);fallback.Children.Add(unavailable);
        var preview=new Border{Width=dimensions.PreviewWidth,Height=dimensions.PreviewHeight,Background=PreviewMaterial,Child=sampleBody??fallback,ClipToBounds=true};
        var outline=new Border{Width=dimensions.PreviewWidth+Inset*2,Height=dimensions.PreviewHeight+Inset*2,Padding=new(Inset),CornerRadius=new(6),Background=Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.Transparent,Child=preview};
        Canvas.SetLeft(outline,dimensions.Frame.X);Canvas.SetTop(outline,dimensions.Frame.Y);canvas.Children.Add(outline);
        icon=new Grid{Width=dimensions.BadgeSize-10,Height=dimensions.BadgeSize-10};
        icon.Children.Add(sampleIcon==null?Icons.Create("screen",17,MayFinderAppearance.Ink):
            new Image{Source=sampleIcon,Width=icon.Width,Height=icon.Height});
        var badge=new Border{Width=dimensions.BadgeSize,Height=dimensions.BadgeSize,CornerRadius=new(9),Background=Material,BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:MayFinderAppearance.Line,BorderThickness=new(1),Child=icon};
        Canvas.SetLeft(badge,Inset+dimensions.Badge.X);Canvas.SetTop(badge,Inset+dimensions.Badge.Y);canvas.Children.Add(badge);
        var button=new Button{Content=canvas,Padding=new(0),Background=Brushes.Transparent,BorderThickness=new(0),Width=canvas.Width,Height=canvas.Height,VerticalAlignment=VerticalAlignment.Top,Cursor=Cursors.Hand,HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch};
        button.Template=new ControlTemplate(typeof(Button)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))};
        return new(window,preview,fallback,outline,badge,button);
    }
    internal static FrameworkElement CreateSampleCard(DockWindow sample,MayStageWindow.CardLayout dimensions,FrameworkElement body,ImageSource icon)
    {
        var card=CreateCardVisual(sample,dimensions,body,icon,out _);
        card.Button.Focusable=false;
        UpdateLabel(card);
        return card.Button;
    }
    private PreviewCard CreateCard(DockWindow window,MayStageWindow.CardLayout dimensions)
    {
        var result=CreateCardVisual(window,dimensions,null,null,out var icon);
        var button=result.Button;var outline=result.Outline;var badge=result.Badge;var preview=result.Preview;
        void Highlight(){bool active=button.IsMouseOver||button.IsKeyboardFocused;var ink=Accessibility.HighContrast?SystemColors.HighlightBrush:MayFinderAppearance.Ink;outline.Background=active?ink:Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.Transparent;badge.BorderBrush=active?ink:MayFinderAppearance.Line;}
        button.MouseEnter+=(_,_)=>Highlight();button.MouseLeave+=(_,_)=>Highlight();button.GotKeyboardFocus+=(_,_)=>Highlight();button.LostKeyboardFocus+=(_,_)=>Highlight();
        button.Click+=(_,_)=>{var current=visible.FirstOrDefault(c=>ReferenceEquals(c.Button,button));if(current!=null)activate(current.Window);dismissed();};
        button.Loaded+=async(_,_)=>{try{var image=await AppIconCache.GetAsync(window.Shortcut,64);if(image!=null&&button.IsLoaded){icon.Children.Clear();icon.Children.Add(new Image{Source=image,Width=icon.Width,Height=icon.Height});}}catch{}};
        if(coordinator.Headless)
        {
            var mock=new StackPanel{Margin=new(10)};mock.Children.Add(UI.Caption("Synthetic preview",10,MayFinderAppearance.Ink));
            foreach(double fraction in new[]{.6,.85,.45})mock.Children.Add(new Border{Height=6,Width=dimensions.PreviewWidth*fraction,HorizontalAlignment=HorizontalAlignment.Left,Background=MayFinderAppearance.Muted,CornerRadius=new(3),Margin=new(0,9,0,0)});
            preview.Child=mock;
        }
        UpdateLabel(result);return result;
    }
    private static void UpdateLabel(PreviewCard card)
    {
        var w=card.Window;string state=Localization.Text(w.Minimized?"Minimized window state":"Opened window state");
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
    internal void Conceal(){Release();if(IsVisible)Hide();EntryId="";lastPlaced=Rect.Empty;}
    private void Release(){foreach(var thumbnail in thumbnails.Values)thumbnail.Dispose();thumbnails.Clear();foreach(var card in visible){card.Placeholder.Visibility=Visibility.Visible;card.Preview.Background=PreviewMaterial;}}
    public void Dispose(){if(disposed)return;disposed=true;Release();Close();}
}

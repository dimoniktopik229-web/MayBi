using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Legacy mode retains authored pixels. Tiles put the logo on a rounded plate in its own colour
// (DockTileLook); the shared mode uses the same tiles in the dock and in the library.
internal static class DockIconVisual
{
    private sealed record PreparedArtwork(BitmapSource Image,double Cover);
    private sealed record SharedArtwork(DockTileLook.Look Look,BitmapSource Display,string Shape="Rounded",bool Muted=false);
    private static readonly ConditionalWeakTable<BitmapSource,Lazy<PreparedArtwork>> prepared=new();
    private static readonly ConditionalWeakTable<BitmapSource,Lazy<BitmapSource>> smoothed=new();
    private static readonly ConditionalWeakTable<Border,SharedArtwork> sharedArtwork=new();
    internal static bool SharedAppEligible(Shortcut item,bool hasCustomArtwork,MayDockItemAppearance appearance)
    {
        if(Accessibility.HighContrast||hasCustomArtwork||appearance.Accent.Length>0||appearance.Background.Length>0||appearance.BackgroundOpacity!=100)return false;
        if(item.AppId!=null)return true;
        string target=Environment.ExpandEnvironmentVariables(item.Target.Trim());
        string extension=Path.GetExtension(target);
        return (extension.Equals(".exe",StringComparison.OrdinalIgnoreCase)||extension.Equals(".lnk",StringComparison.OrdinalIgnoreCase)||extension.Equals(".url",StringComparison.OrdinalIgnoreCase))&&!DockPinPolicy.IsFolder(item);
    }
    internal static bool IsShared(Border frame)=>sharedArtwork.TryGetValue(frame,out _);
    internal static bool ResizeShared(Border frame,double size)
    {
        if(!sharedArtwork.TryGetValue(frame,out var artwork))return false;
        if(frame.Child is not Grid layers||layers.Width!=size)SetSharedImage(frame,artwork,size);
        return true;
    }
    internal static Border Create(double size,bool rounded,string fallback,Brush ink)
    {
        var frame=new Border{Width=size,Height=size,CornerRadius=new(size*.24),BorderThickness=new(0),
            Background=Brushes.Transparent,Child=Icons.Create(fallback,size*.72,ink),
            SnapsToDevicePixels=false,UseLayoutRounding=true};
        RenderOptions.SetEdgeMode(frame,EdgeMode.Unspecified);
        return frame;
    }
    internal static Border Create(double size,string shape,string fallback,Brush ink)
    {
        var frame=Create(size,shape!="Original",fallback,ink);
        ApplyShape(frame,size,shape);
        return frame;
    }
    // Clip the frame so custom artwork, placeholders and both idle layers share the same mask.
    internal static void ApplyShape(Border frame,double size,string shape)
    {
        double radius=shape switch{"Circle"=>size/2,"Rounded"=>size*.24,_=>0};
        frame.CornerRadius=new(radius);
        var bounds=new Rect(0,0,size,size);
        frame.Clip=shape switch
        {
            "Original"=>null,
            "Circle"=>new EllipseGeometry(bounds),
            _=>new RectangleGeometry(bounds,radius,radius)
        };
    }
    internal static void SetImage(Border frame,BitmapSource source,double size,bool rounded,bool shared=false,bool tile=false,DockTileKind kind=DockTileKind.App)
    {
        // Library frames can switch from a page-specific mask to unified artwork.
        if(shared&&!Accessibility.HighContrast)frame.Clip=null;
        SetImage(frame,source,size,rounded?"Rounded":"Original",shared,tile:tile,kind:kind);
    }
    internal static void SetImage(Border frame,BitmapSource source,double size,string shape,bool shared=false,string tint="Colored",Color accent=default,bool tile=false,DockTileKind kind=DockTileKind.App)
    {
        idleLayers.Remove(frame);sharedArtwork.Remove(frame);grayTiles.Remove(frame);
        var artwork=PrepareArtwork(source);var art=artwork.Image;var display=Tint(Smooth(art),tint,accent);
        if((shared||tile)&&shape!="Original"&&!Accessibility.HighContrast)
        {
            var look=DockTileLook.For(art,artwork.Cover,kind);
            var state=new SharedArtwork(look,look.Logo is {} logo?Tint(Smooth(logo),tint,accent):display,shape,tint is "Accent" or "Muted");SetSharedImage(frame,state,size);
            if(shared)sharedArtwork.Add(frame,state);else grayTiles.Add(frame,()=>Tile(state,size,true));
            return;
        }
        double inner=size;
        var image=new Image{Source=display,Width=inner,Height=inner,Stretch=Stretch.Uniform,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false,
            SnapsToDevicePixels=false,UseLayoutRounding=true};
        // WPF's default linear scaling makes a 32/48px legacy application icon
        // look especially poor at the magnified dock size.
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
        frame.Background=shape!="Original"&&HasTransparentMargin(art)?Material():Brushes.Transparent;frame.BorderThickness=new(0);frame.Child=image;
    }
    private static void SetSharedImage(Border frame,SharedArtwork state,double size)
    {
        ApplyShape(frame,size,state.Shape);frame.Background=Brushes.Transparent;frame.BorderThickness=new(0);frame.Child=Tile(state,size,false);
    }
    private static Grid Tile(SharedArtwork state,double size,bool gray)
    {
        var source=state.Display;double scale=size*state.Look.Share/Math.Max(source.PixelWidth,source.PixelHeight);
        var image=new Image{Source=gray?Monochrome(source):source,Width=source.PixelWidth*scale,Height=source.PixelHeight*scale,Stretch=Stretch.Uniform,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false,
            SnapsToDevicePixels=false,UseLayoutRounding=true};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
        if(state.Look.Share>=1)image.Clip=new RectangleGeometry(new Rect(0,0,image.Width,image.Height),size*DockTileLook.Radius,size*DockTileLook.Radius);
        return DockTileLook.Build(size,DockTileLook.Fill(state.Look,gray||state.Muted),image,state.Shape=="Square"?0:null);
    }
    // The tile of an item whose own colours were not changed by hand; those keep the plain artwork.
    internal static bool Tiled(bool rounded,MayDockItemAppearance appearance)=>rounded&&!Accessibility.HighContrast&&appearance.Accent.Length==0&&appearance.Background.Length==0&&appearance.BackgroundOpacity==100;
    internal static void SetUtility(Border frame,string id,double size,bool tile)
    {
        idleLayers.Remove(frame);grayTiles.Remove(frame);
        if(!tile){frame.Child=DockUtilityArtwork.Create(id,size);return;}
        frame.Child=DockTileLook.Utility(id,size);grayTiles.Add(frame,()=>DockTileLook.Utility(id,size,gray:true));
    }
    // Draws the same tile without colour, for the idle dock.
    private static readonly ConditionalWeakTable<Border,Func<FrameworkElement>> grayTiles=new();
    private sealed class IdleLayer {internal required FrameworkElement Normal;internal required FrameworkElement Gray;internal bool Idle;}
    private static readonly ConditionalWeakTable<Border,IdleLayer> idleLayers=new();
    private static readonly ConditionalWeakTable<BitmapSource,BitmapSource> monochrome=new();
    internal static BitmapSource Monochrome(BitmapSource bitmap)
    {
        return monochrome.GetValue(bitmap,source=>{
            var converted=source.Format==PixelFormats.Pbgra32?source:new FormatConvertedBitmap(source,PixelFormats.Pbgra32,null,0);
            int width=converted.PixelWidth,height=converted.PixelHeight,stride=width*4;
            var pixels=new byte[stride*height];converted.CopyPixels(pixels,stride,0);
            for(int i=0;i<pixels.Length;i+=4){byte gray=(byte)Math.Round(.0722*pixels[i]+.7152*pixels[i+1]+.2126*pixels[i+2]);pixels[i]=pixels[i+1]=pixels[i+2]=gray;}
            var result=BitmapSource.Create(width,height,converted.DpiX,converted.DpiY,PixelFormats.Pbgra32,null,pixels,stride);result.Freeze();return result;
        });
    }
    private static readonly ConditionalWeakTable<BitmapSource,System.Collections.Generic.Dictionary<(string,Color),BitmapSource>> tinted=new();
    // "Accent" repaints an icon in the accent's shades, "Muted" takes most of its color away.
    internal static BitmapSource Tint(BitmapSource bitmap,string mode,Color accent)
    {
        if(mode is not ("Accent" or "Muted")||Accessibility.HighContrast)return bitmap;
        var made=tinted.GetOrCreateValue(bitmap);var key=(mode,mode=="Accent"?accent:default);
        if(made.TryGetValue(key,out var ready))return ready;
        var converted=bitmap.Format==PixelFormats.Pbgra32?bitmap:new FormatConvertedBitmap(bitmap,PixelFormats.Pbgra32,null,0);
        int width=converted.PixelWidth,height=converted.PixelHeight,stride=width*4;
        var pixels=new byte[stride*height];converted.CopyPixels(pixels,stride,0);
        for(int i=0;i<pixels.Length;i+=4)
        {
            int alpha=pixels[i+3];if(alpha==0)continue;
            double gray=.0722*pixels[i]+.7152*pixels[i+1]+.2126*pixels[i+2];
            for(int channel=0;channel<3;channel++)
            {
                double value;
                if(mode=="Muted")value=gray+(pixels[i+channel]-gray)*.18;
                else
                {
                    double paint=channel==0?accent.B:channel==1?accent.G:accent.R;
                    value=paint*(.42*alpha/255d+.72*gray/255d);
                }
                pixels[i+channel]=(byte)Math.Clamp((int)Math.Round(value),0,alpha);
            }
        }
        var result=BitmapSource.Create(width,height,converted.DpiX,converted.DpiY,PixelFormats.Pbgra32,null,pixels,stride);result.Freeze();
        // Only the latest accent is kept, so trying colours does not pile up bitmaps.
        if(mode=="Accent")foreach(var old in System.Linq.Enumerable.ToArray(made.Keys))if(old.Item1=="Accent")made.Remove(old);
        return made[key]=result;
    }
    // The dock's own accent when it has one, otherwise the shared accent (the dock's factory white would tint nothing).
    internal static Color TintAccent(Settings settings)=>ThemePalette.Follows(ThemeSurface.Dock,settings)?ThemePalette.SharedAccent(settings):ThemePalette.Accent(ThemeSurface.Dock,settings);
    internal static void SetIdle(Border frame,bool idle,int duration)
    {
        if(IsShared(frame))idle=false;
        if(!idleLayers.TryGetValue(frame,out var layer))
        {
            if(!idle||frame.Child is not FrameworkElement normal)return;
            FrameworkElement gray;
            if(grayTiles.TryGetValue(frame,out var create))gray=create();
            else if(normal is Image{Source:BitmapSource bitmap} image)
            {
                gray=new Image{Source=Monochrome(bitmap),Width=image.Width,Height=image.Height,Stretch=image.Stretch,IsHitTestVisible=false};
                RenderOptions.SetBitmapScalingMode(gray,BitmapScalingMode.HighQuality);
            }
            else return;
            frame.Child=null;gray.Opacity=0;
            var layers=new Grid{IsHitTestVisible=false};layers.Children.Add(normal);layers.Children.Add(gray);frame.Child=layers;
            // Opaque/transparent pixels keep their own alpha, rather than
            // drawing two independently translucent glyphs over each other.
            layer=new(){Normal=normal,Gray=gray};idleLayers.Add(frame,layer);
        }
        if(layer.Idle==idle)return;layer.Idle=idle;
        MayDockWindow.DockMotionItem.Animate(layer.Gray,UIElement.OpacityProperty,idle?1:0,duration);
        MayDockWindow.DockMotionItem.Animate(layer.Normal,UIElement.OpacityProperty,idle?0:1,duration);
    }
    private static bool HasTransparentMargin(BitmapSource source)
    {
        try
        {
            var image=source.Format==PixelFormats.Bgra32?source:new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
            int w=image.PixelWidth,h=image.PixelHeight;var bytes=new byte[w*h*4];image.CopyPixels(bytes,w*4,0);
            int transparent=0,total=0;
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)if(x==0||y==0||x==w-1||y==h-1){total++;if(bytes[(y*w+x)*4+3]<32)transparent++;}
            return transparent>total*.65;
        }
        catch{return false;}
    }
    internal static BitmapSource Prepare(BitmapSource source)
    {
        return PrepareArtwork(source).Image;
    }
    private static PreparedArtwork PrepareArtwork(BitmapSource source)=>!source.IsFrozen?Clean(source):
        prepared.GetValue(source,original=>new Lazy<PreparedArtwork>(()=>Clean(original))).Value;
    // The raw Shell/ICO payload is often only 16–48 pixels across, even when
    // the tile is 100px or enlarged on hover. Resample the premultiplied alpha
    // once at icon resolution, so WPF never enlarges that tiny hard-edged mask
    // independently on each animation frame.
    internal static BitmapSource Smooth(BitmapSource image)
    {
        if(Math.Max(image.PixelWidth,image.PixelHeight)>=256)return image;
        return image.IsFrozen?smoothed.GetValue(image,source=>new Lazy<BitmapSource>(()=>Resample(source))).Value:Resample(image);
    }
    private static BitmapSource Resample(BitmapSource image)
    {
        try
        {
            int wi=image.PixelWidth,hi=image.PixelHeight;if(wi<=0||hi<=0)return image;
            double factor=256d/Math.Max(wi,hi);int wo=Math.Max(1,(int)Math.Round(wi*factor)),ho=Math.Max(1,(int)Math.Round(hi*factor));
            var input=image.Format==PixelFormats.Pbgra32?image:new FormatConvertedBitmap(image,PixelFormats.Pbgra32,null,0);
            int stride=wi*4;var original=new byte[stride*hi];input.CopyPixels(original,stride,0);var output=new byte[wo*ho*4];
            // A separable cubic reconstruction retains contours better than
            // enlarging the already stair-stepped alpha mask with linear taps.
            // Both passes operate on premultiplied colour; constrain the final
            // cubic overshoot to alpha so transparent pixels cannot grow halos.
            var horizontal=new double[wo*hi*4];
            static double Weight(double value)
            {
                double x=Math.Abs(value);
                return x<=1?1.5*x*x*x-2.5*x*x+1:x<2?-.5*x*x*x+2.5*x*x-4*x+2:0;
            }
            for(int x=0;x<wo;x++)
            {
                double sx=(x+.5)*wi/wo-.5;int origin=(int)Math.Floor(sx);
                for(int tap=-1;tap<=2;tap++)
                {
                    int ix=Math.Clamp(origin+tap,0,wi-1);double weight=Weight(sx-origin-tap);
                    for(int y=0;y<hi;y++)for(int channel=0;channel<4;channel++)
                        horizontal[(y*wo+x)*4+channel]+=original[y*stride+ix*4+channel]*weight;
                }
            }
            for(int y=0;y<ho;y++)
            {
                double sy=(y+.5)*hi/ho-.5;int origin=(int)Math.Floor(sy);
                for(int x=0;x<wo;x++)
                {
                    int k=(y*wo+x)*4;
                    double Sample(int channel)
                    {
                        double value=0;for(int tap=-1;tap<=2;tap++)value+=horizontal[(Math.Clamp(origin+tap,0,hi-1)*wo+x)*4+channel]*Weight(sy-origin-tap);
                        return value;
                    }
                    byte alpha=(byte)Math.Clamp((int)Math.Round(Sample(3)),0,255);output[k+3]=alpha;
                    for(int channel=0;channel<3;channel++)output[k+channel]=(byte)Math.Clamp((int)Math.Round(Sample(channel)),0,alpha);
                }
            }
            var result=BitmapSource.Create(wo,ho,96,96,PixelFormats.Pbgra32,null,output,wo*4);result.Freeze();return result;
        }
        catch{return image;}
    }
    private static PreparedArtwork Clean(BitmapSource source)
    {
        try
        {
            int w=source.PixelWidth,h=source.PixelHeight;if(w<1||h<1||w>2048||h>2048)return new(source,1);
            var input=source.Format==PixelFormats.Bgra32?source:new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
            int stride=checked(w*4);var pixels=new byte[checked(stride*h)];input.CopyPixels(pixels,stride,0);
            Int32Rect Bounds()
            {
                int l=w,t=h,r=-1,b=-1;
                for(int y=0;y<h;y++)for(int x=0;x<w;x++)if(pixels[y*stride+x*4+3]>0)
                {l=Math.Min(l,x);t=Math.Min(t,y);r=Math.Max(r,x);b=Math.Max(b,y);}
                return r>=l&&b>=t?new Int32Rect(l,t,r-l+1,b-t+1):Int32Rect.Empty;
            }
            var bounds=Bounds();if(bounds.IsEmpty)return new(source,1);
            bool stripped=false;
            if(AppIconCache.IsShellFallback(source)&&TryIsolatedFrame(pixels,stride,bounds,out var interior))
            {
                // Only a verified Shell HBITMAP may receive this conservative
                // carrier correction. Package, HICON and custom art is authored.
                for(int y=bounds.Y;y<bounds.Y+bounds.Height;y++)for(int x=bounds.X;x<bounds.X+bounds.Width;x++)
                    if(x<interior.X||x>=interior.X+interior.Width||y<interior.Y||y>=interior.Y+interior.Height)Array.Clear(pixels,y*stride+x*4,4);
                bounds=Bounds();stripped=true;if(bounds.IsEmpty)return new(source,1);
            }
            // Classify the original before cropping or adding the antialias
            // gutter. A solid glyph on transparent padding is still a logo.
            // This uses the same pixels as cleanup, once per frozen source.
            double cover=Math.Max(bounds.Width,bounds.Height)/(double)Math.Max(w,h);
            // Keep even faint antialias pixels and a one-pixel transparent
            // gutter. Never guess that an authored white border is Shell chrome.
            int left=Math.Max(0,bounds.X-1),top=Math.Max(0,bounds.Y-1);
            int right=Math.Min(w,bounds.X+bounds.Width+1),bottom=Math.Min(h,bounds.Y+bounds.Height+1);
            bounds=new Int32Rect(left,top,right-left,bottom-top);
            BitmapSource result=source;
            if(stripped){result=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,stride);result.Freeze();}
            if(bounds.X!=0||bounds.Y!=0||bounds.Width!=w||bounds.Height!=h)
            {var crop=new CroppedBitmap(result,bounds);crop.Freeze();return new(crop,cover);}
            return new(result,cover);
        }
        catch{return new(source,1);}
    }
    private static bool TryIsolatedFrame(byte[] pixels,int stride,Int32Rect box,out Int32Rect inner)
    {
        inner=Int32Rect.Empty;int w=box.Width,h=box.Height;if(w<24||h<24||Math.Abs(w-h)>Math.Max(w,h)*.12)return false;
        bool White(int x,int y){int i=(box.Y+y)*stride+(box.X+x)*4;return pixels[i+3]>96&&Math.Min(pixels[i],Math.Min(pixels[i+1],pixels[i+2]))>202&&Math.Max(pixels[i],Math.Max(pixels[i+1],pixels[i+2]))-Math.Min(pixels[i],Math.Min(pixels[i+1],pixels[i+2]))<24;}
        int limit=Math.Clamp(Math.Min(w,h)/24,1,5);bool top=false,bottom=false,left=false,right=false;
        for(int n=0;n<limit;n++)
        {
            int a=0,b=0,c=0,d=0;for(int x=limit;x<w-limit;x++){if(White(x,n))a++;if(White(x,h-1-n))b++;}
            for(int y=limit;y<h-limit;y++){if(White(n,y))c++;if(White(w-1-n,y))d++;}
            top|=a>=(w-2*limit)*.88;bottom|=b>=(w-2*limit)*.88;left|=c>=(h-2*limit)*.88;right|=d>=(h-2*limit)*.88;
        }
        if(!(top&&bottom&&left&&right))return false;
        int inset=Math.Max(limit+2,Math.Min(w,h)/10),occupied=0,moat=0,center=0;
        for(int y=limit+1;y<h-limit-1;y++)for(int x=limit+1;x<w-limit-1;x++)
        {
            bool ring=x<inset||y<inset||x>=w-inset||y>=h-inset;
            bool alpha=pixels[(box.Y+y)*stride+(box.X+x)*4+3]>0;
            if(ring){moat++;if(alpha)occupied++;}else if(alpha)center++;
        }
        if(moat==0||occupied>moat*.07||center<8)return false;
        inner=new Int32Rect(box.X+inset,box.Y+inset,w-2*inset,h-2*inset);return true;
    }
    private static Brush Material()
    {
        if(Accessibility.HighContrast)return SystemColors.WindowBrush;
        // Neutral by default; per-app colors are entered explicitly in MayDock. 
        bool light=MayFinderAppearance.Light;double red=light?226:40,green=light?232:48,blue=light?238:56;
        var brush=new LinearGradientBrush(Color.FromArgb(26,(byte)red,(byte)green,(byte)blue),Color.FromArgb(12,(byte)red,(byte)green,(byte)blue),90);
        brush.Freeze();return MayFinderAppearance.EffectiveStyle=="Glass"?GlassTransparency.Apply(brush,preserveColor:true):brush;
    }
}

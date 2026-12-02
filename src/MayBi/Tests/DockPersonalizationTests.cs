using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class DockPersonalizationTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool condition,string reason){if(!condition)throw new Exception(reason);}
        static BitmapSource Artwork(bool isolatedFrame=true)
        {
            const int size=96;var data=new byte[size*size*4];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                bool inside=x>=34&&x<62&&y>=30&&y<66;
                bool frame=isolatedFrame&&x>=8&&x<=87&&y>=8&&y<=87&&(x==8||x==87||y==8||y==87);
                if(!inside&&!frame)continue;int k=(y*size+x)*4;data[k]=(byte)(frame?255:194);data[k+1]=(byte)(frame?255:95);data[k+2]=(byte)(frame?255:40);data[k+3]=255;
            }
            var result=BitmapSource.Create(size,size,96,96,PixelFormats.Bgra32,null,data,size*4);result.Freeze();return result;
        }
        test("Neutral and custom glass change only the shared paint without cumulative alpha",()=>
        {
            var settings=new Settings{MayFinderStyle="Glass",GlassPalette="Neutral",GlassOpacity=.65};
            var paint=new SolidColorBrush(Color.FromArgb(135,23,44,87));paint.Freeze();
            if(Accessibility.HighContrast||Motion.SimplifyEffects)return;
            var neutral=(SolidColorBrush)GlassTransparency.Apply(paint,settings);
            if(neutral.Color.R!=neutral.Color.G||neutral.Color.R!=neutral.Color.B||neutral.Color.A!=135)throw new Exception("Neutral tint or alpha failed.");
            settings.GlassPalette="Custom";settings.GlassTintColor="#A18250";settings.GlassTintStrength=1;
            var custom=(SolidColorBrush)GlassTransparency.Apply(neutral,settings);
            if(custom.Color.R<=custom.Color.B||custom.Color.A!=135)throw new Exception("Custom hue or alpha failed.");
            settings.GlassPalette="Original";
            if(!ReferenceEquals(paint,GlassTransparency.Apply(custom,settings)))throw new Exception("Original material could not be recovered.");
        });
        test("Dock idle monochrome preserves premultiplied alpha and caches its artwork",()=>
        {
            var bitmap=BitmapSource.Create(1,1,96,96,PixelFormats.Pbgra32,null,new byte[]{20,60,95,120},4);bitmap.Freeze();
            var gray=DockIconVisual.Monochrome(bitmap);var pixels=new byte[4];gray.CopyPixels(pixels,4,0);
            if(pixels[0]!=pixels[1]||pixels[1]!=pixels[2]||pixels[3]!=120||!ReferenceEquals(gray,DockIconVisual.Monochrome(bitmap)))throw new Exception("Gray artwork did not preserve alpha or cache.");
        });
        test("Dock executable captions cache metadata without reusing unrelated paths or retaining unbounded entries",()=>
        {
            var cache=new DockProductNameCache(2,TimeSpan.FromMilliseconds(500));int reads=0;
            string Read(string path){reads++;return path;}
            cache.Get("a.exe",100,Read);cache.Get("A.EXE",200,Read);
            Assert(reads==1,"Repeated foreground query reads executable version resources again.");
            cache.Get("b.exe",250,Read);cache.Get("c.exe",300,Read);cache.Get("a.exe",350,Read);
            Assert(reads==4,"Bounded cache did not evict the oldest entry.");
            cache.Get("a.exe",1000,Read);Assert(reads==5,"Changed metadata never expires.");
        });
        test("Dock hover interpolation is time based, continuous, non-overshooting and terminates",()=>
        {
            double a=1,b=1;
            for(int i=0;i<12;i++)a=DockMotionMath.Sample(a,1.65,DockMotionMath.Blend(1d/60,200),0);
            for(int i=0;i<24;i++)b=DockMotionMath.Sample(b,1.65,DockMotionMath.Blend(1d/120,200),0);
            Assert(Math.Abs(a-b)<.000001&&a>1&&a<1.65,"Magnification depends on refresh rate.");
            double previous=a;double reversed=DockMotionMath.Sample(previous,1,DockMotionMath.Blend(1d/120,200),.001);
            Assert(reversed<previous&&reversed>1,"Retargeting jumped to an endpoint.");
            for(int i=0;i<120;i++)reversed=DockMotionMath.Sample(reversed,1,DockMotionMath.Blend(1d/120,200),.001);
            Assert(reversed==1,"A settled animation would keep running.");
        });
        test("Dock drag grip keeps the exact grabbed position across page changes and rejects invalid external fractions",()=>
        {
            var data=new System.Windows.DataObject();
            var fallback=DockDragGhost.ReadDropGrip(data);
            Assert(fallback.X==.5&&fallback.Y==.5,"External file drop lost its default center.");
            data.SetData("MayBi.LocalDock.DragGrip","0.15|0.8");
            var grip=DockDragGhost.ReadDropGrip(data);Assert(Math.Abs(grip.X-.15)<.001&&Math.Abs(grip.Y-.8)<.001,"Internal drag lost its source anchor.");
            data.SetData("MayBi.LocalDock.DragGrip","NaN|1");
            Assert(DockDragGhost.ReadDropGrip(data)==new System.Windows.Point(.5,.5),"Nonfinite external grip accepted.");
        });
        test("Dock drag follows the exact current pointer without a lagging interpolation",()=>
        {
            var grip=new System.Windows.Point(.25,.75);var a=DockDragGeometry.Position(100,200,80,40,grip);var b=DockDragGeometry.Position(119,215,80,40,grip);
            Assert(a.X==80&&a.Y==170&&b.X-a.X==19&&b.Y-a.Y==15,"The drag image failed to follow the latest pointer at its original offset.");
        });
        test("Dock drag resamples only for a size change and retains premultiplied antialiased alpha",()=>
        {
            byte[] original=[0,0,0,0,50,100,150,200];var unchanged=DockDragGeometry.ResizePremultiplied(original,2,1,2,1);var scaled=DockDragGeometry.ResizePremultiplied(original,2,1,1,1);
            Assert(ReferenceEquals(original,unchanged)&&scaled.SequenceEqual(new byte[]{25,50,75,100}),"Resize altered alpha or allocated unchanged pixels.");
        });
        test("Dock drag resolves mixed DPI monitors and negative coordinates without scanning an unchanged monitor",()=>
        {
            DockDragScreen[] screens=[new(new System.Drawing.Rectangle(-1000,-300,1000,800),1.25,120),new(new System.Drawing.Rectangle(0,0,1920,1080),1,180)];
            Assert(DockDragGeometry.ScreenAt(screens,1,new(){X=50,Y=40})==1&&DockDragGeometry.ScreenAt(screens,1,new(){X=-100,Y=-30})==0&&DockDragGeometry.ScreenAt(screens,0,new(){X=600,Y=60})==1,"Monitor selection lost physical pointer coordinates.");
        });
        test("Dock drag uses active display refresh without relying on the idle island frame cap",()=>
        {
            Assert(DockDragGeometry.FrameRate("Auto",165,false,10)==165&&DockDragGeometry.FrameRate("Maksimal",240,true,90)==240,"Active drag remained capped by the idle island.");
            Assert(DockDragGeometry.FrameRate("Hemat",165,false,10)==60&&DockDragGeometry.FrameRate("Auto",165,true,10)==60&&DockDragGeometry.FrameRate("Auto",0,false,0)==60,"Drag did not preserve the economy or unknown-display fallback.");
        });
        test("Dock artwork trims transparent padding and removes an isolated white shell outline",()=>
        {
            var art=AppIconCache.MarkShellFallback(Artwork());var clean=DockIconVisual.Prepare(art);var ordinary=DockIconVisual.Prepare(Artwork(false));
            Assert(clean.PixelWidth==30&&clean.PixelHeight==38&&ordinary.PixelWidth==30&&ordinary.PixelHeight==38,"Icon content remains shrunken by the original frame or padding, or lost its antialias gutter.");
            Assert(ReferenceEquals(clean,DockIconVisual.Prepare(art))&&clean.IsFrozen,"Repeated artwork updates decoded the same icon again.");
            var authored=DockIconVisual.Prepare(Artwork());Assert(authored.PixelWidth==82&&authored.PixelHeight==82,"An authored white frame was mistaken for Shell carrier chrome.");
            var opaque=new byte[32*32*4];for(int i=0;i<opaque.Length;i+=4){opaque[i]=30;opaque[i+1]=70;opaque[i+2]=230;opaque[i+3]=255;}
            var photo=BitmapSource.Create(32,32,96,96,PixelFormats.Bgra32,null,opaque,128);photo.Freeze();Assert(ReferenceEquals(photo,DockIconVisual.Prepare(photo)),"Opaque authored artwork was cropped.");
        });
        test("Low-resolution artwork receives a cached smoothed alpha edge before magnification",()=>
        {
            var image=BitmapSource.Create(2,2,96,96,PixelFormats.Bgra32,null,new byte[]{0,0,0,0,90,140,200,255,90,140,200,255,0,0,0,0},8);image.Freeze();
            var scaled=DockIconVisual.Smooth(image);var bytes=new byte[scaled.PixelWidth*scaled.PixelHeight*4];scaled.CopyPixels(bytes,scaled.PixelWidth*4,0);
            Assert(scaled.PixelWidth==256&&scaled.PixelHeight==256&&Enumerable.Range(0,bytes.Length/4).Any(i=>bytes[4*i+3] is >20 and <235)&&ReferenceEquals(scaled,DockIconVisual.Smooth(image)),"Bitmap mask was enlarged without smoothing or caching.");
        });
        test("Custom dock names and images remain associated with an unpinned application and utility",()=>
        {
            var app="target:"+@"C:\Fixture\Reader.exe";var icon=@"C:\Fixture\custom.png";
            var s=new Settings{MayDockPins=[],MayDockCustomNames=new(){[app]="My reader",["utility:start"]="Home",["bad"]="Bad"},MayDockCustomIcons=new(){[app]=icon,["utility:start"]=icon,["invalid"]=icon},MayDockItemOrder=[app,"utility:start",app,"invalid"],MayDockHiddenUtilities=["utility:library","invalid"]};
            s.Normalize();var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;restored.Normalize();
            Assert(DockPersonalization.Name(restored,app,"Reader")=="My reader"&&DockPersonalization.Icon(restored,app)==icon,"Unpinned app lost presentation metadata.");
            Assert(restored.MayDockCustomNames.Count==2&&restored.MayDockCustomIcons.Count==2&&restored.MayDockItemOrder.Count==2&&restored.MayDockHiddenUtilities.SequenceEqual(new[]{"utility:library"}),"Invalid metadata, order or utility state normalization failed.");
        });
        test("Chosen custom artwork is stored once in MayBi's profile as a bounded PNG",()=>
        {
            var profile=Path.Combine(Path.GetTempPath(),"MayBi-icon-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(profile);
            try{var art=Artwork(false);var first=DockPersonalization.SaveIcon(profile,art);var second=DockPersonalization.SaveIcon(profile,art);Assert(first==second&&File.Exists(first)&&Directory.GetFiles(Path.GetDirectoryName(first)!).Length==1,"Repeated selection duplicated the stored icon.");Assert(DockFiles.Icon(first).GetAwaiter().GetResult()!=null,"Stored icon cannot be decoded.");}
            finally{var icons=Path.Combine(profile,"DockIcons");if(Directory.Exists(icons)){foreach(var file in Directory.GetFiles(icons))File.Delete(file);Directory.Delete(icons);}Directory.Delete(profile);}
        });
        test("All library groups obvious sibling launcher variants, retains search matches, and leaves other products separate",()=>
        {
            Shortcut App(string name,string folder)=>new(){Name=name,Target=$@"C:\Fixture\{folder}\{name}.lnk"};
            var primary=App("Editor","Suite");var variant=App("Editor (64-bit AVX2)","Suite");var help=App("Editor help","Suite");var unrelated=App("Editor (64-bit)","Other");var separate=App("Viewer","Suite");
            var s=new Settings{MayDockLibraryCatalog=[primary,variant,help,unrelated,separate],MayDockLibraryPersonalInitialized=true};s.Normalize();
            var groups=MayDockLibraryCatalog.GroupApps(s.MayDockLibraryCatalog);Assert(groups.Count==3&&groups.First(g=>g.Main.Name=="Editor").Alternatives.Count==2,"Sibling aliases were not folded or unrelated apps were merged.");
            Assert(MayDockLibraryPolicy.Pages(s,20,"AVX2",true).Single().Single().Name=="Editor","Search lost matches from alternate launchers.");
        });
        test("Global glass opacity is bounded, neutral preserves the current paint, and repeated adjustment is reversible",()=>
        {
            var s=new Settings{MayFinderStyle="Glass",GlassPalette="Original",GlassOpacity=double.NaN};s.Normalize();Assert(s.GlassOpacity==.65,"Nonfinite opacity survived normalization.");
            var paint=new SolidColorBrush(Color.FromArgb(156,12,24,32));paint.Freeze();
            Assert(ReferenceEquals(paint,GlassTransparency.Apply(paint,s)),"Default glass opacity changed the established material.");
            s.GlassOpacity=-1;s.Normalize();Assert(s.GlassOpacity==.2,"Minimum opacity clamp failed.");var low=GlassTransparency.Apply(paint,s);
            if(!Accessibility.HighContrast&&!Motion.SimplifyEffects){Assert(low is SolidColorBrush l&&l.Color.A<80&&ReferenceEquals(low,GlassTransparency.Apply(low,s)),"Glass material did not become transparent or repeated adjustment compounded.");s.GlassOpacity=1;var high=GlassTransparency.Apply(low,s);Assert(high is SolidColorBrush h&&h.Color.A==255,"Maximum material was not opaque.");s.GlassOpacity=.65;Assert(ReferenceEquals(paint,GlassTransparency.Apply(high,s)),"Changing glass back did not recover the original paint.");}
            s.MayFinderStyle="Dark";s.GlassOpacity=.2;Assert(ReferenceEquals(paint,GlassTransparency.Apply(paint,s)),"Solid theme incorrectly became transparent.");
        });
    }
}

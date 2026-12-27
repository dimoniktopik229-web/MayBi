using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class DockQualityTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string reason){if(!ok)throw new Exception(reason);}
        test("Dock forced termination rejects shell, Windows, own process and missing executable identities",()=>
        {
            Assert(!DockProcessTermination.Allowed(0,@"C:\Apps\Editor.exe",@"C:\Windows")&&!DockProcessTermination.Allowed((uint)Environment.ProcessId,@"C:\Apps\Editor.exe",@"C:\Windows"),"System or own PID accepted.");
            Assert(!DockProcessTermination.Allowed(1234,@"C:\Windows\System32\Taskmgr.exe",@"C:\Windows")&&!DockProcessTermination.Allowed(1234,@"C:\Apps\explorer.exe",@"C:\Windows")&&!DockProcessTermination.Allowed(1234,@"C:\Apps\MayBi.exe",@"C:\Windows"),"Protected application accepted.");
            Assert(!DockProcessTermination.Allowed(1234,"",@"C:\Windows")&&!DockProcessTermination.Allowed(1234,@"C:\Windows\..\Windows\System32\cmd.exe",@"C:\Windows"),"Missing or normalized Windows path accepted.");
            Assert(DockProcessTermination.Allowed(1234,@"C:\Apps\Editor.exe",@"C:\Windows")&&DockProcessTermination.Allowed(1234,@"C:\WindowsAppsUser\Editor.exe",@"C:\Windows"),"Normal application or similarly prefixed folder rejected.");
            var stale=new DockWindow(IntPtr.Zero,1234,@"C:\Apps\Editor.exe","Editor","Fixture","fixture",false,ProcessCreated:1);
            try{DockProcessTermination.End(stale);throw new Exception("A missing HWND reached termination.");}catch(InvalidOperationException){}
        });
        test("Dock separator projects pinned apps and utilities left while preserving the user's complete order",()=>
        {
            string[] saved=["running:b","utility:library","pinned:a","running:c","utility:recycle"];
            string[] running=["running:b","running:c"];
            var split=DockGroupingLayout.Arrange(saved,running,true);
            Assert(split.SequenceEqual(new[]{"utility:library","pinned:a","utility:recycle","running:b","running:c"}),"Running group or within-group order is wrong.");
            Assert(DockGroupingLayout.SeparatorIndex(split,running,true)==3&&DockGroupingLayout.Arrange(saved,running,false).SequenceEqual(saved),"Disabling separation did not recover the free order.");
            Assert(DockGroupingLayout.SeparatorIndex(["running:b"],running,true)==-1&&DockGroupingLayout.SeparatorIndex(["pinned:a"],running,true)==-1,"An empty group left an orphan separator.");
            Assert(DockGroupingLayout.DropPinsRunning(split,running,true,"running:b",2)&&!DockGroupingLayout.DropPinsRunning(split,running,true,"running:b",5)&&!DockGroupingLayout.DropPinsRunning(split,running,false,"running:b",2),"A running app should become pinned only when dropped into the explicit pinned group.");
        });
        test("Desktop shortcuts dropped over an app remain pinning targets rather than document-open arguments",()=>
        {
            Assert(DockExternalDragPolicy.LauncherDrop([@"C:\Fixture\browser.lnk",@"C:\Fixture\game.EXE"])&&DockExternalDragPolicy.LauncherDrop([@"C:\Fixture\App.url"]),"Desktop launcher type lost pinning behavior.");
            Assert(!DockExternalDragPolicy.LauncherDrop([@"C:\Fixture\note.txt"])&&!DockExternalDragPolicy.LauncherDrop([@"C:\Fixture\App.lnk",@"C:\Fixture\photo.png"]),"A document would be mistaken for a shortcut.");
        });
        test("Multiple personal tiles align together without moving other icons or page widgets",()=>
        {
            (string Id,Rect Bounds)[] selected=[("a",new(20,30,50,60)),("b",new(90,120,50,60))];Rect[] obstacles=[new(4,4,50,60)];
            Assert(LibraryBatchAlignment.TryArrange(selected,obstacles,350,220,true,out var layout)&&layout.Count==2&&layout["a"].Y==layout["b"].Y&&!layout.Values.Any(r=>obstacles.Any(o=>MayDockLibraryCustomization.Overlap(r,o))),"Batch alignment overlapped a reserved item or ignored its row.");
            Assert(!LibraryBatchAlignment.TryArrange(selected,[new(0,0,350,220)],350,220,false,out var unavailable)&&unavailable.Count==0,"No-space batch alignment mutated a partial result.");
        });
        test("Dock masks survive image loading and idle rendering",()=>
        {
            const int n=32;var bytes=new byte[n*n*4];for(int i=0;i<bytes.Length;i+=4){bytes[i]=40;bytes[i+1]=95;bytes[i+2]=175;bytes[i+3]=255;}
            var source=BitmapSource.Create(n,n,96,96,PixelFormats.Bgra32,null,bytes,n*4);source.Freeze();
            foreach(string shape in new[]{"Rounded","Circle","Square","Original"})
            {
                var frame=DockIconVisual.Create(48,shape,"folder",Brushes.White);
                DockIconVisual.SetImage(frame,source,48,shape);
                Assert(frame.BorderThickness==new Thickness(0)&&ReferenceEquals(frame.Background,Brushes.Transparent),"Opaque artwork received an imposed border or background.");
                Assert(frame.Child is Image {Clip:null,Width:48,Height:48},"Dock artwork was cropped or shrunk inside its frame.");
                DockIconVisual.SetIdle(frame,true,0);
                Assert(shape switch
                {
                    "Circle"=>frame.Clip is EllipseGeometry {RadiusX:24,RadiusY:24},
                    "Square"=>frame.Clip is RectangleGeometry {RadiusX:0,RadiusY:0},
                    "Rounded"=>frame.Clip is RectangleGeometry {RadiusX:>0},
                    _=>frame.Clip==null
                },"Unexpected dock mask for "+shape);
            }
        });
        test("Shared app artwork rounds opaque squares, pads transparent art and retains its original color at both sizes",()=>
        {
            var square=AppArt(32,32,0);
            var transparent=AppArt(32,20,3);
            var dock=DockIconVisual.Create(48,true,"nav-launch",Brushes.White);
            var library=DockIconVisual.Create(80,true,"nav-launch",Brushes.White);
            DockIconVisual.SetImage(dock,square,48,true,shared:true);
            if(Accessibility.HighContrast)
            {
                Assert(!DockIconVisual.IsShared(dock),"Shared artwork displaced the high contrast icon path.");
                return;
            }
            var squareImage=ImageIn(dock.Child);
            Assert(DockIconVisual.IsShared(dock)&&squareImage.Clip is RectangleGeometry corners&&corners.RadiusX>0,
                "The full-color square has no rounded corner mask.");
            DockIconVisual.SetImage(dock,transparent,48,true,shared:true);
            DockIconVisual.SetImage(library,transparent,80,true,shared:true);
            var small=ImageIn(dock.Child);var large=ImageIn(library.Child);
            Assert(Math.Abs(small.Width/48-large.Width/80)<.001&&small.Width<48&&small.Clip==null&&large.Clip==null,
                "Shared icon padding differs between Dock and Library or crops transparent artwork.");
            Assert(ReferenceEquals(small.Source,large.Source),"Preparing the same original produced two separate rasters.");
            DockIconVisual.SetIdle(dock,true,0);
            Assert(ReferenceEquals(small,ImageIn(dock.Child)),"Idle reshaped or desaturated the shared artwork.");
            var display=(BitmapSource)small.Source;
            var pixel=new byte[4];
            display.CopyPixels(new Int32Rect(display.PixelWidth/2,display.PixelHeight/2,1,1),pixel,4,0);
            Assert(pixel.SequenceEqual(new byte[]{34,101,219,255}),"Shared mode changed an authored color.");

            static Image ImageIn(UIElement? visual)
            {
                if(visual is Image image)return image;
                if(visual is Panel panel&&panel.Children.OfType<Image>().SingleOrDefault() is {} child)return child;
                throw new Exception("The shared artwork image is missing.");
            }
            static BitmapSource AppArt(int width,int height,int margin)
            {
                var pixels=new byte[width*height*4];
                for(int y=margin;y<height-margin;y++)for(int x=margin;x<width-margin;x++)
                {
                    int offset=(y*width+x)*4;
                    pixels[offset]=34;pixels[offset+1]=101;pixels[offset+2]=219;pixels[offset+3]=255;
                }
                var result=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,pixels,width*4);
                result.Freeze();
                return result;
            }
        });
        test("Library Original style keeps a manual accent after image replacement",()=>
        {
            const string id="app:library-accent-fixture";
            var settings=new Settings{MayDockLibraryIconShape="Original"};
            settings.MayDockItemAppearances[id]=new(Accent:"#F18063");
            var artwork=DockIconVisual.Create(64,true,"nav-launch",Brushes.White);
            var source=BitmapSource.Create(1,1,96,96,PixelFormats.Bgra32,null,new byte[]{34,101,219,255},4);
            source.Freeze();DockIconVisual.SetImage(artwork,source,64,true);
            MayDockLibraryWindow.ApplySettingsTileArtwork(artwork,id,settings,null);
            Assert(artwork.Background is SolidColorBrush accent&&accent.Color.A>0&&accent.Color.R>accent.Color.B,
                "Original shape discarded the explicitly selected accent.");
        });
        test("Dock utility artwork uses transparent built-in images and keeps scalable fallbacks",()=>
        {
            foreach(string id in DockLayoutPolicy.UtilityIds)
            {
                var image=(Image)DockUtilityArtwork.Create(id,76);
                bool hasArtwork=id is "utility:library" or "utility:recycle" or "utility:settings";
                Assert(image.Clip==null&&image.Source.IsFrozen&&!image.IsHitTestVisible,"Utility artwork changes the control's shape or input behavior.");
                if(!hasArtwork||Accessibility.HighContrast)
                    Assert(image.Source is DrawingImage,"The scalable utility fallback is missing.");
                else
                    CheckImage(image.Source);
            }
            CheckImage(PreviewArtwork.DockIcon("utility:recycle",full:true));
            Assert(!ReferenceEquals(PreviewArtwork.DockIcon("utility:recycle"),PreviewArtwork.DockIcon("utility:recycle",full:true)),"Recycle bin states share the same illustration.");
            static void CheckImage(ImageSource? source)
            {
                Assert(source is BitmapSource {PixelWidth:128,PixelHeight:128},"A generated icon has excessive or mismatched dimensions.");
                var rgba=new FormatConvertedBitmap((BitmapSource)source!,PixelFormats.Bgra32,null,0);
                byte[] pixel=new byte[4];
                rgba.CopyPixels(new Int32Rect(0,0,1,1),pixel,4,0);
                Assert(pixel[3]==0,"A utility asset paints an opaque tile behind the artwork.");
            }
        });
        test("Dock application name prefers an exact executable caption to reused package product metadata",()=>
        {
            Assert(DockWindowCatalog.DisplayName(@"C:\Fixture\Suite\ChatGPT.exe","Codex","ChatGPT")=="ChatGPT","Shared product metadata replaced the actual app name.");
            Assert(DockWindowCatalog.DisplayName(@"C:\Fixture\Suite\ChatGPT.exe","Codex","A conversation about ChatGPT")=="Codex","An ordinary window caption renamed the application.");
            Assert(DockWindowCatalog.DisplayName(@"C:\Fixture\Reader.exe","Reader Pro","Document.pdf — Reader")=="Reader Pro","Document content replaced the product name.");
        });
        test("Dock resampling interpolates premultiplied pixels without dark or colored transparent fringes",()=>
        {
            var source=BitmapSource.Create(2,1,96,96,PixelFormats.Bgra32,null,new byte[]{255,255,255,0,0,120,240,255},8);source.Freeze();
            var image=DockIconVisual.Smooth(source);var bytes=new byte[image.PixelWidth*image.PixelHeight*4];image.CopyPixels(bytes,image.PixelWidth*4,0);
            for(int i=0;i<bytes.Length;i+=4)Assert(bytes[i]<=bytes[i+3]&&bytes[i+1]<=bytes[i+3]&&bytes[i+2]<=bytes[i+3],"Resampling violated premultiplied alpha at an edge.");
            Assert(Enumerable.Range(0,bytes.Length/4).Any(i=>bytes[i*4+3] is >0 and <255),"Resampling left a hard alpha edge.");
        });
        test("Dock artwork keeps faint antialias pixels and avoids resampling real high resolution art",()=>
        {
            const int n=256;var bytes=new byte[n*n*4];
            bytes[(120*n+120)*4+3]=4;bytes[(121*n+121)*4+3]=255;
            var source=BitmapSource.Create(n,n,96,96,PixelFormats.Bgra32,null,bytes,n*4);source.Freeze();
            Assert(ReferenceEquals(source,DockIconVisual.Smooth(source)),"High resolution original artwork was resampled.");
            var prepared=DockIconVisual.Prepare(source);var data=new byte[prepared.PixelWidth*prepared.PixelHeight*4];prepared.CopyPixels(data,prepared.PixelWidth*4,0);
            Assert(Enumerable.Range(0,data.Length/4).Any(i=>data[i*4+3]==4),"A faint authored contour was discarded.");
        });
        test("Package icons select the exact manifest application and a large unplated asset without remote or traversal reads",()=>
        {
            string root=Path.Combine(Path.GetTempPath(),"MayBi-package-art-"+Guid.NewGuid().ToString("N"));string assets=Path.Combine(root,"Images");Directory.CreateDirectory(assets);
            try
            {
                File.WriteAllText(Path.Combine(root,"AppxManifest.xml"),"<Package xmlns='http://schemas.microsoft.com/appx/manifest/foundation/windows10' xmlns:uap='http://schemas.microsoft.com/appx/manifest/uap/windows10'><Applications><Application Id='Other'><uap:VisualElements Square44x44Logo='Images/Missing.png'/></Application><Application Id='App' Executable='App.exe'><uap:VisualElements Square44x44Logo='Images/AppList.png'/></Application></Applications></Package>");
                foreach(var asset in new[]{("AppList.targetsize-32.png",32), ("AppList.scale-200.png",88), ("AppList.targetsize-256.png",256), ("AppList.targetsize-256_altform-unplated.png",256), ("AppList.targetsize-256_altform-lightunplated.png",256)})
                {
                    var data=new byte[asset.Item2*asset.Item2*4];data[(asset.Item2/2*asset.Item2+asset.Item2/2)*4+3]=255;
                    var image=BitmapSource.Create(asset.Item2,asset.Item2,96,96,PixelFormats.Bgra32,null,data,asset.Item2*4);
                    using var output=File.Create(Path.Combine(assets,asset.Item1));var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));png.Save(output);
                }
                var candidates=PackageAppIcon.Candidates(root,"Images/AppList.png",256).ToArray();
                Assert(Path.GetFileName(candidates[0])=="AppList.targetsize-256_altform-unplated.png","Low resolution or theme-specific art replaced the real 256px unplated logo.");
                var actual=PackageAppIcon.ReadInstalled(root,"App",256);
                Assert(actual is{PixelWidth:256,PixelHeight:256}&&actual.IsFrozen&&!AppIconCache.IsShellFallback(actual),"Exact packaged application artwork was not decoded intact.");
                Assert(PackageAppIcon.ReadInstalled(root,"Unknown",256)==null,"A different manifest application supplied the artwork.");
                Assert(PackageAppIcon.ReadInstalled(root,"App",256,Path.Combine(root,"Other.exe"))==null&&PackageAppIcon.ReadInstalled(root,"App",256,Path.Combine(root,"App.exe"))!=null,"A running sibling executable reused unrelated package artwork.");
                foreach(string invalid in new[]{"../outside.png",@"Images\..\outside.png","https://example.invalid/art.png",@"C:\outside.png",@"\\server\art.png","ms-resource:AppList"})
                    Assert(PackageAppIcon.ContainedPath(root,invalid)==null,"Package logo escaped its local install directory.");
            }
            finally{foreach(string file in Directory.GetFiles(assets))File.Delete(file);Directory.Delete(assets);File.Delete(Path.Combine(root,"AppxManifest.xml"));Directory.Delete(root);}
        });
        test("Drag artwork keeps its grab offset without a start jump and across different display scales",()=>
        {
            var grip=DockDragGeometry.Grip(119,226,100,200,80,100);
            var start=DockDragGeometry.Position(119,226,80,100,grip);
            Assert(start.X==100&&start.Y==200,"Drag start recentered the art under the pointer.");
            var moved=DockDragGeometry.Position(-301,91,160,200,grip);
            Assert(moved.X==-339&&moved.Y==39,"Monitor scale changed the point being held or broke negative desktop coordinates.");
        });
        test("Application icon extraction preserves a synthetic 256px ICO resource and its transparent mask",()=>
        {
            const int size=256;var pixels=new byte[size*size*4];
            for(int y=48;y<208;y++)for(int x=64;x<192;x++){int k=(y*size+x)*4;pixels[k]=40;pixels[k+1]=150;pixels[k+2]=220;pixels[k+3]=255;}
            var bitmap=BitmapSource.Create(size,size,96,96,PixelFormats.Bgra32,null,pixels,size*4);bitmap.Freeze();
            using var png=new MemoryStream();var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));encoder.Save(png);var data=png.ToArray();
            string file=Path.Combine(Path.GetTempPath(),"MayBi-dock-icon-"+Guid.NewGuid().ToString("N")+".ico");
            try
            {
                using(var output=new BinaryWriter(File.Create(file)))
                {
                    output.Write((ushort)0);output.Write((ushort)1);output.Write((ushort)1);
                    output.Write((byte)0);output.Write((byte)0);output.Write((byte)0);output.Write((byte)0);output.Write((ushort)1);output.Write((ushort)32);output.Write(data.Length);output.Write(22);output.Write(data);
                }
                var icon=AppIconCache.GetAsync(new Shortcut{Name="Synthetic icon",Target=file},256).GetAwaiter().GetResult();
                Assert(icon!=null&&icon.PixelWidth==256&&icon.PixelHeight==256,"Native icon resource lost its requested resolution.");
                var bgra=new FormatConvertedBitmap(icon!,PixelFormats.Bgra32,null,0);var alpha=new byte[size*size*4];bgra.CopyPixels(alpha,size*4,0);
                Assert(alpha[3]==0&&alpha[(128*size+128)*4+3]==255,"Native icon extraction added an opaque carrier surface.");
            }
            finally{if(File.Exists(file))File.Delete(file);}
        });
    }
}

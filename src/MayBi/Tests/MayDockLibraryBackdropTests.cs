using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class MayDockLibraryBackdropTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Require(bool value){if(!value)throw new InvalidOperationException("Library wallpaper composition invariant failed.");}
        test("Library wallpaper loading coalesces queued decodes and suppresses stale completion",()=>Task.Run(async()=>
        {
            var first=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            var started=new List<int>();var applied=new List<int>();
            using var work=new LatestWallpaperWork<int,int>(value=>
            {
                started.Add(value);return value==1?first.Task:Task.FromResult(value);
            },(_,value)=>applied.Add(value));
            work.Submit(1);work.Submit(2);work.Submit(3);
            Require(started.Count==1&&started[0]==1);
            first.SetResult(1);await work.WhenIdle;
            Require(started.Count==2&&started[1]==3&&applied.Count==1&&applied[0]==3);
        }).GetAwaiter().GetResult());
        test("Closing a Library cancels pending wallpaper work without applying or launching it",()=>Task.Run(async()=>
        {
            var first=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            int started=0,applied=0;
            var work=new LatestWallpaperWork<int,int>(value=>{started++;return first.Task;},(_,_)=>applied++);
            work.Submit(1);work.Submit(2);work.Dispose();first.SetResult(1);await work.WhenIdle;
            Require(started==1&&applied==0);
            work.Submit(3);Require(started==1);
        }).GetAwaiter().GetResult());
        test("Library wallpaper respects Fill Fit Center Stretch and per-monitor Span",()=>
        {
            var monitor=new Rect(1920,0,1920,1080);var desktop=new Rect(0,0,3840,1080);var wide=new Size(3840,1080);
            Require(MayDockLibraryWallpaper.ImageBounds("Fit",wide,monitor,desktop)==new Rect(0,270,1920,540));
            Require(MayDockLibraryWallpaper.ImageBounds("Fill",wide,monitor,desktop)==new Rect(-960,0,3840,1080));
            Require(MayDockLibraryWallpaper.ImageBounds("Center",new(400,200),monitor,desktop)==new Rect(760,440,400,200));
            Require(MayDockLibraryWallpaper.ImageBounds("Stretch",wide,monitor,desktop)==new Rect(0,0,1920,1080));
            Require(MayDockLibraryWallpaper.ImageBounds("Span",wide,monitor,desktop)==new Rect(-1920,0,3840,1080));
            Require(MayDockLibraryWallpaper.ImageBounds("Span",wide,new(-1920,0,1920,1080),new(-1920,0,3840,1080))==new Rect(0,0,3840,1080));
        });
        test("Several panels may ask Windows for the wallpaper at the same moment",()=>
        {
            // Windows gives every caller the same object; one that let it go for good took it away from the others.
            var screen=System.Windows.Forms.Screen.PrimaryScreen;if(screen==null)return;
            Parallel.For(0,1200,new ParallelOptions{MaxDegreeOfParallelism=8},_=>MayDockLibraryWallpaper.Read(screen));
        });
        test("Library wallpaper composes an image directly without desktop windows or icons",()=>
        {
            // Pure in-memory source: nothing is read from the user's desktop.
            var image=new DrawingImage(new GeometryDrawing(Brushes.CornflowerBlue,null,new RectangleGeometry(new Rect(0,0,40,20))));
            var source=new LibraryWallpaperSource("","Stretch",Colors.Black,new(0,0,80,40),new(0,0,80,40),"Fixture");
            var visual=new LibraryWallpaperImage(source,image,new(40,20));
            visual.Measure(new(80,40));visual.Arrange(new Rect(0,0,80,40));
            var bitmap=new RenderTargetBitmap(80,40,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);
            var pixels=new byte[80*40*4];bitmap.CopyPixels(pixels,80*4,0);
            Require(!visual.IsHitTestVisible&&pixels[3]==255&&pixels[^1]==255&&pixels[0]==Colors.CornflowerBlue.B);
            Require(!MayDockLibraryWallpaper.LocalFile("")&&!MayDockLibraryWallpaper.LocalFile(@"\\server\wallpaper.png"));
        });
    }
}

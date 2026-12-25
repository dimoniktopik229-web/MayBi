using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class DockCardsTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string reason){if(!ok)throw new Exception(reason);}
        test("Dock lines divide the MayBi buttons from the apps only where both exist",()=>
        {
            Assert(DockGroupingLayout.UtilityEdges(["utility:start","utility:library","pinned:a","pinned:b","utility:recycle","utility:settings"])==(2,4),"Lines are not at the edges of the apps.");
            Assert(DockGroupingLayout.UtilityEdges(["pinned:a","pinned:b"])==(-1,-1),"A dock without utilities has a line.");
            Assert(DockGroupingLayout.UtilityEdges(["utility:start","utility:recycle"])==(-1,-1)&&DockGroupingLayout.UtilityEdges([])==(-1,-1),"A dock without apps has a line.");
            Assert(DockGroupingLayout.UtilityEdges(["pinned:a","utility:recycle"])==(-1,1),"A single trailing group is wrong.");
        });
        test("Dragged dock icon takes the place under the pointer and its neighbours step aside by its length",()=>
        {
            var slots=Enumerable.Range(0,5).Select(i=>(Center:25d+i*50,Length:50d)).ToArray();
            Assert(DockDragReflow.Slot(slots,3,160)==3,"The icon left its own place.");
            Assert(DockDragReflow.Slot(slots,3,149)==2&&DockDragReflow.Slot(slots,3,10)==0,"Moving left gives a wrong slot.");
            Assert(DockDragReflow.Slot(slots,1,101)==3&&DockDragReflow.Slot(slots,1,900)==5,"Moving right gives a wrong slot.");
            var items=slots.Select(x=>(x.Length,true)).ToArray();
            Assert(DockDragReflow.Offsets(items,3,1,55).SequenceEqual([0,50,50,0,0]),"Neighbours on the left did not make room.");
            Assert(DockDragReflow.Offsets(items,1,4,55).SequenceEqual([0,0,-50,-50,0]),"Neighbours on the right did not close the gap.");
            Assert(DockDragReflow.Offsets(items,1,1,55).All(x=>x==0)&&DockDragReflow.Offsets(items,1,2,55).All(x=>x==0),"The own place moves the row.");
            Assert(DockDragReflow.Offsets(items,-1,2,40).SequenceEqual([-20,-20,20,20,20]),"A new item gets no gap.");
        });
        test("Dividers travel with the icons when a dock icon is dragged across them",()=>
        {
            // start | a b c | bin
            var items=new (double,bool)[]{(50,true),(10,false),(50,true),(50,true),(50,true),(10,false),(50,true)};
            Assert(DockDragReflow.Offsets(items,4,1,55).SequenceEqual([0,0,50,50,0,0,0]),"The first line moved with the apps.");
            Assert(DockDragReflow.Offsets(items,2,4,55).SequenceEqual([0,0,0,-50,-50,0,0]),"The last line moved with the apps.");
        });
        test("Launch hop starts and ends on the dock and rises once",()=>
        {
            Assert(DockMotionMath.Hop(0)==0&&DockMotionMath.Hop(1)<.001,"The hop does not land.");
            var heights=Enumerable.Range(0,101).Select(i=>DockMotionMath.Hop(i/100d)).ToArray();int top=Array.IndexOf(heights,heights.Max());
            Assert(heights.Max()>.99&&top is >35 and <50,"The top of the hop is in a wrong place.");
            Assert(Enumerable.Range(1,top).All(i=>heights[i]>=heights[i-1])&&Enumerable.Range(top+1,100-top).All(i=>heights[i]<=heights[i-1]),"The icon hops more than once.");
        });
        test("Window preview keeps the window's shape inside one common height",()=>
        {
            var wide=MayDockPreviewWindow.Picture(1920,1080,240,145);var tall=MayDockPreviewWindow.Picture(700,1100,240,145);var none=MayDockPreviewWindow.Picture(0,0,240,145);
            Assert(Math.Abs(wide.Width-240)<.01&&Math.Abs(wide.Height-135)<.01,"A wide window is cut.");
            Assert(Math.Abs(tall.Height-145)<.01&&tall.Width<100,"A tall window is stretched.");
            Assert(none.Width>200&&none.Height<=145,"A window without a size has no picture.");
        });
        test("Speaker marks only the window that plays",()=>
        {
            var one=new DockWindow(new(1),1,@"C:\Apps\Browser.exe","Browser","A song - Browser","fixture",false);var other=one with{Handle=new(2),Title="Mail - Browser"};
            var playing=new MayDockMenuLook.MediaView{Title="A song",Playing=true};
            Assert(MayDockPreviewWindow.Plays(playing,one,2)&&!MayDockPreviewWindow.Plays(playing,other,2),"The wrong window is marked.");
            Assert(MayDockPreviewWindow.Plays(playing,other,1),"The only window of a playing app is not marked.");
            playing.Playing=false;Assert(!MayDockPreviewWindow.Plays(playing,one,1)&&!MayDockPreviewWindow.Plays(null,one,1),"A paused app is marked.");
        });
        test("Recycle bin card names its size and number of files in proper Russian",()=>
        {
            string old=Localization.Language;
            try
            {
                Localization.Configure(new Settings{UiLanguage="ru"});
                Assert(MayDockMenuLook.BinSummary(1288490188,214)=="1,2 ГБ, 214 файлов",MayDockMenuLook.BinSummary(1288490188,214));
                Assert(MayDockMenuLook.BinSummary(1024,1).EndsWith("1 файл",StringComparison.Ordinal)&&MayDockMenuLook.BinSummary(1024,22).EndsWith("22 файла",StringComparison.Ordinal)&&MayDockMenuLook.BinSummary(1024,111).EndsWith("111 файлов",StringComparison.Ordinal),"A wrong plural form.");
                Assert(MayDockMenuLook.BinSummary(0,0)=="Пусто","An empty bin is not named.");
            }
            finally{Localization.Configure(new Settings{UiLanguage=old});}
        });
        test("Dock tiles take their colour from the logo",()=>
        {
            BitmapSource Art(Func<int,int,uint> pixel)
            {
                const int n=64;var bytes=new byte[n*n*4];
                for(int y=0;y<n;y++)for(int x=0;x<n;x++)BitConverter.GetBytes(pixel(x,y)).CopyTo(bytes,(y*n+x)*4);
                var image=BitmapSource.Create(n,n,96,96,PixelFormats.Bgra32,null,bytes,n*4);image.Freeze();return image;
            }
            bool Disc(int x,int y,double r)=>Math.Pow(x-31.5,2)+Math.Pow(y-31.5,2)<=r*r;
            DockTileLook.Look Of(Func<int,int,uint> pixel,DockTileKind kind=DockTileKind.App)=>DockTileLook.For(Art(pixel),1,kind);
            var plate=Of((x,y)=>!Disc(x,y,32)?0:Disc(x,y,14)?0xFFFFFFFF:0xFF2AA5F0);
            Assert(plate.Share==1&&plate.Top==Color.FromRgb(0x2A,0xA5,0xF0)&&plate.Bottom==plate.Top,"A one-colour disc does not melt into its tile: "+plate);
            var many=Of((x,y)=>!Disc(x,y,32)?0:y<28?0xFFEA4335:x<32?0xFF34A853:0xFFFBBC05);
            Assert(many.Share<1&&many.Top==Colors.White,"A many-coloured disc has no white tile: "+many);
            var blue=Of((x,y)=>x+y is >50 and <76?0xFF1E80D0:0);
            Assert(blue.Share<1&&blue.Top.R<70&&blue.Bottom.R<50,"A blue sign has no dark tile: "+blue);
            var white=Of((x,y)=>x+y is >50 and <76?0xFFFFFFFF:0);var black=Of((x,y)=>x+y is >50 and <76?0xFF101010:0);
            Assert(white.Top.R<70&&black.Top==Colors.White,"A light or a dark sign is lost on its tile.");
            var face=Of((x,y)=>Disc(x,y,16)?0xFFFFFFFF:0xFF5865F2,DockTileKind.Discord);
            Assert(face.Top==Colors.White&&face.Logo is {PixelWidth:>28 and <38},"Discord's face is not on a white tile: "+face);
            Assert(DockTileLook.Kind(new(){Name="Discord",Target=@"C:\Apps\Update.exe"})==DockTileKind.Discord&&DockTileLook.Kind(new(){Name="Files",Target=@"D:\Photos"})==DockTileKind.Folder&&DockTileLook.Kind(new(){Name="Game",Target=@"D:\Games\game.exe"})==DockTileKind.App,"The kind of an item is wrong.");
        });
    }
}

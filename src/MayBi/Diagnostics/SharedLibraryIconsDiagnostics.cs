using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class SharedLibraryIconsDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("The shared icon fixture requires isolated diagnostics.");
        var settings=app.Settings;
        settings.MayDockEnabled=settings.MayDockLibraryEnabled=true;
        settings.MayStageEnabled=settings.MayDockIndependentDisplays=false;
        settings.MayDockVisibility="Always";settings.MayDockEdge="Bottom";settings.MayDockIconSize=60;
        settings.MayDockLibraryInitialized=settings.MayDockLibraryPersonalInitialized=true;
        settings.MayDockLibraryMode="All";settings.MayDockLibraryAutoRefresh=false;
        settings.MayDockLibraryAllIconSize=88;settings.MayDockLibraryIconShape="Circle";
        settings.MayDockIdleMonochrome=true;settings.MayDockIdleOpacity=100;settings.ReduceMotion=true;
        settings.MayDockSharedAppIcons=true;
        var square=ShortcutWithIcon("Квадратный оригинал","square",Color.FromRgb(229,91,52),0);
        var transparent=ShortcutWithIcon("Прозрачный оригинал","transparent",Color.FromRgb(50,165,225),20);
        var replaced=ShortcutWithIcon("Ручная замена","replaced",Color.FromRgb(229,91,52),0);
        string manual=WritePng("manual",Color.FromRgb(84,228,113),12);
        settings.MayDockPins=[square,transparent,replaced];
        settings.MayDockLibraryCatalog=[square,transparent,replaced];
        settings.MayDockLibraryApps=[square,transparent,replaced];
        settings.MayDockCustomIcons[DockPinPolicy.Identity(replaced)]=manual;
        settings.MayDockCustomIcons[MayDockLibraryPolicy.Id(replaced)]=manual;
        settings.MayDockLibraryRibbonPins=[MayDockLibraryPolicy.Id(transparent)];
        app.ChangeSettings();
        VisibilityCoordinator.For(app).DiagnosticPublish(VisibilitySnapshot.Empty);
        using var manager=new MayDockCoordinator(app,true);
        manager.SetFixture([]);
        manager.OpenLibrary();
        var library=manager.Library??throw new InvalidOperationException("The fixture library did not open.");
        var dock=manager.Dock??throw new InvalidOperationException("The fixture dock did not open.");
        bool highContrast=Accessibility.HighContrast;
        bool sharedExpected=!highContrast;
        await Wait(()=>new[]{square,transparent,replaced}.All(item=>DockFrame(item)!=null&&LibraryFrame(item)!=null));

        foreach(var item in new[]{square,transparent,replaced})
        {
            bool manualOverride=item==replaced;
            var dockFrame=DockFrame(item);var libraryFrame=LibraryFrame(item);
            check(item.Name+" loads the original or manual PNG in both live surfaces",HasExpectedColor(dockFrame,manualOverride,item)&&HasExpectedColor(libraryFrame,manualOverride,item));
            check(item.Name+" uses the correct shared or manual mode in both live surfaces",
                dockFrame!=null&&libraryFrame!=null&&DockIconVisual.IsShared(dockFrame)==(sharedExpected&&!manualOverride)&&
                DockIconVisual.IsShared(libraryFrame)==(sharedExpected&&!manualOverride));
            if(!manualOverride&&sharedExpected)
            {
                var left=FindImage(dockFrame);var right=FindImage(libraryFrame);
                check(item.Name+" uses equal artwork fractions in Dock and Library",
                    left!=null&&right!=null&&Math.Abs(left.Width/dockFrame!.Width-right.Width/libraryFrame!.Width)<.001);
            }
        }
        if(sharedExpected)
            check("Library ribbon uses the shared shape for the same installed-app artwork",
                Diagnostics.Descendants(library).OfType<Border>().Any(b=>b.Width<48&&DockIconVisual.IsShared(b)&&HasExpectedColor(b,false,transparent)));
        StartVisualDiagnostics.Save(dock,Path.Combine(directory,"shared-dock.png"));
        StartVisualDiagnostics.Save(library,Path.Combine(directory,"shared-library.png"));

        settings.MayDockSharedAppIcons=false;
        app.ChangeSettings();
        await Wait(()=>DockFrame(square) is {} d&&!DockIconVisual.IsShared(d)&&
                       LibraryFrame(square) is {} l&&!DockIconVisual.IsShared(l));
        check("Disabling the option restores the previous appearance in the already open surfaces",
            DockFrame(square) is {} legacyDock&&!DockIconVisual.IsShared(legacyDock)&&
            LibraryFrame(square) is {} legacyLibrary&&!DockIconVisual.IsShared(legacyLibrary));
        StartVisualDiagnostics.Save(dock,Path.Combine(directory,"legacy-dock.png"));
        StartVisualDiagnostics.Save(library,Path.Combine(directory,"legacy-library.png"));
        library.Close();

        Border? DockFrame(Shortcut item)=>FindFrame(dock.DiagnosticTileRoot("pinned:"+DockPinPolicy.Identity(item))??dock.DiagnosticTileRoot(DockPinPolicy.Identity(item)));
        Border? LibraryFrame(Shortcut item)
        {
            string id=MayDockLibraryPolicy.Id(item);
            return Diagnostics.Descendants(library).OfType<Button>().Where(button=>Equals(button.Tag,id))
                .Select(FindFrame).FirstOrDefault(frame=>frame!=null);
        }

        Shortcut ShortcutWithIcon(string name,string file,Color color,int inset)
        {
            string icon=WritePng(file,color,inset),shortcut=Path.Combine(directory,file+".url");
            File.WriteAllText(shortcut,"[InternetShortcut]\r\nURL=https://example.invalid/\r\nIconFile="+icon+"\r\n");
            return new Shortcut{Name=name,Target=shortcut};
        }

        string WritePng(string file,Color color,int inset)
        {
            const int size=96;
            var pixels=new byte[size*size*4];
            for(int y=inset;y<size-inset;y++)for(int x=inset;x<size-inset;x++)
            {
                if(inset>0&&x+y<inset*3)continue;
                int index=(y*size+x)*4;
                pixels[index]=color.B;pixels[index+1]=color.G;pixels[index+2]=color.R;pixels[index+3]=255;
                if(x>=size*2/3){pixels[index]=140;pixels[index+1]=205;pixels[index+2]=244;}
            }
            var bitmap=BitmapSource.Create(size,size,96,96,PixelFormats.Bgra32,null,pixels,size*4);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            string path=Path.Combine(directory,file+".png");
            using var stream=File.Create(path);encoder.Save(stream);
            return path;
        }

        bool HasExpectedColor(Border? frame,bool manual,Shortcut item)
        {
            if(FindImage(frame)?.Source is not BitmapSource image)return false;
            var rgba=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
            var pixel=new byte[4];
            rgba.CopyPixels(new Int32Rect(rgba.PixelWidth/2,rgba.PixelHeight/2,1,1),pixel,4,0);
            var color=manual?Color.FromRgb(84,228,113):item==transparent?Color.FromRgb(50,165,225):Color.FromRgb(229,91,52);
            return pixel[3]==255&&Math.Abs(pixel[0]-color.B)+Math.Abs(pixel[1]-color.G)+Math.Abs(pixel[2]-color.R)<12;
        }
    }

    private static Border? FindFrame(FrameworkElement? root)=>root==null?null:Diagnostics.Descendants(root)
        .OfType<Border>().FirstOrDefault(frame=>FindImage(frame)?.Source is BitmapSource);
    private static Image? FindImage(Border? frame)=>frame?.Child switch
    {Image image=>image,Panel panel=>panel.Children.OfType<Image>().FirstOrDefault(image=>image.Source is BitmapSource),_=>null};
    private static async Task Wait(Func<bool> ready)
    {
        long until=Environment.TickCount64+2500;
        while(!ready()&&Environment.TickCount64<until)await Task.Delay(50);
    }
}

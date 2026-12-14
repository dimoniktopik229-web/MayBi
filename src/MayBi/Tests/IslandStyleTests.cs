using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class IslandStyleTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string reason){if(!value)throw new InvalidOperationException(reason);}
        static IslandSurface Surface(string style,Brush? accent=null)
        {
            var surface=new IslandSurface{Width=200,Height=44,SurfaceWidth=200,SurfaceHeight=44,Radius=15,Notch=false,
                Fill=SurfaceMaterial.GlassIsland,SharedMaterial=true,GlassStyle=true,Skin=style,SkinAccent=accent??Brushes.White};
            surface.Measure(new Size(200,44));surface.Arrange(new Rect(0,0,200,44));surface.Refresh();surface.UpdateLayout();
            return surface;
        }
        static byte[] Pixel(IslandSurface surface,int x,int y)
        {
            surface.UpdateLayout();
            var bitmap=new RenderTargetBitmap(200,44,96,96,PixelFormats.Pbgra32);bitmap.Render(surface);
            var pixel=new byte[4];bitmap.CopyPixels(new Int32Rect(x,y,1,1),pixel,4,0);return pixel;
        }

        test("Island style starts as Classic and repairs unknown saved values",()=>
        {
            var s=new Settings();s.Normalize();
            Assert(s.IslandStyle==IslandSkins.Classic&&IslandSkins.Of(s)==IslandSkins.Classic&&!IslandSkins.Active(s),"A new install did not keep the original island.");
            foreach(string? bad in new[]{"","obsidian","Rainbow",null})
            {
                var broken=new Settings{IslandStyle=bad!};broken.Normalize();
                Assert(broken.IslandStyle==IslandSkins.Classic,"Invalid island style was kept: "+(bad??"null"));
            }
            var black=new Settings{IslandStyle="Obsidian"};black.Normalize();
            Assert(black.IslandStyle=="Obsidian"&&(Accessibility.HighContrast||IslandSkins.Active(black)),"A valid island style was lost.");
        });
        test("Island style has a caption and description for every design and is saved like other appearance choices",()=>
        {
            Assert(IslandSkins.Ids.Length>=5&&IslandSkins.Ids.Distinct().Count()==IslandSkins.Ids.Length,"Island styles are missing or repeated.");
            Assert(IslandSkins.Ids.Length==IslandSkins.Captions.Length&&IslandSkins.Ids.Length==IslandSkins.Descriptions.Length,"A style has no caption or description.");
            Assert(IslandSkins.Ids.Contains("Obsidian"),"The black style is missing.");
            Assert(PreferenceReset.Categories["Appearance"].Contains(nameof(Settings.IslandStyle)),"Reset Appearance does not reset the island style.");
            Assert(CustomizationProfile.CustomizationKeys.Contains(nameof(Settings.IslandStyle)),"Customization export leaves out the island style.");
        });
        test("Every island style paints an opaque surface, and black obsidian is truly black",()=>
        {
            foreach(string style in IslandSkins.Ids.Where(id=>id!=IslandSkins.Classic))
            {
                var pixel=Pixel(Surface(style),100,24);
                Assert(pixel[3]==255,style+" left the island translucent.");
                Assert(pixel[0]<90&&pixel[1]<90&&pixel[2]<90,style+" is not a dark style: BGRA="+string.Join(",",pixel));
            }
            var obsidian=Pixel(Surface("Obsidian"),100,30);
            Assert(obsidian[0]<24&&obsidian[1]<24&&obsidian[2]<24,"Black obsidian is not deep black: BGRA="+string.Join(",",obsidian));
            var graphite=Pixel(Surface("Graphite"),100,30);
            Assert(graphite[1]>obsidian[1]+6,"Graphite looks the same as black obsidian.");
            var midnight=Pixel(Surface("Midnight"),60,12);
            Assert(midnight[0]>midnight[2]+8,"Midnight is not blue.");
        });
        test("Classic island style keeps the original translucent glass material",()=>
        {
            var pixel=Pixel(Surface(IslandSkins.Classic),100,22);
            Assert(pixel[3]>150&&pixel[3]<255,"Classic stopped using the original glass material.");
        });
        test("Halo outline follows the island accent, including a changed accent brush",()=>
        {
            var red=new SolidColorBrush(Color.FromRgb(255,40,40));
            var surface=Surface("Halo",red);
            var edge=Pixel(surface,100,43);var center=Pixel(surface,100,22);
            Assert(edge[2]>edge[0]+40&&edge[2]>center[2]+30,"Halo outline did not take the accent: BGRA="+string.Join(",",edge));
            // "Colors from music" swaps in a live brush; the outline must follow it.
            surface.SkinAccent=new SolidColorBrush(Color.FromRgb(40,80,255));
            var blue=Pixel(surface,100,43);
            Assert(blue[0]>blue[2]+40,"Halo outline kept the old accent: BGRA="+string.Join(",",blue));
            // An animated brush changes in place: the retained drawing must show the new color.
            var live=new SolidColorBrush(Color.FromRgb(255,40,40));surface.SkinAccent=live;Pixel(surface,100,43);
            live.Color=Color.FromRgb(40,255,40);
            var green=Pixel(surface,100,43);
            Assert(green[1]>green[2]+40,"Halo outline did not follow an accent that changed in place: BGRA="+string.Join(",",green));
        });
        test("Music glow still draws over every island style",()=>
        {
            foreach(string style in IslandSkins.Ids.Where(id=>id!=IslandSkins.Classic))
            {
                var surface=Surface(style);var before=Pixel(surface,100,40);
                surface.SetAmbient(new CoverPalette(Color.FromRgb(30,230,60),Color.FromRgb(30,230,60)),1,1,"Still",false);
                var after=Pixel(surface,100,40);
                Assert(after[1]>before[1]+25,style+" hid the music glow: before="+string.Join(",",before)+" after="+string.Join(",",after));
            }
        });
        test("Island style choices keep the island text light and the preview in step with the draft",()=>
        {
            var s=new Settings{IslandStyle="Graphite",MayFinderStyle="Light"};s.Normalize();
            var surface=new IslandSurface();
            IslandProfilePreview.ApplySurface(surface,s,false,"Top");
            if(Accessibility.HighContrast){Assert(surface.Skin==IslandSkins.Classic,"High contrast was replaced by a style.");return;}
            Assert(surface.Skin=="Graphite"&&ReferenceEquals(surface.Fill,IslandSkins.Base("Graphite")),"The preview did not show the drafted style.");
            IslandProfilePreview.ApplySurface(surface,s,false,"Top",IslandSkins.Classic);
            Assert(surface.Skin==IslandSkins.Classic&&!ReferenceEquals(surface.Fill,IslandSkins.Base("Graphite")),"A Classic style card painted the drafted style.");
        });
    }
}

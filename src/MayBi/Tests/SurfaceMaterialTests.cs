using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class SurfaceMaterialTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string reason){if(!value)throw new Exception(reason);}
        test("Visible synthetic compositor fixtures cannot be enabled by normal startup or ordinary diagnostics",()=>
        {
            Assert(!MayFinderCompositionDiagnostics.CanRunVisibleFixture(Array.Empty<string>()),"Normal startup enabled a visible fixture.");
            Assert(!MayFinderCompositionDiagnostics.CanRunVisibleFixture(new[]{"--isolated-diagnostics","--mayfinder-composition-only"}),"Ordinary diagnostic args enabled a visible fixture without consent.");
            Assert(!MayFinderCompositionDiagnostics.CanRunVisibleFixture(new[]{"--allow-visible-composition-fixture"}),"A visible fixture was enabled outside isolation.");
            Assert(MayFinderCompositionDiagnostics.CanRunVisibleFixture(new[]{"--isolated-diagnostics","--allow-visible-composition-fixture"}),"Explicit isolated fixture consent was not accepted.");
        });
        test("Glass by the wallpaper takes the wallpaper colour, keeps its alpha and does not stay a dark pane",()=>
        {
            var s=new Settings();s.Normalize();s.GlassPalette="Wallpaper";s.GlassTintStrength=1;
            var dark=Color.FromArgb(180,20,22,26);var toned=GlassTransparency.Tone(dark,s);var wall=WallpaperTint.Current;
            Assert(toned.A==dark.A,"The wallpaper glass changed the transparency.");
            static double Gap(Color a,Color b)=>Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B);
            Assert(Gap(toned,wall)<Gap(dark,wall)*.3,"The wallpaper glass stayed close to the dark pane instead of the wallpaper colour.");
            s.GlassTintStrength=0;
            Assert(GlassTransparency.Tone(dark,s)==dark,"With no tint strength the wallpaper glass still changed the colour.");
        });
        test("The cover behind the player stays dark enough for white text and keeps an even colour",()=>
        {
            foreach(byte level in new byte[]{0,90,255})
            {
                var pixels=new byte[96*96*4];Array.Fill(pixels,level);
                pixels=CoverBackdrop.Average(CoverBackdrop.Average(pixels,4,96*4),96*4,4);CoverBackdrop.Darken(pixels);
                double wanted=Math.Min(level*CoverBackdrop.Light,CoverBackdrop.Brightest);
                for(int i=0;i<pixels.Length;i++)if(i%4!=3&&Math.Abs(pixels[i]-wanted)>1)throw new InvalidOperationException($"Cover level {level} became {pixels[i]} instead of {wanted}.");
            }
        });
        test("Shared island material reaches the actual retained renderer with glass enabled or disabled",()=>
        {
            foreach(bool glass in new[]{false,true})
            {
                var surface=new IslandSurface{Width=200,Height=44,SurfaceWidth=200,SurfaceHeight=44,Radius=15,Notch=false,Fill=SurfaceMaterial.GlassIsland,SharedMaterial=true,GlassStyle=glass,GlassStrength=1};
                surface.Measure(new Size(200,44));surface.Arrange(new Rect(0,0,200,44));surface.Refresh();surface.UpdateLayout();
                var contour=surface.Contour;
                var bitmap=new RenderTargetBitmap(200,44,96,96,PixelFormats.Pbgra32);bitmap.Render(surface);var pixel=new byte[4];bitmap.CopyPixels(new Int32Rect(100,22,1,1),pixel,4,0);
                Assert(pixel[3]>150&&pixel[3]<255,"Glass fill was replaced by an opaque material.");
                Assert(pixel[0]>15&&pixel[1]>15,"Glass fill rendered black.");
                // Fill invalidates the retained drawing through AffectsRender.
                // Flush WPF layout before taking the next synchronous RTB snapshot;
                // RTB.Render itself does not run the element's pending layout pass.
                surface.Fill=SurfaceMaterial.Light;surface.UpdateLayout();bitmap.Clear();bitmap.Render(surface);bitmap.CopyPixels(new Int32Rect(100,22,1,1),pixel,4,0);
                Assert(pixel[0]>220&&pixel[1]>220&&pixel[2]>220&&pixel[3]==255,"Selected light fill never reached the renderer. GlassStyle="+glass+"; BGRA="+string.Join(",",pixel));
                Assert(ReferenceEquals(contour,surface.Contour),"Changing material rebuilt or changed the island geometry.");
            }
        });
        test("Expanded standard glass Auto protects light ink without changing explicit materials or motion policy",()=>
        {
            var s=new Settings{MayFinderStyle="Glass",AdaptiveContrast="Auto",CollapsedSameColor=null};
            Assert(ModeContrastMaterial.ProtectAmbient(s,true,false,false),"Auto did not protect the expanded default lens.");
            s.ReduceMotion=true;Assert(ModeContrastMaterial.ProtectAmbient(s,true,false,false),"Reduced motion disabled static paint protection.");
            Assert(!ModeContrastMaterial.ProtectAmbient(s,false,false,false)&&!ModeContrastMaterial.ProtectAmbient(s,true,true,false)&&!ModeContrastMaterial.ProtectAmbient(s,true,false,true),"Compact, system contrast or simplified effects were changed.");
            s.EcoMode=true;Assert(!ModeContrastMaterial.ProtectAmbient(s,true,false,false),"Eco mode enabled adaptive paint.");s.EcoMode=false;
            s.CollapsedSameColor=true;Assert(!ModeContrastMaterial.ProtectAmbient(s,true,false,false),"Explicit user colors changed.");s.CollapsedSameColor=null;
            foreach(string source in new[]{"Custom color","Custom blend"}){s.AmbientColorSource=source;Assert(!ModeContrastMaterial.ProtectAmbient(s,true,false,false),"An explicit ambient swatch changed.");}s.AmbientColorSource="Album cover";
            foreach(string mode in new[]{"Off","Strong","Manual"}){s.AdaptiveContrast=mode;Assert(!ModeContrastMaterial.ProtectAmbient(s,true,false,false),"Auto override reached "+mode);}
            s.AdaptiveContrast="Auto";
            foreach(string style in new[]{"Dark","Light","System"}){s.MayFinderStyle=style;Assert(!ModeContrastMaterial.ProtectAmbient(s,true,false,false),"Auto glass protection reached "+style);}
        });
        test("Auto bright ambient keeps source colors and alpha but restores lower island contrast",()=>
        {
            if(Accessibility.HighContrast)return;
            var palette=new CoverPalette(Colors.White,Colors.White);var original=AmbientPaint.ColorBand(palette,.5);
            var protectedBand=AmbientPaint.ColorBand(palette,.5,protectLightInk:true);
            Assert(original.GradientStops[0].Color.R==255&&protectedBand.GradientStops[0].Color.A==original.GradientStops[0].Color.A,"Auto modified coverage rather than highlight brightness.");
            Assert(palette.Primary==Colors.White&&palette.Secondary==Colors.White,"Auto mutated the source palette.");
            Assert(AmbientPaint.ForLightInk(Colors.Navy)==Colors.Navy,"Already dim color changed.");
            var warm=Color.FromArgb(192,255,190,80);var limited=AmbientPaint.ForLightInk(warm);
            Assert(limited.A==warm.A&&limited.R>limited.G&&limited.G>limited.B&&ThemeInk.Luminance(limited)<.10,"Warm color lost its hue or source alpha.");
            var surface=new IslandSurface{Width=400,Height=560,SurfaceWidth=400,SurfaceHeight=560,Radius=18,Notch=false,Fill=SurfaceMaterial.GlassIsland,SharedMaterial=true,GlassStyle=false};
            surface.Measure(new Size(400,560));surface.Arrange(new Rect(0,0,400,560));surface.Refresh();var contour=surface.Contour;
            Color Sample(bool protect)
            {
                surface.SetAmbient(palette,.5,1,"Still",false,protectLightInk:protect);surface.UpdateLayout();
                var bitmap=new RenderTargetBitmap(400,560,96,96,PixelFormats.Pbgra32);bitmap.Render(surface);var pixel=new byte[4];bitmap.CopyPixels(new Int32Rect(200,530,1,1),pixel,4,0);
                // The retained surface is translucent. Composite its premultiplied
                // sample over white, the challenging synthetic wallpaper.
                byte OnWhite(int channel)=>(byte)Math.Min(255,pixel[channel]+255-pixel[3]);
                Assert(!surface.AmbientAnimating&&surface.AmbientColor==Colors.White&&surface.AmbientAudioGain==1,"Protection changed the original palette or animation state.");
                Assert(ReferenceEquals(contour,surface.Contour),"Protection rebuilt the contour.");
                return Color.FromRgb(OnWhite(2),OnWhite(1),OnWhite(0));
            }
            var ink=Color.FromRgb(242,243,245);
            void Verify()
            {
                var bright=Sample(false);var readable=Sample(true);
                Assert(ThemeInk.Contrast(ink,bright)<4.5,"The white ambient fixture did not reproduce light ink washout.");
                Assert(ThemeInk.Contrast(ink,readable)>=4.5,"Protected lower ambient is not readable: "+readable);
                Assert(Sample(false)==bright,"Turning protection off failed to restore original paint.");
            }
            Verify(); // readable fallback, without the compositor
            if(!Motion.SimplifyEffects)
            {
                var settings=new Settings{MayFinderStyle="Glass",AdaptiveContrast="Auto",CollapsedSameColor=null};
                surface.Fill=ModeContrastMaterial.Apply(settings,SurfaceMaterial.GlassLens,.9);
                Verify(); // native lens tint, with a bright adjacent sample
            }
        });
        test("Island lens changes only paint coverage and preserves original notch and pill geometry at simulated DPI",()=>
        {
            foreach(bool notch in new[]{false,true})foreach(var size in new[]{new Size(300,44),new Size(400,72),new Size(452,420)})
            foreach(double dpi in new[]{1d,1.25,1.5,2d})
            {
                var surface=new IslandSurface{Width=size.Width+40,Height=size.Height,SurfaceWidth=size.Width,SurfaceHeight=size.Height,Radius=22,Notch=notch,Fill=SurfaceMaterial.GlassIsland,SharedMaterial=true,GlassStyle=true};
                surface.Measure(new Size(size.Width+40,size.Height));surface.Arrange(new Rect(0,0,size.Width+40,size.Height));surface.Refresh();surface.UpdateLayout();var original=surface.Contour;
                int width=(int)Math.Ceiling(surface.ActualWidth*dpi),height=(int)Math.Ceiling(surface.ActualHeight*dpi);
                byte[] Raster()
                {var image=new RenderTargetBitmap(width,height,96*dpi,96*dpi,PixelFormats.Pbgra32);image.Render(surface);var pixels=new byte[width*height*4];image.CopyPixels(pixels,width*4,0);return pixels;}
                var before=Raster();surface.Fill=SurfaceMaterial.GlassLens;surface.UpdateLayout();var after=Raster();
                // Ignore sub-eight-alpha fringe quantization when the tint changes.
                int changedCoverage=0;for(int pixel=3;pixel<before.Length;pixel+=4)if(before[pixel]>8&&after[pixel]==0||after[pixel]>8&&before[pixel]==0)changedCoverage++;
                Assert(changedCoverage==0,"Changing only the lens fill changed the painted contour coverage at DPI "+dpi+" notch="+notch+".");
                Assert(ReferenceEquals(original,surface.Contour),"Lens paint rebuilt the original contour.");
                var expected=IslandGeometry.Create(size.Width,size.Height,22,notch,20);
                Assert(Geometry.Combine(expected,original,GeometryCombineMode.Xor,null).GetArea()<.001,"Island lens changed original geometry or centering.");
            }
        });
        test("Synthetic hit test points preserve negative monitor coordinates without sign extension",()=>
        {
            foreach(int x in new[]{-32768,-1920,-1,0,1920,32767})
            foreach(int y in new[]{-32768,-1080,-1,0,1080,32767})
            {
                long packed=MayFinderCompositionDiagnostics.HitPoint(x,y).ToInt64();
                Assert((short)(packed&0xffff)==x&&(short)((packed>>16)&0xffff)==y,"Native hit-test coordinate packing lost a signed monitor coordinate.");
                Assert((packed>>32)==0,"Coordinate packing sign-extended into the unused LPARAM high word.");
            }
        });
        test("Native rounded region clips physical bounds and all four corners at 100 150 and 200 percent",()=>
        {
            foreach(double scale in new[]{1d,1.5,2})
            foreach(var size in new[]{(Width:96,Height:36,Radius:18),(Width:380,Height:420,Radius:22),(Width:248,Height:536,Radius:30)})
            {
                int w=(int)Math.Ceiling(size.Width*scale),h=(int)Math.Ceiling(size.Height*scale);var region=MayFinderGlass.RoundedRegion(w,h,size.Radius,scale);
                try
                {
                    Assert(region!=IntPtr.Zero,"Native region allocation failed.");
                    Assert(!MayFinderGlass.PtInRegion(region,0,0)&&!MayFinderGlass.PtInRegion(region,w-1,0)&&!MayFinderGlass.PtInRegion(region,0,h-1)&&!MayFinderGlass.PtInRegion(region,w-1,h-1),"A rectangular HWND corner remains inside the region.");
                    Assert(MayFinderGlass.PtInRegion(region,w/2,h/2),"The actual surface center was clipped.");
                    MayFinderGlass.GetRgnBox(region,out var bounds);Assert(bounds.Left>=0&&bounds.Top>=0&&bounds.Right<=w&&bounds.Bottom<=h,"Region extends past the actual physical HWND.");
                }
                finally{MayFinderGlass.DeleteObject(region);}
            }
        });
        test("Liquid glass ignores overlays that do not hide the desktop but still yields to real windows",()=>
        {
            Assert(LiquidGlass.SeeThrough("Chrome_WidgetWin_1",0x80000|0x8|0x80,"Discord",255),"A tool overlay switched the island glass off.");
            Assert(LiquidGlass.SeeThrough("CEF-OSC-WIDGET",0x08000000|0x80000,"NVIDIA Overlay",null),"A no-activate overlay switched the island glass off.");
            Assert(LiquidGlass.SeeThrough("AnyLayer",0x80000,"Widgets",0),"An invisible layered window switched the island glass off.");
            Assert(LiquidGlass.SeeThrough("Shell_TrayWnd",0,"explorer",null),"The taskbar switched the island glass off.");
            Assert(LiquidGlass.SeeThrough("HwndWrapper[MayBi.WallpaperWeb;;1]",0,"MayBi.WallpaperWeb",null),"MayBi's own wallpaper helper switched the island glass off.");
            Assert(!LiquidGlass.SeeThrough("Chrome_WidgetWin_1",0x100,"chrome",null),"A browser window under the island did not count as covering the desktop.");
            Assert(!LiquidGlass.SeeThrough("Notepad",0x80000,"notepad",255),"An opaque layered app window did not count as covering the desktop.");
        });
        test("Glass material keeps alpha and nested cards are lighter than the island",()=>
        {
            var tile=(SolidColorBrush)SurfaceMaterial.GlassTile;var island=(SolidColorBrush)SurfaceMaterial.GlassIsland;
            Assert(tile.Color.A<80&&island.Color.A<255&&island.Color.A>180,"Shared materials became opaque blocks.");
            var material=(GradientBrush)IslandSurface.Material("#70304050");
            Assert(material.GradientStops[0].Color.A==0x70,"Island material color conversion discarded alpha.");
            Assert(ReferenceEquals(SurfaceMaterial.Resolve("Dark"),SurfaceMaterial.Dark)&&ReferenceEquals(SurfaceMaterial.Resolve("Light"),SurfaceMaterial.Light),"Theme material resolution is inconsistent.");
        });
        test("Native safety regions retain every antialiased contour pixel at fractional and integer DPI",()=>
        {
            foreach(double scale in new[]{1d,1.25,1.5,2})
            foreach(var contour in new Geometry[]{new RectangleGeometry(new Rect(0,0,180,120),22,22),Geometry.Parse("M4,42 C4,7 45,0 71,8 C102,17 128,2 155,20 C180,39 175,68 150,91 C120,120 65,115 29,94 C8,82 0,63 4,42 Z")})
            {
                int width=(int)(180*scale),height=(int)(120*scale);var drawing=new DrawingVisual();using(var dc=drawing.RenderOpen())dc.DrawGeometry(Brushes.White,null,contour);
                var image=new RenderTargetBitmap(width,height,96*scale,96*scale,PixelFormats.Pbgra32);image.Render(drawing);var pixels=new byte[width*height*4];image.CopyPixels(pixels,width*4,0);
                var region=contour is RectangleGeometry rectangle?MayFinderGlass.RoundedRegion(width,height,rectangle.RadiusX,scale):MayFinderGlass.GeometryRegion(contour,scale);
                try
                {
                    int soft=0,missing=0,safety=0;
                    for(int y=0;y<height;y++)for(int x=0;x<width;x++)
                    {
                        byte alpha=pixels[(y*width+x)*4+3];bool inside=MayFinderGlass.PtInRegion(region,x,y);
                        if(alpha is >0 and <255)soft++;if(alpha>0&&!inside)missing++;if(alpha==0&&inside)safety++;
                    }
                    Assert(soft>24,"Raster has insufficient fractional coverage to exercise curved antialiasing.");
                    Assert(missing==0,$"Binary HWND clipping removed {missing} rendered coverage pixels at DPI scale {scale}.");
                    Assert(safety>24,"HWND region has no transparent safety band protecting the raster edge.");
                    Assert(!MayFinderGlass.PtInRegion(region,0,0)&&!MayFinderGlass.PtInRegion(region,width-1,height-1),"Safety region filled the exterior corners.");
                }
                finally{MayFinderGlass.DeleteObject(region);}
            }
        });
    }
    // These renderer checks require the real MayBi App, which does not exist in
    // --self-test. Run only after isolated diagnostics creates its synthetic
    // profile; never construct an App or read the user's profile in unit tests.
    internal static void RunAppChecks(App app,Action<string,bool> check)
    {
        if(!Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--isolated-diagnostics")||!ReferenceEquals(app,App.Current))throw new InvalidOperationException("App material checks require an initialized isolated MayBi diagnostic process.");
        static void Assert(bool value,string reason){if(!value)throw new Exception(reason);}
        void Test(string name,Action action){try{action();check(name,true);}catch(Exception ex){check(name+": "+ex.Message,false);}}
        Test("Glass card paints one neutral inset highlight and preserves its child layout",()=>
        {
            if(Accessibility.HighContrast)return;string saved=App.Current.Settings.MayFinderStyle;
            try
            {
                App.Current.Settings.MayFinderStyle="Glass";var child=new System.Windows.Controls.Grid();var card=MayFinderAppearance.Card(child,22);card.Background=Brushes.Transparent;card.BorderBrush=Brushes.Red;
                card.Measure(new Size(180,120));card.Arrange(new Rect(0,0,180,120));card.UpdateLayout();var image=new RenderTargetBitmap(180,120,96,96,PixelFormats.Pbgra32);image.Render(card);
                var pixels=new byte[180*120*4];image.CopyPixels(pixels,180*4,0);int ink=0;
                for(int p=0;p<pixels.Length;p+=4){Assert(Math.Abs(pixels[p+2]-pixels[p])<=1,"Standard Border added a second red rim beneath the glass highlight.");if(pixels[p+3]>40)ink++;}
                Assert(ink>100,"The single glass edge was not painted.");var offset=VisualTreeHelper.GetOffset(child);Assert(Math.Abs(offset.X-.7)<.01&&Math.Abs(offset.Y-.7)<.01,"Removing the double rim changed card content placement.");
                Assert(((GradientBrush)SurfaceMaterial.Glass).GradientStops[1].Color.A==85,"Retained glass lost the approved middle opacity.");
                var capsule=MayFinderAppearance.Card(new System.Windows.Controls.Grid(),18,true);MayFinderAppearance.Apply(capsule);
                Assert(GlassTransparency.Is(capsule.Background,SurfaceMaterial.GlassLens),"Theme refresh replaced the lighter capsule material with the popup material.");
                var lens=(GradientBrush)SurfaceMaterial.GlassLens;Assert(lens.GradientStops[1].Color.A==32&&Math.Abs(lens.GradientStops[1].Offset-.48)<.001,"Capsule material lost the approved base lens opacity.");
            }
            finally{App.Current.Settings.MayFinderStyle=saved;}
        });
        Test("The lens is bent beside the interface thread, one picture at a time",()=>
        {
            var turns=new LiquidGlass.LensTurns();
            Assert(turns.Next(false,false,1000)==LiquidGlass.LensTurn.Now,"A panel opened without its first bent picture.");
            Assert(turns.Next(true,true,1000)==LiquidGlass.LensTurn.Now,"A still preview did not get its picture at once.");
            Assert(turns.Next(true,false,1000)==LiquidGlass.LensTurn.Start&&turns.Working,"A moving panel did not start a new picture.");
            Assert(turns.Next(true,false,5000)==LiquidGlass.LensTurn.Wait,"A second picture started before the first was ready.");
            turns.Done();
            Assert(turns.Next(true,false,1010)==LiquidGlass.LensTurn.Wait&&!turns.Working,"Pictures were made more often than needed.");
            Assert(turns.Next(true,false,1000+LiquidGlass.LensTurns.Pause)==LiquidGlass.LensTurn.Start,"The lens stopped following the panel.");
        });
        Test("Glass reflection follows accepted pointer events and returns to the reduced motion fallback",()=>
        {
            if(Accessibility.HighContrast||!SystemParameters.ClientAreaAnimation)return;
            string savedStyle=App.Current.Settings.MayFinderStyle;bool savedReduce=App.Current.Settings.ReduceMotion,savedMotion=Motion.Enabled;
            try
            {
                App.Current.Settings.MayFinderStyle="Glass";App.Current.Settings.ReduceMotion=false;Motion.Enabled=true;
                var card=(SurfaceBorder)MayFinderAppearance.Card(new System.Windows.Controls.Grid(),22);card.Measure(new Size(180,120));card.Arrange(new Rect(0,0,180,120));card.UpdateLayout();
                byte[] Render(){card.UpdateLayout();var image=new RenderTargetBitmap(180,120,96,96,PixelFormats.Pbgra32);image.Render(card);var pixels=new byte[180*120*4];image.CopyPixels(pixels,180*4,0);return pixels;}
                var before=Render();Assert(card.TrackGlint(new Point(150,80),100),"First pointer event did not move the glass reflection.");var moved=Render();int changed=0;
                for(int p=0;p<before.Length;p++)if(before[p]!=moved[p])changed++;Assert(changed>500,"Cursor movement did not change the rendered glass reading layer.");
                var center=card.GlintCenter;Assert(!card.TrackGlint(new Point(40,20),110)&&card.GlintCenter==center,"Reflection exceeded its 30Hz pointer update budget.");
                Assert(!card.TrackGlint(new Point(151,80),140)&&card.GlintCenter==center,"Sub-threshold pointer jitter repainted the reflection.");
                Assert(card.TrackGlint(new Point(40,20),150),"A later pointer movement did not update the reflection.");card.ResetGlint();Assert(card.GlintCenter==new Point(.5,0),"Leaving the surface did not restore the static glint center.");
                App.Current.Settings.ReduceMotion=true;Assert(!card.TrackGlint(new Point(150,80),200)&&card.GlintCenter==new Point(.5,0),"Reduced motion retained cursor-following animation.");
                Assert(((RadialGradientBrush)SurfaceMaterial.GlassReflection).Center==new Point(.2,0)&&SurfaceMaterial.GlassReflection.IsFrozen,"A card mutated the shared static reflection.");
            }
            finally{App.Current.Settings.MayFinderStyle=savedStyle;App.Current.Settings.ReduceMotion=savedReduce;Motion.Enabled=savedMotion;}
        });
    }
}

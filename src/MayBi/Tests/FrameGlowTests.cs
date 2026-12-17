using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
namespace MayBi;
internal static class FrameGlowTests
{
    internal static void Run(Action<string,Action> test)
    {
        void Assert(bool condition,string reason="Frame glow invariant failed"){if(!condition)throw new Exception(reason);}
        var accent=Color.FromRgb(90,140,220);
        test("Frame glow is off by default and odd values are cleaned up",()=>
        {
            var fresh=new Settings();fresh.Normalize();
            Assert(!fresh.FrameGlowEnabled&&fresh.FrameGlowPreset=="Aurora"&&fresh.FrameGlowEdge&&fresh.FrameGlowIsland&&!fresh.FrameGlowLeftCapsule&&fresh.FrameGlowFrameRate==30&&fresh.FrameGlowPauseGames,"defaults");
            var odd=new Settings{FrameGlowPreset="Lava",FrameGlowColorSource="Sky",FrameGlowColor1="#12",FrameGlowColor2="",FrameGlowEdgeSpan=5,FrameGlowBrightness=500,FrameGlowSize=1,FrameGlowLine=-4,FrameGlowSpeed=900,FrameGlowFrameRate=144};
            odd.Normalize();
            Assert(odd.FrameGlowPreset=="Aurora"&&odd.FrameGlowColorSource=="Preset"&&odd.FrameGlowColor1=="#7C5CFF"&&odd.FrameGlowColor2=="#22D3EE","choices");
            Assert(odd.FrameGlowEdgeSpan==20&&odd.FrameGlowBrightness==100&&odd.FrameGlowSize==50&&odd.FrameGlowLine==0&&odd.FrameGlowSpeed==300&&odd.FrameGlowFrameRate==60,"ranges");
        });
        test("Frame glow styles are distinct and every color source gives real colors",()=>
        {
            Assert(FrameGlowPresets.All.Length>=8&&FrameGlowPresets.All.Select(p=>p.Id).Distinct().Count()==FrameGlowPresets.All.Length,"unique styles");
            foreach(var preset in FrameGlowPresets.All)
            {
                Assert(preset.Colors.All(text=>FrameGlowPresets.ParseColor(text)!=null),"colors of "+preset.Id);
                var look=FrameGlowLook.From(new Settings{FrameGlowPreset=preset.Id},accent);
                Assert(look.Colors.Length>=2&&look.Spread>0,"look of "+preset.Id);
                var picture=FrameGlowPreview.Snapshot(look,92,46);
                var pixels=new byte[picture.PixelWidth*picture.PixelHeight*4];picture.CopyPixels(pixels,picture.PixelWidth*4,0);
                bool painted=false;for(int i=3;i<pixels.Length;i+=4)if(pixels[i]>0){painted=true;break;}
                Assert(painted,"snapshot draws "+preset.Id);
            }
            var followed=FrameGlowLook.From(new Settings{FrameGlowColorSource="Accent"},accent);
            Assert(followed.Colors[0]==FrameGlowPresets.Lift(accent)&&followed.Colors[1]!=followed.Colors[0],"accent pair");
            var mine=FrameGlowLook.From(new Settings{FrameGlowColorSource="Custom",FrameGlowColor1="#FF0000",FrameGlowColor2="#00FF00"},accent);
            Assert(mine.Colors.SequenceEqual(new[]{Color.FromRgb(255,0,0),Color.FromRgb(0,255,0)}),"custom");
            var silent=FrameGlowLook.From(new Settings{FrameGlowColorSource="Music",FrameGlowPreset="Neon"},accent);
            Assert(silent.Colors[0]==FrameGlowPresets.ParseColor("#FF2BD6"),"music falls back to the style in silence");
            var song=FrameGlowLook.From(new Settings{FrameGlowColorSource="Music"},accent,new CoverPalette(Color.FromRgb(20,10,5),Color.FromRgb(200,40,40)));
            Assert(Math.Max(song.Colors[0].R,Math.Max(song.Colors[0].G,song.Colors[0].B))>=180,"dark covers are lifted");
            Assert(FrameGlowLook.From(new Settings{FrameGlowMusic=false},accent).Music==0,"music off");
        });
        test("Frame glow outlines the edge and the island but lights only outside them",()=>
        {
            var monitor=new Rect(0,0,1920,1080);
            var island=IslandGeometry.Create(200,36,16,true,860);
            var region=FrameGlowShape.Build(monitor,true,1,960,1,[island]);
            Assert(!region.IsEmpty(),"shape");
            Assert(region.FillContains(new Point(960,20))&&region.FillContains(new Point(100,-5))&&!region.FillContains(new Point(100,20)),"edge and island joined");
            var lower=new RectangleGeometry(new Rect(900,900,100,30),10,10);
            var skipped=FrameGlowShape.Build(monitor,false,1,960,1,[lower]);
            Assert(skipped.IsEmpty(),"parts low on the screen are left out");
            var shortEdge=FrameGlowShape.Build(monitor,true,.4,960,1,[]);
            Assert(shortEdge.FillContains(new Point(960,-2))&&!shortEdge.FillContains(new Point(40,-2)),"edge length");
            var scene=new FrameGlowScene();
            scene.Build(region,new Rect(0,0,1920,140),1,FrameGlowLook.From(new Settings(),accent),18);
            scene.Animate(0,null,false);scene.Animate(.5,.8,false);
            Assert(!scene.Empty&&scene.Strength>0,"scene draws");
            var visual=new DrawingVisual();using(var dc=visual.RenderOpen())dc.DrawDrawing(scene.Drawing);
            var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(1920,140,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);
            byte Alpha(int x,int y){var px=new byte[4];bitmap.CopyPixels(new Int32Rect(x,y,1,1),px,4,0);return px[3];}
            Assert(Alpha(960,10)==0,"nothing drawn inside the island");
            Assert(Alpha(960,40)>0&&Alpha(300,2)>0,"light under the island and along the edge");
            scene.SetColors([Colors.Red,Colors.Blue]);Assert(scene.Blending,"colors fade");
            for(int i=1;i<200;i++)scene.Animate(.5+i/30.0,null,false);
            Assert(!scene.Blending,"fade ends");
        });
        test("Frame glow edge is a soft ribbon that wraps the island and fades at its ends",()=>
        {
            var monitor=new Rect(0,0,1920,1080);
            var island=IslandGeometry.Create(260,40,18,true,830);
            var look=FrameGlowLook.From(new Settings{FrameGlowBrightness=100},accent);
            var area=new Rect(0,0,1920,FrameGlowScene.RibbonHeight(look,1));
            var scene=new FrameGlowScene();
            scene.Build(FrameGlowShape.Build(monitor,true,1,960,1,[island]),area,1,look,18,FrameGlowShape.Band(monitor,1,960,1,island.Bounds,[island]));
            scene.Animate(5,null,false);
            int rows=(int)area.Height;
            var visual=new DrawingVisual();using(var dc=visual.RenderOpen())dc.DrawDrawing(scene.Drawing);
            var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(1920,rows,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);
            var px=new byte[1920*rows*4];bitmap.CopyPixels(px,1920*4,0);
            int Alpha(int x,int y)=>px[(y*1920+x)*4+3];
            int Peak(int x){int best=0;for(int y=0;y<rows;y++)if(Alpha(x,y)>Alpha(x,best))best=y;return best;}
            Assert(Alpha(400,Peak(400))>60,"ribbon is visible");
            Assert(Alpha(2,Peak(400))<8&&Alpha(1917,Peak(400))<8,"ends fade out");
            Assert(Alpha(400,rows-1)<8,"bottom fades out");
            Assert(Alpha(960,20)==0,"nothing drawn inside the island");
            Assert(Peak(960)>40,"ribbon passes under the island");
            int jump=0;for(int y=1;y<rows;y++)jump=Math.Max(jump,Math.Abs(Alpha(400,y)-Alpha(400,y-1)));
            Assert(jump<24,"no hard line, jump "+jump);
        });
        test("TEMP ribbon previews",()=>
        {
            var folder=Environment.GetEnvironmentVariable("MAYBI_PREVIEW_DIR");
            if(string.IsNullOrEmpty(folder))return;
            System.IO.Directory.CreateDirectory(folder);
            var monitor=new Rect(0,0,1920,1080);
            void Save(string name,Settings s,double time,double? music,Color top,Color bottom,Rect islandRect)
            {
                var island=IslandGeometry.Create(islandRect.Width,islandRect.Height,18,true,islandRect.Left);
                var look=FrameGlowLook.From(s,accent);
                double height=Math.Ceiling(Math.Max(FrameGlowScene.RibbonHeight(look,1),island.Bounds.Bottom+look.Spread*1.15+6));
                var area=new Rect(0,0,1920,height);
                var scene=new FrameGlowScene();
                scene.Build(FrameGlowShape.Build(monitor,true,s.FrameGlowEdgeSpan/100.0,960,1,[island]),area,1,look,22,FrameGlowShape.Band(monitor,s.FrameGlowEdgeSpan/100.0,960,1,island.Bounds,[island]));
                scene.Animate(time,music,false);
                var visual=new DrawingVisual();
                using(var dc=visual.RenderOpen())
                {
                    dc.DrawRectangle(new LinearGradientBrush(top,bottom,90),null,new Rect(0,0,1920,260));
                    dc.DrawDrawing(scene.Drawing);
                    dc.DrawGeometry(Brushes.Black,null,island);
                }
                var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(1920,260,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);
                var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using var file=System.IO.File.Create(System.IO.Path.Combine(folder,name+".png"));png.Save(file);
            }
            var night=Color.FromRgb(14,23,37);var deep=Color.FromRgb(19,19,39);
            var small=new Rect(830,0,260,40);
            foreach(var preset in FrameGlowPresets.All)Save(preset.Id,new Settings{FrameGlowPreset=preset.Id},6,null,night,deep,small);
            Save("Aurora-later",new Settings(),11,null,night,deep,small);
            Save("Aurora-music",new Settings(),6,1,night,deep,small);
            Save("Aurora-light-wallpaper",new Settings(),6,null,Color.FromRgb(214,224,238),Color.FromRgb(240,236,230),small);
            Save("Aurora-open-island",new Settings(),6,null,night,deep,new Rect(660,0,600,200));
            Save("Aurora-short-edge",new Settings{FrameGlowEdgeSpan=40},6,null,night,deep,small);
        });
        test("Frame glow settings reset, export and undo with their page",()=>
        {
            var keys=typeof(Settings).GetProperties().Where(property=>property.Name.StartsWith("FrameGlow")&&property.CanWrite).Select(property=>property.Name).ToArray();
            Assert(keys.Length==21,"property count");
            Assert(keys.All(key=>PreferenceReset.Categories["FrameGlow"].Contains(key)),"reset");
            Assert(keys.All(key=>CustomizationProfile.CustomizationKeys.Contains(key)),"export");
            Assert(SettingsWindow.AuditCategories.Single(c=>c.Id=="FrameGlow").Group=="Desktop","page");
        });
    }
}

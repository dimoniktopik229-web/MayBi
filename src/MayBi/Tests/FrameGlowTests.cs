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
                var picture=FrameGlowPreview.Picture(look,new(180,76),.62,["Edge","Island"],1);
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
        test("Frame glow views start at the edge, go around the island and capsules and fade out softly",()=>
        {
            var monitor=new Rect(0,0,1920,1080);
            var island=IslandGeometry.Create(260,40,18,true,830);
            var capsule=new RectangleGeometry(new Rect(1200,-20,110,54),17,17);
            foreach(var form in Settings.FrameGlowForms)
            {
                var look=FrameGlowLook.From(new Settings{FrameGlowBrightness=100,FrameGlowForm=form},accent);
                Assert(look.Form==form,"form "+form);
                var area=new Rect(0,0,1920,Math.Ceiling(FrameGlowScene.FieldHeight(look,1)));
                var scene=new FrameGlowScene();
                scene.Build(FrameGlowShape.Build(monitor,true,1,960,1,[island,capsule]),area,1,look,18,FrameGlowShape.Band(monitor,1,960,1,island.Bounds,[island,capsule]));
                scene.Animate(5,null,false);
                int rows=(int)area.Height;
                var visual=new DrawingVisual();using(var dc=visual.RenderOpen())dc.DrawDrawing(scene.Drawing);
                var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(1920,rows,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);
                var px=new byte[1920*rows*4];bitmap.CopyPixels(px,1920*4,0);
                int Alpha(int x,int y)=>px[(y*1920+x)*4+3];
                Assert(Alpha(400,2)>20,form+": light starts right at the edge, "+Alpha(400,2));
                Assert(Alpha(400,rows-1)<8,form+": bottom fades out");
                Assert(Alpha(960,20)==0&&Alpha(1255,20)==0,form+": nothing drawn inside the island or the capsule");
                Assert(Alpha(960,48)>0&&Alpha(1255,40)>0,form+": light goes around under the island and the capsule");
                int jump=0;for(int y=8;y<rows;y++)jump=Math.Max(jump,Math.Abs(Alpha(400,y)-Alpha(400,y-1)));
                Assert(jump<24,form+": no hard line, jump "+jump);
            }
            var standing=new FrameGlowScene();
            standing.Build(FrameGlowShape.Build(monitor,true,1,960,1,[island]),new Rect(0,0,1920,160),1,FrameGlowLook.From(new Settings(),accent),18);
            standing.Animate(1,null,true);int painted=standing.Paints;
            standing.Animate(2,null,true);standing.Animate(3,null,true);
            Assert(standing.Paints==painted,"a glow that does not move is not computed again, "+(standing.Paints-painted));
            standing.SetColors([Colors.Red,Colors.Lime,Colors.Blue]);standing.Animate(4,null,true);
            Assert(standing.Paints>painted,"new colors are painted");
            var half=new FrameGlowScene();var calm=FrameGlowLook.From(new Settings(),accent);
            half.Build(FrameGlowShape.Build(monitor,true,.4,960,1,[]),new Rect(0,0,1920,160),1,calm,18,FrameGlowShape.Band(monitor,.4,960,1,Rect.Empty,[]));
            half.Animate(5,null,false);
            var picture=new DrawingVisual();using(var dc=picture.RenderOpen())dc.DrawDrawing(half.Drawing);
            var shot=new System.Windows.Media.Imaging.RenderTargetBitmap(1920,160,96,96,PixelFormats.Pbgra32);shot.Render(picture);
            byte At(int x,int y){var one=new byte[4];shot.CopyPixels(new Int32Rect(x,y,1,1),one,4,0);return one[3];}
            Assert(At(960,2)>20&&At(40,2)<8,"a shorter edge lights only its middle");
        });
        test("Frame glow settings reset, export and undo with their page",()=>
        {
            var keys=typeof(Settings).GetProperties().Where(property=>property.Name.StartsWith("FrameGlow")&&property.CanWrite).Select(property=>property.Name).ToArray();
            Assert(keys.Length==23,"property count");
            Assert(keys.All(key=>PreferenceReset.Categories["FrameGlow"].Contains(key)),"reset");
            // The program list is personal: it stays out of layout files (see PageFunctionTests).
            Assert(keys.All(key=>CustomizationProfile.CustomizationKeys.Contains(key)!=(key==nameof(Settings.FrameGlowExcludedApps))),"export");
            Assert(SettingsWindow.AuditCategories.Single(c=>c.Id=="FrameGlow").Group=="Desktop","page");
        });
    }
}

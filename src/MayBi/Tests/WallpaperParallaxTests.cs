using System;
using System.Drawing;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class WallpaperParallaxTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string reason){if(!value)throw new Exception(reason);}
        static byte[] Picture(int width,int height,Func<int,int,(byte R,byte G,byte B)> color)
        {
            var pixels=new byte[width*height*4];
            for(int y=0;y<height;y++)for(int x=0;x<width;x++){var (r,g,b)=color(x,y);int at=(y*width+x)*4;pixels[at]=b;pixels[at+1]=g;pixels[at+2]=r;pixels[at+3]=255;}
            return pixels;
        }
        test("Parallax depth is a smooth 0–1 map that puts pale sky far and the ground near",()=>
        {
            const int width=96,height=54;
            // Pale blue sky on top, a dark detailed field below.
            var landscape=Picture(width,height,(x,y)=>y<height/2?((byte)170,(byte)200,(byte)240):((x+y)%3==0?((byte)30,(byte)90,(byte)20):((byte)60,(byte)130,(byte)40)));
            var depth=ParallaxDepth.Estimate(landscape,width,height,width*4);
            Assert(depth.Values.All(v=>v>=0&&v<=1&&float.IsFinite(v)),"Depth left the 0–1 range.");
            Assert(depth.Values.Max()-depth.Values.Min()>.5,"Depth was nearly flat for a picture with clear cues.");
            double sky=Enumerable.Range(0,width).Average(x=>depth.Sample(x/(double)(width-1),.1));
            double ground=Enumerable.Range(0,width).Average(x=>depth.Sample(x/(double)(width-1),.92));
            Assert(ground>sky+.3,"The ground was not nearer than the sky.");
            double jump=0;for(int y=1;y<height;y++)for(int x=0;x<width;x++)jump=Math.Max(jump,Math.Abs(depth.Values[y*width+x]-depth.Values[(y-1)*width+x]));
            Assert(jump<.2,"Depth had a hard edge that would tear the picture.");
            var plain=ParallaxDepth.Estimate(Picture(width,height,(_,_)=>((byte)128,(byte)128,(byte)128)),width,height,width*4);
            Assert(plain.Sample(.5,1)>.9&&plain.Sample(.5,0)<.1,"A plain picture did not fall back to a gentle floor.");
            bool rejected=false;try{ParallaxDepth.Estimate(new byte[8],4,4,16);}catch(ArgumentException){rejected=true;}
            Assert(rejected,"A short pixel buffer was accepted.");
        });
        test("Parallax overscan keeps every picture edge off the display for any pointer position",()=>
        {
            var depth=ParallaxDepth.Estimate(Picture(64,36,(x,y)=>((byte)(x*4),(byte)(y*7),(byte)(255-x*3))),64,36,256);
            foreach(string style in ParallaxOptions.Styles)
            foreach(double strength in new[]{.05,.45,1})
            foreach(double aspect in new[]{16d/9,21d/9,4d/3,9d/16})
            foreach(bool invert in new[]{false,true})
            {
                var options=new ParallaxOptions(style,strength,.5,invert);
                var mesh=ParallaxGeometry.Build(aspect,3d/2,false,depth,options);
                Assert(mesh.Overscan>=1&&mesh.Overscan<=ParallaxGeometry.MaxOverscan,"Overscan left its range: "+style);
                Assert(mesh.Positions.Length==(mesh.Columns+1)*(mesh.Rows+1)&&mesh.Indices.Length==mesh.Columns*mesh.Rows*6&&mesh.Indices.All(i=>i>=0&&i<mesh.Positions.Length),"The mesh is malformed.");
                Assert(mesh.TextureCoordinates.All(t=>t.X>=0&&t.X<=1&&t.Y>=0&&t.Y<=1),"Texture coordinates left the picture.");
                foreach(var (x,y) in ParallaxGeometry.Extremes.Concat(new[]{(0d,0d),(.3,-.7)}))
                {
                    var camera=ParallaxGeometry.Camera(options,aspect,x,y);
                    for(int i=0;i<=mesh.Columns;i++)
                    {
                        Assert(ParallaxGeometry.Project(camera,mesh.Positions[i],aspect).Y>=.5-1e-6,"The top edge showed: "+style+" "+strength+" "+aspect);
                        Assert(ParallaxGeometry.Project(camera,mesh.Positions[mesh.Rows*(mesh.Columns+1)+i],aspect).Y<=-.5+1e-6,"The bottom edge showed: "+style);
                    }
                    for(int j=0;j<=mesh.Rows;j++)
                    {
                        Assert(ParallaxGeometry.Project(camera,mesh.Positions[j*(mesh.Columns+1)],aspect).X<=-aspect/2+1e-6,"The left edge showed: "+style);
                        Assert(ParallaxGeometry.Project(camera,mesh.Positions[j*(mesh.Columns+1)+mesh.Columns],aspect).X>=aspect/2-1e-6,"The right edge showed: "+style);
                    }
                }
            }
        });
        test("Parallax at rest shows the picture undistorted, and near parts move further than far ones",()=>
        {
            const double aspect=16d/9;
            var depth=ParallaxDepth.Estimate(Picture(64,36,(x,y)=>y<18?((byte)200,(byte)210,(byte)230):((byte)(40+x),(byte)80,(byte)30)),64,36,256);
            var options=new ParallaxOptions("Depth",.6,.5,false);
            var mesh=ParallaxGeometry.Build(aspect,aspect,false,depth,options);
            var rest=ParallaxGeometry.Camera(options,aspect,0,0);
            for(int j=0;j<=mesh.Rows;j+=4)for(int i=0;i<=mesh.Columns;i+=4)
            {
                int at=j*(mesh.Columns+1)+i;var screen=ParallaxGeometry.Project(rest,mesh.Positions[at],aspect);
                double expectedX=(i/(double)mesh.Columns-.5)*aspect*mesh.Overscan,expectedY=(.5-j/(double)mesh.Rows)*mesh.Overscan;
                Assert(Math.Abs(screen.X-expectedX)<1e-6&&Math.Abs(screen.Y-expectedY)<1e-6,"The resting view bent the picture.");
            }
            var moved=ParallaxGeometry.Camera(options,aspect,1,0);
            int far=0*(mesh.Columns+1)+mesh.Columns/2,near=mesh.Rows*(mesh.Columns+1)+mesh.Columns/2;
            double farShift=Math.Abs(ParallaxGeometry.Project(moved,mesh.Positions[far],aspect).X-ParallaxGeometry.Project(rest,mesh.Positions[far],aspect).X);
            double nearShift=Math.Abs(ParallaxGeometry.Project(moved,mesh.Positions[near],aspect).X-ParallaxGeometry.Project(rest,mesh.Positions[near],aspect).X);
            Assert(nearShift>farShift*1.15,"Near parts did not move further than far ones.");
            var flat=ParallaxGeometry.Build(aspect,aspect,false,depth,options with {Style="Flat"});
            Assert(flat.Positions.All(p=>p.Z==0),"The layer style bent the picture.");
            var crop=ParallaxGeometry.Crop(aspect,4d/3,false);
            Assert(Math.Abs(crop.Width-1)<1e-9&&Math.Abs(crop.Height-.75)<1e-9&&Math.Abs(crop.Y-.125)<1e-9,"Fill did not crop a 4:3 picture like Windows.");
            Assert(ParallaxGeometry.Crop(aspect,4d/3,true)==new System.Windows.Rect(0,0,1,1),"Stretch cropped the picture.");
            var inverted=ParallaxGeometry.Camera(options with {Invert=true},aspect,1,0);
            Assert(Math.Abs(inverted.Position.X+moved.Position.X)<1e-9,"Reverse direction did not flip the movement.");
        });
        test("Parallax motion eases toward the pointer at any frame rate and settles to stop drawing",()=>
        {
            var bounds=new Rectangle(1920,0,2560,1440);
            Assert(ParallaxMotion.Offset(bounds,1920+1280,720)==(0,0),"The middle of the display was not the rest point.");
            Assert(ParallaxMotion.Offset(bounds,0,-500)==(-1,-1)&&ParallaxMotion.Offset(bounds,9000,9000)==(1,1),"A pointer on another display was not clamped.");
            Assert(ParallaxMotion.Offset(new Rectangle(0,0,0,0),5,5)==(0,0),"An empty display moved the picture.");
            double Run(double fps,double seconds)
            {
                var motion=new ParallaxMotion();motion.Target(1,0);
                for(int frame=0;frame<(int)(seconds*fps);frame++)motion.Step(1/fps,.3);
                return motion.X;
            }
            Assert(Math.Abs(Run(60,.3)-Run(144,.3))<.03,"Smoothing depended on the frame rate.");
            Assert(Run(60,.3)>.55&&Run(60,.3)<.7,"Smoothing did not cover about two thirds of the way in one time constant.");
            var settle=new ParallaxMotion();settle.Target(.8,-.4);int frames=0;
            while(settle.Step(1/60d,.2)&&frames<1000)frames++;
            Assert(frames<200&&settle.X==.8&&settle.Y==-.4,"The picture never settled, so frames would keep drawing.");
            var instant=new ParallaxMotion();instant.Target(.5,.5);Assert(!instant.Step(1/60d,0)&&instant.X==.5,"Zero smoothness did not follow at once.");
            instant.Target(double.NaN,5);Assert(instant.TargetX==0&&instant.TargetY==1,"An invalid pointer offset was accepted.");
            var gentle=ParallaxOptions.From(new Settings{WallpaperParallaxStrength=5,WallpaperParallaxSmoothness=0});
            var strong=ParallaxOptions.From(new Settings{WallpaperParallaxStrength=100,WallpaperParallaxSmoothness=100});
            Assert(gentle.MaxShift<strong.MaxShift&&gentle.MaxTiltDegrees<strong.MaxTiltDegrees&&gentle.TimeConstant<strong.TimeConstant,"Strength and smoothness did not scale the motion.");
        });
        test("Parallax settings default off, normalize, and stay out of the desktop until turned on",()=>
        {
            var fresh=new Settings();
            Assert(!fresh.WallpaperParallaxEnabled&&fresh.WallpaperParallaxStyle=="Depth"&&fresh.WallpaperParallaxStrength==45&&fresh.WallpaperParallaxSmoothness==60&&!fresh.WallpaperParallaxInvert&&fresh.WallpaperParallaxPauseBattery,"Parallax defaults changed.");
            var odd=JsonSerializer.Deserialize<Settings>("{\"WallpaperParallaxStyle\":\"Wobble\",\"WallpaperParallaxStrength\":900,\"WallpaperParallaxSmoothness\":-4}")!;odd.NormalizeWallpapers();
            Assert(odd.WallpaperParallaxStyle=="Depth"&&odd.WallpaperParallaxStrength==100&&odd.WallpaperParallaxSmoothness==0,"Invalid parallax settings were kept.");
            Assert(ParallaxOptions.From(new Settings{WallpaperParallaxStyle="Tilt",WallpaperParallaxInvert=true})==new ParallaxOptions("Tilt",.45,.6,true),"Settings did not become parallax options.");

            using var files=new WallpaperTests.Fixture();
            var image=WallpaperLibraryService.Import(files.File("parallax.png"));var video=WallpaperLibraryService.Import(files.File("clip.mp4"));
            var settings=new Settings{WallpaperLibrary=new(){image,video}};
            var desktop=new WallpaperTests.FakeDesktop();using var manager=new WallpaperController(settings,_=>{},desktop);
            manager.Apply(image,desktop.Displays,"Fill",0);
            Assert(desktop.Images.Count==2&&desktop.Parallax.Count==0&&!manager.ParallaxRunning,"Parallax started while it was off.");
            settings.WallpaperParallaxEnabled=true;settings.WallpaperParallaxStyle="Tilt";manager.SettingsChanged();
            Assert(desktop.Parallax.Count==2&&desktop.Parallax.All(p=>p.Placement=="Fill"&&p.Path==image.Path&&p.Surface.Parallax?.Style=="Tilt")&&manager.ParallaxRunning,"Turning parallax on did not start it over the current picture.");
            Assert(manager.PlaybackStatus=="Parallax wallpaper follows the pointer.","Playback status did not describe parallax.");
            settings.WallpaperParallaxStrength=90;manager.SettingsChanged();
            Assert(desktop.Parallax.Count==2&&desktop.Parallax.All(p=>Math.Abs(p.Surface.Parallax!.Strength-.9)<1e-9),"A strength change reopened or skipped the running parallax.");
            desktop.OnBattery=true;manager.Tick();
            Assert(desktop.Parallax.All(p=>p.Surface.Paused),"Parallax kept drawing on battery power.");
            settings.WallpaperParallaxPauseBattery=false;manager.SettingsChanged();
            Assert(desktop.Parallax.All(p=>!p.Surface.Paused),"Parallax stayed paused after its battery rule was turned off.");
            settings.ReduceMotion=true;manager.Tick();
            Assert(desktop.Parallax.All(p=>p.Surface.Paused),"Parallax moved while Reduce motion was on.");
            settings.ReduceMotion=false;
            manager.Apply(video,new[]{desktop.Displays[0]},"Fill",0);
            Assert(!desktop.Parallax[0].Surface.Disposed&&desktop.Parallax[0].Surface.Paused,"Parallax left the display bare before the video had a picture.");
            desktop.Videos[0].Opened=true;manager.Tick();
            Assert(desktop.Parallax[0].Surface.Disposed&&!desktop.Parallax[1].Surface.Disposed&&desktop.Videos.Count==1,"A video did not replace parallax on its own display only.");
            manager.Apply(image,new[]{desktop.Displays[1]},"Center",0);
            Assert(desktop.Parallax[1].Surface.Disposed&&desktop.Parallax.Count==2,"Parallax ran over a centered picture.");
            manager.Apply(image,new[]{desktop.Displays[1]},"Stretch",0);
            Assert(desktop.Parallax.Count==3&&desktop.Parallax[2].Placement=="Stretch","Parallax did not start for a stretched picture.");
            settings.WallpaperParallaxEnabled=false;manager.SettingsChanged();
            Assert(desktop.Parallax.All(p=>p.Surface.Disposed)&&!desktop.Videos[0].Disposed,"Turning parallax off left it running or stopped the video.");

            var restart=new Settings{WallpaperEnabled=true,WallpaperParallaxEnabled=true,WallpaperLibrary=new(){image},WallpaperAssignments=new(){new(){EntryId=image.Id,Monitor="left",Placement="Fill"}}};
            var second=new WallpaperTests.FakeDesktop();using var resumed=new WallpaperController(restart,_=>{},second);resumed.Start();
            Assert(second.Images.Count==0&&second.Parallax.Count==1,"Startup did not resume parallax without reapplying the Windows picture.");
        });
    }
}

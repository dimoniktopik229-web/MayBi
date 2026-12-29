using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
namespace MayBi;
internal static class CursorTrailTests
{
    internal static void Run(Action<string,Action> test)
    {
        void Assert(bool condition,string reason="Cursor trail invariant failed"){if(!condition)throw new Exception(reason);}
        var accent=Color.FromRgb(90,140,220);
        test("Cursor trail is off by default and odd values are cleaned up",()=>
        {
            var fresh=new Settings();fresh.Normalize();
            Assert(!fresh.CursorTrailEnabled&&fresh.CursorTrailPreset=="Neon"&&fresh.CursorTrailFrameRate==60&&fresh.CursorTrailPauseGames&&fresh.CursorTrailPauseFullscreen,"defaults");
            var odd=new Settings{CursorTrailPreset="Plasma",CursorTrailColor="#12",CursorTrailLength=1000,CursorTrailSize=1,CursorTrailOpacity=0,CursorTrailDensity=999,CursorTrailClick="Boom",CursorTrailFrameRate=144};
            odd.Normalize();
            Assert(odd.CursorTrailPreset=="Neon"&&odd.CursorTrailColor==""&&odd.CursorTrailLength==300&&odd.CursorTrailSize==50&&odd.CursorTrailOpacity==20&&odd.CursorTrailDensity==200&&odd.CursorTrailClick=="Preset"&&odd.CursorTrailFrameRate==120,"normalize");
            var hex=new Settings{CursorTrailColor=" #ff00aa "};hex.Normalize();Assert(hex.CursorTrailColor=="#ff00aa","hex color kept");
        });
        test("The cursor trail looks around only while it is on, also when it is paused",()=>
        {
            bool contrast=Accessibility.HighContrast;double text=Accessibility.TextScale;
            var app=ControllerTests.BareApp(new Settings{CursorTrailEnabled=true,AccessibilityHighContrast=true});
            Accessibility.Configure(app.Settings);
            try
            {
                using var trail=new CursorTrailController(app);
                var policy=ControllerTests.Timer(trail,"policy");
                for(int round=0;round<3;round++)
                {
                    app.Settings.CursorTrailEnabled=true;trail.SettingsChanged();
                    Assert(policy.IsEnabled&&trail.PauseReason=="Contrast"&&trail.WindowCount==0,"a paused trail stopped watching for the end of its pause");
                    app.Settings.CursorTrailEnabled=false;trail.SettingsChanged();
                    Assert(!policy.IsEnabled&&trail.PauseReason=="Off","a trail that is off still looks around every second");
                }
            }
            finally{Accessibility.Configure(new Settings{AccessibilityHighContrast=contrast,AccessibilityTextScale=text});}
        });
        test("Cursor trail presets are distinct and each one draws",()=>
        {
            Assert(CursorTrailPresets.All.Length>=20,"many presets");
            Assert(CursorTrailPresets.All.Select(preset=>preset.Id).Distinct().Count()==CursorTrailPresets.All.Length,"unique ids");
            foreach(var preset in CursorTrailPresets.All)
            {
                Assert(preset.Colors.All(text=>text=="Accent"||CursorTrailPresets.ParseColor(text)!=null),"colors of "+preset.Id);
                var look=CursorTrailLook.From(new Settings{CursorTrailPreset=preset.Id},accent);
                Assert(look.Colors.Length>0&&look.Life>0,"look of "+preset.Id);
                var picture=CursorTrailEngine.Snapshot(look,92,46);
                Assert(picture.PixelWidth==184&&picture.PixelHeight==92,"snapshot of "+preset.Id);
                var pixels=new byte[picture.PixelWidth*picture.PixelHeight*4];picture.CopyPixels(pixels,picture.PixelWidth*4,0);
                bool painted=false;for(int i=3;i<pixels.Length;i+=4)if(pixels[i]>0){painted=true;break;}
                Assert(painted,"snapshot draws "+preset.Id);
            }
        });
        test("Cursor trail color choices resolve to real colors",()=>
        {
            var chosen=CursorTrailLook.From(new Settings{CursorTrailPreset="Rainbow",CursorTrailColor="#FF0000"},accent);
            Assert(!chosen.Rainbow&&chosen.Colors[1]==Color.FromRgb(255,0,0),"one color wins over rainbow");
            var followed=CursorTrailLook.From(new Settings{CursorTrailPreset="Neon",CursorTrailColor="Accent"},accent);
            Assert(followed.Colors[1]==accent,"accent");
            var own=CursorTrailLook.From(new Settings{CursorTrailPreset="Accent"},accent);
            Assert(own.Colors[1]==accent,"accent preset");
            var click=CursorTrailLook.From(new Settings{CursorTrailPreset="Neon",CursorTrailClick="None"},accent);
            Assert(click.Click==TrailClick.None,"click off");
        });
        test("Cursor trail engine follows, fades and breaks on jumps",()=>
        {
            var look=CursorTrailLook.From(new Settings{CursorTrailPreset="Neon"},accent);
            var engine=new CursorTrailEngine(look);
            double now=0;
            for(int i=0;i<30;i++){now=i/60.0;engine.Move(new Point(100+i*6,200),now,1);engine.Step(now);}
            Assert(engine.Active&&engine.SampleCount>10,"samples");
            var bounds=engine.Bounds();Assert(!bounds.IsEmpty&&bounds.Contains(new Point(150,200)),"bounds");
            // A far jump starts a new stroke instead of a straight streak across the screen.
            engine.Move(new Point(3000,200),now+.01,1);engine.Step(now+.01);
            Assert(engine.Bounds().Width<4000,"jump");
            engine.Click(new Point(3000,200),now+.02,1,false);Assert(engine.WaveCount==1,"click ring");
            engine.Step(now+5);Assert(!engine.Active&&engine.Bounds().IsEmpty,"fades away");
            var visual=new DrawingVisual();using(var dc=visual.RenderOpen())engine.Render(dc,now+5);
        });
        test("Cursor trail particles stay within their limit",()=>
        {
            var engine=new CursorTrailEngine(CursorTrailLook.From(new Settings{CursorTrailPreset="Fire",CursorTrailDensity=200},accent));
            double now=0;
            for(int i=0;i<600;i++){now=i/120.0;engine.Move(new Point(400+Math.Sin(i*.1)*300,300+Math.Cos(i*.13)*200),now,2);engine.Step(now);}
            Assert(engine.ParticleCount>0&&engine.ParticleCount<=CursorTrailEngine.MaxParticles,"limit");
            var burst=new CursorTrailEngine(CursorTrailLook.From(new Settings{CursorTrailPreset="Confetti"},accent));
            burst.Click(new Point(10,10),0,1,true);Assert(burst.ParticleCount>0&&burst.WaveCount>0,"burst");
        });
        test("Cursor trail settings reset, export and undo with the Cursors page",()=>
        {
            var keys=typeof(Settings).GetProperties().Where(property=>property.Name.StartsWith("CursorTrail")&&property.CanWrite).Select(property=>property.Name).ToArray();
            Assert(keys.Length==13,"property count");
            Assert(keys.All(key=>PreferenceReset.Categories["Cursors"].Contains(key)),"reset");
            Assert(keys.All(key=>CustomizationProfile.CustomizationKeys.Contains(key)),"export");
        });
        test("MayBi cursor files hold every display size and set the Windows pointer size",()=>
        {
            Assert(CursorArt.CursorFileSizes(32).SequenceEqual(new[]{32,40,48,56,64,80,96}),"sizes");
            Assert(CursorArt.CursorFileSizes(128).Max()<=256,"cap");
            var bytes=CursorArt.CursorFile("Arrow",CursorArt.ShapeFor("Rounded"),CursorArt.PaletteFor("Glass"),32,true,accent);
            Assert(BitConverter.ToInt16(bytes,2)==2&&BitConverter.ToInt16(bytes,4)==7,"header");
            string folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"maybi-cursor-size-test-"+Guid.NewGuid().ToString("N"));
            try
            {
                var target=new MemoryCursorTarget();target.Values["Arrow"]="old.cur";
                var scheme=new CursorScheme(folder,target);
                var settings=new Settings{CursorStyle="Rounded",CursorPalette="Glass",CursorSize=64};
                Assert(scheme.Sync(settings,accent)&&target.Values[CursorScheme.BaseSize]=="64","pointer size set");
                settings.CursorStyle="Windows";Assert(scheme.Sync(settings,accent)&&!target.Values.ContainsKey(CursorScheme.BaseSize)&&target.Values["Arrow"]=="old.cur","pointer size restored");
                target.Values[CursorScheme.BaseSize]="48";
                settings.CursorStyle="Classic";scheme.Sync(settings,accent);settings.CursorStyle="Windows";scheme.Sync(settings,accent);
                Assert(target.Values[CursorScheme.BaseSize]=="48","own pointer size comes back");
            }
            finally{try{System.IO.Directory.Delete(folder,true);}catch{}}
        });
        test("Every picture cursor set draws every role and moves where the theme does",()=>
        {
            Assert(CursorSets.All.Length==16&&CursorSets.All.All(set=>CursorSets.Groups.Contains(set.Group)),"sets");
            foreach(var set in CursorSets.All)foreach(var (role,_) in CursorArt.Roles)
            {
                var image=CursorSets.Render(set.Id,role,32,false);var pixels=new byte[32*32*4];image.CopyPixels(pixels,32*4,0);
                Assert(pixels.Where((_,index)=>index%4==3).Any(alpha=>alpha>60),"empty "+set.Id+" "+role);
            }
            var arrow=CursorSets.CursorFile("BibataAmber","Arrow",32,true);
            Assert(arrow.Extension==".cur"&&BitConverter.ToInt16(arrow.Data,2)==2&&BitConverter.ToInt16(arrow.Data,4)==7,"still");
            var wait=CursorSets.CursorFile("Breeze","Wait",32,true);
            Assert(wait.Extension==".ani"&&System.Text.Encoding.ASCII.GetString(wait.Data,8,4)=="ACON"&&BitConverter.ToInt32(wait.Data,4)==wait.Data.Length-8,"animated");
            string file=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"maybi-"+Guid.NewGuid().ToString("N")+".ani");
            try{System.IO.File.WriteAllBytes(file,wait.Data);Assert(CursorOwn.Preview(file,32).PixelWidth>0,"Windows loads the animation");}
            finally{System.IO.File.Delete(file);}
        });
        test("Picture sets, a random set and own cursor files apply and restore the Windows scheme",()=>
        {
            string folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"maybi-cursor-sets-"+Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(folder);
            try
            {
                var target=new MemoryCursorTarget();target.Values["Arrow"]="old.cur";target.Values["Hand"]="old-hand.cur";
                var scheme=new CursorScheme(folder,target);
                var settings=new Settings{CursorStyle="ComixBlue",CursorSize=32};settings.Normalize();
                Assert(settings.CursorStyle=="ComixBlue"&&scheme.Sync(settings,accent)&&target.Values["Wait"]!.EndsWith(".ani")&&System.IO.File.Exists(target.Values["Arrow"]),"set");
                Assert(!scheme.Sync(settings,accent),"applied once");
                settings.CursorStyle=CursorSets.RandomStyle;settings.Normalize();
                Assert(CursorSets.Has(CursorScheme.Style(settings)),"random resolves");
                string before=CursorSets.Session;Assert(CursorSets.Shuffle()!=before,"shuffle changes the set");

                string picture=System.IO.Path.Combine(folder,"mine.png");
                using(var stream=System.IO.File.Create(picture))
                {var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(CursorSets.Render("DmzWhite","Arrow",64,false)));encoder.Save(stream);}
                settings.CursorStyle=CursorSets.OwnStyle;settings.CursorOwnFiles.Clear();
                Assert(CursorScheme.Style(settings)=="Windows","no files means Windows");
                settings.CursorOwnFiles["Arrow"]=CursorOwn.Import(folder,picture);settings.CursorOwnFiles["Bogus"]="x.png";settings.CursorOwnFiles["Wait"]="..\\x.cur";settings.Normalize();
                Assert(settings.CursorOwnFiles.Count==1&&scheme.Sync(settings,accent),"own file");
                Assert(target.Values["Arrow"]!.EndsWith("Arrow.cur")&&target.Values["Hand"]=="old-hand.cur","other roles stay with Windows");
                string bad=System.IO.Path.Combine(folder,"bad.cur");System.IO.File.WriteAllText(bad,"not a cursor");
                bool refused=false;try{CursorOwn.Import(folder,bad);}catch(System.IO.InvalidDataException){refused=true;}Assert(refused,"broken file refused");
                settings.CursorStyle="Windows";Assert(scheme.Sync(settings,accent)&&target.Values["Arrow"]=="old.cur"&&target.Values["Hand"]=="old-hand.cur","restored");
            }
            finally{try{System.IO.Directory.Delete(folder,true);}catch{}}
        });
    }
}

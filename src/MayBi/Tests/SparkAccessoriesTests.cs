using System;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class SparkAccessoriesTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string reason){if(!value)throw new Exception(reason);}
        var now=new DateTimeOffset(2027,1,15,12,0,0,TimeSpan.Zero);
        static WeatherSnapshot Reading(int code,double temperature,DateTimeOffset updated,bool day=true,string units="Celsius")
            =>new(){Key="1.00000,2.00000|"+units,Code=code,Temperature=temperature,Day=day,Updated=updated};

        test("Spark's automatic accessory follows holidays, then the weather, then the season",()=>
        {
            var s=new Settings();s.Normalize();
            string? At(int month,int day,WeatherSnapshot? weather=null)=>SparkAccessories.Resolve(s,new DateTime(2027,month,day,12,0,0),now,weather);
            Assert(s.PetSparkAccessories&&s.PetSparkAccessoryMode=="Auto","Accessories are not on and automatic by default.");
            Assert(At(12,20)=="NewYear"&&At(12,31)=="NewYear"&&At(1,10)=="NewYear","The New Year hat does not cover 20 December to 10 January.");
            Assert(At(2,14)=="Heart"&&At(3,8)=="Flower"&&At(10,25)=="Witch"&&At(11,1)=="Witch","A holiday accessory is missing.");
            Assert(At(12,19)=="Winter"&&At(1,11)=="Winter"&&At(4,10)=="Flower"&&At(7,10)=="Straw"&&At(10,1)=="Autumn","Seasons pick the wrong accessory in the north.");
            s.WeatherLatitude=-33.9;
            Assert(At(7,10)=="Winter"&&At(1,20)=="Straw"&&At(10,1)=="Flower","Seasons are not turned around south of the equator.");
            s.WeatherLatitude=55.7;
            Assert(At(1,20,Reading(71,-3,now))=="Snow","Snowfall does not put snow on Spark.");
            Assert(At(7,10,Reading(61,18,now))=="Rain"&&At(7,10,Reading(95,22,now))=="Rain","Rain or a storm does not give Spark her rain hat.");
            Assert(At(4,10,Reading(0,-4,now))=="Winter","Frost does not give Spark a beanie and scarf.");
            Assert(At(5,10,Reading(0,30,now))=="Sunglasses"&&At(5,10,Reading(0,86,now,units:"Fahrenheit"))=="Sunglasses","A hot sunny day does not give Spark sunglasses.");
            Assert(At(5,10,Reading(0,30,now,day:false))=="Flower","Sunglasses appear at night.");
            Assert(At(5,10,Reading(3,40,now,units:"Fahrenheit"))=="Flower","A mild cloudy reading replaced the season.");
            Assert(At(7,10,Reading(71,-3,now-TimeSpan.FromHours(7)))=="Straw","A reading older than six hours still decides the accessory.");
            Assert(At(12,31,Reading(61,4,now))=="NewYear","Weather replaced a holiday.");
        });
        test("Switched-off rules and accessories hand over to the next rule",()=>
        {
            var s=new Settings();s.Normalize();var day=new DateTime(2027,12,31,12,0,0);
            s.PetSparkAccessoryHolidays=false;
            Assert(SparkAccessories.Resolve(s,day,now,null)=="Winter","Holidays switched off still give the New Year hat.");
            s.PetSparkAccessoryHolidays=true;SparkAccessories.SetAutoAllowed(s,"NewYear",false);
            Assert(s.PetSparkAccessoryAutoOff=="NewYear"&&SparkAccessories.Resolve(s,day,now,null)=="Winter","A switched-off accessory was still chosen.");
            SparkAccessories.SetAutoAllowed(s,"Winter",false);
            Assert(SparkAccessories.Resolve(s,day,now,null)==null,"Spark wore an accessory when every matching one is off.");
            SparkAccessories.SetAutoAllowed(s,"NewYear",true);SparkAccessories.SetAutoAllowed(s,"Winter",true);
            Assert(s.PetSparkAccessoryAutoOff==""&&SparkAccessories.Resolve(s,day,now,null)=="NewYear","Turning accessories back on did not restore them.");
            s.PetSparkAccessorySeasons=false;s.PetSparkAccessoryHolidays=false;
            Assert(SparkAccessories.Resolve(s,day,now,null)==null,"Seasons switched off still dressed Spark.");
            s.PetSparkAccessoryMode="Manual";s.PetSparkAccessory="Crown";
            Assert(SparkAccessories.Resolve(s,day,now,null)=="Crown","The accessory chosen by hand was not worn.");
            s.PetSparkAccessories=false;
            Assert(SparkAccessories.Resolve(s,day,now,Reading(71,-3,now))==null,"Accessories switched off still appear.");
        });
        test("Spark accessory settings are cleaned up, saved and reset with the pet",()=>
        {
            var s=new Settings{PetSparkAccessoryMode="Sometimes",PetSparkAccessory="Top hat",PetSparkAccessoryAutoOff="Rain, Crown,Bogus,Rain,NewYear"};
            s.Normalize();
            Assert(s.PetSparkAccessoryMode=="Auto"&&s.PetSparkAccessory=="NewYear"&&s.PetSparkAccessoryAutoOff=="NewYear,Rain","Unknown accessory values were kept.");
            s.PetSparkAccessories=false;s.PetSparkAccessoryMode="Manual";s.PetSparkAccessory="Party";s.PetSparkAccessoryWeather=false;
            var copy=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;copy.Normalize();
            Assert(!copy.PetSparkAccessories&&copy.PetSparkAccessoryMode=="Manual"&&copy.PetSparkAccessory=="Party"&&!copy.PetSparkAccessoryWeather&&copy.PetSparkAccessoryAutoOff=="NewYear,Rain","Accessory settings did not survive a save.");
            Assert(PreferenceReset.Categories["IslandPet"].Contains(nameof(Settings.PetSparkAccessoryAutoOff))&&CustomizationProfile.CustomizationKeys.Contains(nameof(Settings.PetSparkAccessoryMode)),"Accessory settings are missing from reset or shared setups.");
            copy.PetCharacter="Spark";copy.ResetCurrentPetPreferences();
            Assert(copy.PetSparkAccessories&&copy.PetSparkAccessoryMode=="Auto"&&copy.PetSparkAccessory=="NewYear"&&copy.PetSparkAccessoryWeather&&copy.PetSparkAccessoryAutoOff=="","Reset this pet left Spark's accessories changed.");
        });
        test("Every accessory has complete pixel art in Spark's palette",()=>
        {
            Assert(SparkAccessoryArt.LookIds.OrderBy(id=>id).SequenceEqual(SparkAccessories.Ids.OrderBy(id=>id)),"Accessory art and accessory ids differ.");
            Assert(SparkAccessories.AutoIds.All(id=>SparkAccessories.Ids.Contains(id)&&SparkAccessories.When(id).Length>0),"An automatic accessory has no rule.");
            foreach(var id in SparkAccessories.Ids)
            {
                var look=SparkAccessoryArt.Look(id);
                Assert(look!=null&&(look.Head!=null||look.Tip!=null),"Accessory without art: "+id);
                Assert(SparkAccessories.Caption(id)!=id||id=="Sunglasses"||id=="Crown","Accessory without a caption: "+id);
                foreach(var sprite in new[]{look!.Head,look.Tip,look.Neck})
                {
                    if(sprite==null)continue;
                    int width=sprite.Rows.Length>0?sprite.Rows[0].Length:0;
                    Assert(width>0&&sprite.Rows.All(row=>row.Length==width),"Uneven pixel rows: "+id);
                    Assert(sprite.Rows.SelectMany(row=>row).All(c=>c=='.'||SparkAccessoryArt.PaletteHas(c)),"Unknown color in "+id);
                    Assert(sprite.Rows.Any(row=>row.Any(c=>c!='.')),"Empty layer in "+id);
                    var image=SparkAccessoryArt.Image(sprite);
                    Assert(image.IsFrozen&&image.PixelWidth==width*8&&image.PixelHeight==sprite.Rows.Length*8,"Accessory bitmap has the wrong size: "+id);
                }
            }
        });
        test("Spark wears her accessory on the island head and in full view",()=>
        {
            byte[] Render(Settings settings,PetPresentation presentation)
            {
                var orb=new AssistantOrb{Width=64,Height=64,PreviewSettings=settings,Character="Spark",PreviewMode=true,ReduceMotion=true,Presentation=presentation};
                orb.Measure(new Size(64,64));orb.Arrange(new Rect(0,0,64,64));
                var visual=new DrawingVisual();using(var context=visual.RenderOpen())orb.DrawCharacter(context,false);
                var bitmap=new RenderTargetBitmap(64,64,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);
                var pixels=new byte[64*64*4];bitmap.CopyPixels(pixels,64*4,0);return pixels;
            }
            var plain=new Settings{PetCharacter="Spark",PetSparkAccessories=false};
            Assert(new AssistantOrb{PreviewSettings=plain,Character="Spark"}.SparkAccessory==null,"Spark wears an accessory while they are off.");
            foreach(var presentation in new[]{PetPresentation.IslandHead,PetPresentation.FullCharacter})
            {
                var bare=Render(plain,presentation);
                foreach(var id in SparkAccessories.Ids)
                {
                    var dressed=new Settings{PetCharacter="Spark",PetSparkAccessoryMode="Manual",PetSparkAccessory=id};
                    Assert(new AssistantOrb{PreviewSettings=dressed,Character="Spark"}.SparkAccessory==id,"The chosen accessory was not resolved: "+id);
                    var pixels=Render(dressed,presentation);
                    Assert(!pixels.SequenceEqual(bare),"Accessory is invisible: "+id+" / "+presentation);
                    if(presentation==PetPresentation.IslandHead)
                        Assert(Enumerable.Range(0,64*6).All(i=>pixels[(58*64+i)*4+3]==0),"Island head draws below the CRT with "+id);
                    else
                        Assert(Enumerable.Range(0,64*8).Any(i=>pixels[(56*64+i)*4+3]>0),"Spark lost her feet with "+id);
                }
            }
        });
        test("Accessory menu pictures are drawn for every accessory",()=>
        {
            foreach(var id in SparkAccessories.Ids)
            {
                var visual=new DrawingVisual();
                using(var context=visual.RenderOpen())SparkAccessoryArt.DrawIcon(context,id,new Rect(0,0,48,32));
                var bitmap=new RenderTargetBitmap(48,32,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);
                var pixels=new byte[48*32*4];bitmap.CopyPixels(pixels,48*4,0);
                Assert(Enumerable.Range(0,48*32).Count(i=>pixels[i*4+3]>0)>40,"Menu picture is empty: "+id);
            }
        });
    }
}

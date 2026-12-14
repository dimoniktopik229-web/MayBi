using System;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

public static class SmartClipboardTests
{
    public static void Run(Action<string,bool> report)
    {
        static void Assert(bool value){if(!value)throw new InvalidOperationException("Smart clipboard assertion failed.");}
        void Check(string name,Action test){try{test();report("Smart clipboard: "+name,true);}catch{report("Smart clipboard: "+name,false);}}
        static SmartClip Classify(string value)=>SmartClipboard.Classify(new(){Text=value});
        Check("search combines labels, text and existing favorites",()=>
        {
            var clip=new ClipItem{Text="Test #example",Category="Work",Pinned=true};
            Assert(SmartClipboard.Matches(clip,"work test","pinned")&&SmartClipboard.Matches(clip,"work","text"));
            Assert(!SmartClipboard.Matches(clip,"missing","all")&&!SmartClipboard.Matches(clip,"","image"));
        });
        Check("whole HEX values normalize without altering source",()=>
        {
            var clip=new ClipItem{Text="#aBc"};var result=SmartClipboard.Classify(clip);
            Assert(result.Kind==SmartClipKind.Color && result.Hex=="#AABBCC" && result.Rgb=="rgb(170, 187, 204)");
            Assert(clip.Kind=="text" && clip.Text=="#aBc");
            Assert(Classify("#0012ff").Hex=="#0012FF");
        });
        Check("RGB accepts only complete integer channels within bounds",()=>
        {
            Assert(Classify("rgb(0, 255, 16)").Hex=="#00FF10");
            Assert(Classify("RGB(255,0,0)").Kind==SmartClipKind.Color);
            foreach(var value in new[]{"rgb(256,0,0)","rgb(-1,0,0)","rgb(1.5,2,3)","rgba(1,2,3,1)","rgb(1%,2%,3%)","rgb(1,2,3)\n"," rgb(1,2,3)","rgb(1,2,3) text","#fff\n"," #fff","#ffff","#12345678","#ggg","color: #fff"})Assert(Classify(value).Kind==SmartClipKind.Text);
        });
        Check("links use existing validation and expose an explicit clean variant",()=>
        {
            var original="https://example.com/a?q=keep&utm_source=test#anchor";var clip=new ClipItem{Text=original};
            var result=SmartClipboard.Classify(clip);Assert(result.Kind==SmartClipKind.Link && result.CleanedLink=="https://example.com/a?q=keep#anchor" && clip.Text==original && clip.Kind=="text");
            foreach(var value in new[]{"file:///C:/private.txt","javascript:alert(1)","ftp://example.com","https://user:password@example.com","example.com","read https://example.com","https://example.com/\nsecret"})Assert(Classify(value).Kind==SmartClipKind.Text);
            var signed="https://example.com/?sig=secret&utm_source=keep";Assert(Classify(signed).CleanedLink==signed);
            Assert(SmartClipboard.Classify(new(){Kind="image",Text="#fff"}).Kind==SmartClipKind.Image);
        });
        Check("image descriptions use whole KB and one decimal for MB",()=>
        {
            var language=Localization.Language;
            try
            {
                Localization.Configure(new Settings{UiLanguage="en"});
                Assert(SmartClipboard.DescribeImage(new(1920,1080,240*1024))=="1920×1080 · 240 KB");
                Assert(SmartClipboard.DescribeImage(new(2,3,100))=="2×3 · 1 KB");
                Assert(SmartClipboard.DescribeImage(new(2,3,1536))=="2×3 · 2 KB");
                Assert(SmartClipboard.DescribeImage(new(1920,1080,1024*1024))=="1920×1080 · 1.0 MB");
                Assert(SmartClipboard.DescribeImage(new(1920,1080,1536*1024))=="1920×1080 · 1.5 MB");
                Localization.Configure(new Settings{UiLanguage="ru"});
                Assert(SmartClipboard.DescribeImage(new(2,3,1024))=="2×3 · 1 КБ");
                Assert(SmartClipboard.DescribeImage(new(1920,1080,1536*1024))=="1920×1080 · 1,5 МБ");
            }
            finally{Localization.Configure(new Settings{UiLanguage=language});}
        });
        Check("copy variants offer only changed, unique forms of the same item",()=>
        {
            var spaced=new ClipItem{Text="  Hello\n  big   World "};var forms=SmartClipboard.Variants(spaced);
            Assert(forms.Any(v=>v.Id=="trim"&&v.Value=="Hello\n  big   World") && forms.Any(v=>v.Id=="line"&&v.Value=="Hello big World"));
            Assert(forms.Select(v=>v.Value).Distinct().Count()==forms.Count && forms.All(v=>v.Value!=spaced.Text && v.Value.Length>0));
            Assert(SmartClipboard.IsOfferedText(spaced,spaced.Text) && forms.All(v=>SmartClipboard.IsOfferedText(spaced,v.Value)) && !SmartClipboard.IsOfferedText(spaced,"something else"));
            Assert(SmartClipboard.Variants(new ClipItem{Text="plain"}).All(v=>v.Id!="trim"&&v.Id!="line"&&v.Id!="lower"));
            var color=SmartClipboard.Variants(new ClipItem{Text="#abc"});Assert(color.Select(v=>v.Value).SequenceEqual(new[]{"#AABBCC","rgb(170, 187, 204)"}));
            var link=SmartClipboard.Variants(new ClipItem{Text="https://example.com/a?utm_source=x"});Assert(link.Count==1 && link[0].Value=="https://example.com/a");
            Assert(SmartClipboard.Variants(new ClipItem{Text="https://example.com/a"}).Count==0);
            Assert(SmartClipboard.Variants(new ClipItem{Kind="image",ImagePath="x.png"}).Count==0);
        });
        Check("text stats, link parts and search highlights",()=>
        {
            var stats=SmartClipboard.Stats("one two\nthree");Assert(stats.Characters==13 && stats.Words==3 && stats.Lines==2);
            Assert(SmartClipboard.Stats("").Words==0);
            var parts=SmartClipboard.LinkParts("https://www.example.com/path?q=1#top");Assert(parts.Host=="example.com" && parts.Tail=="/path?q=1#top");
            Assert(SmartClipboard.LinkParts("https://example.com/").Tail=="" && SmartClipboard.LinkParts("not a link").Host=="");
            var marks=SmartClipboard.Highlights("Hello hello world","hello wor");
            Assert(marks.Count==3 && marks[0]==(0,5) && marks[1]==(6,5) && marks[2]==(12,3));
            Assert(SmartClipboard.Highlights("abc","").Count==0 && SmartClipboard.Highlights("aaaa","aa aaa").Count==1);
        });
        Check("history groups into pinned and day sections and counts by filter",()=>
        {
            var today=new DateTime(2026,12,14);DateTimeOffset At(int days)=>new DateTimeOffset(today.AddDays(-days).AddHours(12));
            Assert(SmartClipboard.Section(new ClipItem{Text="a",Pinned=true,Timestamp=At(40)},today)=="pinned");
            Assert(SmartClipboard.Section(new ClipItem{Text="a",Timestamp=At(0)},today)=="today");
            Assert(SmartClipboard.Section(new ClipItem{Text="a",Timestamp=At(1)},today)=="yesterday");
            Assert(SmartClipboard.Section(new ClipItem{Text="a",Timestamp=At(4)},today)=="week");
            Assert(SmartClipboard.Section(new ClipItem{Text="a",Timestamp=At(30)},today)=="earlier");
            Assert(SmartClipboard.Sections.All(id=>SmartClipboard.SectionTitle(id).Length>0));
            var clips=new[]{new ClipItem{Text="#fff"},new ClipItem{Text="https://example.com",Pinned=true},new ClipItem{Text="note"}};
            Assert(SmartClipboard.Count(clips,"color")==1 && SmartClipboard.Count(clips,"link")==1 && SmartClipboard.Count(clips,"pinned")==1 && SmartClipboard.Count(clips,"image")==0);
        });
        Check("clearing keeps pinned items and a removed text item can come back",()=>
        {
            var root=Path.Combine(Path.GetTempPath(),"MayBi-smart-clips-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
            try
            {
                using var service=new ProductivityService(new Store(root),_=>{},false);service.SetClipboardEnabled(true);
                Assert(service.IngestText("first") && service.IngestText("keep me") && service.IngestText("third"));
                var keep=service.Clips.Single(c=>c.Text=="keep me");service.ToggleClipPin(keep.Id);
                var removed=service.Clips.Single(c=>c.Text=="third");int index=service.Clips.IndexOf(removed);
                var copy=new ClipItem{Id=removed.Id,Kind=removed.Kind,Text=removed.Text,Timestamp=removed.Timestamp};
                service.RemoveClip(removed.Id);Assert(service.Clips.All(c=>c.Id!=removed.Id));
                Assert(service.RestoreClip(copy,index) && service.Clips.IndexOf(service.Clips.Single(c=>c.Id==copy.Id))==index);
                Assert(!service.RestoreClip(copy,0) && service.Clips.Count(c=>c.Text=="third")==1);
                Assert(service.ClearUnpinnedClips()==2 && service.Clips.Count==1 && service.Clips[0].Id==keep.Id);
                Assert(service.ClearUnpinnedClips()==0);
            }
            finally {Directory.Delete(root,true);}
        });
        Check("native-free service preserves privacy and persists source data",()=>
        {
            var root=Path.Combine(Path.GetTempPath(),"MayBi-smart-clips-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
            try
            {
                using(var service=new ProductivityService(new Store(root),_=>{},false))
                {
                    Assert(!service.IngestText("#fff"));service.SetClipboardEnabled(true);Assert(service.IngestText("#abc"));
                    var item=service.Clips.Single();Assert(!service.TryCopyClip(item,"#AABBCC"));
                    service.ClipboardPaused=true;Assert(!service.IngestText("https://private.example"));service.ClipboardPaused=false;
                    var bitmap=BitmapSource.Create(1,1,96,96,PixelFormats.Bgra32,null,new byte[]{1,2,3,255},4);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var stream=new MemoryStream();encoder.Save(stream);
                    Assert(service.IngestImage(stream.ToArray()));var image=service.Clips.First();Assert(service.LoadClipImage(image)!=null);
                    var output=Path.Combine(root,"saved.png");Assert(service.SaveClipImage(image,output) && File.Exists(output));
                    Assert(!service.SaveClipImage(image,root) && service.LastError!=null);
                    service.RemoveClip(image.Id);Assert(service.LoadClipImage(image)==null && !service.SaveClipImage(image,Path.Combine(root,"removed.png")));
                }
                using(var service=new ProductivityService(new Store(root),_=>{},false))
                {
                    Assert(!service.ClipboardEnabled && service.Clips.Single().Kind=="text" && service.Clips[0].Text=="#abc");
                    var stale=service.Clips[0];int changes=0;service.Changed+=()=>changes++;service.SetClipboardEnabled(false);
                    Assert(service.Clips.Count==0 && changes>0 && !service.TryCopyClip(stale) && service.LoadClipImage(stale)==null && !service.IngestText("ignored"));
                }
            }
            finally {Directory.Delete(root,true);}
        });
    }
}

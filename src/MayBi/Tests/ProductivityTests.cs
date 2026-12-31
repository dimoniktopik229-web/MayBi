using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

/// <summary>All checks use isolated temporary storage and disable all native clipboard access.</summary>
public static class ProductivityTests
{
    private sealed class FullDisk(string path) : FileStream(path,FileMode.CreateNew,FileAccess.Write)
    {
        public override void Write(byte[] buffer,int offset,int count){base.Write(buffer,offset,Math.Min(count,16));throw new IOException("No space left.");}
        public override void Write(ReadOnlySpan<byte> buffer){base.Write(buffer[..Math.Min(buffer.Length,16)]);throw new IOException("No space left.");}
    }
    public static void Run(Action<string,bool> report)
    {
        void Check(string name,Action<string> check)
        {
            var root=Path.Combine(Path.GetTempPath(),"MayBi-productivity-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            bool passed=false;
            try { check(root); passed=true; }
            catch { passed=false; }
            finally
            {
                try { Directory.Delete(root,true); }
                catch { passed=false; }
            }
            report(name,passed);
        }
        static void Assert(bool condition) { if(!condition)throw new InvalidOperationException("Productivity assertion failed."); }
        static ProductivityService Service(string path) => new(new Store(path),_=>{},false);
        static byte[] Png(int width=1,int height=1)
        {
            var pixels=new byte[width*height*4];new byte[]{22,33,44,255}.CopyTo(pixels,0);
            var bitmap=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,pixels,width*4);
            var encoder=new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream=new MemoryStream(); encoder.Save(stream); return stream.ToArray();
        }

        static BitmapSource Picture(int size=6)
        {
            var bitmap=BitmapSource.Create(size,size,96,96,PixelFormats.Bgra32,null,new byte[size*size*4],size*4);bitmap.Freeze();return bitmap;
        }
        // The encoder is done and what it handed back to this thread has run.
        static void Arrive(System.Threading.Tasks.Task encoding)
        {
            Assert(encoding.Wait(20000));
            System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.Background);
        }

        Check("Productivity: clipboard is disabled by default and ingest cannot read it",root=>
        {
            using var service=Service(root);
            Assert(!service.ClipboardEnabled && !service.IngestText("private") && !service.IngestImage(Png()) && service.Clips.Count==0);
            service.CopyClip(new(){Text="ignored test copy"}); // Native seam also blocks all writes.
        });
        Check("Temporary clipboard isolates text and pictures from saved history and removes only its own entries",root=>
        {
            using var service=Service(root);service.SetClipboardEnabled(true);
            var start=new DateTimeOffset(2026,11,29,12,0,0,TimeSpan.Zero);
            Assert(service.IngestText("synthetic saved")&&service.BeginTemporaryClipboard(10,true,start));
            var png=Png(2,3);
            Assert(service.IngestText("synthetic saved")&&service.IngestText("synthetic expires")&&service.IngestImage(png));
            var image=service.Clips.First(item=>item.Kind=="image");Assert(service.LoadClipImage(image)!=null&&service.IsTemporaryClip(image));
            Assert(service.GetClipImageInfo(image)==new ClipImageInfo(2,3,png.LongLength));
            service.ToggleClipPin(image.Id);Assert(!image.Pinned&&service.Save());
            var saved=new Store(root).Load<ProductivityData>("productivity").Clips;
            // Persisted clip text is encrypted at rest: no plaintext on disk, but it round-trips through a restart.
            Assert(saved.Count==1&&saved[0].Text.Length==0&&!string.IsNullOrEmpty(saved[0].Enc)&&!File.ReadAllText(Path.Combine(root,"productivity.json")).Contains("synthetic saved"));
            using(var reopened=Service(root))Assert(reopened.Clips.Select(item=>item.Text).SequenceEqual(new[]{"synthetic saved"}));
            Assert(!Directory.Exists(Path.Combine(root,"clipboard-images")));
            service.TickTemporaryClipboard(start.AddMinutes(9));Assert(service.TemporaryClipboardEndsAt.HasValue);
            service.TickTemporaryClipboard(start.AddMinutes(10));Assert(!service.TemporaryClipboardEndsAt.HasValue&&service.Clips.Single().Text=="synthetic saved"&&service.LoadClipImage(image)==null);
            Assert(service.GetClipImageInfo(image)==null);
        });
        Check("Temporary clipboard closes on opt-in lock and preserves a newer clipboard sequence",root=>
        {
            using var service=Service(root);service.SetClipboardEnabled(true);
            var now=new DateTimeOffset(2026,11,29,12,0,0,TimeSpan.Zero);
            Assert(service.BeginTemporaryClipboard(5,false,now));service.TickTemporaryClipboard(now.AddSeconds(2),locked:true);
            Assert(service.TemporaryClipboardEndsAt.HasValue);service.EndTemporaryClipboard(now);
            Assert(service.BeginTemporaryClipboard(5,true,now));service.TickTemporaryClipboard(now.AddSeconds(2),locked:true);
            Assert(!service.TemporaryClipboardEndsAt.HasValue&&ProductivityService.SameTemporaryClipboard(19,19)
                &&!ProductivityService.SameTemporaryClipboard(19,20)&&!ProductivityService.SameTemporaryClipboard(0,0));
        });
        Check("A picture still being encoded when its temporary session ends is never stored and leaves the Windows clipboard",root=>
        {
            var start=new DateTimeOffset(2026,11,29,12,0,0,TimeSpan.Zero);
            var ends=new Action<ProductivityService>[]{s=>s.EndTemporaryClipboard(start),s=>s.TickTemporaryClipboard(start.AddMinutes(10)),
                s=>s.TickTemporaryClipboard(start.AddSeconds(2),locked:true),s=>s.SetClipboardEnabled(false)};
            for(int way=0;way<ends.Length;way++)
            {
                uint now=40;var emptied=new List<uint>();var folder=Path.Combine(root,"end"+way);Directory.CreateDirectory(folder);
                using(var service=new ProductivityService(new Store(folder),_=>{},false,()=>now,sequence=>{emptied.Add(sequence);return true;}))
                {
                    service.SetClipboardEnabled(true);Assert(service.BeginTemporaryClipboard(10,true,start));
                    now=41;var encoding=service.CaptureImage(Picture(),service.CopiedNow());
                    ends[way](service);Assert(!service.TemporaryClipboardEndsAt.HasValue&&emptied.SequenceEqual(new uint[]{41}));
                    Arrive(encoding);Assert(service.Clips.Count==0);
                    // Not even a session that was opened in the meantime takes it.
                    service.SetClipboardEnabled(true);Assert(service.BeginTemporaryClipboard(10,true,start));
                    now=50;encoding=service.CaptureImage(Picture(),service.CopiedNow());
                    service.EndTemporaryClipboard(start);Assert(service.BeginTemporaryClipboard(10,true,start));
                    Arrive(encoding);Assert(service.Clips.Count==0);
                }
                using var reopened=Service(folder);
                Assert(reopened.Clips.Count==0&&!Directory.Exists(Path.Combine(folder,"clipboard-images")));
            }
        });
        Check("A newer copy survives the end of a temporary session and pausing drops a picture still being encoded",root=>
        {
            var start=new DateTimeOffset(2026,11,29,12,0,0,TimeSpan.Zero);uint now=40;int emptied=0;
            using var service=new ProductivityService(new Store(root),_=>{},false,()=>now,_=>{emptied++;return true;});service.SetClipboardEnabled(true);
            Assert(service.BeginTemporaryClipboard(10,true,start));
            var encoding=service.CaptureImage(Picture(),service.CopiedNow());now=41;
            service.EndTemporaryClipboard(start);service.TickTemporaryClipboard(start.AddSeconds(1));Arrive(encoding);
            Assert(emptied==0&&service.Clips.Count==0);
            foreach(var stop in new Action[]{()=>{service.ClipboardPaused=true;service.ClipboardPaused=false;},()=>{service.SetClipboardEnabled(false);service.SetClipboardEnabled(true);}})
            {encoding=service.CaptureImage(Picture(),service.CopiedNow());stop();Arrive(encoding);Assert(service.Clips.Count==0);}
            // Copied just before the session: it belongs to the lasting history and is not cleared with the session.
            encoding=service.CaptureImage(Picture(),service.CopiedNow());Assert(service.BeginTemporaryClipboard(10,true,start));Arrive(encoding);
            Assert(service.Clips.Count==1&&!service.IsTemporaryClip(service.Clips[0]));service.EndTemporaryClipboard(start);Assert(service.Clips.Count==1&&emptied==0);
            // An undisturbed one is kept where it was copied.
            Assert(service.BeginTemporaryClipboard(10,true,start));now=42;Arrive(service.CaptureImage(Picture(9),service.CopiedNow()));
            Assert(service.Clips.Count==2&&service.IsTemporaryClip(service.Clips[0]));service.EndTemporaryClipboard(start);Assert(service.Clips.Count==1&&emptied==1);
        });
        Check("Productivity: a failed picture save leaves the old file byte for byte and only a complete one replaces it",root=>
        {
            string target=Path.Combine(root,"Clipboard image.png"),other=target+".tmp";var old=Png(3,2);var fresh=Png(40,30);
            File.WriteAllBytes(target,old);File.WriteAllText(other,"not ours");
            void Save(string path,Func<string,Stream> open)=>FreshTempFile.Replace(new MemoryStream(fresh),path,open);
            bool Failed(string path,Func<string,Stream> open){try{Save(path,open);return false;}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){return true;}}
            void OldStays()=>Assert(File.ReadAllBytes(target).SequenceEqual(old)&&Directory.GetFiles(root).Length==2&&File.ReadAllText(other)=="not ours");
            // The disk runs out after a part of the picture is written.
            Assert(Failed(target,path=>new FullDisk(path)));OldStays();
            // Another program holds the old picture open.
            using(new FileStream(target,FileMode.Open,FileAccess.Read,FileShare.Read))Assert(Failed(target,path=>File.Create(path)));OldStays();
            File.SetAttributes(target,FileAttributes.ReadOnly);Assert(Failed(target,path=>File.Create(path)));File.SetAttributes(target,FileAttributes.Normal);OldStays();
            Assert(Failed(Path.Combine(root,"missing","image.png"),path=>File.Create(path)));
            Save(target,path=>File.Create(path));Assert(File.ReadAllBytes(target).SequenceEqual(fresh)&&Directory.GetFiles(root).Length==2);
        });
        Check("Productivity: a clipboard picture is saved over an existing file",root=>
        {
            using var service=Service(root);service.SetClipboardEnabled(true);Assert(service.IngestImage(Png(40,30)));
            var target=Path.Combine(root,"Clipboard image.png");File.WriteAllBytes(target,Png(3,2));int files=Directory.GetFiles(root).Length;
            Assert(service.SaveClipImage(service.Clips.Single(),target)&&service.LastError==null&&Directory.GetFiles(root).Length==files);
            using var stream=File.OpenRead(target);var frame=new PngBitmapDecoder(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];
            Assert(frame.PixelWidth==40&&frame.PixelHeight==30);
        });
        Check("Productivity: notes, tasks and completion survive restart",root=>
        {
            using(var service=Service(root))
            {
                service.Note=new string('n',51000); Assert(service.Note.Length==50000);
                Assert(!service.AddTask(" ") && service.AddTask("  tugas  "));
                service.Tasks[0].Done=true; service.Save();
            }
            using var restored=Service(root);
            Assert(restored.Note.Length==50000 && restored.Tasks.Single().Text=="tugas" && restored.Tasks[0].Done);
            restored.RemoveTask(restored.Tasks[0].Id); Assert(restored.Tasks.Count==0);
        });
        Check("Productivity: tasks are capped at 100 and text at 20000",root=>
        {
            using var service=Service(root);
            Assert(service.AddTask(new string('t',21000)) && service.Tasks[0].Text.Length==20000);
            for(int i=1;i<100;i++)Assert(service.AddTask("Task "+i));
            Assert(!service.AddTask("overflow") && service.Tasks.Count==100);
        });
        Check("Productivity: shelf handles missing paths, deduplication and 40-file cap",root=>
        {
            using var service=Service(root);
            var path=Path.Combine(root,"missing.txt");
            Assert(service.AddFiles(new[]{path,path.ToUpperInvariant(),"\0"})==1);
            Assert(!service.Shelf[0].Exists && service.Shelf[0].Name=="missing.txt");
            File.WriteAllText(path,"file"); Assert(service.Shelf[0].Exists);
            service.AddFiles(Enumerable.Range(0,50).Select(i=>Path.Combine(root,"file"+i)));
            Assert(service.Shelf.Count==40);
            service.RemoveFile(path); Assert(service.Shelf.Count==39 && File.Exists(path));
        });
        Check("Productivity: shelf survives restart without deleting broken references",root=>
        {
            var path=Path.Combine(root,"gone.txt");
            using(var service=Service(root))Assert(service.AddFiles(new[]{path})==1);
            using var restored=Service(root); Assert(restored.Shelf.Single().Path==path && !restored.Shelf[0].Exists);
        });
        Check("Productivity: shelf deduplicates trailing directory separators and preserves filesystem roots",root=>
        {
            var directory=Path.Combine(root,"folder");Directory.CreateDirectory(directory);
            var filesystemRoot=Path.GetPathRoot(Path.GetFullPath(directory))!;
            using(var service=Service(root))
            {
                Assert(service.AddFiles(new[]{directory,directory+Path.DirectorySeparatorChar,directory+Path.AltDirectorySeparatorChar})==1);
                Assert(service.Shelf.Single().Path==directory && service.Shelf[0].Exists);
                Assert(service.AddFiles(new[]{filesystemRoot})==1 && service.Shelf[1].Path==filesystemRoot);
            }
            using var restored=Service(root);
            Assert(restored.Shelf.Count==2 && restored.Shelf[0].Path==directory && restored.Shelf[1].Path==filesystemRoot);
            restored.RemoveFile(directory+Path.DirectorySeparatorChar);
            Assert(restored.Shelf.Count==1 && Directory.Exists(directory));
        });
        Check("Productivity: clipboard deduplication, empty exclusion and text cap",root=>
        {
            using var service=Service(root); service.SetClipboardEnabled(true);
            Assert(!service.IngestText(null) && !service.IngestText("\r\n "));
            Assert(service.IngestText("first") && service.IngestText("second") && !service.IngestText("first"));
            Assert(service.Clips.Count==2 && service.Clips[0].Text=="first");
            Assert(service.IngestText(new string('a',21000)) && service.Clips[0].Text.Length==20000);
        });
        Check("Productivity: pause stops text and image capture",root=>
        {
            using var service=Service(root); service.SetClipboardEnabled(true); service.ClipboardPaused=true;
            Assert(!service.IngestText("paused") && !service.IngestImage(Png()) && service.Clips.Count==0);
            service.ClipboardPaused=false; Assert(service.IngestText("resumed"));
        });
        Check("Productivity: separate pinned and unpinned limits retain newest entries",root=>
        {
            using var service=Service(root); service.SetClipboardEnabled(true);
            for(int i=0;i<20;i++) { service.IngestText("pin"+i); service.ToggleClipPin(service.Clips[0].Id); }
            for(int i=0;i<40;i++)service.IngestText("item"+i);
            Assert(service.Clips.Count==50 && service.Clips.Count(c=>c.Pinned)==20 && service.Clips.Count(c=>!c.Pinned)==30);
            Assert(!service.Clips.Any(c=>c.Text=="item0") && service.Clips.Any(c=>c.Text=="pin0"));
            service.ToggleClipPin(service.Clips.First(c=>!c.Pinned).Id); Assert(service.Clips.Count(c=>c.Pinned)==20);
            service.ToggleClipPin(service.Clips.First(c=>c.Pinned).Id);
            Assert(service.Clips.Count==49 && service.Clips.Count(c=>!c.Pinned)==30);
        });
        Check("Productivity: the chosen clipboard limit, images and code rules apply",root=>
        {
            using(var service=Service(root))
            {
                service.ApplyClipboardSettings(new Settings{ClipboardKeepCount=50});service.SetClipboardEnabled(true);
                for(int i=0;i<60;i++)service.IngestText("item"+i);
                Assert(service.Clips.Count==50 && !service.IngestText("123456"));
                service.ApplyClipboardSettings(new Settings{ClipboardKeepCount=50,ClipboardKeepImages=false,ClipboardSkipPasswords=false});
                Assert(!service.IngestImage(Png()) && service.IngestText("123456") && service.Clips.Count==50);
            }
            using var restored=Service(root);Assert(restored.Clips.Count==50);
            restored.ApplyClipboardSettings(new Settings{ClipboardKeepCount=20});
            Assert(restored.Clips.Count==20 && restored.Clips[0].Text=="123456");
        });
        Check("Productivity: image deduplication, removal and 10 MB cap",root=>
        {
            using var service=Service(root); service.SetClipboardEnabled(true);
            var png=Png(); Assert(service.IngestImage(png) && !service.IngestImage(png) && service.Clips.Count==1);
            Assert(!service.IngestImage(new byte[10*1024*1024+1]) && !service.IngestImage(new byte[]{1,2,3}));
            var image=service.Clips[0]; Assert(File.Exists(image.ImagePath));
            service.RemoveClip(image.Id); Assert(service.Clips.Count==0 && !File.Exists(image.ImagePath));
        });
        Check("Productivity: image buffer slices preserve exact PNG bytes and deduplicate restored history",root=>
        {
            byte[] png=Png(),buffer=new byte[png.Length+27];png.CopyTo(buffer,11);
            string id;
            using(var service=Service(root))
            {
                service.SetClipboardEnabled(true);
                Assert(service.IngestImage(new ArraySegment<byte>(buffer,11,png.Length)));
                id=service.Clips.Single().Id;
                Assert(ProductivityService.ReadImageBytes(service.Clips.Single().ImagePath).SequenceEqual(png));
            }
            using var restored=Service(root);restored.SetClipboardEnabled(true);
            Assert(!restored.IngestImage(png) && restored.Clips.Count==1 && restored.Clips.Single().Id==id);
            Assert(!restored.IngestImage(default(ArraySegment<byte>)));
            Assert(ProductivityService.ReadImageBytes(restored.Clips.Single().ImagePath).SequenceEqual(png));
        });
        Check("Productivity: a copied image is not read back and decoded again",root=>
        {
            using var service=Service(root);service.SetClipboardEnabled(true);
            Assert(service.IngestImage(Png())&&service.ImageChecks==0&&service.LoadClipImage(service.Clips.Single())!=null&&service.ImageChecks==0);
        });
        Check("Productivity: image info reports plain PNG dimensions and bytes for stored images",root=>
        {
            using var service=Service(root);service.SetClipboardEnabled(true);
            var png=Png(3,2);Assert(service.IngestText("text")&&service.IngestImage(png));
            var image=service.Clips.Single(clip=>clip.Kind=="image");
            Assert(service.GetClipImageInfo(image)==new ClipImageInfo(3,2,png.LongLength));
            Assert(service.GetClipImageInfo(service.Clips.Single(clip=>clip.Kind=="text"))==null);
            service.RemoveClip(image.Id);Assert(service.GetClipImageInfo(image)==null);
        });
        Check("Productivity: image info refreshes when the stored file changes",root=>
        {
            using var service=Service(root);service.SetClipboardEnabled(true);
            var png=Png();Assert(service.IngestImage(png));
            var image=service.Clips.Single();Assert(service.GetClipImageInfo(image)==new ClipImageInfo(1,1,png.LongLength));
            var replacement=Png(4,2);var modified=File.GetLastWriteTimeUtc(image.ImagePath);
            File.WriteAllBytes(image.ImagePath,replacement);File.SetLastWriteTimeUtc(image.ImagePath,modified.AddSeconds(5));
            Assert(service.GetClipImageInfo(image)==new ClipImageInfo(4,2,replacement.LongLength));
        });
        Check("Productivity: clear purges pinned images and leaves source files alone",root=>
        {
            using var service=Service(root); service.SetClipboardEnabled(true);
            var source=Path.Combine(root,"source.png"); File.WriteAllBytes(source,Png());
            service.IngestImage(File.ReadAllBytes(source)); var image=service.Clips[0]; service.ToggleClipPin(image.Id);
            service.IngestText("clear"); service.ClearClips();
            Assert(service.Clips.Count==0 && !File.Exists(image.ImagePath) && File.Exists(source));
        });
        Check("Productivity: evicting an unpinned image removes its cached PNG",root=>
        {
            using var service=Service(root); service.SetClipboardEnabled(true); service.IngestImage(Png());
            var image=service.Clips[0];
            for(int i=0;i<30;i++)service.IngestText("newer "+i);
            Assert(service.Clips.Count==30 && !service.Clips.Any(c=>c.Id==image.Id) && !File.Exists(image.ImagePath));
        });
        Check("Productivity: disabling purges history and cache without altering notes",root=>
        {
            using(var service=Service(root))
            {
                service.Note="keep"; service.SetClipboardEnabled(true); service.IngestImage(Png()); service.IngestText("secret");
                service.ClipboardPaused=true; service.SetClipboardEnabled(false);
                Assert(!service.ClipboardEnabled && !service.ClipboardPaused && service.Clips.Count==0 && !service.IngestText("ignored"));
            }
            using var restored=Service(root);
            Assert(restored.Note=="keep" && restored.Clips.Count==0 && Directory.GetFiles(Path.Combine(root,"clipboard-images")).Length==0);
        });
        Check("Productivity: restart loads history without enabling capture; disabled cleanup still works",root=>
        {
            using(var service=Service(root)) { service.SetClipboardEnabled(true); service.IngestText("persist"); service.ToggleClipPin(service.Clips[0].Id); service.IngestImage(Png()); }
            using var restored=Service(root);
            Assert(!restored.ClipboardEnabled && restored.Clips.Count==2 && restored.Clips.Count(c=>c.Pinned)==1);
            Assert(!restored.IngestText("no capture")); restored.SetClipboardEnabled(false);
            Assert(restored.Clips.Count==0 && Directory.GetFiles(Path.Combine(root,"clipboard-images")).Length==0);
        });
        Check("Productivity: settings that cannot be read neither clear nor cut the saved clipboard history",root=>
        {
            using(var service=Service(root))
            {
                service.ApplyClipboardSettings(new Settings{ClipboardKeepCount=100});service.SetClipboardEnabled(true);
                for(int i=0;i<60;i++)service.IngestText("synthetic item "+i);
                service.ToggleClipPin(service.Clips[^1].Id);
            }
            File.WriteAllText(Path.Combine(root,"settings.json"),"{bad json");
            var store=new Store(root);var settings=store.Load<Settings>("settings");
            Assert(store.FellBack("settings")&&!store.FellBack("productivity")&&!settings.ClipboardHistory);
            // The start of MayBi, and every settings change after it.
            using(var service=new ProductivityService(store,_=>{},false){SettingsKnown=!store.FellBack("settings")})
                for(int round=0;round<2;round++)
                {
                    service.ApplyClipboardSettings(settings);service.SetClipboardEnabled(settings.ClipboardHistory);
                    Assert(!service.ClipboardEnabled&&service.Clips.Count==60);
                }
            using(var service=Service(root))Assert(service.Clips.Count==60&&service.Clips.Count(c=>c.Pinned)==1);
            // Switched on and off again by the person, it is cleared as always.
            using(var service=new ProductivityService(new Store(root),_=>{},false){SettingsKnown=false}){service.SetClipboardEnabled(true);service.SetClipboardEnabled(false);Assert(service.Clips.Count==0);}
        });
        Check("Productivity: malformed JSON recovers through Store with a backup",root=>
        {
            File.WriteAllText(Path.Combine(root,"productivity.json"),"{bad json");
            var store=new Store(root); using var service=new ProductivityService(store,_=>{},false);
            Assert(service.Note=="" && service.Tasks.Count==0 && store.Warning!=null && Directory.GetFiles(root,"productivity.json.backup-*").Length==1);
        });
        Check("Productivity: corrupt collections normalize and cannot delete outside cache",root=>
        {
            var outside=Path.Combine(root,"outside.png"); File.WriteAllBytes(outside,Png());
            var store=new Store(root);
            store.Save("productivity",new ProductivityData
            {
                Note=null!, Tasks=new(){null!,new(){Id="same",Text="first"},new(){Id="same",Text="second"},new(){Text=""}},
                Shelf=new(){null!,new(){Path="\0"},new(){Path=outside},new(){Path=outside}},
                Clips=new(){null!,new(){Kind="image",ImagePath=outside},new(){Kind="invalid"},new(){Text="okay"},new(){Text="okay"}}
            });
            using var service=Service(root);
            Assert(service.Note=="" && service.Tasks.Count==2 && service.Tasks.Select(t=>t.Id).Distinct().Count()==2 && service.Shelf.Count==1 && service.Clips.Count==1);
            service.Clips.Add(new(){Kind="image",ImagePath=outside}); service.ClearClips(); Assert(File.Exists(outside));
        });
        Check("Productivity: orphan cache files are purged on restart",root=>
        {
            var cache=Path.Combine(root,"clipboard-images"); Directory.CreateDirectory(cache);
            var orphan=Path.Combine(cache,Guid.NewGuid().ToString("N")+".png"); File.WriteAllBytes(orphan,Png());
            var unrelated=Path.Combine(cache,"unrelated.png"); File.WriteAllBytes(unrelated,Png());
            using var service=Service(root); Assert(!File.Exists(orphan) && File.Exists(unrelated));
        });
        Check("Productivity: corrupt cached images are discarded on restart",root=>
        {
            string path;
            using(var service=Service(root)) { service.SetClipboardEnabled(true); service.IngestImage(Png()); path=service.Clips[0].ImagePath; }
            File.WriteAllText(path,"not a PNG");
            using var restored=Service(root); Assert(restored.Clips.Count==0 && !File.Exists(path));
        });
        Check("Productivity: persistence failures are logged; note typing stays in memory",root=>
        {
            int errors=0,changes=0;
            using var service=new ProductivityService(new Store(root),_=>errors++,false);
            service.Changed+=()=>changes++;
            Assert(service.Save());using var locked=new FileStream(Path.Combine(root,"productivity.json"),FileMode.Open,FileAccess.Read,FileShare.Read);
            service.Note="editable despite disk error";
            Assert(errors==0 && changes==1); service.Note="editable despite disk error"; Assert(changes==1); Assert(!service.Save());
            Assert(errors==1 && changes==1 && service.Note=="editable despite disk error" && !string.IsNullOrEmpty(service.LastError));
        });
        Check("Productivity: closing the island writes only what was changed, and a failed write is made good",root=>
        {
            string file=Path.Combine(root,"productivity.json");
            using(var seeded=Service(root)){seeded.SetClipboardEnabled(true);seeded.Note="first";seeded.AddTask("call");seeded.AddFiles(new[]{root});seeded.IngestText("copied");seeded.IngestImage(Png());}
            using(var service=Service(root))
            {
                service.SetClipboardEnabled(true);
                var old=new DateTime(2020,1,1,0,0,0,DateTimeKind.Utc);
                bool Written(){bool changed=File.GetLastWriteTimeUtc(file)!=old;File.SetLastWriteTimeUtc(file,old);return changed;}
                _=Written();
                for(int i=0;i<10;i++)Assert(service.SaveChanges() && !Written());
                service.Note="second";Assert(service.SaveChanges() && Written() && service.SaveChanges() && !Written());
                // The task views change a task in place, without telling the service.
                service.Tasks[0].Done=true;Assert(service.SaveChanges() && Written());
                service.Tasks[0].Text="call back";Assert(service.SaveChanges() && Written());
                service.Shelf.Clear();Assert(service.SaveChanges() && Written());
                service.Clips[0].Pinned=true;Assert(service.SaveChanges() && Written());
                service.Clips.RemoveAt(1);Assert(service.SaveChanges() && Written() && !Written());
                service.Note="third";
                using(var locked=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))Assert(!service.SaveChanges() && !service.SaveChanges());
                Assert(service.SaveChanges() && Written() && service.SaveChanges() && !Written());
                var read=new Store(root).Load<ProductivityData>("productivity");
                Assert(read.Note=="third" && read.Tasks.Single() is {Done:true,Text:"call back"} && read.Shelf.Count==0 && read.Clips.Single().Pinned);
            }
        });
        Check("Productivity: readable clipboard text of an older version is still protected without an edit",root=>
        {
            string file=Path.Combine(root,"productivity.json");
            File.WriteAllText(file,System.Text.Json.JsonSerializer.Serialize(new ProductivityData{Clips=new(){new(){Text="readable-synthetic"}}}));
            using var service=Service(root);service.SaveChanges();
            Assert(!File.ReadAllText(file).Contains("readable-synthetic") && service.Clips.Single().Text=="readable-synthetic");
        });
    }
}

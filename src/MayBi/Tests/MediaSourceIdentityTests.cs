using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

internal static class MediaSourceIdentityTests
{
    internal static void Run(Action<string,bool> test)
    {
        const string source="A11CE01234567890",other="B00B501234567890",path=@"C:\Apps\FixtureBrowser\browser.exe";
        var processes=new Dictionary<int,MediaProcessIdentity>
        {
            [10]=new(10,1,path,null),[11]=new(11,10,path,null),[12]=new(12,11,path,null),
            [20]=new(20,1,@"D:\Portable\FixtureBrowser\browser.exe",null),[21]=new(21,20,@"D:\Portable\FixtureBrowser\browser.exe",null),
            [30]=new(30,1,path,null),[31]=new(31,30,path,null),
            [50]=new(50,1,@"C:\Program Files\WindowsApps\Fixture\player.exe","Vendor.Player_0123456789abc!Player")
        };
        var windows=new List<MediaWindowIdentity>{new(10,source),new(20,other),new(30,other)};
        int processReads=0;bool queriedUnrelatedOwner=false;
        MediaSourceIdentity Resolver(string id)=>new(id,pid=>{processReads++;return processes.GetValueOrDefault(pid);},allowed=>
        {
            queriedUnrelatedOwner|=allowed.Contains(1);
            return windows.Where(window=>allowed.Contains(window.Pid));
        });
        var resolver=Resolver(source);
        test("Opaque media identity binds the exact window owner and its audio descendants",resolver.Matches(10) && resolver.Matches(11) && resolver.Matches(12));
        test("Opaque media identity rejects another install with the same executable name",!resolver.Matches(21));
        test("Opaque media identity rejects a sibling browser profile sharing the same full executable path",!resolver.Matches(31));
        test("Media identity inspects window properties only for same-path ancestors",!queriedUnrelatedOwner);
        int readsBefore=processReads;resolver.Matches(12);resolver.Matches(11);
        test("Media identity caches process metadata inside one discovery",processReads==readsBefore);
        test("Packaged media identity uses its exact process AUMID",Resolver("Vendor.Player_0123456789abc!Player").Matches(50) && !Resolver("Vendor.Other_0123456789abc!Player").Matches(50));
        var switched=Resolver(other);
        test("Changing the selected media source never reuses the prior source mapping",switched.Matches(31) && !switched.Matches(11));
        var foreign=new MediaSourceIdentity(source,pid=>processes.GetValueOrDefault(pid),_=>new[]{new MediaWindowIdentity(30,source)});
        test("An exact media window ID outside the audio process ancestry is rejected",!foreign.Matches(11));
        var mismatchedPid=new MediaSourceIdentity(source,_=>new(42,10,path,null),_=>windows);
        test("Media identity rejects a process snapshot whose PID does not match its lookup",!mismatchedPid.Matches(11));
        var relative=new MediaSourceIdentity(source,pid=>new(pid,10,"browser.exe",null),_=>windows);
        test("An executable basename alone never establishes an opaque media identity",!relative.Matches(11));

        var now=new DateTimeOffset(2026,11,9,0,0,0,TimeSpan.Zero);int generations=0;MediaSourceIdentity? lease=null;
        using(var cache=new PeakCache<int>(()=>{generations++;lease=Resolver(source);return new[]{11};},pid=>lease!.Matches(pid)?1:0,_=>{},error=>throw error))
        {
            bool before=cache.Read(now)==1;
            processes[11]=new(11,10,@"D:\Replacement\browser.exe",null);
            bool rejected=cache.Read(now.AddSeconds(2))==0;
            test("The two-second discovery lease discards stale PID and executable-path mappings",before && rejected && generations==2);
            processes[11]=new(11,10,path,null);windows[0]=new(10,other);
            test("Renewed discovery discards an old window AUMID after profile changes",cache.Read(now.AddSeconds(4))==0 && generations==3);
        }
        int boundedReads=0;
        var bounded=new MediaSourceIdentity(source,pid=>{boundedReads++;return new(pid,pid+1,path,null);},_=>Array.Empty<MediaWindowIdentity>());
        test("Media identity traversal is bounded for malformed process trees",!bounded.Matches(100) && boundedReads<=33);
        int cycleReads=0;
        var cycle=new MediaSourceIdentity(source,pid=>{cycleReads++;return new(pid,pid==60?61:60,path,null);},_=>Array.Empty<MediaWindowIdentity>());
        test("Media identity stops at process-parent cycles",!cycle.Matches(60) && cycleReads==2);
    }
}

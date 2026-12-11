using System;
using System.Linq;

namespace MayBi;

internal static class MayDockLibrarySearchTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
        static Shortcut App(string name,string file)=>new(){Name=name,Target=@"C:\Synthetic\"+file+".exe"};
        test("Library search ranks word starts initials file names and the other keyboard layout",()=>
        {
            var s=new Settings();
            var steam=App("Steam","steam");var code=App("Visual Studio Code","Code");var notes=App("Sticky Notes","notes");
            var telegram=App("Telegram Desktop","Telegram");var fastest=App("Fastest Browser","fastest");
            var apps=new[]{fastest,steam,code,notes,telegram};
            string[] Names(string query)=>MayDockLibrarySearch.Rank(s,apps,query).Select(a=>a.Name).ToArray();
            Assert(Names("ste").First()=="Steam","A name prefix did not outrank a match inside another word.");
            Assert(Names("ste").Contains("Fastest Browser"),"A match inside a word was dropped.");
            Assert(Names("ыеуфь").First()=="Steam","A query typed in the Russian layout did not find the English name.");
            Assert(Names("vsc").First()=="Visual Studio Code","Initials did not find the application.");
            Assert(Names("code").First()=="Visual Studio Code","A word start did not find the application.");
            Assert(Names("desk").First()=="Telegram Desktop","A later word start did not find the application.");
            Assert(Names("zzzz").Length==0,"An unrelated query matched applications.");
            Assert(MayDockLibrarySearch.Rank(s,apps,"  ").SequenceEqual(apps),"An empty query changed the order.");
            Assert(MayDockLibrarySearch.Highlight("Visual Studio Code","stud") is {Start:7,Length:4},"The highlighted part does not match the query.");
            Assert(MayDockLibrarySearch.Highlight("Steam","ыеу") is {Start:0,Length:3},"The other layout was not highlighted.");
        });
        test("Library search keeps the chosen order for equal matches and prefers often opened apps",()=>
        {
            var s=new Settings();
            var first=App("Shared One","one");var second=App("Shared Two","two");var third=App("Shared Three","three");
            var apps=new[]{third,first,second};
            Assert(MayDockLibrarySearch.Rank(s,apps,"shared").SequenceEqual(apps),"Equal matches lost the chosen order.");
            s.MayDockLibraryUsage[MayDockLibraryPolicy.Id(second)]=new(){Count=5,LastOpened=10};
            Assert(MayDockLibrarySearch.Rank(s,apps,"shared").First()==second,"An often opened app did not come first among equal matches.");
        });
        test("Library Most used order puts frequent then recent apps first and keeps names for the rest",()=>
        {
            var s=new Settings();
            var a=App("Alpha","a");var b=App("Beta","b");var c=App("Gamma","c");var d=App("Delta","d");
            s.MayDockLibraryUsage[MayDockLibraryPolicy.Id(c)]=new(){Count=3,LastOpened=5};
            s.MayDockLibraryUsage[MayDockLibraryPolicy.Id(b)]=new(){Count=3,LastOpened=9};
            Assert(MayDockLibraryPolicy.MostUsed(s,new[]{a,b,c,d}).SequenceEqual(new[]{b,c,a,d}),"Most used order is wrong.");
            s.MayDockLibrarySortMode="MostUsed";MayDockLibraryPolicy.Normalize(s);
            Assert(s.MayDockLibrarySortMode=="MostUsed","Most used was not kept as a sort mode.");
        });
    }
}

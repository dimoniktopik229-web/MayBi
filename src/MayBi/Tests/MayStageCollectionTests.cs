using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Text.Json;

namespace MayBi;

internal static class MayStageCollectionTests
{
    private sealed class StageGhost:IDisposable{internal int Ended;public void Dispose()=>Ended++;}
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string message){if(!value)throw new Exception(message);}
        var a=new DockWindow(new(101),1,@"C:\Fixture\Writer.exe","Writer","Document A","main",false);
        var b=a with{Handle=new(102),Title="Document B"};
        var c=new DockWindow(new(103),2,@"C:\Fixture\Browser.exe","Browser","Page C","main",false);
        test("MayStage retakes a still that only shows in the corners far less often than one behind a card",()=>
        {
            Assert(!MayStageWindow.StillDue(9_000,false,false)&&MayStageWindow.StillDue(10_000,false,false),"A still behind a card waits ten seconds.");
            Assert(!MayStageWindow.StillDue(59_000,true,false)&&MayStageWindow.StillDue(60_000,true,false),"A still in the corners waits a minute.");
            Assert(MayStageWindow.StillDue(1_000,true,true),"A new title asks for a new picture at once.");
        });
        test("MayStage privacy persists per application through JSON, HWND and caption changes",()=>
        {
            var settings=new Settings();MayStagePolicy.SetPrivate(settings,a,true);
            var saved=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;saved.Normalize();
            Assert(MayStagePolicy.Private(saved,a with{Handle=new(202),Pid=200,Title="New private caption"}),"Reopening the app lost preview privacy.");
            Assert(MayStagePolicy.Private(saved,b)&&!MayStagePolicy.Private(saved,c),"Privacy did not apply exclusively to all windows of its app.");
            MayStagePolicy.SetPrivate(saved,b,false);Assert(!MayStagePolicy.Private(saved,a),"Turning privacy off did not restore the app preference.");
        });
        test("MayStage automatic application grouping is independently optional and keeps priority order",()=>
        {
            var settings=new Settings();var live=new Dictionary<DockWindowIdentity,string>();
            Assert(MayStagePolicy.Collections(settings,[c,a,b],live).Length==3,"Disabled app grouping still merged windows.");
            settings.MayStageGroupByApp=true;var grouped=MayStagePolicy.Collections(settings,[c,a,b],live);
            Assert(grouped.Length==2&&grouped[0].Windows.Single()==c&&grouped[1].Windows.SequenceEqual(new[]{a,b}),"Grouping lost ordered priority, membership or a window.");
            Assert(!grouped.Any(g=>g.Manual),"Automatic grouping created a saved manual group.");
            settings.MayStageGroupByApp=false;settings.MayStageCompactStack=true;
            var compact=MayStagePolicy.Collections(settings,[c,a,b],new());
            Assert(compact.Length==3&&compact.All(group=>group.Windows.Length==1),"Compact presentation merged unrelated windows while grouping was disabled.");
        });
        test("MayStage manual groups select exact windows, retain live caption changes and reopen safely",()=>
        {
            var settings=new Settings{MayStageGroups=[new(){Name="Writing",Members=[new(MayStagePolicy.AppIdentity(a),a.Title),new(MayStagePolicy.AppIdentity(c),c.Title)]}]};
            var live=new Dictionary<DockWindowIdentity,string>();var groups=MayStagePolicy.Collections(settings,[a,b,c],live);
            Assert(groups.First().Manual&&groups.First().Windows.SequenceEqual(new[]{a,c})&&groups.Last().Windows.Single()==b,"Manual grouping swept in an unrelated same-app window.");
            var renamed=a with{Title="Renamed document"};
            var retained=MayStagePolicy.Collections(settings,[renamed,b,c],live).First();
            Assert(retained.Windows.Contains(renamed)&&retained.Windows.Length==2&&!retained.Windows.Contains(b),"A live caption edit detached its HWND or rebound its occupied descriptor to another window.");
            var saved=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;saved.Normalize();
            var reopened=a with{Handle=new(401),Pid=40};
            Assert(MayStagePolicy.Collections(saved,[reopened,b,c],new()).First().Windows.Contains(reopened),"A reopened exact app/caption pair lost its group.");
            var duplicate=b with{Handle=new(402),Title=a.Title};
            Assert(!MayStagePolicy.Collections(saved,[a,duplicate,c],new()).Where(g=>g.Manual).SelectMany(g=>g.Windows).Any(w=>w.Path==a.Path),"Ambiguous identical captions bound multiple windows to one saved member.");
        });
        test("MayStage manual groups do not override explicit Stage exclusion or merge pathless windows",()=>
        {
            var settings=new Settings{MayStageGroupByApp=true,MayStageGroups=[new(){Name="Writing",Members=[new(MayStagePolicy.AppIdentity(a),a.Title),new(MayStagePolicy.AppIdentity(c),c.Title)]}]};
            settings.MayStageAppPreferences[DockPinPolicy.Identity(a.Shortcut)]=MayStageAppPreference.Excluded;
            var filtered=DockAppearancePolicy.StageOrder(settings,[a,b,c]);var groups=MayStagePolicy.Collections(settings,filtered,new());
            Assert(groups.SelectMany(g=>g.Windows).SequenceEqual(new[]{c}),"A named/automatic group reintroduced an excluded application.");
            var pathless=a with{Path=""};Assert(MayStagePolicy.Collections(new(){MayStageGroupByApp=true},[pathless,pathless with{Handle=new(777)}],new()).Length==2,"Inaccessible app identities were grouped together.");
        });
        test("Only windows of one app lie in a stack, and only the edges of the ones behind are drawn",()=>
        {
            DockWindow W(int id,string app)=>new(new(id),(uint)id,@"C:\Fixture\"+app+".exe",app,"Window "+id,"main",false);
            var windows=new[]{W(1,"Chrome"),W(2,"Mail"),W(3,"Chrome"),W(4,"Chrome")};
            var settings=new Settings{MayStageGroupByApp=false};
            Assert(settings.MayStageCompactStack,"Stacks are off in a new installation.");
            var stacks=MayStagePolicy.Collections(settings,windows,new(),true);
            Assert(stacks.Length==2&&MayStagePolicy.OneApp(stacks[0])&&stacks[0].Windows.Length==3&&!MayStagePolicy.OneApp(stacks[1]),"The stack does not hold exactly one app.");
            Assert(MayStagePolicy.Collections(settings,windows,new()).Length==4,"Windows were grouped while stacks are off.");
            Assert(!MayStagePolicy.OneApp(new("x","Mixed",windows,true))&&MayStagePolicy.OneApp(new("x","Same",[windows[0],windows[2]],true)),"A group of different apps lies in a stack.");
            foreach(bool left in new[]{true,false})foreach(int count in new[]{2,3,9})
            {
                var card=MayStageWindow.CardLayout.Create(200,left,1600,1000,600,true) with{Stack=true,StackCount=count};var rear=card.Layers;
                Assert(rear.Length==Math.Min(2,count-1)&&rear.All(r=>r.Size==card.Frame.Size&&r.Left>=0&&r.Right<=card.Width+.001&&r.Top>=0),"The windows behind leave the card.");
                Assert(rear[^1].Top<card.Frame.Top&&(left?rear[^1].Right>card.Frame.Right:rear[^1].Left<card.Frame.Left),"The window behind does not stick out up and to the side.");
            }
        });
        test("A Stage drag shows a simple picture at once and changes to the live one only while it goes on",()=>
        {
            foreach(string end in new[]{"ready","failed","released","prompt"})
            {
                var ready=new System.Threading.Tasks.TaskCompletionSource<bool>();var live=new StageGhost();int simple=0,shown=0;
                var posted=new System.Collections.Concurrent.BlockingCollection<Action>();
                if(end=="prompt")ready.SetResult(true);
                var clock=System.Diagnostics.Stopwatch.StartNew();var drag=new StageDragPresentation(live,ready.Task,posted.Add);
                drag.ShowSimple(()=>{shown++;simple++;return ()=>simple--;});
                Assert(clock.ElapsedMilliseconds<200,"The interface waited for the live picture.");
                Assert(shown==(end=="prompt"?0:1)&&drag.Live==(end=="prompt"),"The picture did not appear at once, or twice.");
                if(end=="released"){drag.Dispose();Assert(live.Ended==1&&simple==0,"A release left a picture behind.");}
                if(end!="prompt")ready.SetResult(end!="failed");
                Assert(posted.TryTake(out var change,5000),"The change never came to the interface.");change!();
                Assert(end switch{"failed"=>simple==1&&live.Ended==1&&!drag.Live,"released"=>simple==0&&live.Ended==1&&!drag.Live,_=>simple==0&&live.Ended==0&&drag.Live},"The wrong picture stayed: "+end);
                drag.Dispose();drag.Dispose();Assert(simple==0&&live.Ended==1&&shown<=1,"The end of the drag left a picture behind: "+end);
            }
        });
        test("MayStage adaptive sizes shrink with window count and compact layer geometry fits the card",()=>
        {
            double few=MayStagePolicy.AdaptiveSize(200,650,2,true),many=MayStagePolicy.AdaptiveSize(200,650,5,true);
            Assert(few>many&&many>=72&&MayStagePolicy.AdaptiveSize(200,650,5,false)==200,"Adaptive sizing does not follow count or ignores its off setting.");
            var card=MayStageWindow.CardLayout.Create(many,false,1920,1080,650,true) with{Stack=true};
            Assert(card.Layers.Length==2&&card.Layers.All(r=>r.Left>=0&&r.Top>=0&&r.Right<=card.Width&&r.Bottom<=card.Height)&&card.Frame.Bottom<card.Badge.Top,"Compact stack layers escape the card or cover the app badge.");
            var layouts=Enumerable.Repeat(card,8).ToArray();var pages=MayStageWindow.Paginate(layouts,650,5);
            Assert(pages.Length>=2&&pages[0]==0,"Compact adaptive stack bypassed bounded pagination.");
        });
    }
}

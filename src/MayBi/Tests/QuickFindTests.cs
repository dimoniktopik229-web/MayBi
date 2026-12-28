using System;
using System.Linq;
using System.Windows;

namespace MayBi;

internal static class QuickFindTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string reason){if(!ok)throw new Exception(reason);}
        static DockWindow Window(int id,string name,string title)=>new(new IntPtr(id),1,$@"C:\Fixture\{name}.exe",name,title,"",false);
        test("Search beside Start puts an open window before its program and asks each source once",()=>
        {
            var s=new Settings{StartSearchApps=true,StartSearchWeb=true};s.Normalize();
            DockWindow[] windows=[Window(1,"Photos","Aurora"),Window(2,"Chat","Photos for Ann"),Window(3,"Player","Quiet wave")];
            InstalledApp[] apps=[new("Photos",@"C:\Fixture\Photos.exe"),new("Photos Editor",@"C:\Fixture\Editor.exe")];
            var all=QuickFind.Find("photos",QuickFind.All,s,windows,apps,[@"C:\Synthetic\Photos.zip"]);
            var programs=all.First(g=>g.Title=="Programs").Rows;
            Assert(programs.Length==QuickFind.Few&&programs.All(r=>r.Kind==FindKind.Window)&&programs[0].Name=="Photos"&&programs[1].Note=="Photos for Ann","Open windows are not first.");
            var only=QuickFind.Find("photos",QuickFind.Apps,s,windows,apps,[]);
            Assert(only.Length==1&&only[0].Rows.Count(r=>r.Name=="Photos")==1&&only[0].Rows.Any(r=>r.Name=="Photos Editor"),"A program with an open window is listed twice, or the others are missing.");
            Assert(all[^1].Rows.Single() is {Kind:FindKind.Web,Name:"photos"}&&all.Any(g=>g.Title=="Files"),"The web or the files are missing.");
            s.StartSearchWeb=false;Assert(QuickFind.Find("photos",QuickFind.All,s,windows,apps,[]).All(g=>g.Title!="Internet"),"The web is offered although it is off.");
            Assert(QuickFind.Find("  ",QuickFind.All,s,windows,apps,[]).Length==0,"An empty question has answers.");
        });
        test("Search beside Start offers what can be done at once by the start of a word",()=>
        {
            foreach(var (text,id) in new[]{("звук","volume"),("громкости","volume"),("ярк","brightness"),("тёмный","dark"),("темная","dark"),("темнее","brightness"),("вайфай","wifi"),("Bluetooth","bluetooth")})Assert(QuickFind.Action(text)==id,text+" gives "+QuickFind.Action(text));
            Assert(QuickFind.Action("з")==null&&QuickFind.Action("отпуск")==null&&QuickFind.Action("")==null,"An action is offered for nothing.");
        });
        test("The search keeps beside Start in the dock until it is moved, and the line stands after the pair",()=>
        {
            string[] visible=["utility:start","utility:search","utility:library","pinned:a","utility:recycle"];
            var order=DockLayoutPolicy.Arrange(["utility:library","utility:start","pinned:a"],visible);
            Assert(order.SequenceEqual(new[]{"utility:library","utility:start","utility:search","pinned:a","utility:recycle"}),string.Join(",",order));
            var moved=DockLayoutPolicy.Move(["utility:start","pinned:a"],visible,"utility:search",visible.Length);
            Assert(DockLayoutPolicy.Arrange(moved,visible)[^1]=="utility:search","A search moved by hand came back to Start.");
            Assert(DockGroupingLayout.UtilityEdges(visible,true)==(2,4)&&DockGroupingLayout.UtilityEdges(visible)==(3,4),"The line does not stand after the pair.");
            Assert(DockGroupingLayout.UtilityEdges(["utility:library","pinned:a"],true)==(1,-1),"Without the pair the usual line is gone.");
        });
        test("The search stands on the strip and in the dock only beside Start",()=>
        {
            var s=new Settings{StartPlace="Finder",MayFinderLayout="Line",StartMenuEnabled=true,MayDockEnabled=true};s.Normalize();
            Assert(MayFinderLayout.Side(s,true).Take(2).SequenceEqual(new[]{"Start","Find"})&&!StartDockLayout.SearchInDock(s),"The magnifier is not on the strip.");
            Assert(MayFinderLayout.NormalizeOrder("App|Start,Tray").StartsWith("App,Network|Start,Find,Tray",StringComparison.Ordinal),MayFinderLayout.NormalizeOrder("App|Start,Tray"));
            s.StartPlace="Dock";Assert(!MayFinderLayout.Side(s,true).Contains("Find")&&StartDockLayout.SearchInDock(s),"The magnifier is not in the dock.");
            s.StartSearchBeside=false;Assert(!StartDockLayout.SearchInDock(s),"The magnifier stays although it is off.");
        });
        test("The search window fits between its icon and the screen edge",()=>
        {
            var work=new Rect(0,0,1920,1040);var icon=new Rect(700,980,44,44);
            var place=StartDockLayout.Place(work,1,new(new(600,970,720,60),icon,"Bottom","A"),"Bottom",size:new(QuickFindWindow.PaneWidth,QuickFindWindow.Tallest));
            Assert(place.Pane.Width==480&&place.Pane.Height==700&&place.Pane.Bottom==970-StartDockLayout.Gap&&Math.Abs(place.Pane.X+240-960)<1,place.Pane.ToString());
            var top=StartDockLayout.Place(work,1,new(new(40,0,30,30),new(40,0,30,30),"Top","A"),"Top",size:new(480,700),lead:68);
            Assert(top.Pane.X==StartDockLayout.Edge&&top.Pane.Y==30+StartDockLayout.Gap,top.Pane.ToString());
        });
        test("Search beside Start finds copied texts and puts a question to May Ai first",()=>
        {
            var s=new Settings{StartSearchWeb=true,StartSearchAi=true};s.Normalize();
            ClipItem[] clips=[new(){Text="Meeting with\r\nthe designer",Timestamp=DateTimeOffset.UtcNow.AddMinutes(-3)},new(){Kind="image",ImagePath="x"},new(){Text="Colour #F2A07C"}];
            var copied=QuickFind.Find("designer",QuickFind.All,s,[],[],[],clips).Single(g=>g.Title=="You copied¦find").Rows;
            Assert(copied.Length==1&&copied[0].Name=="Meeting with  the designer"&&ReferenceEquals(copied[0].Target,clips[0]),"The copied text is not found, or runs over several lines.");
            Assert(QuickFind.Copied(clips).Length==2&&QuickFind.Copied(null).Length==0,"The latest copies are wrong.");
            Assert(QuickFind.Find("how to take a screenshot",QuickFind.All,s,[],[],[],clips)[0].Title=="May Ai","A question does not come first.");
            var plain=QuickFind.Find("designer",QuickFind.All,s,[],[],[],clips);Assert(plain[^1].Title=="Internet"&&plain[^2].Title=="May Ai","An ordinary word lost its order.");
            s.StartSearchAi=false;Assert(QuickFind.Find("how to",QuickFind.All,s,[],[],[]).All(g=>g.Title!="May Ai"),"May Ai is offered although it is off.");
            Assert(QuickFind.Question("когда выйдет фильм")&&QuickFind.Question("погода?")&&!QuickFind.Question("как")&&!QuickFind.Question("каталог фото"),"Questions are told apart wrongly.");
        });
        test("Search beside Start travels with profiles, resets and backups",()=>SettingPathTests.Follow((nameof(Settings.StartSearchBeside),false),(nameof(Settings.StartSearchClips),false),(nameof(Settings.StartSearchAi),false)));
    }
}

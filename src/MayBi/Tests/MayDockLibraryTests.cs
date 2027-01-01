using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class MayDockLibraryTests
{
    internal static void Run(Action<string,Action> test)
    {
        MayDockLibraryBackdropTests.Run(test);
        MayDockCatalogTests.Run(test);
        MayDockLibraryCustomizationTests.Run(test);
        MayDockLibraryAdvancedTests.Run(test);
        MayDockLibraryExtrasTests.Run(test);
        MayDockLibrarySearchTests.Run(test);
        MayDockLibraryGridTests.Run(test);
        MayDockLibraryEverydayTests.Run(test);
        MayDockLibraryCategoryLookTests.Run(test);
        static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
        test("Library list row uses its finite content slot without horizontal clipping",()=>
        {
            var button=MayDockLibraryWindow.ButtonFrame("Synthetic application",true);
            button.HorizontalContentAlignment=System.Windows.HorizontalAlignment.Stretch;
            var content=new System.Windows.Controls.Grid();
            button.Content=content;
            button.Measure(new System.Windows.Size(304,52));
            button.Arrange(new System.Windows.Rect(0,0,304,52));
            button.UpdateLayout();
            Assert(content.ActualWidth>=300&&content.ActualWidth<=304,"Row content did not fill the viewport slot.");
        });
        static InstalledApp App(string name)=>new(name,@"C:\Synthetic\"+name+".lnk");
        test("Library shares one All snapshot between page filtering and category counts",()=>
        {
            var s=new Settings{MayDockLibrarySearchAllApps=false};var apps=new[]{App("Shared Alpha").ToShortcut(),App("Shared Beta").ToShortcut(),App("Other").ToShortcut()};
            MayDockLibraryPolicy.DiscoverCatalog(s,apps);MayDockLibraryPolicy.Add(s,apps[2]);
            s.MayDockCategoryOverrides[MayDockLibraryPolicy.Id(apps[0])]="Games";s.MayDockCategoryOverrides[MayDockLibraryPolicy.Id(apps[1])]="Utilities";s.MayDockLibrarySortMode="NameDescending";
            var snapshot=MayDockLibraryPolicy.AllApps(s,"Shared");
            var expected=MayDockLibraryPolicy.Pages(s,1,"Shared",true,"Games");
            var actual=MayDockLibraryPolicy.Pages(s,1,"Shared",true,"Games",allApps:snapshot);
            Assert(snapshot.Count==2&&snapshot[0]==apps[1]&&actual.SelectMany(p=>p).SequenceEqual(expected.SelectMany(p=>p)),"Shared snapshot changed search, category or sort results.");
            Assert(MayDockLibraryPolicy.Pages(s,1,"Shared",true,"Games",false,snapshot).Sum(p=>p.Count)==2,"Unprepared categories filtered the shared snapshot.");
            Assert(MayDockLibraryPolicy.Pages(s,1).Single().Single()==apps[2],"All snapshot changed Mine membership.");
        });
        test("Library global search reaches catalog and personal apps once from either tab",()=>
        {
            var s=new Settings{MayDockLibrarySearchAllApps=true,MayDockLibrarySortMode="NameDescending"};
            var games=App("Shared Game").ToShortcut();
            var utility=App("Shared Utility").ToShortcut();
            var manual=App("Shared Manual").ToShortcut();
            MayDockLibraryPolicy.DiscoverCatalog(s,[games,utility]);
            MayDockLibraryPolicy.Add(s,games);
            MayDockLibraryPolicy.Add(s,manual);
            s.MayDockCategoryOverrides[MayDockLibraryPolicy.Id(games)]="Games";
            s.MayDockCategoryOverrides[MayDockLibraryPolicy.Id(utility)]="Utilities";

            string[] expected=["Shared Utility","Shared Manual","Shared Game"];
            foreach(bool all in new[]{false,true})
            {
                var pages=MayDockLibraryPolicy.Pages(s,2," shared ",all,"Games");
                Assert(pages.Count==2&&pages.SelectMany(p=>p).Select(item=>item.Name).SequenceEqual(expected),
                    "Global query lost a catalog or personal app, duplicated an identity, or changed sort order.");
            }
            Assert(MayDockLibraryPolicy.Pages(s,2,all:true,category:"Games").Single().Single()==games,
                "Global scope changed category browsing without a search.");

            s.MayDockLibrarySearchAllApps=false;
            Assert(MayDockLibraryPolicy.Pages(s,2,"Shared",true,"Games").Single().Single()==games,
                "Scoped search ignored the selected catalog category.");
            Assert(MayDockLibraryPolicy.Pages(s,2,"Shared",false).Single().SequenceEqual(new[]{games,manual}),
                "Scoped search ignored the personal collection.");
        });
        test("Personal library pages preserve empty pages names and settings across persistence and a smaller viewport",()=>
        {
            var s=new Settings();var apps=Enumerable.Range(0,5).Select(i=>App("Personal "+i).ToShortcut()).ToArray();foreach(var item in apps)MayDockLibraryPolicy.Add(s,item);
            var old=MayDockLibraryPolicy.PageSettings(s,MayDockLibraryPolicy.Pages(s,3)[0],true)!;old.Name="Work";old.IconSize=96;old.SnapToGrid=false;
            string[] original=s.MayDockLibraryApps.Select(MayDockLibraryPolicy.Id).ToArray();
            int empty=MayDockLibraryPolicy.CreatePage(s,3);s.MayDockLibraryPages[empty].Name="Games";
            string emptyId=s.MayDockLibraryPages[empty].Id;Assert(empty==2&&s.MayDockLibraryPages[0].Name=="Work","Migration changed the old page or did not create a blank one.");
            Assert(MayDockLibraryPolicy.MovePage(s,3,empty,0),"Empty page could not be reordered.");
            var saved=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;saved.Normalize();var pages=MayDockLibraryPolicy.Pages(saved,1);
            Assert(pages.Count==3&&pages[0].Count==0&&pages[1].Count==3,"Smaller viewport repartitioned persistent pages.");
            Assert(saved.MayDockLibraryPages[0].Id==emptyId&&MayDockLibraryPolicy.PageSettings(saved,pages[0],false,0)?.Name=="Games","Empty page identity or label was lost.");
            var restored=MayDockLibraryPolicy.PageSettings(saved,pages[1])!;Assert(restored.Name=="Work"&&restored.IconSize==96&&restored.SnapToGrid==false,"Old page customization was lost.");
            Assert(original.SequenceEqual(saved.MayDockLibraryApps.Select(MayDockLibraryPolicy.Id)),"Migration changed the curated order.");
        });
        test("Personal library adds to the selected page and retains a page after moving or removing its final application",()=>
        {
            var s=new Settings();var a=App("Page A").ToShortcut();var b=App("Page B").ToShortcut();MayDockLibraryPolicy.Add(s,a);
            int empty=MayDockLibraryPolicy.CreatePage(s,3);string pageId=s.MayDockLibraryPages[empty].Id;s.MayDockLibraryPages[empty].IconSize=80;
            Assert(MayDockLibraryPolicy.Add(s,b,empty)&&MayDockLibraryPolicy.Pages(s,3)[empty].Single()==b,"Selected empty page did not receive the new app.");
            Assert(MayDockLibraryPolicy.Move(s,3,MayDockLibraryPolicy.Id(b),0,null),"Move out of the page failed.");
            Assert(s.MayDockLibraryPages[empty].Id==pageId&&MayDockLibraryPolicy.Pages(s,3)[empty].Count==0,"Moving the last app deleted the page.");
            MayDockLibraryPolicy.Move(s,3,MayDockLibraryPolicy.Id(a),empty,null);MayDockLibraryPolicy.Remove(s,MayDockLibraryPolicy.Id(a));s.Normalize();
            Assert(s.MayDockLibraryPages[empty].Id==pageId&&s.MayDockLibraryPages[empty].IconSize==80,"Removing the final app erased page layout.");
            Assert(MayDockLibraryPolicy.RemoveEmptyPage(s,empty)&&s.MayDockLibraryPages.Count==1&&!MayDockLibraryPolicy.RemoveEmptyPage(s,0),"Explicit removal failed or deleted the only page.");
        });
        test("Personal page full destination keeps every application once and All remains unchanged",()=>
        {
            var s=new Settings();var apps=Enumerable.Range(0,7).Select(i=>App("Overflow "+i).ToShortcut()).ToArray();foreach(var item in apps)MayDockLibraryPolicy.Add(s,item);
            MayDockLibraryPolicy.DiscoverCatalog(s,apps);MayDockLibraryPolicy.EnsurePersonalPages(s,3);
            Assert(MayDockLibraryPolicy.Move(s,1,MayDockLibraryPolicy.Id(apps[6]),0,null),"Move into a full personal page failed.");
            var flattened=MayDockLibraryPolicy.Pages(s,1).SelectMany(p=>p).ToArray();
            Assert(flattened.Length==7&&flattened.Select(MayDockLibraryPolicy.Id).Distinct().Count()==7&&MayDockLibraryPolicy.Pages(s,1).All(p=>p.Count<=3),"Overflow dropped or duplicated an app.");
            Assert(s.MayDockLibraryCatalog.SequenceEqual(apps)&&s.MayDockLibraryAllIconSize==104,"Personal page movement changed All.");
            Assert(MayDockLibraryPolicy.Pages(s,3,"Overflow 6").Single().Single()==apps[6]&&s.MayDockLibraryPages.Count==3,"Search altered or included empty personal pages.");
        });
        test("Library All sorting changes presentation and preserves Mine order and high resolution identities",()=>
        {
            var s=new Settings();var b=App("Beta").ToShortcut();var a=App("Alpha").ToShortcut();MayDockLibraryPolicy.DiscoverCatalog(s,[b,a]);MayDockLibraryPolicy.Add(s,b);MayDockLibraryPolicy.Add(s,a);
            s.MayDockLibrarySortMode="NameAscending";Assert(MayDockLibraryPolicy.AllApps(s).Select(x=>x.Name).SequenceEqual(new[]{"Alpha","Beta"}),"Ascending name sort failed.");
            s.MayDockLibrarySortMode="NameDescending";Assert(MayDockLibraryPolicy.AllApps(s).Select(x=>x.Name).SequenceEqual(new[]{"Beta","Alpha"}),"Descending name sort failed.");
            s.MayDockLibraryAddedAt[MayDockLibraryPolicy.Id(a)]=20;s.MayDockLibraryAddedAt[MayDockLibraryPolicy.Id(b)]=10;s.MayDockLibrarySortMode="Recent";
            Assert(MayDockLibraryPolicy.AllApps(s)[0]==a&&MayDockLibraryPolicy.Pages(s,10)[0][0]==b,"Recent sort changed Mine or failed.");
        });
        test("Library page names sizes spacing snap and per item sizes survive persistence and page reordering",()=>
        {
            var s=new Settings();var apps=Enumerable.Range(0,6).Select(i=>App("Page "+i).ToShortcut()).ToArray();foreach(var a in apps)MayDockLibraryPolicy.Add(s,a);
            var page=MayDockLibraryPolicy.PageSettings(s,MayDockLibraryPolicy.Pages(s,3)[0],true)!;page.Name="Work";page.IconSize=80;page.HorizontalSpacing=13;page.VerticalSpacing=19;page.SnapToGrid=false;
            s.MayDockLibraryItemSizes[MayDockLibraryPolicy.Id(apps[1])]=120;
            MayDockLibraryPolicy.MovePage(s,3,0,1);var saved=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;saved.Normalize();
            var restored=MayDockLibraryPolicy.PageSettings(saved,MayDockLibraryPolicy.Pages(saved,3)[1])!;
            Assert(restored.Name=="Work"&&restored.IconSize==80&&restored.HorizontalSpacing==13&&restored.VerticalSpacing==19&&restored.SnapToGrid==false,"Page customization did not follow page reorder.");
            Assert(MayDockLibraryPolicy.ItemSize(saved,MayDockLibraryPolicy.Id(apps[1]),80)==120&&saved.MayDockLibraryAllIconSize==104,"Individual size or All independence failed.");
            var before=MayDockLibraryPolicy.Pages(saved,3).SelectMany(p=>p).Select(MayDockLibraryPolicy.Id).ToArray();
            var basis=MayDockLibraryPolicy.Layout(saved,1600,900,false);var layout=MayDockLibraryPolicy.PageLayout(saved,basis,restored,1600,900);
            Assert(MayDockLibraryPolicy.PageLayout(saved,basis,new(){Id=restored.Id,Name="Label only"},1600,900)==basis,"Adding a page label changed its geometry.");
            Assert(layout.Columns==basis.Columns&&layout.Rows==basis.Rows&&layout.Width==1600&&layout.Height==900,"Page geometry changed capacity or free layout did not fill board.");
            Assert(before.SequenceEqual(MayDockLibraryPolicy.Pages(saved,3).SelectMany(p=>p).Select(MayDockLibraryPolicy.Id)),"Page size changed curated grouping.");
        });
        test("Library placement mode preserves exact positions through toggles persistence and the next snapped drag",()=>
        {
            var s=new Settings();var apps=Enumerable.Range(0,3).Select(i=>App("Mode "+i).ToShortcut()).ToArray();foreach(var item in apps)MayDockLibraryPolicy.Add(s,item);
            MayDockLibraryPolicy.EnsurePersonalPages(s,3);var page=s.MayDockLibraryPages[0];
            var points=new System.Collections.Generic.Dictionary<string,(double X,double Y)>{{MayDockLibraryPolicy.Id(apps[0]),(.213,.674)},{MayDockLibraryPolicy.Id(apps[1]),(.44,.25)},{MayDockLibraryPolicy.Id(apps[2]),(1,1)}};
            MayDockLibraryPolicy.SetPagePlacement(s,page,false,points);MayDockLibraryPolicy.SetPagePlacement(s,page,true,points);
            var saved=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;saved.Normalize();
            var group=MayDockLibraryPolicy.Pages(saved,3)[0];var restored=MayDockLibraryPolicy.GridLocations(saved,group,3,2);
            Assert(points.All(p=>restored[p.Key]==p.Value),"Switching placement modes or reopening snapped existing positions.");
            var basis=MayDockLibraryPolicy.Layout(saved,1600,900,false);var grid=MayDockLibraryPolicy.PageLayout(saved,basis,saved.MayDockLibraryPages[0],1600,900);
            saved.MayDockLibraryPages[0].SnapToGrid=false;var free=MayDockLibraryPolicy.PageLayout(saved,basis,saved.MayDockLibraryPages[0],1600,900);
            Assert(grid==free&&grid.Width==1600&&grid.Height==900,"The placement toggle changed the board geometry.");
            saved.MayDockLibraryPages[0].SnapToGrid=true;MayDockLibraryPolicy.Place(saved,MayDockLibraryPolicy.Id(apps[0]),.47,.2,3,2,3);
            var after=MayDockLibraryPolicy.GridLocations(saved,group,3,2);
            Assert(after[MayDockLibraryPolicy.Id(apps[0])]==(.5,0)&&after[MayDockLibraryPolicy.Id(apps[1])]==points[MayDockLibraryPolicy.Id(apps[1])]&&after[MayDockLibraryPolicy.Id(apps[2])]==(1,1),"The next snapped drag moved other icons or ignored the grid.");
        });
        test("Library page metadata stays with remaining page when its anchor moves or is removed",()=>
        {
            var s=new Settings();var apps=Enumerable.Range(0,5).Select(i=>App("Anchor "+i).ToShortcut()).ToArray();foreach(var a in apps)MayDockLibraryPolicy.Add(s,a);
            var customization=MayDockLibraryPolicy.PageSettings(s,MayDockLibraryPolicy.Pages(s,3)[0],true)!;customization.Name="Tools";
            MayDockLibraryPolicy.Move(s,3,MayDockLibraryPolicy.Id(apps[0]),1,null);
            Assert(MayDockLibraryPolicy.PageSettings(s,MayDockLibraryPolicy.Pages(s,3)[0])?.Name=="Tools","Moving anchor moved page customization.");
            MayDockLibraryPolicy.Remove(s,MayDockLibraryPolicy.Id(apps[1]));s.Normalize();
            Assert(MayDockLibraryPolicy.PageSettings(s,MayDockLibraryPolicy.Pages(s,3)[0])?.Name=="Tools","Removing anchor discarded remaining page settings.");
            customization.SnapToGrid=false;Assert(MayDockLibraryPolicy.Place(s,MayDockLibraryPolicy.Id(apps[2]),.213,.674,3,1),"Per page free placement failed.");
            Assert(Math.Abs(s.MayDockLibraryPositions.Single(p=>p.Id==MayDockLibraryPolicy.Id(apps[2])).X-.213)<.00001,"Page snap override was ignored.");
        });
        test("Library page customization normalization rejects orphan metadata and clamps bounded fields",()=>
        {
            var s=new Settings();var item=App("Bounds").ToShortcut();MayDockLibraryPolicy.Add(s,item);string id=MayDockLibraryPolicy.Id(item);
            s.MayDockLibraryPages.Add(new(){Id=id,Name=new string('x',120),IconSize=999,HorizontalSpacing=-10,VerticalSpacing=999});s.MayDockLibraryPages.Add(new(){Id="missing",Name="Orphan"});
            s.MayDockLibraryItemSizes[id]=1;s.MayDockLibraryItemSizes["missing"]=100;s.Normalize();
            var page=s.MayDockLibraryPages.Single();Assert(page.Name.Length==80&&page.IconSize==140&&page.HorizontalSpacing==0&&page.VerticalSpacing==200,"Invalid page fields escaped normalization.");
            Assert(s.MayDockLibraryItemSizes.Count==1&&s.MayDockLibraryItemSizes[id]==52,"Invalid per app size escaped normalization.");
        });
        test("Library starts in Mine and keeps size spacing and blur independent",()=>
        {
            var s=new Settings();s.Normalize();
            Assert(s.MayDockLibraryMode=="Mine"&&s.MayDockLibraryBlur==0&&s.MayDockLibraryDim==0,"First-open mode or clear backdrop default changed.");
            var old=new Settings{MayDockLibraryBlur=25,MayDockLibraryDim=48};old.Normalize();
            Assert(old.MayDockLibraryBlur==0&&old.MayDockLibraryDim==0,"Old factory backdrop was not cleared.");
            old.MayDockLibraryBlur=25;old.Normalize();Assert(old.MayDockLibraryBlur==25,"A chosen blur was reset.");
            var chosen=new Settings{MayDockLibraryBlur=40,MayDockLibraryDim=60};chosen.Normalize();
            Assert(chosen.MayDockLibraryBlur==40&&chosen.MayDockLibraryDim==60,"Chosen backdrop values changed.");
            s.MayDockLibraryMode="All";s.MayDockLibraryIconSize=92;s.MayDockLibraryHorizontalSpacing=17;s.MayDockLibraryVerticalSpacing=71;s.Normalize();
            Assert(s.MayDockLibraryMode=="All"&&s.MayDockLibraryIconSize==92&&s.MayDockLibraryHorizontalSpacing==17&&s.MayDockLibraryVerticalSpacing==71,"Remembered mode or independent layout dimensions were overwritten.");
        });
        test("Library migrates existing density once and retains independent All and Mine settings",()=>
        {
            var s=new Settings{MayDockLibraryIconSize=90,MayDockLibraryHorizontalSpacing=18,MayDockLibraryVerticalSpacing=65};s.Normalize();
            Assert(s.MayDockLibraryAllIconSize==90&&s.MayDockLibraryAllHorizontalSpacing==18&&s.MayDockLibraryAllVerticalSpacing==65,"All did not inherit the existing density on migration.");
            s.MayDockLibraryAllIconSize=56;s.MayDockLibraryAllHorizontalSpacing=5;s.MayDockLibraryAllVerticalSpacing=8;s.MayDockLibraryMode="All";s.Normalize();
            var saved=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;saved.Normalize();
            Assert(saved.MayDockLibraryIconSize==90&&saved.MayDockLibraryHorizontalSpacing==18&&saved.MayDockLibraryVerticalSpacing==65,"All changed Mine density.");
            Assert(saved.MayDockLibraryAllIconSize==56&&saved.MayDockLibraryAllHorizontalSpacing==5&&saved.MayDockLibraryAllVerticalSpacing==8,"Repeated normalization or restore copied Mine back over All.");
        });
        test("Library All density fills the available height and adds rows and columns when icons shrink",()=>
        {
            var s=new Settings{MayDockLibraryAllLayoutInitialized=true,MayDockLibraryAllIconSize=120,MayDockLibraryAllHorizontalSpacing=40,MayDockLibraryAllVerticalSpacing=40,MayDockLibraryRows=3,MayDockLibraryColumns=7};s.Normalize();
            var large=MayDockLibraryPolicy.Layout(s,1600,1000,true);
            s.MayDockLibraryAllIconSize=52;var small=MayDockLibraryPolicy.Layout(s,1600,1000,true);
            Assert(large.Rows>3&&small.Rows>large.Rows&&small.Columns>large.Columns,"All retained a personal row/column cap or shrinking did not increase density.");
            Assert(small.Width==1600&&small.Height==1000,"All board left available rows unused.");
            var mine=MayDockLibraryPolicy.Layout(s,1600,1000,false);
            Assert(mine.Rows==3&&mine.Columns<=7&&mine.Icon==104,"All density changed the personal layout.");
            var narrow=MayDockLibraryPolicy.Layout(s,80,90,true);
            Assert(narrow.Columns==1&&narrow.Rows==1&&narrow.TileWidth<=80&&narrow.TileHeight<=90,"Small canvas overflowed or lost its only cell.");
        });
        test("Library categories filter compact pages while All searches across every category",()=>
        {
            var s=new Settings{MayDockLibrarySortByCategory=true,MayDockLibrarySearchAllApps=false};
            var apps=new[]{App("Shared game").ToShortcut(),App("Shared app").ToShortcut(),App("Shared tool").ToShortcut(),App("Different app").ToShortcut()};
            MayDockLibraryPolicy.DiscoverCatalog(s,apps);
            for(int i=0;i<apps.Length;i++)s.MayDockCategoryOverrides[MayDockLibraryPolicy.Id(apps[i])]=new[]{"Games","Applications","Utilities","Applications"}[i];
            Assert(MayDockLibraryPolicy.Pages(s,10,all:true).Count==1,"Category transitions forced unnecessary extra pages.");
            Assert(MayDockLibraryPolicy.Pages(s,10,"Shared",true).Single().Count==3,"All search excluded other categories.");
            Assert(MayDockLibraryPolicy.Pages(s,10,"Shared",true,"Games").Single().Single()==apps[0],"Category selection did not combine with search.");
            MayDockLibraryPolicy.Add(s,apps[2]);
            Assert(MayDockLibraryPolicy.Pages(s,10,all:false,category:"Games").Single().Single()==apps[2],"All filter altered Mine.");
        });
        test("Library discovery updates All without selecting any apps for Mine",()=>
        {
            var s=new Settings();var a=App("A");var b=App("B");var c=App("C");
            Assert(MayDockLibraryPolicy.Discover(s,[a,b]),"First catalog was not saved.");
            Assert(s.MayDockLibraryCatalog.Count==2&&s.MayDockLibraryApps.Count==0,"Discovery populated Mine.");
            Assert(MayDockLibraryPolicy.Add(s,b.ToShortcut())&&!MayDockLibraryPolicy.Add(s,b.ToShortcut()),"Explicit selection or deduplication failed.");
            s.MayDockLibraryAutoAdd=true;MayDockLibraryPolicy.Discover(s,[a,b,c]);
            Assert(s.MayDockLibraryApps.Select(x=>x.Name).SequenceEqual(new[]{"B"}),"New installation was silently selected.");
            Assert(MayDockLibraryPolicy.Remove(s,MayDockLibraryPolicy.Id(b.ToShortcut())),"Could not remove from Mine.");
            Assert(!MayDockLibraryPolicy.Discover(s,[a,b,c])&&s.MayDockLibraryApps.Count==0,"Refresh restored an unselected app.");
            Assert(MayDockLibraryPolicy.Pages(s,2,"C",true).Single().Single().Name=="C","All search omitted an unselected app.");
        });
        test("Library migration archives an untouched catalog without calling it personal",()=>
        {
            var old=Enumerable.Range(0,173).Select(i=>App("App "+i).ToShortcut()).ToList();
            var s=new Settings{MayDockLibraryInitialized=true,MayDockLibraryApps=old};s.Normalize();
            Assert(s.MayDockLibraryPersonalInitialized&&s.MayDockLibraryApps.Count==0,"Auto-catalog became Mine.");
            Assert(s.MayDockLibraryCatalog.Count==173&&s.MayDockLibraryLegacyApps.Count==173,"Migration lost old entries.");
            MayDockLibraryPolicy.Add(s,old[4]);s.Normalize();
            Assert(s.MayDockLibraryApps.Count==1&&s.MayDockLibraryLegacyApps.Count==173,"Migration repeated or damaged its snapshot.");
            var arranged=new Settings{MayDockLibraryInitialized=true,MayDockLibraryApps=old,MayDockLibraryPageBreaks=[MayDockLibraryPolicy.Id(old[7])]};arranged.Normalize();
            Assert(arranged.MayDockLibraryApps.Count==0&&arranged.MayDockLibraryLegacyPageBreaks.Count==1,"Old automatic library was falsely made personal or lost.");
            Assert(MayDockLibraryPolicy.ImportLegacy(arranged)&&arranged.MayDockLibraryApps.Count==173&&arranged.MayDockLibraryPageBreaks.Count==1,"Explicit previous layout restore did not preserve its page arrangement.");
        });
        test("Library deduplicates launch targets while preserving distinct arguments and executables",()=>
        {
            var items=new[]{App("Cheat Engine 64-bit").ToShortcut(),App("Cheat Engine 64-bit duplicate").ToShortcut(),App("Cheat Engine alternate").ToShortcut(),App("Cheat Engine 32-bit").ToShortcut()};
            var result=MayDockLibraryCatalog.Deduplicate(items,item=>MayDockLibraryCatalog.LaunchIdentity(item==items[3]?@"C:\Tools\ce32.exe":@"C:\Tools\ce64.exe",item==items[2]?"--alternate":""));
            Assert(result.Count==3,"Equivalent shortcut duplicates or different launch targets were handled incorrectly.");
            Assert(MayDockLibraryCatalog.LaunchIdentity(@"C:\Tools\CE64.exe","")==MayDockLibraryCatalog.LaunchIdentity(@"c:\tools\ce64.EXE",""),"Windows executable identity was not canonical.");
            Assert(MayDockLibraryCatalog.LaunchIdentity(@"C:\Tools\ce64.exe","--name A")!=MayDockLibraryCatalog.LaunchIdentity(@"C:\Tools\ce64.exe","--name a"),"Case-sensitive argument variants were merged.");
        });
        test("Library persists deliberate page groups and reorders across pages independently of pins",()=>
        {
            var s=new Settings();foreach(var item in new[]{App("A"),App("B"),App("C"),App("D"),App("E")})MayDockLibraryPolicy.Add(s,item.ToShortcut());
            var c=MayDockLibraryPolicy.Id(App("C").ToShortcut());
            Assert(MayDockLibraryPolicy.Move(s,3,c,2,null),"Move to a new page failed.");
            var pages=MayDockLibraryPolicy.Pages(s,3);Assert(pages.Count==3&&pages[0].Count==2&&pages[1].Count==2&&pages[2][0].Name=="C","Page grouping collapsed.");
            var a=MayDockLibraryPolicy.Id(App("A").ToShortcut());var d=MayDockLibraryPolicy.Id(App("D").ToShortcut());
            Assert(MayDockLibraryPolicy.Move(s,3,a,1,d),"Cross-page reorder failed.");
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;restored.Normalize();
            pages=MayDockLibraryPolicy.Pages(restored,50);
            Assert(pages.Count==3&&pages[0][0].Name=="B"&&pages[1].Select(x=>x.Name).SequenceEqual(new[]{"A","D","E"})&&pages[2][0].Name=="C","Saved layout or page boundaries failed to survive larger monitor.");
            Assert(restored.MayDockPins.Count==s.MayDockPins.Count,"Library changed dock pins.");
        });
        test("Library search and validation retain underlying order and reject duplicate or network targets",()=>
        {
            var s=new Settings{MayDockLibraryApps=[App("Alpha").ToShortcut(),App("Beta").ToShortcut(),new(){Name="Duplicate",Target=@"c:\synthetic\ALPHA.LNK"},new(){Name="Forbidden",Target=@"\\server\share\app.exe"},new(){Name="Invalid",Target="javascript:1"}]};
            s.Normalize();Assert(s.MayDockLibraryApps.Count==2,"Invalid or duplicate apps survived.");
            Assert(MayDockLibraryPolicy.Pages(s,3,"  ALPHA ").Single().Single().Name=="Alpha","Search was not case-insensitive.");
            Assert(MayDockLibraryPolicy.Pages(s,3,"none").Single().Count==0&&s.MayDockLibraryApps.Count==2,"Filtering mutated the arrangement.");
        });
        test("Library free positions survive page reorder serialization and filtering",()=>
        {
            var s=new Settings{MayDockLibrarySnapToGrid=false};
            var apps=Enumerable.Range(0,6).Select(i=>App("Position "+i).ToShortcut()).ToArray();
            foreach(var item in apps)MayDockLibraryPolicy.Add(s,item);
            var id=MayDockLibraryPolicy.Id(apps[1]);
            Assert(MayDockLibraryPolicy.Place(s,id,.213,.674,3,1),"Free placement failed.");
            Assert(MayDockLibraryPolicy.MovePage(s,3,0,1),"Page reorder failed.");
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;restored.Normalize();
            var page=MayDockLibraryPolicy.Pages(restored,20);
            Assert(page.Count==2&&page[0][0].Name=="Position 3"&&page[1][0].Name=="Position 0","Page order was not persisted independently of capacity.");
            var position=restored.MayDockLibraryPositions.Single();
            Assert(position.Id==id&&Math.Abs(position.X-.213)<.00001&&Math.Abs(position.Y-.674)<.00001,"Page reorder damaged an icon position.");
            MayDockLibraryPolicy.Pages(restored,3,"Position 1");
            Assert(restored.MayDockLibraryPositions.Count==1&&restored.MayDockLibraryApps.Select(a=>a.Target).SequenceEqual(s.MayDockLibraryApps.Select(a=>a.Target)),"Search changed layout or launch metadata.");
            Assert(MayDockLibraryPolicy.Remove(restored,id)&&restored.MayDockLibraryPositions.Count==0,"Removed app left an orphan position.");
        });
        test("Library snapping swaps occupied cells without changing app or pin order",()=>
        {
            var s=new Settings();var a=App("Snap A").ToShortcut();var b=App("Snap B").ToShortcut();
            MayDockLibraryPolicy.Add(s,a);MayDockLibraryPolicy.Add(s,b);
            Assert(MayDockLibraryPolicy.Place(s,MayDockLibraryPolicy.Id(a),.47,.2,3,2),"Grid placement failed.");
            Assert(s.MayDockLibraryPositions.Single(p=>p.Id==MayDockLibraryPolicy.Id(a)).X==.5,"Drop did not snap to the nearest column.");
            Assert(s.MayDockLibraryPositions.Single(p=>p.Id==MayDockLibraryPolicy.Id(b)).X==0,"Occupied cell did not swap to the source location.");
            Assert(s.MayDockLibraryApps[0]==a&&s.MayDockLibraryApps[1]==b&&s.MayDockPins.Count==DockPinPolicy.Defaults().Count,"Placement modified app order or dock pins.");
            Assert(!MayDockLibraryPolicy.Place(s,MayDockLibraryPolicy.Id(a),double.NaN,0,3,2),"Nonfinite coordinate was accepted.");
            s.MayDockLibraryPositions.Add(new(){Id="missing",X=.5,Y=.5});s.MayDockLibraryBlur=120;s.Normalize();
            Assert(s.MayDockLibraryPositions.Count==2&&s.MayDockLibraryBlur==100,"Invalid positions or blur escaped normalization.");
        });
        test("Explicit local shortcut import copies shell bytes once and keeps the source",()=>
        {
            string folder=Path.Combine(Path.GetTempPath(),"MayBi-library-import-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
            string profile=Path.Combine(folder,"profile"),source=Path.Combine(folder,"Synthetic.url");
            byte[] bytes=System.Text.Encoding.UTF8.GetBytes("[InternetShortcut]\r\nURL=steam://rungameid/42\r\nIconIndex=3\r\n");File.WriteAllBytes(source,bytes);
            try
            {
                var first=MayDockLibraryImports.Create(profile,source);var second=MayDockLibraryImports.Create(profile,source);
                Assert(first.Target!=source&&first.Target==second.Target&&File.ReadAllBytes(first.Target).SequenceEqual(bytes),"Shortcut bytes were rewritten, not copied, or duplicated.");
                Assert(File.ReadAllBytes(source).SequenceEqual(bytes)&&Directory.GetFiles(Path.Combine(profile,"LibraryShortcuts")).Length==1,"Import moved the source or left temporary files.");
                string executable=Path.Combine(folder,"Synthetic.exe");File.WriteAllBytes(executable,[1,2,3]);
                Assert(MayDockLibraryImports.Create(profile,executable).Target==executable,"Executable was copied instead of referenced.");
                File.WriteAllBytes(source,new byte[65537]);bool rejected=false;
                try{MayDockLibraryImports.Create(profile,source);}catch(InvalidDataException){rejected=true;}
                Assert(rejected&&File.ReadAllBytes(first.Target).SequenceEqual(bytes),"Oversized input changed an existing saved shortcut.");
            }
            finally
            {
                var copies=Path.Combine(profile,"LibraryShortcuts");if(Directory.Exists(copies)){foreach(var copy in Directory.GetFiles(copies))File.Delete(copy);Directory.Delete(copies);}
                if(Directory.Exists(profile))Directory.Delete(profile);foreach(var file in Directory.GetFiles(folder))File.Delete(file);Directory.Delete(folder);
            }
        });
    }
}

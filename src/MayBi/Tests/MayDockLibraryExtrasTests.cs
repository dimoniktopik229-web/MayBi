using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class MayDockLibraryExtrasTests
{
    internal static void Run(Action<string,Action> test)
    {
        MayDockLibraryWidgetPlacementTests.Run(test);
        static void Assert(bool ok,string reason){if(!ok)throw new Exception(reason);}
        static Shortcut App(string name)=>new(){Name=name,Target=@"C:\Synthetic\"+name+".exe"};
        test("Library widget pages preserve apps positions independent All layout and widget identity across persistence",()=>
        {
            var s=new Settings();var item=App("Editor");MayDockLibraryPolicy.Add(s,item);MayDockLibraryPolicy.EnsurePersonalPages(s,3);
            string appId=MayDockLibraryPolicy.Id(item);s.MayDockLibraryPositions.Add(new(){Id=appId,X=.27,Y=.41});
            var widget=new MayDockLibraryWidget{Kind="Notes",X=.63,Y=.74,Width=300,Height=220};s.MayDockLibraryPages[0].Widgets.Add(widget);
            int page=MayDockLibraryPolicy.CreatePage(s,3);MayDockLibraryPolicy.MovePage(s,3,0,page);
            var saved=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;saved.Normalize();
            Assert(saved.MayDockLibraryPages[page].Widgets.Single().Id==widget.Id&&saved.MayDockLibraryPages[page].Widgets[0].X==.63,"Widget did not travel with its page.");
            Assert(saved.MayDockLibraryApps.Single().Target==item.Target&&saved.MayDockLibraryPositions.Single().X==.27&&saved.MayDockLibraryAllIconSize==104,"Widget mutation changed launch data, app position or All density.");
        });
        test("Library widget normalization bounds malformed definitions and keeps widget-only pages",()=>
        {
            var s=new Settings();MayDockLibraryPolicy.EnsurePersonalPages(s,3);MayDockLibraryPolicy.CreatePage(s,3);
            var page=s.MayDockLibraryPages[0];var valid=new MayDockLibraryWidget{Kind="Calendar",X=4,Y=-2,Width=900,Height=1};
            page.Widgets=[valid,new(){Id=valid.Id,Kind="Clock"},new(){Kind="Script"},new(){Kind="Clock",X=double.NaN}];s.Normalize();
            Assert(page.Widgets.Count==1&&valid.X==1&&valid.Y==0&&valid.Width==480&&valid.Height==112,"Malformed widgets were not safely normalized.");
            Assert(!MayDockLibraryPolicy.RemoveEmptyPage(s,0)&&s.MayDockLibraryPages.Count==2,"A page containing a widget was erased as empty.");
            page.Widgets.Clear();Assert(MayDockLibraryPolicy.RemoveEmptyPage(s,0),"Explicit deletion of an empty page failed.");
        });
        test("Library ribbon separates installation evidence usage and Games without altering Mine",()=>
        {
            var s=new Settings();var a=App("Editor");var b=App("Game");var c=App("New app");MayDockLibraryPolicy.DiscoverCatalog(s,[a,b,c]);MayDockLibraryPolicy.Add(s,b);
            string id=MayDockLibraryPolicy.Id(b);s.MayDockCategoryOverrides[id]="Games";
            var before=s.MayDockLibraryApps.Select(MayDockLibraryPolicy.Id).ToArray();
            var installed=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase){{c.Name,50}};
            Assert(MayDockLibraryExtras.RibbonApps(s,"Installed",new Dictionary<string,long>()).Count==0,"Discovery time was represented as installation time.");
            Assert(MayDockLibraryExtras.RibbonApps(s,"Installed",installed).Single()==c,"Installation evidence did not select the catalog shortcut.");
            Assert(MayDockLibraryExtras.RibbonApps(s,"Games",installed).Single()==b&&MayDockLibraryExtras.RibbonApps(s,"Games",installed,false).Count==0,"Unprepared game categorization leaked a guess.");
            Assert(MayDockLibraryExtras.RibbonApps(s,"Frequent",installed).Count==0,"Unlaunched apps were presented as frequent.");
            MayDockLibraryExtras.RecordLaunch(s,a,10);MayDockLibraryExtras.RecordLaunch(s,b,20);MayDockLibraryExtras.RecordLaunch(s,a,30);
            Assert(MayDockLibraryExtras.RibbonApps(s,"Frequent",installed).First()==a,"Launch frequency ordering failed.");
            Assert(before.SequenceEqual(s.MayDockLibraryApps.Select(MayDockLibraryPolicy.Id)),"Ribbon changed Mine order or membership.");
        });
        test("Library usage normalization preserves bounded history without executable group identities",()=>
        {
            var s=new Settings();MayDockLibraryExtras.RecordLaunch(s,App("Valid"),100);MayDockLibraryExtras.RecordLaunch(s,new(){Name="Bad",Target=""},200);
            s.MayDockLibraryUsage["bad"]=new(){Count=-3,LastOpened=20};s.MayDockLibraryUsage["future-entry"]=new(){Count=int.MaxValue,LastOpened=400};
            MayDockLibraryExtras.NormalizeUsage(s);
            Assert(s.MayDockLibraryUsage.Count==2&&s.MayDockLibraryUsage["future-entry"].Count==1000000,"Usage was unbounded or invalid entries survived.");
            var saved=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;saved.Normalize();
            Assert(saved.MayDockLibraryUsage[MayDockLibraryPolicy.Id(App("Valid"))].Count==1,"Successful history was lost during persistence.");
        });
        test("Library recommendations separate launch evidence from the installation filter and reserve compact controls",()=>
        {
            var s=new Settings();var frequent=App("Editor");var installed=App("New app");var game=App("Game");var personal=App("Personal");
            MayDockLibraryPolicy.DiscoverCatalog(s,[frequent,installed,game,personal]);MayDockLibraryPolicy.Add(s,personal);
            s.MayDockCategoryOverrides[MayDockLibraryPolicy.Id(game)]="Games";
            MayDockLibraryExtras.RecordLaunch(s,frequent,100);MayDockLibraryExtras.RecordLaunch(s,game,200);MayDockLibraryExtras.RecordLaunch(s,frequent,300);
            var dates=new Dictionary<string,long>{{installed.Name,100},{frequent.Name,90}};
            var ribbon=MayDockLibraryExtras.RibbonApps(s,"Recommended",dates);
            Assert(ribbon.SequenceEqual(new[]{frequent,game,personal}),"Recommendations included an unopened install, duplicated an app, or lost usage order.");
            Assert(MayDockLibraryExtras.RibbonApps(s,"Frequent",dates).SequenceEqual(new[]{frequent,game})&&MayDockLibraryExtras.RibbonApps(s,"Installed",dates).SequenceEqual(new[]{installed,frequent}),"Category switching changed its actual evidence.");
            Assert(s.MayDockLibraryApps.SequenceEqual(new[]{personal}),"Rendering ribbon recommendations changed personal membership.");
            Assert(MayDockLibraryExtras.RibbonCapacity(720,false)==12&&MayDockLibraryExtras.RibbonCapacity(300,true)<MayDockLibraryExtras.RibbonCapacity(720,true),"Ribbon does not adapt to smaller screens.");
        });
        test("Smart ribbon uses real foreground activity and recent opens, not untouched alphabetical games",()=>
        {
            var s=new Settings();var editor=App("Editor");var game=App("Actual Game");var untouched=App("AAA Unplayed Game");var favorite=App("Favorite");
            MayDockLibraryPolicy.DiscoverCatalog(s,[editor,game,untouched,favorite]);
            s.MayDockCategoryOverrides[MayDockLibraryPolicy.Id(untouched)]="Games";s.MayDockPins.Add(favorite);
            var now=new DateTimeOffset(2026,11,20,14,0,0,TimeSpan.Zero);
            MayDockLibraryExtras.RecordLaunch(s,editor,now.AddHours(-1).ToUnixTimeMilliseconds());
            var foreground=new[]{new ForegroundUsageBucket{App="ActualGame",Game=true,Day=DateOnly.FromDateTime(now.Date),Seconds=3600}};
            var dates=new Dictionary<string,long>();
            var recommendations=MayDockLibraryExtras.RibbonApps(s,"Recommended",dates,true,foreground,now);
            Assert(recommendations.Contains(game)&&recommendations.Contains(editor)&&recommendations.Contains(favorite)&&!recommendations.Contains(untouched),"Recommendations ignored real usage/favorites or invented a game recommendation.");
            Assert(MayDockLibraryExtras.RibbonApps(s,"Frequent",dates,true,foreground,now).First()==game,"Actual foreground duration did not influence frequency.");
            Assert(MayDockLibraryExtras.RibbonApps(s,"Recent",dates,true,foreground,now).First()==editor,"Recently opened did not preserve real launch recency.");
        });
        test("Ribbon foreground activity accepts only known app IDs, coalesces fast switches and uses current running fallback",()=>
        {
            var s=new Settings();var a=App("Observed");var b=App("Other");var installed=App("Unused Install");
            MayDockLibraryPolicy.DiscoverCatalog(s,[a,b,installed]);string aid=MayDockLibraryPolicy.Id(a),bid=MayDockLibraryPolicy.Id(b);
            var none=new Dictionary<string,string>();var keys=MayDockLibraryExtras.KnownWindowKeys(s,none,none);
            Assert(keys.GetValueOrDefault(DockPinPolicy.Key(a.Target))==aid&&keys.GetValueOrDefault(DockPinPolicy.Key(b.Target))==bid,"Known executable identities were not mapped.");
            Assert(MayDockLibraryExtras.RibbonApps(s,"Recommended",new Dictionary<string,long>{{installed.Name,200}},runningIds:[bid]).SequenceEqual(new[]{b}),"An unopened installation replaced a running known application.");
            MayDockLibraryExtras.RecordLaunch(s,a,1000);Assert(!MayDockLibraryExtras.RecordForeground(s,aid,2000),"A launch and immediate foreground event counted as two uses.");
            Assert(!MayDockLibraryExtras.RecordForeground(s,"target:C:\\Unknown.exe",62000)&&MayDockLibraryExtras.RecordForeground(s,aid,62000)&&!MayDockLibraryExtras.RecordForeground(s,aid,63000),"Unknown foreground ID or repeated switch was recorded.");
            Assert(s.MayDockLibraryUsage[aid].Count==2&&s.MayDockLibraryUsage[aid].LastOpened==62000,"Foreground event failed to retain bounded use count and recency.");
        });
        test("Field geometry is independent per page and All reflows every catalog application without moving Mine",()=>
        {
            var s=new Settings();var items=Enumerable.Range(0,40).Select(i=>App("App "+i)).ToArray();MayDockLibraryPolicy.DiscoverCatalog(s,items);
            foreach(var item in items.Take(6))MayDockLibraryPolicy.Add(s,item);
            MayDockLibraryPolicy.EnsurePersonalPages(s,3);var one=s.MayDockLibraryPages[0];var two=s.MayDockLibraryPages[1];
            one.FieldWidth=65;one.FieldHeight=75;one.GridPrecision=5;s.MayDockLibraryPositions.Add(new(){Id=one.AppIds[0],X=.25,Y=.55});
            var basis=MayDockLibraryPolicy.Layout(s,1200,700,false);var resized=MayDockLibraryPolicy.PageLayout(s,basis,one,1200,700,requiredItems:3);
            Assert(resized.Width==780&&resized.Height==525&&two.FieldWidth==null&&two.FieldHeight==null,"Personal field percentage leaked to another page or ignored the viewport.");
            var full=MayDockLibraryPolicy.Layout(s,1200,700,true);s.MayDockLibraryAllFieldWidth=50;s.MayDockLibraryAllFieldHeight=50;
            var small=MayDockLibraryPolicy.Layout(s,1200,700,true);Assert(small.Width==600&&small.Height==350&&small.Columns*small.Rows<full.Columns*full.Rows,"All field did not reduce page capacity.");
            var all=MayDockLibraryPolicy.Pages(s,small.Columns*small.Rows,all:true).SelectMany(p=>p).Select(MayDockLibraryPolicy.Id).ToArray();
            Assert(all.Length==items.Length&&all.Distinct().Count()==items.Length&&s.MayDockLibraryPages[0].AppIds.Count==3&&s.MayDockLibraryPositions.Single().X==.25,"All reflow dropped an app, changed membership, or moved a personal position.");
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;restored.Normalize();
            Assert(restored.MayDockLibraryAllFieldWidth==50&&restored.MayDockLibraryPages[0].FieldWidth==65&&restored.MayDockLibraryPages[0].GridPrecision==5,"Field or precision preferences did not persist.");
        });
        test("Fine placement subdivides the lattice without changing page capacity or losing exact drop locations",()=>
        {
            var s=new Settings();var a=App("Precise");MayDockLibraryPolicy.Add(s,a);MayDockLibraryPolicy.EnsurePersonalPages(s,6);
            var page=s.MayDockLibraryPages[0];page.GridPrecision=3;
            var fine=MayDockLibraryExtras.FineGrid(3,2,3);Assert(fine==(7,4),"Fine grid did not subdivide the regular app lattice.");
            string id=MayDockLibraryPolicy.Id(a);Assert(MayDockLibraryExtras.PlaceOnGrid(s,id,1d/6,1d/3,3,2,6,900,500,180,190),"Fine point placement rejected an empty intermediate point.");
            var p=MayDockLibraryPolicy.GridLocations(s,new[]{a},3,2)[id];
            Assert(Math.Abs(p.X-1d/6)<.00001&&Math.Abs(p.Y-1d/3)<.00001&&s.MayDockLibraryPageCapacity==6&&page.AppIds.Count==1,"Fine placement snapped back to the coarse grid or changed the collection.");
        });
        test("Library regular grid keeps uniform centres independent artwork sizes and exchanges occupied cells safely",()=>
        {
            var s=new Settings();var apps=Enumerable.Range(0,6).Select(i=>App("Grid "+i)).ToArray();foreach(var app in apps)MayDockLibraryPolicy.Add(s,app);
            MayDockLibraryPolicy.EnsurePersonalPages(s,6);s.MayDockLibraryItemSizes[MayDockLibraryPolicy.Id(apps[0])]=52;s.MayDockLibraryItemSizes[MayDockLibraryPolicy.Id(apps[1])]=140;
            var centres=MayDockLibraryExtras.GridCenters(3,2,900,500,180,190);
            Assert(centres.Length==6&&Math.Abs((centres[1].X-centres[0].X)-(centres[2].X-centres[1].X))<.00001&&centres[0].X==centres[3].X&&centres[1].Y==centres[0].Y,"Grid columns or rows are not regular.");
            Assert(MayDockLibraryExtras.PlaceOnGrid(s,MayDockLibraryPolicy.Id(apps[0]),1,0,3,2,6,900,500,180,190),"A full-grid exchange failed.");
            var locations=MayDockLibraryPolicy.GridLocations(s,apps,3,2);
            Assert(locations[MayDockLibraryPolicy.Id(apps[0])]==(1,0)&&locations[MayDockLibraryPolicy.Id(apps[2])]==(0,0),"The targeted cell did not exchange with the source.");
            Assert(locations.Values.Distinct().Count()==6,"Grid placement created overlap.");
            var before=s.MayDockLibraryPositions.Select(p=>(p.Id,p.X,p.Y)).ToArray();
            MayDockLibraryPolicy.SetPagePlacement(s,s.MayDockLibraryPages[0],false,locations);var free=s.MayDockLibraryPositions.Select(p=>(p.Id,p.X,p.Y)).ToArray();
            MayDockLibraryPolicy.SetPagePlacement(s,s.MayDockLibraryPages[0],true,locations);
            Assert(free.SequenceEqual(s.MayDockLibraryPositions.Select(p=>(p.Id,p.X,p.Y)))&&before.All(p=>s.MayDockLibraryPositions.Any(q=>q.Id==p.Id&&q.X==p.X&&q.Y==p.Y)),"Placement toggle moved saved coordinates.");
        });
        test("Library synthetic file import targets the chosen page and moving it does not move the user file",()=>
        {
            string folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"MayBi-library-page-drop-"+Guid.NewGuid().ToString("N"));System.IO.Directory.CreateDirectory(folder);
            try
            {
                string source=System.IO.Path.Combine(folder,"Synthetic document.txt");System.IO.File.WriteAllText(source,"Synthetic content only");
                var s=new Settings();MayDockLibraryPolicy.EnsurePersonalPages(s,3);int destination=MayDockLibraryPolicy.CreatePage(s,3);
                var shortcut=MayDockLibraryImports.Create(folder,source);
                Assert(MayDockLibraryPolicy.Add(s,shortcut,destination)&&s.MayDockLibraryPages[destination].AppIds.Single()==MayDockLibraryPolicy.Id(shortcut)&&s.MayDockLibraryPages[0].AppIds.Count==0,"File drop was inserted on a different page.");
                Assert(MayDockLibraryPolicy.Move(s,3,MayDockLibraryPolicy.Id(shortcut),0,null)&&s.MayDockLibraryPages[destination].AppIds.Count==0&&System.IO.File.ReadAllText(source)=="Synthetic content only"&&shortcut.Target==source,"Moving a library reference changed the underlying file.");
            }
            finally{System.IO.Directory.Delete(folder,true);}
        });
    }
}

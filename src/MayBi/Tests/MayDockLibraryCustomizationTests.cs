using System;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class MayDockLibraryCustomizationTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
        static Shortcut App(string name)=>new(){Name=name,Target=@"C:\Synthetic\"+name+".exe"};
        test("Personal page dimensions decorations and lock persist independently of All",()=>
        {
            var s=new Settings();var apps=Enumerable.Range(0,4).Select(i=>App("Item "+i)).ToArray();foreach(var item in apps)MayDockLibraryPolicy.Add(s,item);
            MayDockLibraryPolicy.EnsurePersonalPages(s,6);
            var page=s.MayDockLibraryPages[0];page.Columns=5;page.Rows=2;page.ShowGrid=false;
            var id=MayDockLibraryPolicy.Id(apps[0]);page.LockedIds=[id,"invalid"];
            var section=new MayDockLibraryDecoration{Kind="Section",Text="Work",X=.2,Y=.5,Width=250,Height=40};
            page.Decorations=[section,new(){Kind="Unknown"},new(){Kind="Label",Id=section.Id}];
            page.Widgets.Add(new(){Kind="Clock"});
            s.MayDockLibraryPositions.Add(new(){Id=id,X=.15,Y=.11});
            int next=MayDockLibraryPolicy.CreatePage(s,6);MayDockLibraryPolicy.MovePage(s,6,0,next);
            var saved=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;saved.Normalize();
            var restored=saved.MayDockLibraryPages[next];
            Assert(restored.Columns==5&&restored.Rows==2&&!restored.ShowGrid&&restored.LockedIds.SequenceEqual(new[]{id}),"Per-page density and lock state did not persist.");
            Assert(restored.Decorations.Single().Id==section.Id&&restored.Decorations[0].Text=="Work"&&restored.Widgets.Count==1,"Page decorations or existing widget identity changed.");
            var all=MayDockLibraryPolicy.Layout(saved,1500,800,true);
            var mine=MayDockLibraryPolicy.PageLayout(saved,MayDockLibraryPolicy.Layout(saved,1500,800,false),restored,1500,800,requiredItems:4);
            Assert(mine.Columns==5&&mine.Rows==2&&all==MayDockLibraryPolicy.Layout(s,1500,800,true),"Per-page geometry affected All or did not use the requested density.");
            Assert(saved.MayDockLibraryPositions.Single().X==.15,"Saved icon position was lost.");
            MayDockLibraryPolicy.CreatePage(saved,6);var empty=saved.MayDockLibraryPages[^1];empty.Decorations.Add(new(){Kind="Spacer"});
            Assert(!MayDockLibraryPolicy.RemoveEmptyPage(saved,saved.MayDockLibraryPages.Count-1),"A spacer-only page was deleted as empty.");
        });
        test("Library lock prevents grid swap and cross-page movement",()=>
        {
            var s=new Settings();var a=App("Movable");var b=App("Locked");MayDockLibraryPolicy.Add(s,a);MayDockLibraryPolicy.Add(s,b);
            MayDockLibraryPolicy.EnsurePersonalPages(s,2);MayDockLibraryPolicy.CreatePage(s,2);
            string source=MayDockLibraryPolicy.Id(a),target=MayDockLibraryPolicy.Id(b);
            s.MayDockLibraryPages[0].LockedIds.Add(target);
            Assert(!MayDockLibraryPolicy.Move(s,2,target,1,null)&&!MayDockLibraryPolicy.Place(s,target,0,1,2,1),"Locked app could still be moved.");
            Assert(!MayDockLibraryPolicy.Place(s,source,1,0,2,1),"Grid swap displaced a locked app.");
            MayDockLibraryExtras.PlaceOnGrid(s,source,1,0,2,1,2,500,200,120,130);
            var locations=MayDockLibraryPolicy.GridLocations(s,new[]{a,b},2,1);
            // A finer snap lattice may find a nearer free point for the
            // movable icon; the locked app must remain exact and nonoverlapping.
            Assert(locations[target]==(1,0)&&Math.Abs(locations[target].X-locations[source].X)*(500-120-8)>=120-.1,"Grid drag displaced or overlapped the locked icon.");
        });
        test("Layout undo deep-restores personal positions widgets decorations locks and page order only",()=>
        {
            var s=new Settings();var a=App("First");var b=App("Second");MayDockLibraryPolicy.Add(s,a);MayDockLibraryPolicy.Add(s,b);MayDockLibraryPolicy.EnsurePersonalPages(s,2);
            string aid=MayDockLibraryPolicy.Id(a);var page=s.MayDockLibraryPages[0];string pageId=page.Id;
            page.Widgets.Add(new(){Kind="Notes",X=.4});page.Decorations.Add(new(){Kind="Label",Text="Original"});page.LockedIds.Add(aid);
            s.MayDockLibraryPositions.Add(new(){Id=aid,X=.3,Y=.4});
            var history=new MayDockLibraryLayoutHistory();history.Push(s,pageId);
            page.Widgets[0].X=.9;page.Decorations[0].Text="Changed";page.LockedIds.Clear();page.Rows=6;s.MayDockLibraryPositions[0].X=.9;MayDockLibraryPolicy.CreatePage(s,2);MayDockLibraryPolicy.Remove(s,aid);
            s.MayDockLibraryCatalog.Add(App("Catalog"));s.MayDockLibraryAllIconSize=75;
            Assert(history.Undo(s,out string? oldPage)&&oldPage==pageId,"Undo did not identify the restored page.");
            var restored=s.MayDockLibraryPages.Single();
            Assert(s.MayDockLibraryApps.Count==2&&restored.LockedIds.Single()==aid&&restored.Rows==null&&restored.Widgets[0].X==.4&&restored.Decorations[0].Text=="Original"&&s.MayDockLibraryPositions.Single().X==.3,"Undo failed to restore the deep personal snapshot.");
            Assert(s.MayDockLibraryCatalog.Single().Name=="Catalog"&&s.MayDockLibraryAllIconSize==75,"Undo changed independent All settings.");
        });
        test("A page folder or launch-set is a typed reference independent of global group membership",()=>
        {
            var s=new Settings();MayDockLibraryPolicy.EnsurePersonalPages(s,4);
            var group=new MayDockAppGroup{Name="Folder",Kind=MayDockAppGroupKind.Folder,Items=[App("Member")]};
            Assert(DockAppGroupPolicy.Save(s,group),"Global group could not be saved.");
            string identity=DockAppGroupPolicy.Identity(group);var page=s.MayDockLibraryPages[0];
            page.Decorations.Add(new(){Kind="Group",GroupIdentity=identity,X=.8,Y=.4,Width=120,Height=160});
            page.Decorations.Add(new(){Kind="Group",GroupIdentity="fake-shortcut"});
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;restored.Normalize();
            var reference=restored.MayDockLibraryPages[0].Decorations.Single();
            Assert(reference.Kind=="Group"&&reference.GroupIdentity==identity&&reference.X==.8,"Typed group reference did not persist.");
            Assert(restored.MayDockLibraryApps.Count==0&&restored.MayDockLibraryCatalog.Count==0&&DockAppGroupPolicy.Find(restored,identity)!=null,"Group reference fabricated a launch shortcut.");
            restored.MayDockLibraryPages[0].Decorations.Remove(reference);
            Assert(DockAppGroupPolicy.Find(restored,identity)?.Items.Count==1,"Removing a page reference deleted or modified the global group.");
        });
        test("Grid widget placement bounds reject icon and decoration intersections; apps avoid widgets",()=>
        {
            var s=new Settings();var app=App("Source");
            MayDockLibraryPolicy.Add(s,app);MayDockLibraryPolicy.EnsurePersonalPages(s,3);
            var widget=new MayDockLibraryWidget{X=1,Y=0,Width=120,Height=130};
            s.MayDockLibraryPages[0].Widgets.Add(widget);
            var bounds=MayDockLibraryCustomization.WidgetBounds(widget,600,200);
            var icon=new System.Windows.Rect(4,4,120,130);
            var decoration=new System.Windows.Rect(250,4,40,80);
            Assert(MayDockLibraryCustomization.IsUnoccupied(bounds,new[]{icon,decoration}),"Free widget location was incorrectly rejected.");
            Assert(!MayDockLibraryCustomization.IsUnoccupied(MayDockLibraryCustomization.WidgetBounds(widget,600,200,newX:0),new[]{icon}),"Widget drag overlapped an application.");
            Assert(!MayDockLibraryCustomization.IsUnoccupied(MayDockLibraryCustomization.WidgetBounds(widget,600,200,400,130),new[]{decoration}),"Widget resize overlapped a decoration.");
            string id=MayDockLibraryPolicy.Id(app);
            MayDockLibraryExtras.PlaceOnGrid(s,id,1,0,3,1,3,600,200,120,130);
            Assert(MayDockLibraryPolicy.GridLocations(s,new[]{app},3,1)[id].X<1,"Application snapping entered the widget bounds.");
        });
        test("Spacer blocks a snap target without displacing an existing icon",()=>
        {
            var s=new Settings();var a=App("Movable");MayDockLibraryPolicy.Add(s,a);MayDockLibraryPolicy.EnsurePersonalPages(s,3);
            s.MayDockLibraryPages[0].Decorations.Add(new(){Kind="Spacer",Width=120,Height=130,X=1,Y=0});
            var id=MayDockLibraryPolicy.Id(a);
            MayDockLibraryExtras.PlaceOnGrid(s,id,1,0,3,1,3,600,200,120,130);
            var location=MayDockLibraryPolicy.GridLocations(s,new[]{a},3,1)[id];
            Assert(location.X<1,"A grid drag entered the reserved spacer.");
        });
    }
}

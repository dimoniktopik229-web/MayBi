using System;
using System.Linq;

namespace MayBi;

internal static class MayDockLibraryGridTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
        static Shortcut App(string name)=>new(){Name=name,Target=@"C:\Synthetic\"+name+".exe"};
        static bool OnLattice(double value,int count)=>count<=1?Math.Abs(value)<.00001:Math.Abs(value*(count-1)-Math.Round(value*(count-1)))<.00001;
        test("Align to grid moves loose icons onto whole cells and keeps locked icons in place",()=>
        {
            var s=new Settings();var apps=Enumerable.Range(0,5).Select(i=>App("Loose "+i)).ToArray();foreach(var app in apps)MayDockLibraryPolicy.Add(s,app);
            MayDockLibraryPolicy.EnsurePersonalPages(s,6);var page=s.MayDockLibraryPages[0];page.PreservePositions=true;page.PrecisePositions=true;page.GridPrecision=3;
            void Put(int index,double x,double y)=>s.MayDockLibraryPositions.Add(new(){Id=MayDockLibraryPolicy.Id(apps[index]),X=x,Y=y});
            Put(0,.17,.3);Put(1,.52,.04);Put(2,.9,.1);Put(3,.31,.71);
            page.LockedIds.Add(MayDockLibraryPolicy.Id(apps[2]));
            Assert(MayDockLibraryPolicy.AlignPage(s,page,apps,3,2),"Aligning a loose page reported no change.");
            var locations=MayDockLibraryPolicy.GridLocations(s,apps,3,2);
            var locked=locations[MayDockLibraryPolicy.Id(apps[2])];
            Assert(Math.Abs(locked.X-.9)<.00001&&Math.Abs(locked.Y-.1)<.00001,"A locked icon moved.");
            var free=apps.Where((_,i)=>i!=2).Select(a=>locations[MayDockLibraryPolicy.Id(a)]).ToArray();
            Assert(free.All(p=>OnLattice(p.X,3)&&OnLattice(p.Y,2)),"An unlocked icon stayed between cells.");
            Assert(free.Distinct().Count()==free.Length&&!free.Contains((1d,0d)),"Aligned icons overlap each other or the locked icon's cell.");
            Assert(!page.PrecisePositions&&page.PreservePositions,"The page still uses fine placement after aligning.");
            Assert(!MayDockLibraryPolicy.AlignPage(s,page,apps,3,2),"Aligning an aligned page reported a change.");
        });
        test("Dragging near a whole cell snaps to it while a deliberate fine point is kept",()=>
        {
            var s=new Settings();var a=App("Magnet");MayDockLibraryPolicy.Add(s,a);MayDockLibraryPolicy.EnsurePersonalPages(s,6);
            s.MayDockLibraryPages[0].GridPrecision=3;string id=MayDockLibraryPolicy.Id(a);
            // Fine step is 1/6 of the span: .6 is closer to the fine point
            // at 2/3 than to the whole cell at .5, but the cell must win.
            Assert(MayDockLibraryExtras.PlaceOnGrid(s,id,.6,0,3,2,6,900,500,180,190),"The drop was rejected.");
            var p=MayDockLibraryPolicy.GridLocations(s,new[]{a},3,2)[id];
            Assert(Math.Abs(p.X-.5)<.00001&&Math.Abs(p.Y)<.00001,"A near miss stayed between columns.");
            Assert(MayDockLibraryExtras.PlaceOnGrid(s,id,2d/3,0,3,2,6,900,500,180,190),"The deliberate drop was rejected.");
            p=MayDockLibraryPolicy.GridLocations(s,new[]{a},3,2)[id];
            Assert(Math.Abs(p.X-2d/3)<.00001,"An exact fine point was pulled to a whole cell.");
        });
        test("Library tiles use whole pixels, even steps and one label baseline",()=>
        {
            var s=new Settings();var apps=Enumerable.Range(0,12).Select(i=>App("Tile "+i)).ToArray();
            var layout=MayDockLibraryPolicy.Layout(s,1003.7,707.3,true);
            var bounds=apps.Select((a,i)=>MayDockLibraryPolicy.PlaceTile(s,layout,a,i,true,false,true,null).Bounds).ToArray();
            Assert(bounds.All(b=>b.X==Math.Round(b.X)&&b.Y==Math.Round(b.Y)),"A tile sits on a fractional pixel.");
            var row=bounds.Take(Math.Min(layout.Columns,bounds.Length)).Select(b=>b.X).ToArray();
            var steps=row.Zip(row.Skip(1),(l,r)=>r-l).ToArray();
            Assert(steps.Length==0||steps.Max()-steps.Min()<=1,"Columns are not evenly spaced.");
            Assert(bounds.Take(row.Length).Select(b=>b.Y).Distinct().Count()==1,"A row is not straight.");
            foreach(var (size,slot) in new[]{(52d,64d),(64d,64d),(53d,64d)})
            {
                var margin=MayDockLibraryWindow.ArtworkSlotMargin(size,slot);
                Assert(Math.Abs(margin.Top+size+margin.Bottom-(slot+8))<.00001,"Artwork of another size moves the label.");
                Assert(Math.Abs(margin.Top-(margin.Bottom-8))<=1,"Artwork is not centred in its slot.");
            }
        });
        test("Free placement starts from centred cells",()=>
        {
            var s=new Settings{MayDockLibrarySnapToGrid=false};var apps=Enumerable.Range(0,3).Select(i=>App("Free "+i)).ToArray();
            var layout=MayDockLibraryPolicy.Layout(s,900,500,false);
            var first=MayDockLibraryPolicy.PlaceTile(s,layout,apps[0],0,false,false,false,null).Bounds;
            double cellLeft=(layout.Width-layout.Columns*layout.CellX)/2;
            Assert(Math.Abs(first.X+first.Width/2-(cellLeft+layout.CellX/2))<=1,"The first free tile is not centred in its cell.");
            Assert(Math.Abs(first.Y+first.Height/2-layout.CellY/2)<=1,"The first free tile is not vertically centred in its row.");
        });
    }
}

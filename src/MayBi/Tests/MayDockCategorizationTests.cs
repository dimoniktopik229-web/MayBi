using System;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class MayDockCategorizationTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string message){if(!value)throw new Exception(message);}
        static Shortcut App(string name,string? path=null)=>new(){Name=name,Target=path??$@"C:\Fixture\{name}.lnk"};
        test("MayDock offline text index contains real application and game aliases beyond built-in examples",()=>
        {
            var counts=MayDockCategorization.IndexCounts;Assert(counts.Apps>15000&&counts.Games>150000,"Category dataset missing or unexpectedly small.");
            var settings=new Settings();
            Assert(MayDockCategorization.Category(App("OpenToolbox"),settings)=="Applications"&&MayDockCategorization.Category(App("Message Quest"),settings)=="Games","Embedded catalogue did not recognize real names.");
            Assert(MayDockCategorization.Category(App("World of Tanks"),settings)=="Games"&&MayDockCategorization.Category(App("Steam"),settings)=="Applications","Known game or launcher classification incorrect.");
        });
        test("MayDock sorting separates games, apps, utilities, system and unknowns without changing personal order",()=>
        {
            var settings=new Settings();var items=new[]{App("Unknown fixture ZQX-5512"),App("Windows settings"),App("HWiNFO64"),App("Firefox"),App("Valheim")};
            var sorted=MayDockCategorization.Sort(items,settings);
            Assert(sorted.Select(x=>MayDockCategorization.Category(x,settings)).SequenceEqual(MayDockCategorization.Categories)&&items[0].Name.StartsWith("Unknown"),"Sorting grouped incorrectly or changed source.");
            settings.MayDockLibraryCatalog=items.ToList();settings.MayDockLibrarySortByCategory=true;settings.MayDockLibraryPersonalInitialized=true;settings.Normalize();
            Assert(MayDockLibraryPolicy.Pages(settings,21,"",true).Single().Select(x=>MayDockCategorization.Category(x,settings)).SequenceEqual(MayDockCategorization.Categories),"Sorted All did not fill the page or keep category order.");
        });
        test("MayDock explicit category correction overrides automatic classification and persists",()=>
        {
            var app=App("Valheim");var id=DockPinPolicy.Identity(app);var settings=new Settings{MayDockCategoryOverrides=new(){[id]="Utilities",["bad"]="Other",["target:C:\\Fixture\\Other.exe"]="Invalid"}};settings.Normalize();
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;restored.Normalize();
            Assert(restored.MayDockCategoryOverrides.Count==1&&MayDockCategorization.Category(app,restored)=="Utilities","Manual category lost or invalid entries retained.");
            restored.MayDockCategoryOverrides.Remove(id);Assert(MayDockCategorization.Category(app,restored)=="Games","Returning to automatic did not reclassify.");
        });
    }
}

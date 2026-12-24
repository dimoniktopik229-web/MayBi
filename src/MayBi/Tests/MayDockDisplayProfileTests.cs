using System;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class MayDockDisplayProfileTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string reason){if(!value)throw new Exception(reason);}
        test("MayDock independent display profiles keep legacy single-display settings until explicitly enabled",()=>
        {
            var s=new Settings{MayDockMonitor="legacy-dock",MayStageMonitor="legacy-stage",MayDockEdge="Left",MayStageEdge="Right",MayDockPins=[new(){Name="Original",Target=@"C:\Fixture\Original.exe"}]};
            s.Normalize();
            Assert(!s.MayDockIndependentDisplays&&s.MayDockDisplayProfiles.Count==0,"Legacy settings silently enabled independent panels.");
            var first=MayDockDisplayProfilePolicy.GetOrCreate(s,"monitor-a","Display A");
            var second=MayDockDisplayProfilePolicy.GetOrCreate(s,"monitor-b","Display B");
            Assert(first.MayDockEdge=="Left"&&second.MayStageEdge=="Right"&&first.MayDockMonitor=="monitor-a"&&second.MayStageMonitor=="monitor-b","A new panel lost its inherited layout or explicit monitor.");
            Assert(s.MayDockMonitor=="legacy-dock"&&s.MayStageMonitor=="legacy-stage"&&s.MayDockPins[0].Name=="Original","Creating profiles changed the legacy layout.");
        });
        test("MayDock independent display profiles deeply isolate pins, customizations and icon order",()=>
        {
            var s=new Settings{MayDockPins=[new(){Name="Original",Target=@"C:\Fixture\Original.exe"}]};
            var id=DockPinPolicy.Identity(s.MayDockPins[0]);s.MayDockItemOrder=[id];s.MayDockCustomNames[id]="Shared initial name";s.MayDockCustomIcons[id]=@"C:\Fixture\icon.png";
            var a=MayDockDisplayProfilePolicy.GetOrCreate(s,"a","A");var b=MayDockDisplayProfilePolicy.GetOrCreate(s,"b","B");
            a.MayDockPins[0].Name="A only";a.MayDockPins.Add(new(){Name="Second",Target=@"C:\Fixture\Second.exe"});a.MayDockItemOrder.Clear();a.MayDockCustomNames[id]="A name";a.MayDockCustomIcons.Clear();a.MayDockHiddenUtilities.Add("utility:start");a.MayDockEdge="Top";a.MayStageEnabled=false;a.MayDockFileDropEnabled=false;
            Assert(b.MayDockPins.Count==1&&b.MayDockPins[0].Name=="Original"&&s.MayDockPins[0].Name=="Original","Profiles share mutable shortcuts or pin lists.");
            Assert(b.MayDockItemOrder.SequenceEqual(new[]{id})&&s.MayDockItemOrder.SequenceEqual(new[]{id})&&b.MayDockCustomNames[id]=="Shared initial name"&&b.MayDockCustomIcons.Count==1&&b.MayDockHiddenUtilities.Count==0,"Profile customizations leaked across screens.");
            Assert(b.MayDockEdge=="Bottom"&&b.MayStageEnabled&&b.MayDockFileDropEnabled,"Independent placement or enabled state leaked across screens.");
        });
        test("MayStage order, stacks and middle button follow the shared choice until a display has its own",()=>
        {
            var s=new Settings{MayDockIndependentDisplays=true,MayStageOrder="Recent",MayStageCompactStack=true,MayStageMiddleClick="Close"};
            var a=MayDockDisplayProfilePolicy.GetOrCreate(s,"a","A");var b=MayDockDisplayProfilePolicy.GetOrCreate(s,"b","B");
            bool Has(IMayDockSurfaceSettings surface,string order,bool stacks,string middle)=>MayStagePolicy.Order(s,surface)==order&&MayStagePolicy.Stacks(s,surface)==stacks&&MayStagePolicy.MiddleClick(s,surface)==middle;
            Assert(Has(a,"Recent",true,"Close")&&Has(b,"Recent",true,"Close"),"A saved display lost the choice made before.");
            MayStagePolicy.SetOrder(s,a,"Opened");MayStagePolicy.SetStacks(s,a,false);MayStagePolicy.SetMiddleClick(s,a,"Minimize");
            Assert(Has(a,"Opened",false,"Minimize")&&Has(b,"Recent",true,"Close")&&Has(s,"Recent",true,"Close"),"One display changed the others.");
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;restored.Normalize();
            var ra=restored.MayDockDisplayProfiles.Single(p=>p.MonitorId=="a");
            Assert(ra.MayStageOrder=="Opened"&&ra.MayStageCompactStack==false&&ra.MayStageMiddleClick=="Minimize"&&restored.MayDockDisplayProfiles.Single(p=>p.MonitorId=="b").MayStageOrder==null,"The choice of a display was not saved.");
            a.MayStageOrder="random";a.MayStageMiddleClick="explode";s.Normalize();
            Assert(Has(a,"Opened",false,"None"),"Unknown choices were kept.");
            a.MayStageOrder="Recent";var reset=PreferenceReset.ResetCandidate(s,"MayStage").MayDockDisplayProfiles.Single(p=>p.MonitorId=="a");
            Assert(reset.MayStageOrder==null&&reset.MayStageCompactStack==null&&reset.MayStageMiddleClick==null,"Reset kept the choice of a display.");
            MayStagePolicy.SetOrder(s,s,"Opened");Assert(s.MayStageOrder=="Opened"&&Has(b,"Opened",true,"Close"),"The shared choice no longer reaches the displays.");
        });
        test("MayDock disconnected display profiles survive normalization and reconnect without replacement",()=>
        {
            var s=new Settings{MayDockIndependentDisplays=true};var a=MayDockDisplayProfilePolicy.GetOrCreate(s,"a","A");var disconnected=MayDockDisplayProfilePolicy.GetOrCreate(s,"b","B");
            disconnected.MayDockEdge="Right";disconnected.MayStageVisibility="Hover";disconnected.MayDockEnabled=false;
            // Only A is connected now. Creation/reconciliation never removes B.
            MayDockDisplayProfilePolicy.GetOrCreate(s,"a","A");s.Normalize();
            Assert(s.MayDockDisplayProfiles.Count==2&&s.MayDockDisplayProfiles.Contains(disconnected),"Disconnected profile was pruned.");
            var reconnected=MayDockDisplayProfilePolicy.GetOrCreate(s,"B","Reconnected B");
            Assert(ReferenceEquals(reconnected,disconnected)&&reconnected.MayDockEdge=="Right"&&reconnected.MayStageVisibility=="Hover"&&!reconnected.MayDockEnabled,"Reconnect replaced the profile or lost preferences.");
            Assert(s.MayDockDisplayProfiles.Count==2,"Case-only identity change duplicated a panel profile.");
        });
        test("MayDock independent display profile roundtrip retains each display and disabled legacy mode",()=>
        {
            var s=new Settings{MayDockIndependentDisplays=true};var a=MayDockDisplayProfilePolicy.GetOrCreate(s,"a","A");var b=MayDockDisplayProfilePolicy.GetOrCreate(s,"b","B");
            a.MayDockPins=[new(){Name="A app",Target=@"C:\Fixture\A.exe"}];b.MayDockPins=[new(){Name="B app",Target=@"C:\Fixture\B.exe"}];a.MayDockVisibility="Always";b.MayDockVisibility="Hover";b.MayStageMaxCards=3;
            s.MayDockIndependentDisplays=false;
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;restored.Normalize();
            Assert(!restored.MayDockIndependentDisplays&&restored.MayDockDisplayProfiles.Count==2,"Disabling independent panels discarded saved profiles.");
            var ra=restored.MayDockDisplayProfiles.Single(p=>p.MonitorId=="a");var rb=restored.MayDockDisplayProfiles.Single(p=>p.MonitorId=="b");
            Assert(ra.MayDockPins[0].Name=="A app"&&rb.MayDockPins[0].Name=="B app"&&ra.MayDockVisibility=="Always"&&rb.MayDockVisibility=="Hover"&&rb.MayStageMaxCards==3,"Serialized profiles merged their pins or layout.");
        });
        test("MayDock independent display planner creates simultaneous targets and routes windows only to their own monitor",()=>
        {
            var a=new DockDisplaySnapshot("a",new(-1920,-100,1920,1080),new(-1920,-100,1920,1040),1,false);
            var b=new DockDisplaySnapshot("b",new(0,0,2560,1440),new(0,0,2560,1400),1.5,true);
            var s=new Settings{MayDockIndependentDisplays=true};var targets=DockMonitorPlanner.Targets(s,[a,b]);
            var windows=new[]{new DockWindow(new(11),1,@"C:\Fixture\A.exe","A","A window","a",false),new DockWindow(new(12),2,@"C:\Fixture\B.exe","B","B window","b",false)};
            Assert(targets.Length==2&&targets.All(t=>t.Independent)&&!ReferenceEquals(targets[0].Settings,targets[1].Settings),"Planner selected one monitor instead of creating independent simultaneous targets.");
            Assert(DockMonitorPlanner.WindowsFor(targets[0],windows).Single().Handle==new IntPtr(11)&&DockMonitorPlanner.WindowsFor(targets[1],windows).Single().Handle==new IntPtr(12),"A panel received another monitor's running windows.");
            var moved=new[]{windows[0] with{Monitor="b"},windows[1]};
            Assert(DockMonitorPlanner.WindowsFor(targets[0],moved).Length==0&&DockMonitorPlanner.WindowsFor(targets[1],moved).Length==2,"Moving a window did not transfer its projection between monitors.");
            var onlyA=DockMonitorPlanner.Targets(s,[a]);Assert(onlyA.Length==1&&s.MayDockDisplayProfiles.Count==2,"Disconnected monitor remained active or its saved profile disappeared.");
            var again=DockMonitorPlanner.Targets(s,[b,a]);Assert(ReferenceEquals(again[0].Settings,targets[1].Settings),"Reordered display enumeration replaced saved preferences.");
            s.MayDockIndependentDisplays=false;var legacy=DockMonitorPlanner.Targets(s,[a,b]);
            Assert(legacy.Length==1&&!legacy[0].Independent&&ReferenceEquals(legacy[0].Settings,s)&&DockMonitorPlanner.WindowsFor(legacy[0],windows).Length==2,"Legacy mode lost its single shared projection.");
        });
        test("MayDock independent display profiles validate malformed persisted preferences without importing defaults",()=>
        {
            var bad=new MayDockDisplayProfile{MonitorId="offline",DisplayName="Saved\nname",MayDockPins=null!,MayDockCustomNames=null!,MayDockCustomIcons=null!,MayDockItemOrder=null!,MayDockHiddenUtilities=null!,MayDockEdge="invalid",MayStageEdge="Top",MayDockIconSize=1000,MayStageMaxCards=-1,MayDockVisibility="invalid",MayStageVisibility="invalid"};
            var s=new Settings{MayDockDisplayProfiles=[bad,new(){MonitorId="OFFLINE"},new(){MonitorId=""},new(){MonitorId="invalid\nidentity"}]};s.Normalize();
            Assert(s.MayDockDisplayProfiles.Count==1&&ReferenceEquals(s.MayDockDisplayProfiles[0],bad),"Invalid or duplicate monitor identities survived normalization.");
            Assert(bad.DisplayName=="Savedname"&&bad.MayDockPins.Count==0&&bad.MayDockCustomNames.Count==0&&bad.MayDockCustomIcons.Count==0,"Malformed content was not normalized safely.");
            Assert(bad.MayDockEdge=="Bottom"&&bad.MayStageEdge=="Right"&&bad.MayDockIconSize==76&&bad.MayStageMaxCards==2&&bad.MayDockVisibility=="Smart"&&bad.MayStageVisibility=="Smart","Panel bounds or option IDs were not validated.");
        });
        test("MayStage per-app priorities retain stable relative order and exclude only configured apps",()=>
        {
            var s=new Settings();
            DockWindow w(int h,string file)=>new(new(h),1,@"C:\Fixture\"+file+".exe",file,file,"a",false);
            var normal=w(1,"Normal");var pinned=w(2,"Pinned");var excluded=w(3,"Excluded");var priority=w(4,"Priority");var pinned2=w(5,"Pinned");
            s.MayStageAppPreferences[DockPinPolicy.Identity(pinned.Shortcut)]=MayStageAppPreference.Pinned;
            s.MayStageAppPreferences[DockPinPolicy.Identity(priority.Shortcut)]=MayStageAppPreference.Priority;
            s.MayStageAppPreferences[DockPinPolicy.Identity(excluded.Shortcut)]=MayStageAppPreference.Excluded;
            var windows=DockAppearancePolicy.StageOrder(s,[normal,priority,pinned2,excluded,pinned]);
            Assert(windows.SequenceEqual(new[]{pinned2,pinned,priority,normal}),"Stage did not preserve stable relative order within priority groups.");
            s.MayStageAppPreferences.Remove(DockPinPolicy.Identity(excluded.Shortcut));
            Assert(DockAppearancePolicy.StageOrder(s,[normal,priority,pinned2,excluded,pinned]).Contains(excluded),"Resetting the app preference did not restore the card.");
        });
        test("Dock manually authored appearance and divider rules normalize and isolate between display profiles",()=>
        {
            var s=new Settings();string id=DockPinPolicy.Identity(new(){Name="A",Target=@"C:\Fixture\A.exe"});
            s.MayDockItemAppearances[id]=new("#aabbcc","not-a-color","#334455",900,"Trailing","Stack");
            s.MayDockItemAppearances["invalid"]=new("#AABBCC");s.MayDockDividers[id]=MayDockDividerKind.LargeSpace;
            s.Normalize();var normalized=DockAppearancePolicy.Get(s,id);
            Assert(normalized.Accent=="#AABBCC"&&normalized.Indicator==""&&normalized.Background=="#334455"&&normalized.SizePercent==100&&normalized.Alignment=="Trailing"&&s.MayDockItemAppearances.Count==1,"Appearance validation failed.");
            var a=MayDockDisplayProfilePolicy.GetOrCreate(s,"a","A");var b=MayDockDisplayProfilePolicy.GetOrCreate(s,"b","B");
            a.MayDockItemAppearances.Remove(id);a.MayDockDividers.Clear();
            Assert(b.MayDockItemAppearances[id]==normalized&&b.MayDockDividers[id]==MayDockDividerKind.LargeSpace&&s.MayDockItemAppearances.ContainsKey(id),"Profiles shared customization dictionaries.");
            DockAppearancePolicy.Set(s,id,new());Assert(!s.MayDockItemAppearances.ContainsKey(id),"Default appearance should not synthesize a per-app color.");
        });
        test("Named dock layouts roundtrip and recover the prior surface without switching displays",()=>
        {
            var s=new Settings{MayDockMonitor="a",MayStageMonitor="b",MayDockIconSize=60};
            string id="utility:start";s.MayDockDividers[id]=MayDockDividerKind.SmallSpace;
            var profile=DockSavedLayoutPolicy.Capture(s);s.MayDockSavedLayouts.Add(new("My layout",profile));s.MayDockIconSize=36;s.MayDockDividers.Clear();s.MayDockMonitor="new-a";
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;restored.Normalize();
            DockSavedLayoutPolicy.Apply(restored,restored,restored.MayDockSavedLayouts.Single().Layout);
            Assert(restored.MayDockMonitor=="new-a"&&restored.MayStageMonitor=="b"&&restored.MayDockIconSize==60&&restored.MayDockDividers[id]==MayDockDividerKind.SmallSpace,"Applying a layout did not preserve the current screen or restore content.");
            DockSavedLayoutPolicy.Apply(restored,restored,restored.MayDockPreviousLayout!);
            Assert(restored.MayDockIconSize==36&&restored.MayDockDividers.Count==0,"Previous layout could not be recovered.");
        });
        test("Named layouts preserve Mine pages, widgets, groups and visual state without catalog or usage",()=>
        {
            var a=new Shortcut{Name="A",Target=@"C:\Fixture\A.exe"};var b=new Shortcut{Name="B",Target=@"C:\Fixture\B.exe"};
            var catalog=new Shortcut{Name="DiscoveredSecret",Target=@"C:\Fixture\CatalogOnly.exe"};
            string id=DockPinPolicy.Identity(a),bid=DockPinPolicy.Identity(b),catalogId=DockPinPolicy.Identity(catalog);
            var group=new MayDockAppGroup{Name="A folder",Kind=MayDockAppGroupKind.Folder,Items=[a]};
            var s=new Settings{
                MayDockMonitor="display-a",MayDockLibraryPersonalInitialized=true,MayDockLibraryPagesInitialized=true,MayDockLibraryAllLayoutInitialized=true,MayDockLibraryAllIconSize=88,
                MayDockLibraryApps=[a],MayDockLibraryCatalog=[catalog],MayDockAppGroups=[group],MayDockLibraryColumns=8,MayDockLibraryIconSize=112,
                MayDockLibraryPositions=[new(){Id=id,X=.31,Y=.53}],MayDockLibraryPages=[new(){Id="page-a",Name="My first",AppIds=[id],FieldWidth=72,GridPrecision=5,LockedIds=[id],Widgets=[new(){Kind="Clock"}],
                    Decorations=[new(){Kind="Group",GroupIdentity=DockAppGroupPolicy.Identity(group)}]},new(){Id="empty-page",Name="Empty"}]};
            s.MayDockLibraryItemSizes[id]=120;s.MayDockCustomNames[id]="My alias";s.MayDockLibraryUsage[catalogId]=new(){Count=4,LastOpened=1234};s.MayDockLibraryAddedAt[catalogId]=5678;
            s.MayDockCustomIcons[id]=@"C:\Fixture\Icon.png";var layout=DockSavedLayoutPolicy.Capture(s,s,"Personal layout");
            string exported=JsonSerializer.Serialize(layout);Assert(!exported.Contains("DiscoveredSecret")&&!exported.Contains("LastOpened")&&!exported.Contains("CatalogOnly"),"Export leaked the discovered catalog or usage history.");
            Assert(layout.Library!.Pages.Count==2&&layout.Library.Pages[0].Widgets.Single().Kind=="Clock"&&layout.Library.Groups[0].Items.Single().Target==a.Target,"Snapshot lost empty pages, widgets or groups.");
            s.MayDockLibraryPages[0].Name="Changed after capture";s.MayDockLibraryApps=[b];s.MayDockLibraryPages=[new(){Id="page-b",AppIds=[bid],Name="Other"}];s.MayDockLibraryPositions=[];s.MayDockLibraryItemSizes.Clear();s.MayDockCustomNames[id]="Changed alias";s.MayDockAppGroups=[];s.MayDockLibraryColumns=3;
            var imported=JsonSerializer.Deserialize<MayDockSavedLayout>(exported)!;DockSavedLayoutPolicy.Normalize(imported);
            Assert(s.MayDockLibraryPages.Single().Name=="Other"&&s.MayDockLibraryApps.Single().Target==b.Target,"Import modified the active personal library before Apply.");
            DockSavedLayoutPolicy.Apply(s,s,imported);s.Normalize();
            Assert(s.MayDockLibraryApps.Single().Target==a.Target&&s.MayDockLibraryPages.Count==2&&s.MayDockLibraryPages[0].Name=="My first"&&s.MayDockLibraryPages[0].FieldWidth==72&&s.MayDockLibraryPages[0].LockedIds.Contains(id)&&s.MayDockLibraryPositions.Single().Y==.53&&s.MayDockLibraryItemSizes[id]==120,"Apply did not restore full personal page state.");
            Assert(s.MayDockAppGroups.Single().Name=="A folder"&&s.MayDockLibraryColumns==8&&s.MayDockCustomNames[id]=="My alias"&&s.MayDockCustomIcons[id]==@"C:\Fixture\Icon.png","Apply lost group definitions, common layout or icon metadata.");
            Assert(s.MayDockLibraryCatalog.Single().Target==catalog.Target&&s.MayDockLibraryUsage[catalogId].Count==4&&s.MayDockLibraryAddedAt[catalogId]==5678&&s.MayDockLibraryAllIconSize==88,"Apply replaced catalog discovery, usage or independent All layout.");
            var previous=DockSavedLayoutPolicy.Previous(s,s)!;DockSavedLayoutPolicy.Apply(s,s,previous);s.Normalize();
            Assert(s.MayDockLibraryApps.Single().Target==b.Target&&s.MayDockLibraryPages.Single().Name=="Other"&&s.MayDockLibraryColumns==3&&s.MayDockAppGroups.Count==0,"Previous-state recovery did not restore prior Mine.");
            var legacy=JsonSerializer.Deserialize<MayDockSavedLayout>(JsonSerializer.Serialize(new MayDockSavedLayout("Old",layout.Layout)))!;
            s.MayDockCustomNames[bid]="Keep alias";DockSavedLayoutPolicy.Apply(s,s,legacy);
            Assert(s.MayDockLibraryApps.Single().Target==b.Target&&s.MayDockCustomNames[bid]=="Keep alias"&&s.MayDockLibraryPages.Single().Name=="Other"&&s.MayDockPreviousLibraryLayout==null,"Old surface-only layout changed personal pages or named metadata.");
        });
        test("Imported Mine layouts normalize malformed boards and invalid membership without touching live preferences",()=>
        {
            var app=new Shortcut{Name="Valid",Target=@"C:\Fixture\Valid.exe"};string id=DockPinPolicy.Identity(app);
            var live=new Settings{MayDockLibraryApps=[new(){Name="Live",Target=@"C:\Fixture\Live.exe"}]};
            var snapshot=new MayDockLibraryLayoutSnapshot{Apps=[app,new(){Name="Invalid",Target=@"\\server\share\Program.exe"}],
                PagesInitialized=true,Pages=[new(){Id="board",AppIds=[id,"missing"],FieldHeight=500,GridPrecision=0},new(){Id="invalid\npage"}],
                Positions=[new(){Id=id,X=-2,Y=2}],ItemSizes=new(){[id]=1000},Columns=500,Rows=-1,CustomIcons=new(){[id]=@"\\server\share\bad.png"}};
            DockMineLayoutPolicy.Normalize(snapshot);
            Assert(snapshot.Apps.Count==1&&snapshot.Pages.Count==1&&snapshot.Pages[0].AppIds.SequenceEqual(new[]{id})&&snapshot.Pages[0].FieldHeight==100&&snapshot.Pages[0].GridPrecision==1&&snapshot.Positions.Single().X==0&&snapshot.ItemSizes[id]==140&&snapshot.Columns==10&&snapshot.Rows==1&&snapshot.CustomIcons.Count==0,"Unsafe or malformed personal-layout data survived normalization.");
            Assert(live.MayDockLibraryApps.Single().Name=="Live","Normalizing import modified active collection.");
        });
    }
}

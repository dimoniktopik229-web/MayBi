using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace MayBi;

internal static class DesktopIconLayoutTests
{
    internal static void Run(Action<string,bool> check)
    {
        var display=new DesktopScreen("left","Fixture left",new(-1600,0,1600,840),new(-1600,0,1600,900),1,true);
        var first=new DesktopIconItem("fixture:a","Same name",new(-1400,140));
        var second=new DesktopIconItem("fixture:b","Same name",new(-1200,140));
        var original=new DesktopIconView([display],[first,second],false,true,new Size(70,80));
        var saved=DesktopIconLayoutPolicy.Capture("Synthetic original",original);
        var changed=original with{Icons=[first with{Position=new(-800,400)}]};
        var restore=DesktopIconLayoutPolicy.Preview(saved,changed);
        check("Desktop icon preview matches exact Shell identity and lists missing items with identical display names",restore.CanApply&&restore.Rows[0].Target==first.Position&&restore.Rows[1].Status==DesktopIconPlanStatus.Missing);
        var resized=changed with{Displays=[display with{Work=new(-1200,0,1200,630),Bounds=new(-1200,0,1200,675),Scale=1.25}]};
        var fitted=DesktopIconLayoutPolicy.Preview(saved,resized);
        check("Desktop icon snapshot scales against the original display identity after a resolution change",fitted.Rows[0].Target==new Point(-1050,105));
        check("Desktop icon previews do not move items from a missing display or while Windows auto-arrange is on",
            DesktopIconLayoutPolicy.Preview(saved,changed with{Displays=[display with{Id="other"}]}).Rows[0].Status==DesktopIconPlanStatus.UnavailableDisplay&&
            !DesktopIconLayoutPolicy.Preview(saved,changed with{AutoArrange=true}).CanApply);
        var blocked=changed with{Icons=[..changed.Icons,new("fixture:new","New icon",first.Position)]};
        check("A new stationary desktop icon prevents restoring another icon onto its position",DesktopIconLayoutPolicy.Preview(saved,blocked).Rows[0].Status==DesktopIconPlanStatus.Conflict);

        string directory=Path.Combine(Path.GetTempPath(),"MayBi-DesktopIcons-"+Guid.NewGuid().ToString("N"));
        try{Task.Run(()=>ExerciseStore(directory,original,changed,check)).GetAwaiter().GetResult();}
        finally{if(Directory.Exists(directory))Directory.Delete(directory,true);}
    }

    private static async Task ExerciseStore(string directory,DesktopIconView original,DesktopIconView changed,Action<string,bool> check)
    {
        var token=CancellationToken.None;
        var store=new Store(directory);
        var backend=new RecordingBackend(store,original);
        var layouts=new DesktopIconLayouts(store,backend);
        var saved=await layouts.Capture("Synthetic default",token)??throw new InvalidOperationException("Missing saved fixture.");
        backend.Current=changed;
        var plan=await layouts.Preview(saved.Id,false,token)??throw new InvalidOperationException("Missing plan fixture.");
        string file=Path.Combine(directory,"desktop-icon-layouts.json");
        using(var held=new FileStream(file,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
        {
            bool rejected=false;
            try{await layouts.Apply(plan,token);}catch(IOException){rejected=true;}catch(UnauthorizedAccessException){rejected=true;}
            check("Desktop restore performs no Shell writes if persistence of the undo snapshot fails",rejected&&backend.Writes==0);
        }
        backend.Current=changed with{Icons=[changed.Icons[0] with{Position=new(-777,400)}]};
        var stale=await layouts.Apply(plan,token);
        check("A desktop icon moved after preview invalidates the entire write",stale.Stale&&backend.Writes==0);
        backend.Current=changed;
        var applied=await layouts.Apply(plan,token);
        check("Desktop icon restore persists undo before the synthetic Shell write and verifies moved positions",applied.Confirmed==1&&backend.UndoWasPresent&&backend.Current.Icons[0].Position==original.Icons[0].Position);
        var reopened=new DesktopIconLayouts(store,backend);
        var undo=await reopened.Preview(null,true,token)??throw new InvalidOperationException("Missing undo fixture.");
        var undone=await reopened.Apply(undo,token);
        check("Reopening the stored desktop layouts can undo the last confirmed move",undone.Confirmed==1&&backend.Current.Icons[0].Position==changed.Icons[0].Position);
    }

    private sealed class RecordingBackend(Store store,DesktopIconView initial):IDesktopIconLayoutBackend
    {
        private readonly SyntheticDesktopIconLayout inner=new(){Current=initial};
        internal DesktopIconView Current{get=>inner.Current;set=>inner.Current=value;}
        internal int Writes {get;private set;}
        internal bool UndoWasPresent {get;private set;}
        public DesktopIconView Read()=>inner.Read();
        public DesktopIconApplyResult Apply(DesktopIconPlan plan)
        {
            UndoWasPresent=store.Load<DesktopIconLayoutDocument>("desktop-icon-layouts").Undo!=null;
            Writes++;
            return inner.Apply(plan);
        }
    }
}

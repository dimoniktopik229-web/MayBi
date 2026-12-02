using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace MayBi;

public sealed class DesktopIconLayoutDocument
{
    public List<DesktopIconLayoutSnapshot> Saved {get;set;}=[];
    public DesktopIconLayoutSnapshot? Undo {get;set;}
}
public sealed record DesktopIconLayoutSnapshot(string Id,string Name,DateTimeOffset SavedAt,DesktopIconSavedPosition[] Icons);
public sealed record DesktopIconSavedPosition(string Key,string Name,string Display,double X,double Y);
internal sealed record DesktopIconItem(string Key,string Name,Point Position);
internal sealed record DesktopIconView(DesktopScreen[] Displays,DesktopIconItem[] Icons,bool AutoArrange,bool Visible,Size Spacing);
internal enum DesktopIconPlanStatus { Move, Unchanged, Missing, UnavailableDisplay, Conflict }
internal sealed record DesktopIconPlanRow(DesktopIconSavedPosition Saved,DesktopIconItem? Current,Point Target,DesktopIconPlanStatus Status);
internal sealed record DesktopIconPlan(DesktopIconLayoutSnapshot Snapshot,DesktopIconView Current,DesktopIconPlanRow[] Rows,bool Undo)
{
    internal bool CanApply=>Current.Visible&&!Current.AutoArrange&&Rows.Any(row=>row.Status==DesktopIconPlanStatus.Move);
}
internal sealed record DesktopIconApplyResult(bool Stale,int Requested,int Confirmed,int OtherMoved);

internal interface IDesktopIconLayoutBackend
{
    DesktopIconView Read();
    DesktopIconApplyResult Apply(DesktopIconPlan plan);
}

internal static class DesktopIconLayoutPolicy
{
    internal const int MaxIcons=500;

    internal static DesktopIconLayoutSnapshot Capture(string name,DesktopIconView view)
    {
        if(!view.Visible||view.Icons.Length>MaxIcons)throw new InvalidOperationException("Desktop icons cannot be captured safely.");
        var saved=new List<DesktopIconSavedPosition>();
        foreach(var item in view.Icons)
        {
            var screen=view.Displays.FirstOrDefault(display=>display.Bounds.Contains(item.Position));
            if(screen==null||screen.Work.IsEmpty||screen.Work.Width<=0||screen.Work.Height<=0)throw new InvalidOperationException("A desktop icon is outside the current display layout.");
            var bounds=screen.Work;
            saved.Add(new(item.Key,item.Name,screen.Id,Math.Clamp((item.Position.X-bounds.Left)/bounds.Width,0,1),Math.Clamp((item.Position.Y-bounds.Top)/bounds.Height,0,1)));
        }
        if(saved.Count==0)throw new InvalidOperationException("No desktop icons could be located.");
        return new(Guid.NewGuid().ToString("N"),name,DateTimeOffset.UtcNow,saved.ToArray());
    }

    internal static DesktopIconPlan Preview(DesktopIconLayoutSnapshot snapshot,DesktopIconView view,bool undo=false)
    {
        var current=view.Icons.ToLookup(icon=>icon.Key,StringComparer.OrdinalIgnoreCase);
        var repeated=snapshot.Icons.GroupBy(item=>item.Key,StringComparer.OrdinalIgnoreCase)
            .Where(group=>group.Count()>1).Select(group=>group.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rows=snapshot.Icons.Select(saved=>
        {
            var matching=current[saved.Key].ToArray();
            if(matching.Length==0)return new DesktopIconPlanRow(saved,null,default,DesktopIconPlanStatus.Missing);
            if(matching.Length>1||repeated.Contains(saved.Key))return new DesktopIconPlanRow(saved,null,default,DesktopIconPlanStatus.Conflict);
            var icon=matching[0];
            var display=view.Displays.FirstOrDefault(screen=>screen.Id==saved.Display);
            if(display==null||display.Work.IsEmpty)return new DesktopIconPlanRow(saved,icon,icon.Position,DesktopIconPlanStatus.UnavailableDisplay);
            var work=display.Work;
            var target=new Point(Math.Clamp(Math.Round(work.Left+saved.X*work.Width),work.Left,Math.Max(work.Left,work.Right-1)),
                Math.Clamp(Math.Round(work.Top+saved.Y*work.Height),work.Top,Math.Max(work.Top,work.Bottom-1)));
            return new(saved,icon,target,Near(icon.Position,target,1.1)?DesktopIconPlanStatus.Unchanged:DesktopIconPlanStatus.Move);
        }).ToArray();
        // A stationary item may be a newly added shortcut or a failed move.
        // Re-evaluate blockers until an omitted move cannot strand another.
        var moveTargets=rows.Where(row=>row.Status==DesktopIconPlanStatus.Move).Select(row=>row.Target).ToArray();
        for(int i=0;i<rows.Length;i++)
            if(rows[i].Status==DesktopIconPlanStatus.Move&&moveTargets.Count(target=>Collides(target,rows[i].Target,view.Spacing))>1)
                rows[i]=rows[i] with{Status=DesktopIconPlanStatus.Conflict};
        bool changed;
        do
        {
            changed=false;
            var moving=rows.Where(row=>row.Status==DesktopIconPlanStatus.Move).Select(row=>row.Saved.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach(int index in Enumerable.Range(0,rows.Length))
            {
                var row=rows[index];
                if(row.Status!=DesktopIconPlanStatus.Move||!view.Icons.Any(item=>!moving.Contains(item.Key)&&Collides(item.Position,row.Target,view.Spacing)))continue;
                rows[index]=row with{Status=DesktopIconPlanStatus.Conflict};changed=true;
            }
        }while(changed);
        return new(snapshot,view,rows,undo);
    }

    private static bool Collides(Point a,Point b,Size spacing)
        =>Math.Abs(a.X-b.X)<Math.Max(4,spacing.Width*.5)&&Math.Abs(a.Y-b.Y)<Math.Max(4,spacing.Height*.5);
    internal static bool Near(Point a,Point b,double tolerance)=>Math.Abs(a.X-b.X)<=tolerance&&Math.Abs(a.Y-b.Y)<=tolerance;
    internal static bool SameView(DesktopIconView a,DesktopIconView b)
        =>a.Visible==b.Visible&&a.AutoArrange==b.AutoArrange&&a.Spacing==b.Spacing&&a.Displays.OrderBy(item=>item.Id,StringComparer.Ordinal).SequenceEqual(b.Displays.OrderBy(item=>item.Id,StringComparer.Ordinal))&&
          a.Icons.OrderBy(icon=>icon.Key,StringComparer.Ordinal).ThenBy(icon=>icon.Position.X).ThenBy(icon=>icon.Position.Y)
              .SequenceEqual(b.Icons.OrderBy(icon=>icon.Key,StringComparer.Ordinal).ThenBy(icon=>icon.Position.X).ThenBy(icon=>icon.Position.Y));
}

internal sealed class DesktopIconLayouts
{
    private const string DocumentKey="desktop-icon-layouts";
    internal const int MaxSnapshots=16;
    private readonly Store store;
    private readonly IDesktopIconLayoutBackend shell;
    private readonly SemaphoreSlim operations=new(1,1);
    private DesktopIconLayoutDocument document;
    internal IReadOnlyList<DesktopIconLayoutSnapshot> Saved=>document.Saved;
    internal DesktopIconLayoutSnapshot? Undo=>document.Undo;

    internal DesktopIconLayouts(Store store,IDesktopIconLayoutBackend shell)
    {
        this.store=store;this.shell=shell;
        document=store.Load<DesktopIconLayoutDocument>(DocumentKey);
        document.Saved=(document.Saved??[]).Where(Valid).DistinctBy(snapshot=>snapshot.Id).Take(MaxSnapshots).ToList();
        if(!Valid(document.Undo))document.Undo=null;
    }

    private static bool Valid(DesktopIconLayoutSnapshot? snapshot)=>snapshot!=null&&Guid.TryParseExact(snapshot.Id,"N",out _)&&
        ValidName(snapshot.Name)&&snapshot.Icons is {Length:>0 and <=DesktopIconLayoutPolicy.MaxIcons}&&snapshot.Icons.All(icon=>icon!=null&&
            icon.Key is {Length:>0 and <=4096}&&icon.Name is {Length:<=512}&&icon.Display is {Length:>0 and <=1024}&&
            double.IsFinite(icon.X)&&double.IsFinite(icon.Y)&&icon.X is >=0 and <=1&&icon.Y is >=0 and <=1);
    internal static bool ValidName(string? name)=>name is {Length:>0 and <=80}&&!string.IsNullOrWhiteSpace(name)&&!name.Any(char.IsControl);

    internal async Task<DesktopIconLayoutSnapshot?> Capture(string name,CancellationToken token)
    {
        await operations.WaitAsync(token);
        try
        {
            if(!ValidName(name)||document.Saved.Count>=MaxSnapshots)return null;
            var view=await ShellWorker.Run(shell.Read,token);
            token.ThrowIfCancellationRequested();
            var snapshot=DesktopIconLayoutPolicy.Capture(name.Trim(),view);
            Commit(new(){Saved=[snapshot,..document.Saved],Undo=document.Undo});
            return snapshot;
        }
        finally{operations.Release();}
    }

    internal async Task<DesktopIconPlan?> Preview(string? id,bool undo,CancellationToken token)
    {
        await operations.WaitAsync(token);
        try
        {
            var snapshot=undo?document.Undo:document.Saved.FirstOrDefault(item=>item.Id==id);
            return snapshot==null?null:DesktopIconLayoutPolicy.Preview(snapshot,await ShellWorker.Run(shell.Read,token),undo);
        }
        finally{operations.Release();}
    }

    internal async Task<DesktopIconApplyResult> Apply(DesktopIconPlan plan,CancellationToken token)
    {
        await operations.WaitAsync(token);
        try
        {
            if(!plan.CanApply||(plan.Undo?document.Undo?.Id!=plan.Snapshot.Id:!document.Saved.Any(item=>item.Id==plan.Snapshot.Id)))return new(true,0,0,0);
            var current=await ShellWorker.Run(shell.Read,token);
            if(!DesktopIconLayoutPolicy.SameView(current,plan.Current))return new(true,0,0,0);
            token.ThrowIfCancellationRequested();
            var previous=document;
            var undo=DesktopIconLayoutPolicy.Capture("Desktop icon positions before change",current);
            // No Shell write is possible unless the complete undo data made it to disk.
            Commit(new(){Saved=document.Saved,Undo=undo});
            var result=await ShellWorker.Run(()=>shell.Apply(plan),CancellationToken.None);
            if(result.Stale)Commit(previous);
            return result;
        }
        finally{operations.Release();}
    }

    internal async Task<bool> Remove(string id,CancellationToken token)
    {
        await operations.WaitAsync(token);
        try
        {
            if(!document.Saved.Any(item=>item.Id==id))return false;
            Commit(new(){Saved=document.Saved.Where(item=>item.Id!=id).ToList(),Undo=document.Undo});
            return true;
        }
        finally{operations.Release();}
    }

    private void Commit(DesktopIconLayoutDocument next)
    {store.Save(DocumentKey,next);document=next;}
}

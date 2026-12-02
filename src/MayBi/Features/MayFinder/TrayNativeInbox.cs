using System;
using System.Collections.Generic;
using System.Linq;
using MayBi.NativeTrayCapture;
namespace MayBi;
internal sealed record TrayNativeBatch(long Token,NativeTrayRecord[] Records,bool Gap,long GapSerial);
internal sealed class TrayNativeInbox
{
    internal const int MaximumQueuedRecords=8192;
    private readonly object gate=new();
    private readonly Queue<TrayNativeBatch> queue=new();
    private long token,gapSerial,processedGap,overflows;
    private int queuedRecords;
    internal long Token{get{lock(gate)return token;}}
    internal long Overflows{get{lock(gate)return overflows;}}
    internal bool Uncertain{get{lock(gate)return gapSerial!=processedGap;}}
    internal bool HasPending{get{lock(gate)return queue.Count!=0;}}
    internal void Reset(){lock(gate){token++;queue.Clear();queuedRecords=0;processedGap=gapSerial;}}
    internal bool IsCurrent(long candidate){lock(gate)return token==candidate;}
    internal bool Enqueue(long candidate,IReadOnlyList<NativeTrayRecord> records,bool gap)
    {
        lock(gate)
        {
            if(candidate!=token)return false;
            // Native batches may contain a single update. Counting batches made
            // nine harmless updates look like record loss while the window was
            // busy probing Explorer. Bound actual records instead.
            bool overflow=records.Count>MaximumQueuedRecords||queuedRecords+records.Count>MaximumQueuedRecords;
            if(overflow){gap=true;overflows++;}
            if(gap){gapSerial++;queue.Clear();queuedRecords=0;queue.Enqueue(new(token,Array.Empty<NativeTrayRecord>(),true,gapSerial));}
            // The copied current batch follows the loss boundary. It must not
            // disappear along with older pending records; only its own fresh
            // accepted fields can rebuild registrations after CompleteGap.
            if(records.Count>0&&records.Count<=MaximumQueuedRecords)
            {var copy=records.ToArray();queue.Enqueue(new(token,copy,false,gapSerial));queuedRecords+=copy.Length;}
            return true;
        }
    }
    internal bool TryTake(out TrayNativeBatch batch)
    {
        lock(gate){if(queue.Count==0){batch=null!;return false;}batch=queue.Dequeue();queuedRecords-=batch.Records.Length;return true;}
    }
    internal void CompleteGap(TrayNativeBatch batch)
    {lock(gate){if(batch.Token==token&&batch.Gap)processedGap=Math.Max(processedGap,batch.GapSerial);}}
}

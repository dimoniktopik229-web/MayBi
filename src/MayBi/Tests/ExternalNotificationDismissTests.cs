using System;

namespace MayBi;

internal static class ExternalNotificationDismissTests
{
    private sealed class Source(ExternalNotificationIdentity? current) : IExternalNotificationDismissSource
    {
        internal ExternalNotificationIdentity? Current=current;
        internal int Reads,Removes,AccessChecks;
        internal bool Allowed=true,KeepAfterRemove,ThrowOnRead;
        internal int RevokeAfterRead=int.MaxValue;
        public bool HasAccess {get{AccessChecks++;return Allowed&&Reads<RevokeAfterRead;}}
        public ExternalNotificationIdentity? Get(uint id){Reads++;if(ThrowOnRead)throw new InvalidOperationException();return Current;}
        public void Remove(uint id){Removes++;if(!KeepAfterRemove)Current=null;}
    }

    internal static void Run(Action<string,bool> check)
    {
        var expected=new ExternalNotificationIdentity(42,"Synthetic.Sender",new(2026,11,11,12,0,0,TimeSpan.Zero));
        var valid=new Source(expected);
        check("An exact current Windows identity is removed and its absence verified",ExternalNotificationDismiss.Try(expected,valid)==ExternalNotificationDismissResult.Removed&&valid.Removes==1&&valid.Reads==2);
        var reused=new Source(expected with{CreatedAt=expected.CreatedAt.AddTicks(1)});
        check("A reused ID with a different exact creation time is never removed",ExternalNotificationDismiss.Try(expected,reused)==ExternalNotificationDismissResult.NotCurrent&&reused.Removes==0);
        var otherSender=new Source(expected with{AppId="Synthetic.OtherSender"});
        check("A matching ID and time from a different sender is never removed",ExternalNotificationDismiss.Try(expected,otherSender)==ExternalNotificationDismissResult.NotCurrent&&otherSender.Removes==0);
        var otherId=new Source(expected with{Id=43});
        check("An ID mismatch is never removed",ExternalNotificationDismiss.Try(expected,otherId)==ExternalNotificationDismissResult.NotCurrent&&otherId.Removes==0);
        var stale=new Source(null);
        check("Historical entries absent from Windows remain local until explicitly removed",ExternalNotificationDismiss.Try(expected,stale)==ExternalNotificationDismissResult.NotCurrent&&stale.Removes==0);
        var denied=new Source(expected){Allowed=false};
        check("Revoked permission prevents reading or removing Windows notifications",ExternalNotificationDismiss.Try(expected,denied)==ExternalNotificationDismissResult.AccessDenied&&denied.Reads==0&&denied.Removes==0);
        var revokedDuringRead=new Source(expected){RevokeAfterRead=1};
        check("Permission revoked during the fresh lookup prevents removal",ExternalNotificationDismiss.Try(expected,revokedDuringRead)==ExternalNotificationDismissResult.AccessDenied&&revokedDuringRead.Removes==0);
        var unchanged=new Source(expected){KeepAfterRemove=true};
        check("A silent Windows removal failure is never reported as success",ExternalNotificationDismiss.Try(expected,unchanged)==ExternalNotificationDismissResult.Failed&&unchanged.Removes==1);
        var broken=new Source(expected){ThrowOnRead=true};
        check("A lookup failure leaves the notification alone",ExternalNotificationDismiss.Try(expected,broken)==ExternalNotificationDismissResult.Failed&&broken.Removes==0);
        var missingProvenance=new Source(expected);
        check("Incomplete sender or creation provenance never reaches Windows",ExternalNotificationDismiss.Try(expected with{AppId=""},missingProvenance)==ExternalNotificationDismissResult.NotCurrent&&ExternalNotificationDismiss.Try(expected with{CreatedAt=default},missingProvenance)==ExternalNotificationDismissResult.NotCurrent&&missingProvenance.AccessChecks==0);
        check("Disabled notifications never create a Windows listener",ExternalNotificationDismiss.Try(expected,false)==ExternalNotificationDismissResult.AccessDenied);
    }
}

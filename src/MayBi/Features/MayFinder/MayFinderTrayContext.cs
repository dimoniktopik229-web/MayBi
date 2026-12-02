using System;
using System.Threading.Tasks;

namespace MayBi;

// Resolve only the selected live registration at gesture time. The view's old
// CanContext flag and generation are not evidence about a newly captured tuple.
internal static class MayFinderTrayContext
{
    internal static async Task<bool> Open(MayFinderTrayItem item,int x,int y,long deadline,
        Func<MayFinderTrayBackend.IconIdentity,TrayContextTarget?> resolve,
        Func<uint,string> processPath,
        Func<TrayContextTarget,int,int,long,Task<bool>> dispatch,Func<long>? clock=null,Action<TrayContextRejection>? rejected=null)
    {
        clock??=()=>Environment.TickCount64;
        bool Reject(TrayContextRejection reason){rejected?.Invoke(reason);return false;}
        if(clock()>=deadline)return Reject(TrayContextRejection.DeadlineExpired);
        if(x<short.MinValue || x>short.MaxValue || y<short.MinValue || y>short.MaxValue ||
            string.IsNullOrWhiteSpace(item.ExecutablePath) || item.Identity.Guid==Guid.Empty&&item.Identity.Window==IntPtr.Zero)return Reject(TrayContextRejection.InvalidSelection);
        var current=resolve(item.Identity);
        if(current is not {} target || clock()>=deadline || target.Owner==IntPtr.Zero || target.Process.Pid==0 || target.Process.Created==0 ||
            target.Generation<=0 || target.Epoch<=0 || target.Callback<0x400 || target.Callback>0xffff || target.Version is not (0 or 3 or 4) || target.Version==4&&target.Uid>ushort.MaxValue)return Reject(clock()>=deadline?TrayContextRejection.DeadlineExpired:TrayContextRejection.ProtocolUnavailable);
        if(item.Identity.Guid==Guid.Empty && (target.Owner!=item.Identity.Window || target.Uid!=item.Identity.Uid))return Reject(TrayContextRejection.SelectedOwnerMismatch);
        // The captured callback's actual process must still be the executable of
        // this selected registration, rather than another owner of a reused ID.
        if(!string.Equals(item.ExecutablePath,processPath(target.Process.Pid),StringComparison.OrdinalIgnoreCase))return Reject(TrayContextRejection.SelectedOwnerMismatch);
        if(clock()>=deadline)return Reject(TrayContextRejection.DeadlineExpired);
        // The native dispatcher independently rechecks live identity, owner,
        // Explorer epoch and this fresh generation before posting any callback.
        return await dispatch(target,x,y,deadline).ConfigureAwait(false);
    }
}

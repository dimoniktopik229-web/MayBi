using System;
using Windows.UI.Notifications.Management;

namespace MayBi;

// Session-only provenance captured from Windows, never reconstructed from captions
// or MayBi's arrival timestamp. Windows may reuse notification IDs.
internal sealed record ExternalNotificationIdentity(uint Id,string AppId,DateTimeOffset CreatedAt)
{
    internal bool Usable=>!string.IsNullOrWhiteSpace(AppId)&&CreatedAt!=default;
}

internal enum ExternalNotificationDismissResult { Removed, NotCurrent, AccessDenied, Failed }

internal interface IExternalNotificationDismissSource
{
    bool HasAccess { get; }
    ExternalNotificationIdentity? Get(uint id);
    void Remove(uint id);
}

internal static class ExternalNotificationDismiss
{
    private sealed class WindowsSource : IExternalNotificationDismissSource
    {
        private readonly UserNotificationListener listener=UserNotificationListener.Current;
        public bool HasAccess=>listener.GetAccessStatus()==UserNotificationListenerAccessStatus.Allowed;
        public ExternalNotificationIdentity? Get(uint id)
        {
            var current=listener.GetNotification(id);
            return current==null?null:new(current.Id,current.AppInfo?.AppUserModelId??"",current.CreationTime);
        }
        public void Remove(uint id)=>listener.RemoveNotification(id);
    }

    internal static ExternalNotificationDismissResult Try(ExternalNotificationIdentity expected,bool enabled)
    {
        if(!enabled)return ExternalNotificationDismissResult.AccessDenied;
        try{return Try(expected,new WindowsSource());}
        catch{return ExternalNotificationDismissResult.Failed;}
    }

    internal static ExternalNotificationDismissResult Try(ExternalNotificationIdentity expected,IExternalNotificationDismissSource source)
    {
        if(!expected.Usable)return ExternalNotificationDismissResult.NotCurrent;
        try
        {
            if(!source.HasAccess)return ExternalNotificationDismissResult.AccessDenied;
            // GetNotification is synchronous: no asynchronous gap between this fresh
            // identity check and RemoveNotification, whose API accepts only an ID.
            if(source.Get(expected.Id)!=expected)return ExternalNotificationDismissResult.NotCurrent;
            if(!source.HasAccess)return ExternalNotificationDismissResult.AccessDenied;
            source.Remove(expected.Id);
            // Revoked access can fail silently. Never report removal without both
            // access and a fresh observation that the original alert has gone.
            if(!source.HasAccess)return ExternalNotificationDismissResult.AccessDenied;
            return source.Get(expected.Id)==expected?ExternalNotificationDismissResult.Failed:ExternalNotificationDismissResult.Removed;
        }
        catch{return ExternalNotificationDismissResult.Failed;}
    }
}

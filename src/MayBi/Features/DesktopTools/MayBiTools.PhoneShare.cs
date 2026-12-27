using System;
using System.IO;
using System.Linq;

namespace MayBi;

// Sharing one file with the phone from the settings page. The same transfer is shown in the tool's own window.
internal sealed partial class MayBiTools
{
    internal sealed record PhoneShare(string Name,long Length,string? Link,DateTimeOffset Expires,PhoneDownloadState State,double Progress);

    internal event Action? PhoneShareChanged{add=>desktopPhoneRefresh+=value;remove=>desktopPhoneRefresh-=value;}

    // Null while nothing is shared. Without a local network address the link is null too.
    internal PhoneShare? SharedWithPhone=>desktopTransfer is {IsActive:true} transfer
        ?new(transfer.Name,transfer.Length,transfer.ReceiverUrls.FirstOrDefault(),transfer.Expires,transfer.State,transfer.Length>0?(double)transfer.Sent/transfer.Length:0)
        :null;

    // False with the reason when the file could not be shared.
    internal bool ShareWithPhone(string path,int minutes,out string problem)
    {
        problem="";
        if(!File.Exists(path)){problem=Localization.Text("File sharing unavailable");return false;}
        DesktopChoosePhoneFile(path);DesktopStartTransfer(minutes);
        if(SharedWithPhone!=null)return true;
        problem=desktopPhoneStatus;return false;
    }

    internal void StopPhoneShare()=>DesktopCancelTransfer();
}

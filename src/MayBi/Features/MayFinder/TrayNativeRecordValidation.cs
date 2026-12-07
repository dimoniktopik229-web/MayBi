using System;
using MayBi.NativeTrayCapture;
namespace MayBi;
internal static class TrayNativeRecordValidation
{
    internal static MayFinderTrayBackend.IconIdentity Identity(NativeTrayRecord record)=>new(new IntPtr(record.Owner),record.Uid,(record.Flags&0x20)!=0?record.IconGuid:Guid.Empty);
    internal static bool TryCapturedPacket(NativeTrayRecord record,out TrayCapturePacket packet,out TrayOwnerStamp captured)
    {
        packet=default;captured=default;
        if(record.Result==0||record.Operation>4||record.Owner==0||!record.OwnerValid||record.OwnerPid==0||record.OwnerTid==0||record.OwnerCreated==0)return false;
        var identity=Identity(record);packet=new(record.Operation,identity.Window,identity.Uid,record.Flags,record.Callback,record.Version,identity.Guid);
        captured=new(record.OwnerPid,record.OwnerCreated,record.OwnerTid);return true;
    }
    // A NIM_ADD that Explorer refused because the icon already exists. The
    // sending owner must still be verified exactly like an accepted record.
    internal static bool TryRefusedAdd(NativeTrayRecord record,TrayOwnerStamp current,out TrayCapturePacket packet)
    {
        packet=default;
        if(record.Result!=0||record.Operation!=0||record.Owner==0||!record.OwnerValid||record.OwnerPid==0||record.OwnerTid==0||record.OwnerCreated==0)return false;
        if(current.Pid!=record.OwnerPid||current.Thread!=record.OwnerTid||current.Created!=record.OwnerCreated||string.IsNullOrEmpty(current.ClassName))return false;
        var identity=Identity(record);packet=new(0,identity.Window,identity.Uid,record.Flags,record.Callback,record.Version,identity.Guid);
        return true;
    }
    internal static bool TryPacket(NativeTrayRecord record,TrayOwnerStamp current,out TrayCapturePacket packet)
    {
        packet=default;
        if(!TryCapturedPacket(record,out var accepted,out var captured)||current.Pid!=captured.Pid||current.Thread!=captured.Thread||current.Created!=captured.Created||string.IsNullOrEmpty(current.ClassName))return false;
        packet=accepted;return true;
    }
}

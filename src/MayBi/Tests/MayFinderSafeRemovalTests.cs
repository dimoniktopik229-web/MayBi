using System;
using System.Linq;
using System.Threading;

namespace MayBi;

internal static class MayFinderSafeRemovalTests
{
    internal static void Run(Action<string,bool> test)
    {
        const string usbDisk="USBSTOR\\Disk&Ven_MayBi&Prod_Test\\disk";
        const string usbDevice="USB\\VID_1234&PID_5678\\demo";
        test("Safe drive removal only accepts a removable simple USB parent with a single disk child",
            MayFinderSafeRemoval.SimpleUsb(usbDisk,usbDevice,4,true) &&
            !MayFinderSafeRemoval.SimpleUsb(usbDisk,usbDevice,0,true) &&
            !MayFinderSafeRemoval.SimpleUsb(usbDisk,usbDevice,12,true) &&
            !MayFinderSafeRemoval.SimpleUsb(usbDisk,usbDevice,4,false) &&
            !MayFinderSafeRemoval.SimpleUsb("SCSI\\Disk\\demo",usbDevice,4,true) &&
            !MayFinderSafeRemoval.SimpleUsb(usbDisk,"USB\\VID_1234&PID_5678&MI_00\\demo",4,true) &&
            !MayFinderSafeRemoval.SimpleUsb(usbDisk,"USB\\ROOT_HUB30\\demo",4,true));
        var first=new RemovableDrive(11,usbDevice,usbDisk,4,"Drive one",[new("E:","Volume one"),new("G:","Volume three")]);
        var second=new RemovableDrive(12,usbDevice+"-2",usbDisk+"-2",5,"Drive two",[new("F:","Volume two")]);
        var backend=new FakeBackend { Fresh=first with { DevInst=21,Volumes=first.Volumes.Reverse().ToArray() } };
        var success=MayFinderSafeRemoval.Remove(backend,first,CancellationToken.None);
        test("Safe drive removal uses the fresh device handle after matching all volume identities",
            success.Kind==DriveRemovalKind.Removed&&backend.Requests==1&&backend.LastHandle==21);
        var changedCases=new RemovableDrive?[]{
            null,
            first with { UsbId=second.UsbId },
            first with { DiskId=second.DiskId },
            first with { DiskNumber=second.DiskNumber },
            first with { Volumes=[new("E:","reused drive letter"),first.Volumes[1]] },
            first with { Volumes=[first.Volumes[0]] }
        };
        test("Safe drive removal skips a disappeared device and any changed letter, volume or device identity",
            changedCases.All(changed=>
            {
                backend.Fresh=changed;
                return MayFinderSafeRemoval.Remove(backend,first,CancellationToken.None).Kind==DriveRemovalKind.Changed;
            })&&backend.Requests==1);
        using var cancelled=new CancellationTokenSource();
        backend.Fresh=first;backend.AfterResolve=cancelled.Cancel;
        bool cancelledBeforeNative=false;
        try {MayFinderSafeRemoval.Remove(backend,first,cancelled.Token);}
        catch (OperationCanceledException) {cancelledBeforeNative=true;}
        test("Safe drive removal honors cancellation after revalidating and before asking Windows",cancelledBeforeNative&&backend.Requests==1);
        test("Safe drive removal preserves Windows result codes and distinguishes busy, denied, removed and other vetoes",
            DriveRemovalResult.FromWindows(0,0).Kind==DriveRemovalKind.Removed &&
            DriveRemovalResult.FromWindows(23,5)==new DriveRemovalResult(DriveRemovalKind.Busy,23,5) &&
            DriveRemovalResult.FromWindows(23,12)==new DriveRemovalResult(DriveRemovalKind.Denied,23,12) &&
            DriveRemovalResult.FromWindows(13,0)==new DriveRemovalResult(DriveRemovalKind.Changed,13,0) &&
            DriveRemovalResult.FromWindows(23,7)==new DriveRemovalResult(DriveRemovalKind.Vetoed,23,7) &&
            DriveRemovalResult.FromWindows(133,0)==new DriveRemovalResult(DriveRemovalKind.Failed,133,0));
        var synthetic=new SyntheticRemovableDriveBackend();
        var example=synthetic.Scan(CancellationToken.None);
        var firstExample=MayFinderSafeRemoval.Remove(synthetic,example[0],CancellationToken.None);
        var secondExample=MayFinderSafeRemoval.Remove(synthetic,example[1],CancellationToken.None);
        test("Safe drive removal fixture returns independent removed and busy results with generated drives",
            firstExample.Kind==DriveRemovalKind.Removed&&secondExample.Kind==DriveRemovalKind.Busy&&
            synthetic.Scan(CancellationToken.None).Select(disk=>disk.DevInst).SequenceEqual([2u]));
    }

    private sealed class FakeBackend:IRemovableDriveBackend
    {
        internal RemovableDrive? Fresh;
        internal Action? AfterResolve;
        internal int Requests;
        internal uint LastHandle;
        public RemovableDrive[] Scan(CancellationToken token)=>[];
        public RemovableDrive? Resolve(string letter,CancellationToken token)
        {
            AfterResolve?.Invoke();
            return Fresh;
        }
        public DriveRemovalResult RequestEject(uint handle)
        {
            Requests++;LastHandle=handle;
            return DriveRemovalResult.FromWindows(0,0);
        }
    }
}

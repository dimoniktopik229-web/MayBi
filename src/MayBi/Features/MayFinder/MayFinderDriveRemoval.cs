using System;
using System.Linq;
using System.Threading;

namespace MayBi;

internal readonly record struct RemovableVolume(string Letter,string VolumeId);

internal sealed record RemovableDrive(uint DevInst,string UsbId,string DiskId,uint DiskNumber,string Caption,RemovableVolume[] Volumes)
{
    internal string Letters=>string.Join(", ",Volumes.Select(volume=>volume.Letter));
}

internal enum DriveRemovalKind { Removed,Busy,Denied,Vetoed,Changed,Failed }

internal readonly record struct DriveRemovalResult(DriveRemovalKind Kind,uint Code=0,uint Veto=0)
{
    // CONFIGRET and PNP_VETO_TYPE values from the Windows SDK.
    internal static DriveRemovalResult FromWindows(uint code,uint veto)=>new(
        code switch
        {
            0=>DriveRemovalKind.Removed,
            0x0D=>DriveRemovalKind.Changed,
            0x33=>DriveRemovalKind.Denied,
            0x17 when veto==13=>DriveRemovalKind.Changed,
            0x17 when veto==12=>DriveRemovalKind.Denied,
            0x17 when veto is 2 or 3 or 4 or 5=>DriveRemovalKind.Busy,
            0x17=>DriveRemovalKind.Vetoed,
            _=>DriveRemovalKind.Failed
        },code,veto);
}

internal interface IRemovableDriveBackend
{
    RemovableDrive[] Scan(CancellationToken token);
    RemovableDrive? Resolve(string letter,CancellationToken token);
    DriveRemovalResult RequestEject(uint handle);
}

internal static class MayFinderSafeRemoval
{
    private static readonly StringComparer IdComparer=StringComparer.OrdinalIgnoreCase;

    internal static bool SimpleUsb(string diskId,string usbId,uint caps,bool onlyDiskChild)
    {
        const uint removable=4,dockDevice=8;
        if(!diskId.StartsWith("USBSTOR\\Disk",StringComparison.OrdinalIgnoreCase)||!onlyDiskChild||
            (caps&(removable|dockDevice))!=removable)return false;
        string[] parts=usbId.Split('\\');
        if(parts.Length!=3||!IdComparer.Equals(parts[0],"USB")||parts[2].Length==0)return false;
        string hardware=parts[1].ToUpperInvariant();
        // A simple USB VID/PID function has no composite interface suffix.
        return hardware.Length==17&&hardware.StartsWith("VID_",StringComparison.Ordinal)&&
            hardware.AsSpan(8,5).SequenceEqual("&PID_")&&
            AllHex(hardware.AsSpan(4,4))&&AllHex(hardware.AsSpan(13,4));
    }

    private static bool AllHex(ReadOnlySpan<char> value)
    {
        foreach(char character in value)if(!char.IsAsciiHexDigit(character))return false;
        return true;
    }

    internal static DriveRemovalResult Remove(IRemovableDriveBackend backend,RemovableDrive chosen,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if(chosen.Volumes.Length==0)return new(DriveRemovalKind.Changed);
        var fresh=backend.Resolve(chosen.Volumes[0].Letter,token);
        if(fresh==null||!IdComparer.Equals(chosen.UsbId,fresh.UsbId)||!IdComparer.Equals(chosen.DiskId,fresh.DiskId)||
            chosen.DiskNumber!=fresh.DiskNumber||chosen.Volumes.Length!=fresh.Volumes.Length||
            !chosen.Volumes.All(volume=>fresh.Volumes.Any(candidate=>IdComparer.Equals(candidate.Letter,volume.Letter)&&
                IdComparer.Equals(candidate.VolumeId,volume.VolumeId))))
            return new(DriveRemovalKind.Changed);
        token.ThrowIfCancellationRequested();
        return backend.RequestEject(fresh.DevInst);
    }
}

internal sealed class SyntheticRemovableDriveBackend:IRemovableDriveBackend
{
    private RemovableDrive[] connected=[
        new(1,"demo-usb-a","demo-disk-a",1,"Example archive drive",[new("E:","demo-volume-a")]),
        new(2,"demo-usb-b","demo-disk-b",2,"Example project drive",[new("F:","demo-volume-b")])
    ];
    public RemovableDrive[] Scan(CancellationToken token)
    {token.ThrowIfCancellationRequested();return connected.ToArray();}
    public RemovableDrive? Resolve(string letter,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return connected.FirstOrDefault(drive=>drive.Volumes.Any(volume=>volume.Letter==letter));
    }
    public DriveRemovalResult RequestEject(uint handle)
    {
        if(handle==2)return DriveRemovalResult.FromWindows(23,5);
        if(handle!=1||connected.All(drive=>drive.DevInst!=handle))return DriveRemovalResult.FromWindows(13,0);
        connected=connected.Where(drive=>drive.DevInst!=handle).ToArray();
        return DriveRemovalResult.FromWindows(0,0);
    }
}

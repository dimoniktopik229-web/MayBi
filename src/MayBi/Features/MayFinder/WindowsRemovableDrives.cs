using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace MayBi;

internal sealed class WindowsRemovableDrives:IRemovableDriveBackend
{
    private const uint RemovableDriveType=2,NoSuchDevNode=0x0D,CapabilitiesProperty=0x10,RegistryDword=4;
    private static readonly StringComparer IdComparer=StringComparer.OrdinalIgnoreCase;
    private const string LetterToPartition="AssocClass=Win32_LogicalDiskToPartition ResultClass=Win32_DiskPartition";
    private const string PartitionToDisk="AssocClass=Win32_DiskDriveToDiskPartition ResultClass=Win32_DiskDrive";
    private const string DiskToPartition="AssocClass=Win32_DiskDriveToDiskPartition ResultClass=Win32_DiskPartition";
    private const string PartitionToLetter="AssocClass=Win32_LogicalDiskToPartition ResultClass=Win32_LogicalDisk";
    private sealed record Partition(string Path,uint DiskIndex,bool IsBoot);
    private sealed record Disk(string Path,uint Number,string PnpId,string Model);

    public RemovableDrive[] Scan(CancellationToken token)
    {
        var results=new List<RemovableDrive>();var examined=new HashSet<string>(IdComparer);
        uint letters=GetLogicalDrives();
        if(letters==0)throw new InvalidOperationException("Windows did not return local drive letters.");
        for(int index=0;index<26;index++)
        {
            token.ThrowIfCancellationRequested();
            if((letters&(1u<<index))==0)continue;
            string letter=((char)('A'+index))+":";
            if(examined.Contains(letter)||Resolve(letter,token) is not {} drive)continue;
            foreach(var volume in drive.Volumes)examined.Add(volume.Letter);
            results.Add(drive);
        }
        // Hot-plug between lookups can invalidate this snapshot. Never present ambiguous duplicates.
        return results.GroupBy(drive=>drive.UsbId,IdComparer).Where(group=>group.Count()==1)
            .Select(group=>group.Single()).ToArray();
    }

    public RemovableDrive? Resolve(string letter,CancellationToken token)
    {
        string? identity=VolumeId(letter);
        if(identity==null)return null;

        // Follow Microsoft's local CIMWin32 volume/partition/disk associations.
        // The metadata query works without requesting raw volume access or elevation.
        var partitions=Associated("Win32_LogicalDisk.DeviceID='"+letter+"'",LetterToPartition,ReadPartition,token);
        if(partitions.Count!=1)return null;
        var anchor=partitions[0];
        var disks=Associated(anchor.Path,PartitionToDisk,ReadDisk,token);
        if(disks.Count!=1)return null;
        var disk=disks[0];
        if(anchor.IsBoot||disk.Number==uint.MaxValue||disk.Number!=anchor.DiskIndex||
            !disk.PnpId.StartsWith("USBSTOR\\Disk",StringComparison.OrdinalIgnoreCase))return null;

        // Ejecting a device affects all its volumes. Bind every visible letter and
        // compare the entire set again when the user confirms the operation.
        var siblings=Associated(disk.Path,DiskToPartition,ReadPartition,token);
        if(!siblings.Any(part=>IdComparer.Equals(part.Path,anchor.Path))||
            siblings.Any(part=>part.IsBoot||part.DiskIndex!=disk.Number))return null;
        var volumes=new List<RemovableVolume>();
        string? labeledName=null;
        foreach(var part in siblings)
        {
            var mounts=Associated(part.Path,PartitionToLetter,row=>(
                Letter:row["DeviceID"] as string,Caption:row["VolumeName"] as string),token);
            foreach(var volume in mounts)
            {
                if(volume.Letter==null||VolumeId(volume.Letter) is not {} volumeId||
                    volumes.Exists(item=>IdComparer.Equals(item.Letter,volume.Letter)))return null;
                volumes.Add(new(volume.Letter,volumeId));
                if(IdComparer.Equals(volume.Letter,letter))labeledName=volume.Caption;
            }
        }
        if(!volumes.Exists(volume=>IdComparer.Equals(volume.Letter,letter)&&IdComparer.Equals(volume.VolumeId,identity)))return null;

        // USBSTOR creates one PDO per logical unit. Accept a physical USB parent
        // only when this disk is its sole child and the parent itself is removable.
        if(CM_Locate_DevNodeW(out uint diskNode,disk.PnpId,0)!=0||
            CM_Get_Parent(out uint usbNode,diskNode,0)!=0||
            CM_Get_Child(out uint firstChild,usbNode,0)!=0||firstChild!=diskNode||
            CM_Get_Sibling(out _,firstChild,0)!=NoSuchDevNode)return null;
        var usbId=new StringBuilder(200);
        uint size=sizeof(uint);
        if(CM_Get_Device_IDW(usbNode,usbId,usbId.Capacity,0)!=0||
            CM_Get_DevNode_Registry_PropertyW(usbNode,CapabilitiesProperty,out uint type,out uint caps,ref size,0)!=0||
            type!=RegistryDword||size!=sizeof(uint)||!MayFinderSafeRemoval.SimpleUsb(disk.PnpId,usbId.ToString(),caps,true))
            return null;
        if(volumes.Any(volume=>!IdComparer.Equals(volume.VolumeId,VolumeId(volume.Letter))))return null;
        string name=volumes.Count==1&&!string.IsNullOrWhiteSpace(labeledName)?labeledName:disk.Model;
        return new(usbNode,usbId.ToString(),disk.PnpId,disk.Number,name,
            volumes.OrderBy(volume=>volume.Letter,IdComparer).ToArray());
    }

    public DriveRemovalResult RequestEject(uint handle)
    {
        // Supplying the optional veto-name buffer leaves feedback in MayFinder.
        // A rejected request is never followed by a forced dismount or a retry.
        var vetoName=new StringBuilder(200);
        uint code=CM_Request_Device_EjectW(handle,out uint veto,vetoName,vetoName.Capacity,0);
        return DriveRemovalResult.FromWindows(code,veto);
    }

    private static string? VolumeId(string letter)
    {
        string? systemDrive=Path.GetPathRoot(Environment.SystemDirectory);
        if(letter.Length!=2||letter[0] is <'A' or >'Z'||letter[1]!=':'||
            IdComparer.Equals(letter+"\\",systemDrive)||GetDriveTypeW(letter+"\\")!=RemovableDriveType)return null;
        var volume=new StringBuilder(128);
        return GetVolumeNameForVolumeMountPointW(letter+"\\",volume,volume.Capacity)?volume.ToString():null;
    }

    private static Partition ReadPartition(ManagementObject partition)=>new(partition.Path.RelativePath,
        partition["DiskIndex"] is uint index?index:uint.MaxValue,partition["BootPartition"] is true);
    private static Disk ReadDisk(ManagementObject disk)=>new(disk.Path.RelativePath,
        disk["Index"] is uint index?index:uint.MaxValue,disk["PNPDeviceID"] as string??"",disk["Model"] as string??"");

    private static List<T> Associated<T>(string path,string filter,Func<ManagementObject,T> read,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var options=new System.Management.EnumerationOptions{ReturnImmediately=true,Rewindable=false,Timeout=TimeSpan.FromSeconds(3)};
        using var search=new ManagementObjectSearcher(new ManagementScope(@"root\cimv2"),
            new ObjectQuery("ASSOCIATORS OF {"+path+"} WHERE "+filter),options);
        using var items=search.Get();
        var result=new List<T>();
        foreach(ManagementObject item in items)
        {
            using(item){token.ThrowIfCancellationRequested();result.Add(read(item));}
        }
        return result;
    }

    [DllImport("kernel32.dll",ExactSpelling=true)]
    private static extern uint GetLogicalDrives();
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern uint GetDriveTypeW(string root);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumeNameForVolumeMountPointW(string root,StringBuilder volume,int capacity);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern uint CM_Locate_DevNodeW(out uint handle,string instance,uint flags);
    [DllImport("cfgmgr32.dll",ExactSpelling=true)]
    private static extern uint CM_Get_Parent(out uint parent,uint node,uint flags);
    [DllImport("cfgmgr32.dll",ExactSpelling=true)]
    private static extern uint CM_Get_Child(out uint child,uint node,uint flags);
    [DllImport("cfgmgr32.dll",ExactSpelling=true)]
    private static extern uint CM_Get_Sibling(out uint sibling,uint node,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern uint CM_Get_Device_IDW(uint node,StringBuilder value,int capacity,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern uint CM_Get_DevNode_Registry_PropertyW(uint node,uint property,out uint type,out uint value,ref uint size,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern uint CM_Request_Device_EjectW(uint node,out uint veto,StringBuilder vetoName,int capacity,uint flags);
}

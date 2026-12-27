using System;
using System.Collections.Generic;

namespace MayBi;

internal static partial class PanelSettingPreviews
{
    private static IEnumerable<PanelSettingPreview> StartFinderEntries()=>
    [
        ..Group("MayFinder","MayFinder appearance","""
            MayFinder appearance|MayFinderStyle
            Show right capsule|MayFinderRightCapsuleEnabled
            """),
        ..Group("MayFinder","Left capsule","""
            Left capsule content|MayFinderLeftSlot
            """),
        ..Group("MayFinder","Capsule sizes","""
            Default left capsule size|DefaultLeftCapsule
            Left capsule width|MayFinderLeftCapsuleWidth
            Left capsule height|MayFinderLeftCapsuleHeight
            Default right capsule size|DefaultRightCapsule
            Right capsule width|MayFinderRightCapsuleWidth
            Right capsule height|MayFinderRightCapsuleHeight
            """),
        ..Group("MayFinder","Edge monitoring","""
            Pin CPU|MayFinderEdgeCpuEnabled
            Pin RAM|MayFinderEdgeRamEnabled
            Pin GPU|MayFinderEdgeGpuEnabled
            Pin network|MayFinderEdgeNetworkEnabled
            Pin disk C:|MayFinderDisk:C:
            Pin disk activity|MayFinderEdgeDiskActivityEnabled
            """),
        ..Group("MayFinder","Monitoring placement","""
            Mini-widget direction|MayFinderMonitoringDirection
            Shared glass background|MayFinderMonitoringJoined
            Move monitoring pins|MayFinderMonitoringMoveEnabled
            Snap monitoring pins to grid|MayFinderMonitoringSnapToGrid
            Monitoring grid size|MayFinderMonitoringGridSize
            Reset monitoring positions|MayFinderMonitoringPositions
            Configure automatic hiding|FinderVisibilityLink
            """),
        ..Group("MayFinder","Refresh frequency","""
            Global interval|MonitoringIntervalSeconds
            CPU interval|MonitoringCpuIntervalSeconds
            RAM interval|MonitoringRamIntervalSeconds
            GPU interval|MonitoringGpuIntervalSeconds
            Network interval|MonitoringNetworkIntervalSeconds
            Disk interval|MonitoringDiskIntervalSeconds
            """),
        ..Group("StartMenu","Start monitoring","""
            Show CPU widget|MayFinderCpuEnabled
            Show RAM widget|MayFinderRamEnabled
            Show GPU widget|MayFinderGpuEnabled
            Show network widget|MayFinderNetworkEnabled
            Show disk activity widget|MayFinderDiskActivityEnabled
            Open disk activity|OpenDiskActivity
            """),
        ..Group("StartPet","Start mascot","""
            Start icon|StartMenuIconStyle
            Little surprises|StartMenuPlayful
            """),
        ..Group("StartMenu","MayBi Start","""
            Enable MayBi Start|StartMenuEnabled
            Win opens MayBi Start|StartMenuWinKey
            Show Phone Link beside Start|StartMenuPhonePanel
            Try MayBi Start|TryStart
            """),
        ..Group("StartMenu","Start sections","""
            Show menu content section|StartContentEnabled
            Menu content|StartContentMode
            Show apps in menu content|StartRecommendedApps
            Show files in menu content|StartRecommendedFiles
            Recommended rows|StartRecommendedRows
            Manage pinned apps|ManagePinnedApps
            """),
        ..Group("StartMenu","Start position","""
            MayBi Start corner|StartMenuCorner
            MayBi Start display|StartMenuMonitor
            """),
        ..Group("StartMenu","Start search","""
            Start search engine|StartSearchEngine
            Start search browser|StartSearchBrowser
            Add browser…|AddStartBrowser
            Remove selected browser|RemoveStartBrowser
            Search files with Everything|StartSearchEverything
            Choose Everything.exe…|StartEverythingPath
            Start Everything|StartEverything
            Download Everything|DownloadEverything
            """)
    ];

    internal static PanelSettingPreview? FindDrive(string category,string section,string control)
    {
        const string prefix="Pin disk ";
        if(category!="MayFinder" || section!="Edge monitoring" || !control.StartsWith(prefix,StringComparison.Ordinal))return null;
        return MayFinderDrivePins.Normalize(control[prefix.Length..]) is string drive?new(category,section,control,"MayFinderDisk:"+drive):null;
    }
}

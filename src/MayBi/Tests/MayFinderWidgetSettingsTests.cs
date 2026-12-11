using System;
using System.Linq;
using System.IO;
using System.Text.Json;
using System.Windows;

namespace MayBi;

internal static class MayFinderWidgetSettingsTests
{
    internal static void Run(Action<string,bool> test)
    {
        var legacy=JsonSerializer.Deserialize<Settings>("{}")!;
        test("Monitoring legacy profiles start in a separate vertical column",legacy.MayFinderMonitoringDirection=="Vertical"&&!legacy.MayFinderMonitoringJoined);
        foreach(string? invalid in new string?[]{null,"","horizontal","Diagonal"})
        {
            var invalidSettings=new Settings{MayFinderMonitoringDirection=invalid!,MayFinderMonitoringJoined=true};
            invalidSettings.Normalize();
            test("Monitoring invalid directions recover to vertical without losing the common background",invalidSettings.MayFinderMonitoringDirection=="Vertical"&&invalidSettings.MayFinderMonitoringJoined);
        }
        var live=new Settings();
        var draft=new SettingsDraft(live);
        draft.Working.MayFinderMonitoringDirection="Horizontal";draft.Working.MayFinderMonitoringJoined=true;
        test("Monitoring layout edits remain staged before Apply",draft.IsDirty&&live.MayFinderMonitoringDirection=="Vertical"&&!live.MayFinderMonitoringJoined);
        draft.ResetFrom(live);
        test("Monitoring layout discard restores both choices",!draft.IsDirty&&draft.Working.MayFinderMonitoringDirection=="Vertical"&&!draft.Working.MayFinderMonitoringJoined);
        draft.Working.MayFinderMonitoringDirection="Horizontal";draft.Working.MayFinderMonitoringJoined=true;
        draft.ApplyTo(live);
        var restoredLayout=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(live))!;restoredLayout.Normalize();
        test("Monitoring layout Apply persists direction and shared background together",restoredLayout.MayFinderMonitoringDirection=="Horizontal"&&restoredLayout.MayFinderMonitoringJoined);
        var profile=new Settings();CustomizationProfile.Import(CustomizationProfile.Export(restoredLayout),profile);
        test("Monitoring layout travels with the exported layout profile",profile.MayFinderMonitoringDirection=="Horizontal"&&profile.MayFinderMonitoringJoined);
        var reset=PreferenceReset.ResetCandidate(profile,"MayFinder");
        test("Monitoring category reset restores the legacy column and separate tiles",reset.MayFinderMonitoringDirection=="Vertical"&&!reset.MayFinderMonitoringJoined);
        var undo=SettingsWindow.ChangedUndoValues(JsonSerializer.SerializeToElement(new Settings()),JsonSerializer.SerializeToElement(live));
        test("Monitoring layout changes are included in appearance Undo",undo.ContainsKey(nameof(Settings.MayFinderMonitoringDirection))&&undo.ContainsKey(nameof(Settings.MayFinderMonitoringJoined)));
        string backupRoot=Path.Combine(Path.GetTempPath(),"MayBi-monitoring-layout-"+Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(backupRoot);
            var older=System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(new Settings()))!.AsObject();
            older.Remove(nameof(Settings.MayFinderMonitoringDirection));older.Remove(nameof(Settings.MayFinderMonitoringJoined));
            File.WriteAllText(Path.Combine(backupRoot,"preference-backup.json"),older.ToJsonString());
            var restoredBackup=PreferenceReset.RestoreCandidate(new Store(backupRoot),live);
            test("Monitoring pre-layout backups preserve the current direction and common background",restoredBackup.MayFinderMonitoringDirection=="Horizontal"&&restoredBackup.MayFinderMonitoringJoined);
        }
        finally{if(Directory.Exists(backupRoot))Directory.Delete(backupRoot,true);}
        var settings=new Settings{MayFinderMonitoringMoveEnabled=true,MayFinderMonitoringSnapToGrid=true};
        settings.MayFinderMonitoringScaleOverrides["cpu"]=1.5;
        settings.MayFinderMonitoringScaleOverrides["network"]=1.8;
        settings.MayFinderMonitoringMoveOverrides["cpu"]=false;
        settings.MayFinderMonitoringSnapOverrides["network"]=false;
        settings.MayFinderMonitoringAutoHideOverrides["cpu"]=false;
        settings.MayFinderMonitoringPositions["cpu"]=new(){Monitor="left",X=.2,Y=.4};
        settings.MayFinderMonitoringPositions["network"]=new(){Monitor="right",X=.8,Y=.3};
        var copy=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;
        test("Monitoring widget overrides persist independently and inherit untouched global behavior",MayFinderMonitoringPlacement.Size(copy,"cpu")==new Size(54,54)&&MayFinderMonitoringPlacement.Size(copy,"network")==new Size(115.2,64.8)&&!MayFinderMonitoringPlacement.MoveEnabled(copy,"cpu")&&MayFinderMonitoringPlacement.MoveEnabled(copy,"network")&&!MayFinderMonitoringPlacement.SnapToGrid(copy,"network")&&MayFinderMonitoringPlacement.SnapToGrid(copy,"cpu")&&!MayFinderMonitoringPlacement.AutoHide(copy,"cpu"));
        MayFinderMonitoringPlacement.ResetSize(copy,"cpu");MayFinderMonitoringPlacement.ResetPosition(copy,"cpu");
        test("Monitoring single-widget size and position reset preserves other pins and all behavior overrides",MayFinderMonitoringPlacement.Size(copy,"cpu")==new Size(36,36)&&!copy.MayFinderMonitoringPositions.ContainsKey("cpu")&&copy.MayFinderMonitoringPositions["network"].Monitor=="right"&&MayFinderMonitoringPlacement.Scale(copy,"network")==1.8&&!MayFinderMonitoringPlacement.MoveEnabled(copy,"cpu")&&!MayFinderMonitoringPlacement.AutoHide(copy,"cpu"));
        test("Monitoring scales stay finite within the supported range",MayFinderMonitoringPlacement.NormalizeScale(double.NaN)==1&&MayFinderMonitoringPlacement.NormalizeScale(double.PositiveInfinity)==1&&MayFinderMonitoringPlacement.NormalizeScale(-5)==.75&&MayFinderMonitoringPlacement.NormalizeScale(9)==1.8);
        test("Monitoring widget identifiers preserve canonical drive keys",new[]{"cpu","ram","gpu","network","disk-activity","disk","disk:D:"}.All(MayFinderMonitoringPlacement.ValidPinId)&&new[]{"","CPU","disk:C:","disk:d:","disk:no","unknown"}.All(id=>!MayFinderMonitoringPlacement.ValidPinId(id)));
        foreach(string corner in new[]{"TopLeft","TopRight","BottomLeft","BottomRight"})
        {
            var work=new Rect(-800,-600,800,600);
            var layout=MayFinderEdgePolicy.Layout(work,corner,["cpu","network","disk","disk:D:"],id=>id=="network"?new(115.2,64.8):id=="disk:D:"?new(54,54):new(36,36));
            var local=new Rect(new Point(),layout.Bounds.Size);
            test("Monitoring mixed widget sizes fit every corner without overlap",work.Contains(layout.Bounds)&&layout.Pins.Length==4&&layout.Pins.All(pin=>local.Contains(pin.Bounds))&&layout.Pins.All(pin=>layout.Pins.All(other=>pin.Id==other.Id||!pin.Bounds.IntersectsWith(other.Bounds))));
            var original=MayFinderEdgePolicy.Layout(work,corner,["cpu","network","disk","disk:D:"]);
            var defaults=MayFinderEdgePolicy.Layout(work,corner,["cpu","network","disk","disk:D:"],id=>new(id=="network"?64:36,36));
            test("Monitoring default scale retains the original rail geometry",original.Bounds==defaults.Bounds&&original.Pins.SequenceEqual(defaults.Pins));
        }
    }
}

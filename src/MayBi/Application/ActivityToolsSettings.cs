using System;
using System.Collections.Generic;
using System.Linq;
namespace MayBi;
internal static class ActivityOrder
{
    // The rows of the settings page; the other kinds keep their places behind them.
    internal static readonly string[] Shown=["downloads","timer","record","event","copy","transfer"];
    internal static readonly string[] Default=[..Shown,"power","workspace"];
    private static readonly string[] before=["record","event","power","workspace","transfer"];
    internal static void Complete(List<string> order)
    {
        // An order nobody touched becomes the new one. In a chosen order timers stay first, as they always were.
        if(order.SequenceEqual(before)){order.Clear();order.AddRange(Default);return;}
        if(!order.Contains("timer"))order.Insert(0,"timer");
        foreach(var kind in Default)if(!order.Contains(kind))order.Add(kind);
    }
    internal static string[] Rows(Settings settings)=>settings.ActivityKindOrder.Where(Shown.Contains).ToArray();
    // Puts a row at a new place among the shown ones.
    internal static void Move(Settings settings,string kind,int place)
    {
        var rows=Rows(settings).ToList();if(!rows.Remove(kind))return;
        rows.Insert(Math.Clamp(place,0,rows.Count),kind);int next=0;
        for(int i=0;i<settings.ActivityKindOrder.Count;i++)if(Shown.Contains(settings.ActivityKindOrder[i]))settings.ActivityKindOrder[i]=rows[next++];
    }
}
public sealed partial class Settings
{
    public List<string> ActivityKindOrder {get;set;}=ActivityOrder.Default.ToList();
    public List<string> ActivityEnabledKinds {get;set;}=["record","event","power","workspace","transfer"];
    public List<string> CapsuleLeftOrder {get;set;}=["Network","Volume"];
    public string CapsuleLeftClick {get;set;}="Open";
    public string CapsuleLeftDoubleClick {get;set;}="None";
    public string CapsuleLeftWheel {get;set;}="None";
    public bool CapsuleAmbient {get;set;}
    // One of CapsuleForm.Shapes: the outline of the activity capsules. Colour and style always come from the island.
    public string CapsuleShape {get;set;}="Island";
    // One of CapsuleTimerPaint.Looks.
    public string TimerLook {get;set;}="Ring";
    // One of CapsuleMotion.Kinds, and how long it takes. The capsule leaves the same way.
    public string CapsuleAppear {get;set;}="Out";
    public int CapsuleAppearMs {get;set;}=CapsuleMotion.DefaultMs;
    public bool CapsuleWheel {get;set;}=true;
    public bool CapsuleMove {get;set;}=true;
    // A moved capsule brought back near the island takes its place again.
    public bool CapsuleSnap {get;set;}=true;
    public double CapsuleGap {get;set;}=8;
    public Dictionary<string,double[]> CapsulePositions {get;set;}=new();
    public string ActivityDoubleClick {get;set;}="Open";
    public bool SmartDiskWarnings {get;set;}
    public bool SmartRamWarnings {get;set;}
    public bool SmartHungWarnings {get;set;}
    public double SmartDiskFreeGb {get;set;}=10;
    public int SmartRamPercent {get;set;}=90;
    public int SmartHungSeconds {get;set;}=15;
    public int SmartWarningCooldownMinutes {get;set;}=15;
    public bool SmartWarningsFollowQuiet {get;set;}=true;
    internal void NormalizeActivityTools()
    {
        if(!CapsuleForm.Shapes.Contains(CapsuleShape))CapsuleShape="Island";
        if(!CapsuleTimerPaint.Looks.Contains(TimerLook))TimerLook="Ring";
        if(!CapsuleMotion.Kinds.Contains(CapsuleAppear))CapsuleAppear="Out";
        CapsuleAppearMs=Math.Clamp(CapsuleAppearMs,CapsuleMotion.ShortestMs,CapsuleMotion.LongestMs);
        CapsuleGap=double.IsFinite(CapsuleGap)?Math.Clamp(Math.Round(CapsuleGap),0,40):8;
        CapsulePositions??=new();
        foreach(var (key,point) in CapsulePositions.ToArray())
            if(key is not ("left" or "right" or "activity") || point is not {Length:2} || point.Any(x=>!double.IsFinite(x)||x<0||x>1))
                CapsulePositions.Remove(key);
        CapsuleLeftOrder=(CapsuleLeftOrder??[]).Where(id=>id!="Hidden"&&MayFinderSlotSettings.Sources.Contains(id)).Distinct().ToList();if(CapsuleLeftOrder.Count==0)CapsuleLeftOrder.Add("Network");
        MayFinderSlotSettings.NormalizeSelection(this);
        if(!new[]{"Open","Mixer","Next","None"}.Contains(CapsuleLeftClick))CapsuleLeftClick="Open";if(!new[]{"Open","Mixer","Next","None"}.Contains(CapsuleLeftDoubleClick))CapsuleLeftDoubleClick="None";if(!new[]{"Volume","Next","None"}.Contains(CapsuleLeftWheel))CapsuleLeftWheel="None";
        string[] kinds=["record","event","power","workspace","transfer"];
        // Workspace restoration used the old shared download category. Preserve its position and opt-out.
        if(ActivityKindOrder?.Contains("download")==true&&!ActivityKindOrder.Contains("workspace"))
        {
            ActivityKindOrder=ActivityKindOrder.Select(kind=>kind=="download"?"workspace":kind).ToList();
            if(ActivityEnabledKinds?.Contains("download")==true&&!ActivityEnabledKinds.Contains("workspace"))ActivityEnabledKinds.Add("workspace");
        }
        ActivityKindOrder=(ActivityKindOrder??[]).Where(MayBi.ContentPlaces.Kinds.Contains).Distinct().ToList();ActivityOrder.Complete(ActivityKindOrder);
        ActivityEnabledKinds=(ActivityEnabledKinds??[]).Where(kinds.Contains).Distinct().ToList();
        MayBi.ContentPlaces.Normalize(this);
        if(ActivityDoubleClick is not ("Open" or "Next" or "None"))ActivityDoubleClick="Open";
        SmartDiskFreeGb=double.IsFinite(SmartDiskFreeGb)?Math.Clamp(SmartDiskFreeGb,1,1000):10;SmartRamPercent=Math.Clamp(SmartRamPercent,30,99);SmartHungSeconds=Math.Clamp(SmartHungSeconds,5,300);SmartWarningCooldownMinutes=Math.Clamp(SmartWarningCooldownMinutes,1,1440);
    }
}

using System;
using System.Linq;
namespace MayBi;
public sealed partial class Settings
{
    public string MayFinderLeftSlot {get;set;}="Network";
}
internal static class MayFinderSlotSettings
{
    internal static readonly string[] Sources={"Network","Volume","Focus","Timer","Media","Reminder","Clipboard","Quiet","Battery","Weather","QuickActions","Hidden"};
    internal static string Normalize(string? value)=>Array.IndexOf(Sources,value)>=0?value!:"Network";
    // Keep the original traffic visibility flag compatible with existing preferences.
    internal static string ActiveSource(Settings settings)=>settings.MayFinderTrafficEnabled?Normalize(settings.MayFinderLeftSlot):"Hidden";
    internal static void NormalizeSelection(Settings settings)
    {
        settings.MayFinderLeftSlot=settings.MayFinderLeftSlot=="Downloads"?settings.CapsuleLeftOrder.FirstOrDefault()??"Network":Normalize(settings.MayFinderLeftSlot);
        // Older profiles selected a source before the carousel list existed.
        // Retain that choice and make it editable instead of changing live content.
        if(settings.MayFinderLeftSlot!="Hidden"&&!settings.CapsuleLeftOrder.Contains(settings.MayFinderLeftSlot))settings.CapsuleLeftOrder.Add(settings.MayFinderLeftSlot);
    }
    internal static void Select(Settings settings,string source)
    {
        settings.MayFinderLeftSlot=Normalize(source);settings.MayFinderTrafficEnabled=settings.MayFinderLeftSlot!="Hidden";NormalizeSelection(settings);
    }
    internal static void Replace(Settings settings,string previous,string source)
    {
        var order=settings.CapsuleLeftOrder;int index=order.IndexOf(previous);
        if(index<0||source=="Hidden"||!Sources.Contains(source))return;
        int duplicate=order.IndexOf(source);if(duplicate>=0)order[duplicate]=previous;
        order[index]=source;if(settings.MayFinderLeftSlot==previous)settings.MayFinderLeftSlot=source;
    }
    internal static void Remove(Settings settings,string source)
    {
        var order=settings.CapsuleLeftOrder;int index=order.IndexOf(source);if(index<0||order.Count<=1)return;
        order.RemoveAt(index);if(settings.MayFinderLeftSlot==source)settings.MayFinderLeftSlot=order[Math.Min(index,order.Count-1)];
    }
    internal static void Cycle(Settings settings,int steps)
    {
        var order=settings.CapsuleLeftOrder;if(order.Count==0||steps==0)return;
        int index=order.IndexOf(settings.MayFinderLeftSlot);if(index<0)index=steps<0?0:-1;
        Select(settings,order[(index+steps%order.Count+2*order.Count)%order.Count]);
    }
    internal static string Caption(string id)=>id switch{"Volume"=>"Volume","Network"=>"Network activity","Focus"=>"Focus session","Timer"=>"Timer","Media"=>"Now playing","Reminder"=>"Next reminder","Clipboard"=>"Clipboard history","Quiet"=>"Quiet mode","Battery"=>"Battery","Weather"=>"Weather","QuickActions"=>"Quick actions",_=>"Hidden"};
}

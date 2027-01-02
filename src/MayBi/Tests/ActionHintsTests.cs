using System;
using System.Windows;

namespace MayBi;

internal static class ActionHintsTests
{
    internal static void Run(Action<string,bool> check)
    {
        var hints=new ActionHints();int changes=0;hints.Changed+=()=>changes++;
        ActionHint Hint(string id,int priority=50,string title="Title")=>new(id,"x",title,"Detail","Go",()=>{},priority);
        hints.Update("b",Hint("b"));hints.Update("a",Hint("a",10));
        check("Action hints list the most important first",hints.Count==2&&hints.Visible[0].Id=="a");
        int before=changes;hints.Update("a",Hint("a",10));
        check("Action hints ignore an identical update",changes==before);
        hints.Update("a",Hint("a",10,"New title"));
        check("Action hints publish a changed text",changes>before&&hints.Visible[0].Title=="New title");
        hints.Snooze("a",TimeSpan.FromHours(1));
        check("A snoozed action hint disappears",hints.Count==1&&hints.Visible[0].Id=="b");
        hints.Tick(DateTimeOffset.UtcNow.AddHours(2));
        check("A snoozed action hint returns after its time",hints.Count==2);
        hints.Waiting=true;hints.Update("late",Hint("late"));
        check("During the quick setup no action hint shows",hints.Count==0);
        hints.Waiting=false;
        check("After the quick setup the waiting action hints show",hints.Count==3);
        hints.Update("late",null);
        hints.Update("a",null);
        check("A solved action hint is removed",hints.Count==1);
        int ran=0;hints.Update("c",new("c","x","T","D","Go",()=>ran++,1,true));
        hints.Run("c");hints.Run("c");
        check("A keep-open action hint runs once while busy",ran==1&&hints.IsBusy("c"));
        hints.Tick(DateTimeOffset.UtcNow+ActionHints.BusyTime+TimeSpan.FromSeconds(1));
        check("The busy state ends by itself",!hints.IsBusy("c"));
        var display=new Rect(0,0,1920,1080);var island=new Rect(800,0,320,40);var tools=new Rect(1124,0,160,38);var traffic=new Rect(600,0,196,38);
        var free=ActionHintWindow.Place(island,display,new Size(150,40),"Top",1,new[]{tools,traffic});
        check("The action capsule sits beyond the island's right capsule",free.Left>=tools.Right&&free.Top==0);
        var leftSide=ActionHintWindow.Place(new Rect(1500,0,320,40),display,new Size(150,40),"Top",1,new[]{new Rect(1824,0,90,38),new Rect(1300,0,196,38)});
        check("The action capsule moves left of the left capsule when the right has no room",leftSide.Right<=1300&&leftSide.Left>=0);
        var below=ActionHintWindow.Place(new Rect(100,0,320,40),new Rect(0,0,420,1080),new Size(300,40),"Top",1,new[]{new Rect(424,0,0.5,38),new Rect(0,0,95,38)});
        check("With no room beside the island the action capsule hangs under it",below.Top>=40);
        var slot=ActionHintWindow.CompanionSlot(island,display,1);
        check("The activity slot is beside the island",slot is Rect s0&&s0.Left>=island.Right&&s0.Top<island.Bottom);
        var noTools=ActionHintWindow.Place(island,display,new Size(150,40),"Top",1,new[]{slot!.Value,traffic});
        check("Without the right capsule the action capsule keeps clear of the activity capsule",noTools.Left>=slot.Value.Right&&noTools.Top==0);
        var reelOpen=new Rect(slot.Value.Left,0,96,120);
        var unfolded=ActionHintWindow.Place(island,display,new Size(340,160),"Top",1,new[]{slot.Value,reelOpen,tools,traffic});
        check("The unfolded action capsule keeps clear of the open activity carousel",!unfolded.IntersectsWith(reelOpen)&&!unfolded.IntersectsWith(tools));
        string path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"maybi-hints-"+Guid.NewGuid().ToString("N")+".txt");
        try
        {
            var first=new ActionHints(path);first.Update("h",Hint("h"));first.Hide("h");
            var second=new ActionHints(path);second.Update("h",Hint("h"));
            check("A hidden action hint stays hidden after a restart",first.Count==0&&second.Count==0);
        }
        finally{try{System.IO.File.Delete(path);}catch(System.IO.IOException){}}
    }
}

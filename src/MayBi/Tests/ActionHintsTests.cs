using System;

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
        hints.Update("a",null);
        check("A solved action hint is removed",hints.Count==1);
        int ran=0;hints.Update("c",new("c","x","T","D","Go",()=>ran++,1,true));
        hints.Run("c");hints.Run("c");
        check("A keep-open action hint runs once while busy",ran==1&&hints.IsBusy("c"));
        hints.Tick(DateTimeOffset.UtcNow+ActionHints.BusyTime+TimeSpan.FromSeconds(1));
        check("The busy state ends by itself",!hints.IsBusy("c"));
        hints.Run("c");hints.Finish("c","No permission");
        check("A failed action hint says why and can be tried again",ran==2&&!hints.IsBusy("c")&&hints.Failure("c")=="No permission"&&hints.Count==2);
        hints.Run("c");
        check("A new try forgets the failure",ran==3&&hints.IsBusy("c")&&hints.Failure("c")==null);
        hints.Finish("c");
        check("A finished action hint is no longer busy",!hints.IsBusy("c")&&hints.Failure("c")==null);
        hints.Run("c");hints.Finish("c","No permission");hints.ForgetFailure("c");
        check("Putting a failure away keeps the action hint",hints.Failure("c")==null&&hints.Count==2);
        hints.Run("c");hints.Update("c",null);hints.Finish("c","Late");
        check("A solved action hint keeps no failure",hints.Failure("c")==null&&hints.Count==1);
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

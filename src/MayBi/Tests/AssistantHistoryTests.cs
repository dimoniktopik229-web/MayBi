using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal static class AssistantHistoryTests
{
    private static void Assert(bool value,string what){if(!value)throw new Exception("May Ai history: "+what);}
    private static AssistantMessage[] Turn(string question,string answer)=>[new("user",question),new("assistant",answer)];
    private static void InFolder(Action<Store,string> body)
    {
        string folder=Path.Combine(Path.GetTempPath(),"MayBi-history-"+Guid.NewGuid().ToString("N"));
        try{body(new Store(folder),folder);}finally{Directory.Delete(folder,true);}
    }
    private sealed class Transport(Func<int,AssistantReply> reply):IAssistantTransport
    {
        private int turn;
        public Task<AssistantReply> Complete(AssistantProvider p,string? key,IReadOnlyList<AssistantMessage> messages,IReadOnlyList<AssistantTool> tools,CancellationToken token)
        {try{return Task.FromResult(reply(++turn));}catch(Exception ex){return Task.FromException<AssistantReply>(ex);}}
    }
    internal static void Run(Action<string,Action> test)
    {
        test("May Ai history keeps conversations between starts, newest first, and finds them by words",()=>InFolder((store,folder)=>
        {
            var time=new DateTimeOffset(2026,12,20,9,0,0,TimeSpan.Zero);
            using(var history=new AssistantHistory(store,()=>time))
            {
                history.Append(Turn("Обои под осенний вечер","Попробуйте тёплые цвета."),false);history.StartNew();time=time.AddHours(1);
                history.Append(Turn("  Напомнить\n про отчёт ","Хорошо."),true);history.Append([new("user","Завтра"),new("assistant",""),new("tool","secret tool result"),new("user",AssistantConversation.ScreenRefresh,"data:image/png;base64,AAAA")],true);
            }
            foreach(string file in Directory.GetFiles(folder))Assert(!File.ReadAllText(file).Contains("отчёт") && !Encoding.UTF8.GetString(File.ReadAllBytes(file)).Contains("\\u043E\\u0442\\u0447"),"text is readable in "+Path.GetFileName(file));
            using var again=new AssistantHistory(new Store(folder));var rows=again.List();
            Assert(rows.Count==2 && rows[0] is {Title:"Напомнить про отчёт",Count:3,Voice:true} && rows[1] is {Title:"Обои под осенний вечер",Count:2,Voice:false} && rows[0].Updated==time,"rows after a restart");
            Assert(again.List("ЦВЕТА тёплые").Single().Id==rows[1].Id && again.List("отчёт завтра").Count==1 && again.List("нет такого").Count==0,"search");
            Assert(!again.Continue(rows[0].Id)!.Any(m=>m.Role=="tool" || m.ImageDataUrl!=null),"tool data or pictures were kept");
            again.Append(Turn("И ещё","Готово."),false);Assert(again.List().Count==2 && again.List()[0] is {Count:5,Voice:true},"an opened conversation continues in its row");
        }));
        test("Deleted May Ai conversations leave no copy in any file",()=>InFolder((store,folder)=>
        {
            using var history=new AssistantHistory(store);int changes=0;history.Changed+=()=>changes++;
            history.Append(Turn("Первый","1"),false);history.StartNew();history.Append(Turn("Второй","2"),false);history.Flush();
            history.Delete(history.List("Первый").Single().Id);
            Assert(history.List().Single().Title=="Второй" && history.Keeping && changes==3,"one row is deleted");
            long Size()=>Directory.GetFiles(folder,"assistant-history.json*").Max(file=>new FileInfo(file).Length);
            long one=Size();history.Clear();
            Assert(!history.Any && !history.Keeping && Size()<one,"clearing");
            Assert(Directory.GetFiles(folder,"assistant-history.json*").Where(file=>!file.EndsWith(".schema.json")).All(file=>Data(file)=="[]"),"a copy of the deleted text is left");
            history.Append(Turn("Третий","3"),false);history.Flush();Assert(new AssistantHistory(new Store(folder)).List().Single().Title=="Третий","a new conversation after clearing");
            static string Data(string file)=>Encoding.UTF8.GetString(System.Security.Cryptography.ProtectedData.Unprotect(
                Convert.FromBase64String(JsonDocument.Parse(File.ReadAllText(file)).RootElement.GetProperty("Data").GetString()!),Encoding.UTF8.GetBytes("MayBi.AssistantHistory.v1"),System.Security.Cryptography.DataProtectionScope.CurrentUser));
        }));
        test("May Ai history stays within its limits and drops the oldest first",()=>InFolder((store,_)=>
        {
            var time=DateTimeOffset.UnixEpoch;using var history=new AssistantHistory(store,()=>time=time.AddMinutes(1));
            for(int i=0;i<AssistantHistory.MaximumConversations+3;i++){history.StartNew();history.Append(Turn("Вопрос "+i,"Ответ"),false);}
            var rows=history.List();Assert(rows.Count==AssistantHistory.MaximumConversations && rows[^1].Title=="Вопрос 3","number of conversations");
            history.StartNew();for(int i=0;i<30;i++)history.Append(Turn("Длинный "+new string('я',200),new string('x',60000)),false);
            Assert(history.List().Count==1 && history.List()[0].Count<60 && history.List()[0].Title.Length<=AssistantHistory.MaximumTitle,"total size and title");
        }));
        test("A May Ai conversation reports only finished turns and can be put back",()=>Task.Run(async()=>
        {
            var provider=new AssistantProvider{Tools=true};var tool=new AssistantTool("fixture","",JsonSerializer.SerializeToElement(new{type="object"}));
            using var chat=new AssistantConversation(new Transport(n=>n switch{1=>new("Привет",[]),2=>new("",[new("a","fixture","{}")]),3=>new("Сделано",[]),_=>throw new IOException("offline")}));
            var kept=new List<AssistantMessage>();int cleared=0;chat.Settled+=kept.AddRange;chat.Cleared+=()=>cleared++;
            Task Say(string text)=>chat.Send(provider,null,"",text,null,[tool],(_,_)=>Task.FromResult("ok"));
            await Say("Раз");Assert(kept.Count==2,"a simple turn");
            await Say("Два");Assert(kept.Count(m=>m.Role=="user")==2 && kept[^1].Text=="Сделано","a turn with a tool");
            int before=kept.Count;try{await Say("Три");}catch(IOException){}Assert(kept.Count==before,"a failed turn is not kept");
            chat.Record("assistant","Голос");Assert(kept.Count==before+1,"a voice line");
            chat.Restore([new("assistant","хвост"),new("user","Старый вопрос"),new("assistant","Старый ответ")]);
            Assert(chat.Messages.Count==2 && chat.Messages[0].Text=="Старый вопрос" && cleared==0 && kept.Count==before+1,"putting back");
            chat.Clear();Assert(cleared==1,"clearing starts a new one");
        }).GetAwaiter().GetResult());
        test("May Ai settings list holds only real, harmless settings with their true limits",()=>
        {
            var options=new AssistantOptions();Assert(options.KeepConversations && !options.MayChangeSettings,"starting values");
            Assert(AssistantSettingsCatalog.All.Select(item=>item.Name).Distinct().Count()==AssistantSettingsCatalog.All.Length,"a repeated setting");
            foreach(var item in AssistantSettingsCatalog.All)
            {
                Assert(item.Property!=null && item.Page.Length>0,item.Name+" has no page");
                Assert(!new[]{"Path","Hotkey","Startup","File","Url","Key","Apps","Explorer","Taskbar","Update","Clipboard","GameBoost","Microphone"}.Any(item.Name.Contains),item.Name+" must not be offered");
                var type=item.Property!.PropertyType;object[] values=item.Choices??(item.Max>0?new object[]{item.Min,item.Max}:new object[]{true,false});
                foreach(var value in values)
                {
                    var draft=new Settings();draft.Normalize();draft.MayDockIndependentDisplays=false;
                    var next=AssistantSettingsCatalog.Change(draft,item.Name,JsonSerializer.SerializeToElement(value),out _,out string error)??throw new Exception(item.Name+": "+error);
                    var set=item.Property.GetValue(next);next.Normalize();
                    Assert(Equals(item.Property.GetValue(next),set) && Convert.ToString(set)==Convert.ToString(type==typeof(int)?Convert.ToInt32(value):value),item.Name+" does not take "+value);
                }
            }
        });
        test("May Ai cannot change a setting outside its list, its range or its type",()=>
        {
            var draft=new Settings();draft.Normalize();draft.MayDockIndependentDisplays=false;string before=JsonSerializer.Serialize(draft);
            bool Refused(string name,object value)=>AssistantSettingsCatalog.Change(draft,name,JsonSerializer.SerializeToElement(value),out _,out string error)==null && error.Length>0;
            Assert(Refused("StartEverythingPath","C:\\x.exe") && Refused("width",300) && Refused("","1") && Refused("Width",5000) && Refused("Width",-1) && Refused("Width","wide") && Refused("Width",true) &&
                Refused("MayDockEdge","Middle") && Refused("HoverPeek","yes") && Refused("HoverPeek",1),"a wrong request passed");
            var next=AssistantSettingsCatalog.Change(draft,"Width",JsonSerializer.SerializeToElement(300),out var setting,out _)!;
            Assert(next.Width==300 && setting!.Page=="Layout" && JsonSerializer.Serialize(draft)==before,"the source must stay untouched");
            draft.MayDockIndependentDisplays=true;Assert(Refused("MayDockIconSize",40) && !Refused("Width",300),"a dock of its own on every display");
            AssistantCall Call(string name,string arguments)=>new("x",name,arguments);
            bool Read(string name,string arguments)=>AssistantRuntime.ReadSettingsCall(Call(name,arguments),out _,out _);
            Assert(Read(AssistantRuntime.ListSettingsTool,"{}") && Read(AssistantRuntime.ListSettingsTool,"") && !Read(AssistantRuntime.ListSettingsTool,"{\"a\":1}"),"list arguments");
            Assert(Read(AssistantRuntime.ChangeSettingTool,"{\"name\":\"Width\",\"value\":\"300\"}") && Read(AssistantRuntime.ChangeSettingTool,"{\"name\":\"Width\",\"value\":300}") &&
                !Read(AssistantRuntime.ChangeSettingTool,"{\"name\":\"Width\"}") && !Read(AssistantRuntime.ChangeSettingTool,"{\"name\":\"Width\",\"value\":[1]}") && !Read(AssistantRuntime.ChangeSettingTool,"{\"name\":\"Width\",\"value\":1,\"apply\":true}") &&
                !Read(AssistantRuntime.ChangeSettingTool,"not json"),"change arguments");
            Assert(AssistantRuntime.ReadSettingsCall(Call(AssistantRuntime.ChangeSettingTool,"{\"name\":\"HoverPeek\",\"value\":\"false\"}"),out _,out var off) && off.ValueKind==JsonValueKind.False,"a switch given as text");
        });
    }
}

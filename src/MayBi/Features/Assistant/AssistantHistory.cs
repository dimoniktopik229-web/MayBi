using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal sealed record AssistantHistoryLine(string Role,string Text);
// Stored as one block that only this Windows account can read, like the clipboard history.
internal sealed class AssistantHistoryFile {public string Data {get;set;}="";}
internal sealed class AssistantHistoryEntry
{
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string Title {get;set;}="";
    public DateTimeOffset Updated {get;set;}
    public bool Voice {get;set;}
    public List<AssistantHistoryLine> Lines {get;set;}=new();
}
// A row for the settings card. Count is the number of messages from both sides.
internal sealed record AssistantHistoryRow(string Id,string Title,DateTimeOffset Updated,int Count,bool Voice);

// Text of finished May Ai conversations, on this PC only. Pictures, files and tool data are never kept.
internal sealed class AssistantHistory : IDisposable
{
    internal const int MaximumConversations=100,MaximumCharacters=1_500_000,MaximumTitle=80;
    private const string Document="assistant-history";
    private static readonly byte[] Entropy=Encoding.UTF8.GetBytes("MayBi.AssistantHistory.v1");
    private readonly Store store;
    private readonly Func<DateTimeOffset> now;
    private readonly object gate=new(),writing=new();
    private List<AssistantHistoryEntry>? entries;
    private AssistantHistoryEntry? current;
    private int version,saved;
    private Task writer=Task.CompletedTask;
    internal event Action? Changed;
    internal AssistantHistory(Store store,Func<DateTimeOffset>? now=null){this.store=store;this.now=now??(()=>DateTimeOffset.Now);}

    private List<AssistantHistoryEntry> Entries
    {
        get
        {
            if(entries!=null)return entries;
            try
            {
                string data=store.Load<AssistantHistoryFile>(Document).Data??"";
                var read=data.Length==0?null:JsonSerializer.Deserialize<List<AssistantHistoryEntry>>(ProtectedData.Unprotect(Convert.FromBase64String(data),Entropy,DataProtectionScope.CurrentUser));
                entries=(read??new()).Where(entry=>entry is {Id.Length:>0,Lines.Count:>0}).DistinctBy(entry=>entry.Id).ToList();
            }
            // Another Windows account or a moved profile: the old text can't be read any more.
            catch(Exception ex) when(ex is CryptographicException or FormatException or JsonException){store.Log(ex);entries=new();}
            return entries;
        }
    }

    internal bool Any {get{lock(gate)return Entries.Count>0;}}
    // Is the conversation on the screen kept?
    internal bool Keeping {get{lock(gate)return current!=null;}}

    // Newest first. Every word of the query must be in the title or in the text.
    internal IReadOnlyList<AssistantHistoryRow> List(string? query=null)
    {
        var words=(query??"").Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
        lock(gate)return Entries.Where(entry=>words.All(word=>entry.Title.Contains(word,StringComparison.CurrentCultureIgnoreCase)||
                entry.Lines.Any(line=>line.Text.Contains(word,StringComparison.CurrentCultureIgnoreCase))))
            .OrderByDescending(entry=>entry.Updated).Select(entry=>new AssistantHistoryRow(entry.Id,entry.Title,entry.Updated,entry.Lines.Count,entry.Voice)).ToArray();
    }

    internal void Append(IReadOnlyList<AssistantMessage> messages,bool voice)
    {
        var lines=messages.Where(message=>message.Role is "user" or "assistant" && !string.IsNullOrWhiteSpace(message.Text) && message.Text!=AssistantConversation.ScreenRefresh)
            .Select(message=>new AssistantHistoryLine(message.Role,message.Text)).ToArray();
        if(lines.Length==0)return;
        lock(gate)
        {
            var all=Entries;
            if(current==null)all.Add(current=new(){Voice=voice});
            bool named=current.Lines.Any(line=>line.Role=="user");
            current.Lines.AddRange(lines);current.Updated=now();
            if(!named)current.Title=Title((current.Lines.FirstOrDefault(line=>line.Role=="user")??current.Lines[0]).Text);
            Trim(all);version++;
        }
        writer=writer.ContinueWith(_=>{try{Write();}catch(Exception ex){store.Log(ex);}},CancellationToken.None,TaskContinuationOptions.None,TaskScheduler.Default);
        Changed?.Invoke();
    }

    // The next message begins a new conversation.
    internal void StartNew(){lock(gate)current=null;}

    // The conversation continues in the same row. Null when it was deleted.
    internal IReadOnlyList<AssistantMessage>? Continue(string id)
    {
        lock(gate)
        {
            var entry=Entries.FirstOrDefault(item=>item.Id==id);if(entry==null)return null;
            current=entry;return entry.Lines.Select(line=>new AssistantMessage(line.Role,line.Text)).ToArray();
        }
    }

    internal void Delete(string id)=>Remove(entry=>entry.Id==id);
    internal void Clear()=>Remove(_=>true);

    // Deleting is written at once. If the file can't be changed, nothing disappears from the list either.
    private void Remove(Predicate<AssistantHistoryEntry> match)
    {
        List<AssistantHistoryEntry> before;AssistantHistoryEntry? open;
        lock(gate)
        {
            before=Entries.ToList();open=current;
            if(Entries.RemoveAll(match)==0)return;
            if(current!=null && match(current))current=null;
            version++;
        }
        try
        {
            Write();
            // The store keeps the previous version of a file next to it: write again so that the deleted text is not left there.
            Write(true);
        }
        catch{lock(gate){entries=before.Concat(Entries.Except(before)).ToList();current??=open;version++;}throw;}
        Changed?.Invoke();
    }

    private void Write(bool again=false)
    {
        lock(writing)
        {
            byte[] text;int writes;
            lock(gate){if(saved==version && !again)return;writes=version;text=JsonSerializer.SerializeToUtf8Bytes(Entries);}
            store.Save(Document,new AssistantHistoryFile{Data=Convert.ToBase64String(ProtectedData.Protect(text,Entropy,DataProtectionScope.CurrentUser))});
            saved=writes;
        }
    }

    private void Trim(List<AssistantHistoryEntry> all)
    {
        long total=all.Sum(entry=>entry.Lines.Sum(line=>(long)line.Text.Length));
        while(all.Count>MaximumConversations || total>MaximumCharacters && all.Count>1)
        {
            var oldest=all.Where(entry=>entry!=current).MinBy(entry=>entry.Updated)!;
            total-=oldest.Lines.Sum(line=>(long)line.Text.Length);all.Remove(oldest);
        }
        while(total>MaximumCharacters && current!.Lines.Count>1){total-=current.Lines[0].Text.Length;current.Lines.RemoveAt(0);}
    }

    private static string Title(string text)
    {
        string line=string.Join(' ',text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
        if(line.Length<=MaximumTitle)return line;
        int end=MaximumTitle-1;if(char.IsHighSurrogate(line[end-1]))end--;
        return line[..end].TrimEnd()+"…";
    }

    // Waits for the last message to reach the disk.
    internal void Flush()=>writer.Wait(5000);
    public void Dispose()=>Flush();
}

internal sealed partial class AssistantRuntime
{
    // For the "Conversation history" card: List(query), OpenConversation(id), History.Delete(id), History.Clear(), History.Changed.
    internal readonly AssistantHistory History;
    private void KeepHistory()
    {
        // A problem with the history must never break the reply itself.
        Conversation.Settled+=messages=>{if(Options.KeepConversations)try{History.Append(messages,VoiceConnected);}catch(Exception ex){app.Store.Log(ex);}};
        Conversation.Cleared+=History.StartNew;
    }
    internal void SetKeepConversations(bool value)
    {
        bool previous=Options.KeepConversations;Options.KeepConversations=value;
        try{app.Store.Save("assistant",Options);}catch{Options.KeepConversations=previous;throw;}
        // What is already kept stays until it is deleted; the talk that goes on now is not added to it any more.
        if(!value)History.StartNew();
        Notify();
    }
    // Shows a kept conversation in the chat; the next message continues it.
    internal bool OpenConversation(string id)
    {
        StopSession();
        if(History.Continue(id) is not { } messages){Status="This conversation is no longer in the history.";Notify();return false;}
        draftFiles.Clear();Conversation.Restore(messages);Status="Conversation opened from the history.";Notify();app.ShowAssistant();return true;
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

// The files Start offers: from Everything while it runs, otherwise from the index the search of Windows uses.
internal static class StartFileSearch
{
    // Asking an absent Everything starts its helper program at every letter, so for a while it is not asked again.
    private const long Rest=10_000;
    private static long asleepUntil;
    private static string asleep="";
    internal static async Task<EverythingResult> Find(string root,string query,CancellationToken token)
    {
        // A place written out is opened, not searched for. A sleeping disk or a missing network holds only this answer.
        if(Place(query) is {} place)return new(await Task.Run(()=>At(place),token).WaitAsync(token).ConfigureAwait(false),"");
        var found=await Ask(root,query,token).ConfigureAwait(false);
        // Typed in the other keyboard layout: asked again only when the letters as they are find nothing.
        return found.Paths.Length>0||found.Status.Length>0||MayDockLibrarySearch.SwapLayout(query) is var other&&other==query?found:await Ask(root,other,token).ConfigureAwait(false);
    }
    // C:\Games, D:, %temp% or \\server\films, in full; anything else is a question.
    internal static string? Place(string text)
    {
        string path=Environment.ExpandEnvironmentVariables(text.Trim().Trim('"'));if(path.Length==2&&path[1]==':')path+="\\";
        return Path.IsPathFullyQualified(path)&&path.IndexOfAny(Path.GetInvalidPathChars())<0?path:null;
    }
    private static string[] At(string place)=>(Path.Exists(place)?new[]{place}:[]).Concat(RunSuggestions.Paths(place).Select(item=>item.Title))
        .Select(Path.TrimEndingDirectorySeparator).Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToArray();
    /// <summary>A place on the disk of Windows, which never sleeps: known at the letter itself, so Enter right after typing opens it.</summary>
    internal static string[] Near(string query)=>Place(query) is {} place&&Path.GetPathRoot(place)!.Equals(Path.GetPathRoot(Environment.SystemDirectory),StringComparison.OrdinalIgnoreCase)?At(place):[];
    private static async Task<EverythingResult> Ask(string root,string query,CancellationToken token)
    {
        if(Environment.TickCount64>=Interlocked.Read(ref asleepUntil))
        {
            var found=await EverythingSearch.Find(root,query,token).ConfigureAwait(false);if(found.Status.Length==0)return found;
            asleep=found.Status;Interlocked.Exchange(ref asleepUntil,Environment.TickCount64+Rest);
        }
        var paths=await WindowsFileIndex.Find(query,token).ConfigureAwait(false);
        return new(paths??[],paths==null?asleep:"");
    }
}

internal static class WindowsFileIndex
{
    private const int Shown=8;
    private static readonly SemaphoreSlim one=new(1,1);

    // Only whole words without signs get into the question, each as the beginning of a word in the name.
    internal static string? Question(string text)
    {
        var words=Regex.Matches(text,@"\w+").Select(word=>word.Value).ToArray();if(words.Length==0)return null;
        return "SELECT TOP 40 System.ItemPathDisplay FROM SYSTEMINDEX WHERE SCOPE='file:' AND CONTAINS(System.FileName,'"+string.Join(" AND ",words.Select(word=>"\""+word+"*\""))+"') ORDER BY System.DateModified DESC";
    }
    // Names that begin like the question come first, then the newest. Shortcuts are programs, which Start lists itself.
    internal static string[] Choose(IEnumerable<string> paths,string text)=>paths.Where(path=>Path.IsPathFullyQualified(path)&&!path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))
        .OrderByDescending(path=>Path.GetFileName(path).StartsWith(text,StringComparison.CurrentCultureIgnoreCase)).Take(Shown).ToArray();

    /// <summary>The files found, or null when the search of Windows is switched off on this PC.</summary>
    internal static async Task<string[]?> Find(string text,CancellationToken token)
    {
        if(Question(text) is not {} question)return [];
        // The index answers one question at a time; a newer letter does not wait for answers nobody needs any more.
        await one.WaitAsync(token).ConfigureAwait(false);
        try{return Choose(await Task.Run(()=>Ask(question),token).ConfigureAwait(false),text);}
        catch(Exception error)when(error is COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException){Trace.TraceInformation("The index of Windows did not answer: "+error.Message);return null;}
        finally{one.Release();}
    }
    private static List<string> Ask(string question)
    {
        var found=new List<string>();if(Type.GetTypeFromProgID("ADODB.Connection") is not {} kind||Activator.CreateInstance(kind) is not {} made)return found;
        dynamic connection=made;dynamic? rows=null;
        try
        {
            connection.ConnectionTimeout=2;connection.CommandTimeout=3;
            connection.Open("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';");rows=connection.Execute(question);
            while(!(bool)rows.EOF){if(rows.Fields.Item(0).Value is string path)found.Add(path);rows.MoveNext();}
            return found;
        }
        finally
        {
            if(rows!=null)Marshal.FinalReleaseComObject(rows);
            try{if((int)connection.State!=0)connection.Close();}catch(COMException){}
            Marshal.FinalReleaseComObject(made);
        }
    }
}

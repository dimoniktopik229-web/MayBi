using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace MayBi;

internal enum CrashKind { Fatal, Interface, Background, Startup, Windows }

// Plain-text crash reports kept on this PC, in the MayBi data folder. Nothing is uploaded: the user opens
// or copies a report from Settings and decides where it goes. A report holds the version, Windows and .NET
// details, memory use and the failing code path. Exception messages stay out, because they can name the
// user's files; they remain in the existing local errors.log.
internal static class CrashReports
{
    internal const string FolderName="crash-reports";
    internal const int KeepReports=20;
    private const string PendingMarker="unseen.txt";
    private const string WindowsCheckpoint="windows-checked.txt";
    private static readonly object gate=new();
    private static readonly HashSet<string> writtenThisRun=new(StringComparer.Ordinal);

    internal static string Folder(string storeDirectory)=>Path.Combine(storeDirectory,FolderName);

    // Never throws: this runs inside exception handlers, sometimes on a thread that is about to die.
    internal static string? Write(string? storeDirectory,CrashKind kind,Exception error,DateTimeOffset? at=null)
    {
        if(string.IsNullOrEmpty(storeDirectory))return null;
        try
        {
            string key=kind+"|"+Signature(error);
            lock(gate)
            {
                // A fault that repeats on a timer gets one report per run, not one per tick.
                if(kind!=CrashKind.Fatal && !writtenThisRun.Add(key))return null;
                if(writtenThisRun.Count>256)writtenThisRun.Clear();
            }
            return Save(storeDirectory,kind,Compose(kind,error,at??DateTimeOffset.Now),kind is CrashKind.Fatal or CrashKind.Startup);
        }
        catch{return null;}
    }

    internal static string? Save(string storeDirectory,CrashKind kind,string text,bool remember)
    {
        try
        {
            lock(gate)
            {
                string folder=Folder(storeDirectory);
                Directory.CreateDirectory(folder);
                string name="crash-"+DateTime.Now.ToString("yyyy-MM-dd-HHmmss",System.Globalization.CultureInfo.InvariantCulture)+"-"+kind.ToString().ToLowerInvariant();
                string path=Path.Combine(folder,name+".txt");
                for(int n=2;File.Exists(path);n++)path=Path.Combine(folder,name+"-"+n+".txt");
                File.WriteAllText(path,text,new UTF8Encoding(false));
                if(remember)File.WriteAllText(Path.Combine(folder,PendingMarker),Path.GetFileName(path));
                Prune(folder);
                return path;
            }
        }
        catch{return null;}
    }

    internal static string Compose(CrashKind kind,Exception error,DateTimeOffset at)
    {
        var text=new StringBuilder();
        Header(text,kind,at);
        text.AppendLine();
        text.AppendLine("Exception");
        int depth=0;
        foreach(var (item,level) in Chain(error))
        {
            if(++depth>8){text.AppendLine("  …more inner exceptions left out");break;}
            string indent=new(' ',2+level*2);
            text.Append(indent).Append(item.GetType().FullName).Append(" (0x").Append(item.HResult.ToString("X8",System.Globalization.CultureInfo.InvariantCulture)).AppendLine(")");
            foreach(string frame in Frames(item.StackTrace))text.Append(indent).Append("  ").AppendLine(frame);
        }
        text.AppendLine();
        text.AppendLine("The exception message is not included because it can name your files. It stays in errors.log on this PC.");
        return Scrub(text.ToString());
    }

    internal static void Header(StringBuilder text,CrashKind kind,DateTimeOffset at)
    {
        text.AppendLine("MayBi crash report");
        text.Append("Kind: ").AppendLine(kind switch
        {
            CrashKind.Fatal=>"MayBi closed unexpectedly",
            CrashKind.Interface=>"An action in the interface failed",
            CrashKind.Background=>"A background task failed",
            CrashKind.Startup=>"MayBi could not start",
            _=>"Windows recorded a MayBi failure"
        });
        text.Append("Time: ").AppendLine(at.ToString("yyyy-MM-dd HH:mm:ss zzz",System.Globalization.CultureInfo.InvariantCulture));
        text.Append("MayBi: ").AppendLine(Safe(()=>OfficialUpdates.InstalledVersion.ToString()));
        text.Append("Windows: ").Append(Safe(()=>Environment.OSVersion.Version.ToString())).Append(' ').AppendLine(RuntimeInformation.OSArchitecture.ToString());
        text.Append(".NET: ").AppendLine(RuntimeInformation.FrameworkDescription);
        text.Append("Process: ").Append(RuntimeInformation.ProcessArchitecture).Append(", ").Append(Environment.ProcessorCount).AppendLine(" logical processors");
        text.Append("Running for: ").AppendLine(Safe(()=>Duration(DateTime.Now-Process.GetCurrentProcess().StartTime)));
        text.Append("Memory: ").Append(Environment.WorkingSet/(1024*1024)).Append(" MB working set, ").Append(GC.GetTotalMemory(false)/(1024*1024)).AppendLine(" MB managed");
    }

    private static IEnumerable<(Exception Item,int Level)> Chain(Exception root)
    {
        var pending=new Stack<(Exception,int)>();pending.Push((root,0));
        var seen=new HashSet<Exception>(ReferenceEqualityComparer.Instance);
        while(pending.Count>0)
        {
            var (item,level)=pending.Pop();
            if(!seen.Add(item))continue;
            yield return (item,level);
            if(item is AggregateException aggregate)
                for(int i=aggregate.InnerExceptions.Count-1;i>=0;i--)pending.Push((aggregate.InnerExceptions[i],level+1));
            else if(item.InnerException!=null)pending.Push((item.InnerException,level+1));
        }
    }

    private static IEnumerable<string> Frames(string? stack)
    {
        if(string.IsNullOrWhiteSpace(stack)){yield return "(no stack trace)";yield break;}
        int count=0;
        foreach(string line in stack.Split('\n'))
        {
            string frame=line.Trim();
            if(frame.Length==0)continue;
            if(++count>40){yield return "…";yield break;}
            yield return frame;
        }
    }

    // Same failure, same signature: the type and the first frames, without the message.
    internal static string Signature(Exception error)
        =>error.GetType().FullName+"|"+string.Join("|",Frames(error.StackTrace).Take(4));

    // Takes the user's own profile folder out, so a report can be pasted into a message.
    internal static string Scrub(string text)
    {
        // Only whole folder paths: a short account name would also match words in the code path.
        string profile=Safe(()=>Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)).TrimEnd('\\');
        if(profile.Length>3 && profile!="unknown")
            text=Regex.Replace(text,Regex.Escape(profile)+@"(?=[\\/]|$|\s|')","%USERPROFILE%",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Multiline);
        return text;
    }

    private static void Prune(string folder)
    {
        foreach(var old in new DirectoryInfo(folder).GetFiles("crash-*.txt").OrderByDescending(f=>f.LastWriteTimeUtc).Skip(KeepReports))
            try{old.Delete();}catch(IOException){}catch(UnauthorizedAccessException){}
    }

    internal static FileInfo? Latest(string storeDirectory)
    {
        try
        {
            var folder=new DirectoryInfo(Folder(storeDirectory));
            return folder.Exists?folder.GetFiles("crash-*.txt").OrderByDescending(f=>f.LastWriteTimeUtc).FirstOrDefault():null;
        }
        catch(IOException){return null;}
        catch(UnauthorizedAccessException){return null;}
    }

    // The report the user has not been told about yet, once. Cleared as it is returned.
    internal static string? TakeUnseen(string storeDirectory)
    {
        try
        {
            lock(gate)
            {
                string marker=Path.Combine(Folder(storeDirectory),PendingMarker);
                if(!File.Exists(marker))return null;
                string name=File.ReadAllText(marker).Trim();
                File.Delete(marker);
                string path=Path.Combine(Folder(storeDirectory),Path.GetFileName(name));
                return File.Exists(path)?path:null;
            }
        }
        catch{return null;}
    }

    // Crashes the app cannot catch itself: the MayBi services and the lock screen module run in other
    // processes. Windows keeps a record of those in its event logs; copy the MayBi ones into a report.
    // Returns the report path when something new was found.
    internal static string? CollectWindowsEvents(string storeDirectory,DateTimeOffset now)
    {
        try
        {
            string folder=Folder(storeDirectory);
            Directory.CreateDirectory(folder);
            string checkpoint=Path.Combine(folder,WindowsCheckpoint);
            bool first=!File.Exists(checkpoint);
            DateTimeOffset since=now.AddDays(-3);
            if(!first && DateTimeOffset.TryParse(File.ReadAllText(checkpoint).Trim(),System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.RoundtripKind,out var last) && last<now && last>since)since=last;
            var events=ReadWindowsEvents(since);
            File.WriteAllText(checkpoint,now.ToString("O",System.Globalization.CultureInfo.InvariantCulture));
            if(events.Count==0)return null;
            var text=new StringBuilder();
            Header(text,CrashKind.Windows,now);
            text.AppendLine();
            text.AppendLine("Windows event logs since "+since.ToString("yyyy-MM-dd HH:mm",System.Globalization.CultureInfo.InvariantCulture));
            foreach(string line in events)text.Append("  ").AppendLine(line);
            // The first check after an update only fills the folder; later finds are worth a notice, unless
            // MayBi's own report of the same crash is already waiting to be shown.
            return Save(storeDirectory,CrashKind.Windows,Scrub(text.ToString()),remember:!first && !File.Exists(Path.Combine(folder,PendingMarker)));
        }
        catch{return null;}
    }

    private static List<string> ReadWindowsEvents(DateTimeOffset since)
    {
        var found=new List<string>();
        long age=Math.Max(1000,(long)(DateTimeOffset.Now-since).TotalMilliseconds);
        // Application Error 1000: a process crashed. .NET Runtime 1026: a .NET process died of an exception.
        Read("Application",$"*[System[(EventID=1000 or EventID=1026) and TimeCreated[timediff(@SystemTime) <= {age}]]]",record=>
        {
            var values=record.Properties.Select(p=>Convert.ToString(p.Value,System.Globalization.CultureInfo.InvariantCulture)??"").ToArray();
            if(record.Id==1000 && values.Length>6)
            {
                string app=values[0],module=values[3];
                if(!Mine(app) && !Mine(module))return null;
                return $"{Stamp(record)} {app} {values[1]} crashed in {module} {values[4]}, code 0x{Hex(values[6])}";
            }
            if(record.Id==1026 && values.Length>0)
            {
                string body=values[0];
                var app=Regex.Match(body,@"Application:\s*(\S+)");
                if(!app.Success || !Mine(app.Groups[1].Value))return null;
                var types=Regex.Matches(body,@"Exception Info:\s*([\w.`+]+)").Select(m=>m.Groups[1].Value).Distinct().Take(3);
                return $"{Stamp(record)} {app.Groups[1].Value} stopped on {string.Join(", ",types)}";
            }
            return null;
        },found);
        // Service Control Manager 7031/7034: a service stopped unexpectedly.
        Read("System",$"*[System[Provider[@Name='Service Control Manager'] and (EventID=7031 or EventID=7034) and TimeCreated[timediff(@SystemTime) <= {age}]]]",record=>
        {
            string service=record.Properties.Count>0?Convert.ToString(record.Properties[0].Value,System.Globalization.CultureInfo.InvariantCulture)??"":"";
            return Mine(service)?$"{Stamp(record)} The {service} service stopped unexpectedly":null;
        },found);
        found.Sort(StringComparer.Ordinal);
        return found;
    }

    private static void Read(string log,string query,Func<EventRecord,string?> describe,List<string> found)
    {
        try
        {
            using var reader=new EventLogReader(new EventLogQuery(log,PathType.LogName,query));
            for(int n=0;n<200;n++)
            {
                using var record=reader.ReadEvent();
                if(record==null)break;
                string? line=null;
                try{line=describe(record);}catch(Exception error) when(error is not OutOfMemoryException){}
                if(line!=null && found.Count<50)found.Add(line);
            }
        }
        catch(EventLogException){}
        catch(UnauthorizedAccessException){}
    }

    internal static bool Mine(string name)=>name.Contains("MayBi",StringComparison.OrdinalIgnoreCase);
    private static string Stamp(EventRecord record)=>record.TimeCreated?.ToString("yyyy-MM-dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)??"";
    private static string Hex(string value)=>long.TryParse(value,out long code)?((uint)code).ToString("X8",System.Globalization.CultureInfo.InvariantCulture):value.Replace("0x","",StringComparison.OrdinalIgnoreCase);
    private static string Duration(TimeSpan span)=>span.TotalHours>=1?$"{(int)span.TotalHours} h {span.Minutes} min":span.TotalMinutes>=1?$"{span.Minutes} min {span.Seconds} s":$"{span.Seconds} s";
    private static string Safe(Func<string> read){try{return read();}catch{return "unknown";}}
}

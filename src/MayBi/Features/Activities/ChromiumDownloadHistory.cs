using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace MayBi;

internal static class ChromiumDownloadHistory
{
    internal const int Interrupted=4,Held=100; // Held: paused, reported only by Firefox.
    internal sealed record Download(string CurrentPath,string TargetPath,long Received,long Total,int State)
    {
        // Chromium's on-disk enum reserves 3 for a legacy bug.
        internal ProgressOperationState Status=>State switch{2=>ProgressOperationState.Cancelled,Interrupted=>ProgressOperationState.Failed,Held=>ProgressOperationState.Paused,_=>ProgressOperationState.Running};
    }

    internal static IEnumerable<string> ProfileHistories()
    {
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string roaming=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string[] roots=
        {
            Path.Combine(local,@"Google\Chrome\User Data"),Path.Combine(local,@"Microsoft\Edge\User Data"),
            Path.Combine(local,@"BraveSoftware\Brave-Browser\User Data"),Path.Combine(local,@"Yandex\YandexBrowser\User Data"),
            Path.Combine(roaming,@"Opera Software\Opera Stable"),Path.Combine(roaming,@"Opera Software\Opera GX Stable")
        };
        foreach(string root in roots)
        {
            yield return Path.Combine(root,"History");
            string[] profiles;
            try{profiles=Directory.GetDirectories(root);}
            catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){continue;}
            foreach(var profile in profiles)
                if(Path.GetFileName(profile)=="Default"||Path.GetFileName(profile).StartsWith("Profile ",StringComparison.Ordinal))
                    yield return Path.Combine(profile,"History");
        }
    }

    // Size and write time of History and its log, asked through an open handle: the folder entry can lag
    // behind while the browser keeps the file open.
    internal static string Mark(string history)
    {
        static string One(string path)
        {
            try
            {
                using var file=File.OpenHandle(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
                return RandomAccess.GetLength(file)+":"+File.GetLastWriteTimeUtc(file).Ticks;
            }
            catch(Exception ex)when(ex is FileNotFoundException or DirectoryNotFoundException){return "-";}
            catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){return "?"+DateTime.UtcNow.Ticks;}
        }
        return One(history)+"/"+One(history+"-wal");
    }
    // Null when the file is there but could not be read.
    internal static Dictionary<string,Download>? TryRead(string history,IReadOnlyList<string> paths)
    {
        var matches=new Dictionary<string,Download>(StringComparer.OrdinalIgnoreCase);
        if(paths.Count==0||!File.Exists(history))return matches;
        string? temp=null;
        try
        {
            temp=Directory.CreateTempSubdirectory("MayBi-download-history-").FullName;
            string snapshot=Path.Combine(temp,"History");
            Copy(history,snapshot);
            if(File.Exists(history+"-wal"))Copy(history+"-wal",snapshot+"-wal");
            if(!Query(snapshot,paths,matches))return null;
        }
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or DllNotFoundException or EntryPointNotFoundException){return null;}
        finally
        {
            if(temp!=null)try{Directory.Delete(temp,true);}
            catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){}
        }
        return matches;
    }

    private static void Copy(string source,string target)
    {
        using var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        using var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write);
        input.CopyTo(output);
    }

    private static bool Query(string snapshot,IReadOnlyList<string> paths,Dictionary<string,Download> matches)
    {
        IntPtr db=IntPtr.Zero,statement=IntPtr.Zero;
        try
        {
            // The writable snapshot lets SQLite build its own WAL index. The original files are opened read-only.
            if(sqlite3_open_v2(snapshot,out db,2,IntPtr.Zero)!=0)return false;
            string parameters=string.Join(",",paths.Select(_=>"?"));
            string sql="SELECT current_path,target_path,received_bytes,total_bytes,state FROM downloads WHERE "+
                $"current_path COLLATE NOCASE IN ({parameters}) OR (state<>1 AND target_path COLLATE NOCASE IN ({parameters})) ORDER BY rowid DESC";
            if(sqlite3_prepare_v2(db,sql,-1,out statement,IntPtr.Zero)!=0)return false;
            var byPartial=paths.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var byTarget=paths.ToDictionary(p=>Path.ChangeExtension(p,null),StringComparer.OrdinalIgnoreCase);
            for(int i=0;i<paths.Count;i++)
            {
                if(sqlite3_bind_text(statement,i+1,paths[i],-1,new IntPtr(-1))!=0||
                    sqlite3_bind_text(statement,paths.Count+i+1,Path.ChangeExtension(paths[i],null),-1,new IntPtr(-1))!=0)return false;
            }
            int step;
            while((step=sqlite3_step(statement))==100)
            {
                string current=ColumnText(statement,0),target=ColumnText(statement,1);
                var item=new Download(current,target,sqlite3_column_int64(statement,2),sqlite3_column_int64(statement,3),sqlite3_column_int(statement,4));
                if(byPartial.TryGetValue(current,out var partial)&&(!matches.TryGetValue(partial,out var old)||!byPartial.Comparer.Equals(old.CurrentPath,partial)))
                    matches[partial]=item;
                if(item.State!=1&&byTarget.TryGetValue(target,out partial))matches.TryAdd(partial,item);
            }
            // 101 = every row was read.
            return step==101;
        }
        finally
        {
            if(statement!=IntPtr.Zero)sqlite3_finalize(statement);
            if(db!=IntPtr.Zero)sqlite3_close(db);
        }
    }
    private static string ColumnText(IntPtr statement,int column)=>Marshal.PtrToStringUTF8(sqlite3_column_text(statement,column))??"";
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]
    private static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)]string path,out IntPtr db,int flags,IntPtr vfs);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]
    private static extern int sqlite3_prepare_v2(IntPtr db,[MarshalAs(UnmanagedType.LPUTF8Str)]string sql,int bytes,out IntPtr statement,IntPtr tail);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]
    private static extern int sqlite3_bind_text(IntPtr statement,int index,[MarshalAs(UnmanagedType.LPUTF8Str)]string value,int bytes,IntPtr destructor);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_step(IntPtr statement);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] private static extern IntPtr sqlite3_column_text(IntPtr statement,int column);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] private static extern long sqlite3_column_int64(IntPtr statement,int column);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_column_int(IntPtr statement,int column);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_finalize(IntPtr statement);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] private static extern int sqlite3_close(IntPtr db);
}

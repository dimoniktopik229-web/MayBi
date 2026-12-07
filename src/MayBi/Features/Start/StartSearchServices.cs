using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

public sealed class StartBrowser
{
    public string Name {get;set;}="";
    public string Path {get;set;}="";
}
internal static class StartWebSearch
{
    internal static readonly string[] Engines={"Google","Bing","DuckDuckGo","Yandex"};
    internal static string Url(string engine,string query)=>(engine switch{"Bing"=>"https://www.bing.com/search?q=","DuckDuckGo"=>"https://duckduckgo.com/?q=","Yandex"=>"https://yandex.ru/search/?text=",_=>"https://www.google.com/search?q="})+Uri.EscapeDataString(query);
    internal static ProcessStartInfo StartInfo(Settings settings,string query)
    {
        string url=Url(settings.StartSearchEngine,query);
        var browser=settings.StartBrowsers.FirstOrDefault(b=>b.Path.Equals(settings.StartSearchBrowser,StringComparison.OrdinalIgnoreCase));
        if(browser==null)return new(url){UseShellExecute=true};
        if(!System.IO.Path.IsPathFullyQualified(browser.Path) || !File.Exists(browser.Path) || !browser.Path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))throw new FileNotFoundException(Localization.Text("Select your browser again in Start settings."));
        var start=new ProcessStartInfo(browser.Path){UseShellExecute=false};start.ArgumentList.Add(url);return start;
    }
    internal static void Open(Settings settings,string query)=>Process.Start(StartInfo(settings,query));
}
internal sealed record EverythingResult(string[] Paths,string Status);
internal static class EverythingSearch
{
    private static readonly object gate=new();
    internal static ProcessStartInfo QueryInfo(string executable,string query,string output)
    {
        var start=new ProcessStartInfo(executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in new[]{"-n","8","-timeout","1000","-export-txt",output,"-utf8-bom","-search*",query})start.ArgumentList.Add(arg);
        return start;
    }
    private static string? verifiedTool;
    private static string Tool(string root)
    {
        // Extracted and hash-verified once per session; later queries only confirm the file is still there.
        if(verifiedTool is {} known&&known.StartsWith(root,StringComparison.OrdinalIgnoreCase)&&File.Exists(known))return known;
        string architecture=System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture==System.Runtime.InteropServices.Architecture.Arm64?"arm64":"x64";
        using var stream=typeof(EverythingSearch).Assembly.GetManifestResourceStream("MayBi.ES."+architecture)??throw new IOException("Everything search component missing.");
        using var data=new MemoryStream();stream.CopyTo(data);byte[] bytes=data.ToArray();string path=Path.Combine(root,"runtime","everything","es-1.1.0.38-"+architecture+".exe");
        lock(gate){Directory.CreateDirectory(Path.GetDirectoryName(path)!);if(!File.Exists(path) || !System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)).SequenceEqual(System.Security.Cryptography.SHA256.HashData(bytes)))File.WriteAllBytes(path,bytes);}
        verifiedTool=path;return path;
    }
    internal static async Task<EverythingResult> Find(string root,string query,CancellationToken token)
    {
        string temp=Path.Combine(root,"runtime","everything",Guid.NewGuid().ToString("N")+".txt");
        try
        {
            string executable=await Task.Run(()=>Tool(root),token).ConfigureAwait(false);token.ThrowIfCancellationRequested();using var process=new Process{StartInfo=QueryInfo(executable,query,temp)};
            process.Start();var stdout=process.StandardOutput.ReadToEndAsync(token);var stderr=process.StandardError.ReadToEndAsync(token);
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(3500);
            try{await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);}catch(OperationCanceledException){try{process.Kill(true);await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(1));}catch{}token.ThrowIfCancellationRequested();return new(Array.Empty<string>(),"Everything did not respond.");}
            await Task.WhenAll(stdout,stderr).ConfigureAwait(false);token.ThrowIfCancellationRequested();
            if(process.ExitCode!=0)return new(Array.Empty<string>(),process.ExitCode==8?"Start Everything to search files.":process.ExitCode==7?"Everything did not respond.":"Everything search unavailable.");
            return new(File.Exists(temp)?File.ReadAllLines(temp,Encoding.UTF8).Where(Path.IsPathFullyQualified).Take(8).ToArray():Array.Empty<string>(),"");
        }
        catch(OperationCanceledException){throw;}
        catch{return new(Array.Empty<string>(),"Everything search unavailable.");}
        finally{try{if(File.Exists(temp))File.Delete(temp);}catch{}}
    }
}

using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using Microsoft.Win32;
namespace MayBi;
// MayBi itself is self-contained (.NET is bundled). Native components and the web wallpaper host need the
// Visual C++ runtime and the WebView2 runtime, so the installer adds whichever is missing.
internal static class InstallPrerequisites
{
    private const string WebView2ClientKey=@"Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";
    private static string Architecture=>RuntimePlatform.Rid=="win-arm64"?"arm64":"x64";
    internal static bool VcRuntimeInstalled()
    {
        using var key=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\"+Architecture);
        return key?.GetValue("Installed") is int installed && installed==1 && key.GetValue("Major") is int major && major>=14;
    }
    internal static bool WebView2Installed()
    {
        foreach(var (hive,path) in new[]{(Registry.LocalMachine,@"SOFTWARE\WOW6432Node\"+WebView2ClientKey),(Registry.LocalMachine,@"SOFTWARE\"+WebView2ClientKey),(Registry.CurrentUser,@"Software\"+WebView2ClientKey)})
        {
            using var key=hive.OpenSubKey(path);
            if(key?.GetValue("pv") is string version && version.Length>0 && version!="0.0.0.0")return true;
        }
        return false;
    }
    // One limit for everything Ensure downloads and installs: during an update MayBi is closed until setup ends.
    internal static readonly TimeSpan Limit=TimeSpan.FromMinutes(10);
    // Returns a short warning when something could not be installed; the app install itself is never blocked by it.
    internal static string? Ensure()
    {
        string? warning=null;using var limit=new CancellationTokenSource(Limit);var clock=Stopwatch.StartNew();
        try{if(!VcRuntimeInstalled())Run("https://aka.ms/vs/17/release/vc_redist."+Architecture+".exe","vc_redist."+Architecture+".exe",new[]{"/install","/quiet","/norestart"},clock,limit.Token);}
        catch(Exception ex){warning="Visual C++ runtime: "+ex.Message;Log(ex);}
        try{if(!WebView2Installed())Run("https://go.microsoft.com/fwlink/p/?LinkId=2124703","MicrosoftEdgeWebview2Setup.exe",new[]{"/silent","/install"},clock,limit.Token);}
        catch(Exception ex){warning=(warning==null?"":warning+" ")+"WebView2 runtime: "+ex.Message;Log(ex);}
        return warning;
    }
    private static void Run(string url,string fileName,string[] arguments,Stopwatch clock,CancellationToken token)
    {
        string folder=Path.Combine(Path.GetTempPath(),"MayBi-prerequisites-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string file=Path.Combine(folder,fileName);
            using(var http=new HttpClient{Timeout=TimeSpan.FromMinutes(5)})
            using(var response=http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token).GetAwaiter().GetResult())
            {
                response.EnsureSuccessStatusCode();
                using var input=response.Content.ReadAsStreamAsync(token).GetAwaiter().GetResult();
                using var output=File.Create(file);
                input.CopyToAsync(output,token).GetAwaiter().GetResult();
            }
            // Only a validly signed Microsoft installer is ever started.
            UpdateSignature.VerifyIfPresent(file,true);
            using(var certificate=new X509Certificate2(X509Certificate.CreateFromSignedFile(file)))
                if(!certificate.Subject.Contains("O=Microsoft Corporation",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("The installer is not signed by Microsoft.");
            var start=new ProcessStartInfo(file){UseShellExecute=!InstallPaths.IsAdministrator,CreateNoWindow=true};
            if(!InstallPaths.IsAdministrator)start.Verb="runas";
            foreach(string argument in arguments)start.ArgumentList.Add(argument);
            using var process=Process.Start(start)??throw new IOException("Could not start the installer.");
            if(!process.WaitForExit(clock.Elapsed<Limit?Limit-clock.Elapsed:TimeSpan.Zero))throw new IOException("The installer did not finish in time.");
            // 3010 = installed, restart suggested; 1638 = a newer version is already present.
            if(process.ExitCode is not (0 or 3010 or 1638))throw new IOException("Installer exit code "+process.ExitCode+".");
        }
        finally{try{Directory.Delete(folder,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
    private static void Log(Exception ex){try{File.AppendAllText(Path.Combine(Path.GetTempPath(),"maybi-prerequisites.log"),DateTimeOffset.Now+" "+ex+Environment.NewLine);}catch(IOException){}catch(UnauthorizedAccessException){}}
}

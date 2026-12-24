using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using Microsoft.Win32;
namespace MayBi;
// MayBi itself is self-contained (.NET is bundled). Native components and the web wallpaper host need the
// Visual C++ runtime and the WebView2 runtime, the search in Start uses Everything. Setup offers whichever is missing.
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
    // Downloaded only after the person said yes in setup, each with the reason shown there. An update asks nobody, so it downloads nothing.
    internal const string VisualC="vc",WebView2="webview2",Everything="everything";
    internal static readonly string[] All=[VisualC,WebView2,Everything];
    internal const string Argument="--components";
    internal static string Name(string component)=>component switch{VisualC=>"Visual C++",WebView2=>"WebView2",_=>"Everything"};
    internal static bool Installed(string component)=>component switch{VisualC=>VcRuntimeInstalled(),WebView2=>WebView2Installed(),_=>EverythingLocator.Resolve("").Length>0};
    internal static string[] Missing()=>All.Where(component=>!Installed(component)).ToArray();
    // Only the three known names; anything else on the command line is ignored.
    internal static string[] FromArguments(string[] args)
    {
        int index=Array.IndexOf(args,Argument);if(index<0||index+1>=args.Length)return [];
        var asked=args[index+1].Split(',');return All.Where(asked.Contains).ToArray();
    }
    // Installs what was chosen and returns what did not work out; the app install itself is never blocked by it.
    internal static string[] Ensure(IReadOnlyCollection<string> chosen)
    {
        var failed=new List<string>();using var limit=new CancellationTokenSource(Limit);var clock=Stopwatch.StartNew();
        foreach(string component in All.Where(chosen.Contains))
            try
            {
                if(Installed(component))continue;
                switch(component)
                {
                    case VisualC:Run("https://aka.ms/vs/17/release/vc_redist."+Architecture+".exe","vc_redist."+Architecture+".exe",["/install","/quiet","/norestart"],"Microsoft Corporation",clock,limit.Token);break;
                    case WebView2:Run("https://go.microsoft.com/fwlink/p/?LinkId=2124703","MicrosoftEdgeWebview2Setup.exe",["/silent","/install"],"Microsoft Corporation",clock,limit.Token);break;
                    // Free (MIT) and signed by its author. Its own service reads the file list, so it runs without administrator rights.
                    case Everything:Run("https://www.voidtools.com/"+EverythingSetup,EverythingSetup,["/S","-install-options","-app-data -install-service -install-run-on-system-startup -disable-run-as-admin"],"voidtools PTY LTD",clock,limit.Token);break;
                }
                if(!Installed(component))throw new IOException("Setup ended, but the program is not there.");
            }
            catch(Exception ex){failed.Add(component);Log(Name(component)+": "+ex);}
        return failed.ToArray();
    }
    private static string EverythingSetup=>"Everything-1.4.1.1032."+(Architecture=="arm64"?"x86":"x64")+"-Setup.exe";
    // An update or an unattended setup goes on without them and says so in the log.
    internal static void LogMissing()
    {
        var missing=Missing();if(missing.Length>0)Log("Not installed and not downloaded without asking: "+string.Join(", ",missing.Select(Name)));
    }
    // Only the exact name of the company in the certificate counts, not a text that merely contains it.
    internal static bool SignedBy(X509Certificate2 certificate,string company)=>
        certificate.SubjectName.EnumerateRelativeDistinguishedNames().Any(part=>!part.HasMultipleElements&&part.GetSingleElementType().Value=="2.5.4.10"&&part.GetSingleElementValue()==company);
    private static void Run(string url,string fileName,string[] arguments,string company,Stopwatch clock,CancellationToken token)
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
            // Only an installer with a valid signature of the expected company is ever started.
            UpdateSignature.VerifyIfPresent(file,true);
            using(var certificate=new X509Certificate2(X509Certificate.CreateFromSignedFile(file)))
                if(!SignedBy(certificate,company))throw new InvalidDataException("The installer is not signed by "+company+".");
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
    private static void Log(string text){try{File.AppendAllText(Path.Combine(Path.GetTempPath(),"maybi-prerequisites.log"),DateTimeOffset.Now+" "+text+Environment.NewLine);}catch(IOException){}catch(UnauthorizedAccessException){}}
}

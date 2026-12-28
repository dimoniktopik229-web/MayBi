using System;
using System.IO;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;

namespace MayBi;

// Produces reviewable files only. This path never launches an installer or UAC.
internal static class StartupServiceSetup
{
    private const string HostResource="MayBi.StartupService";
    internal static bool Available=>typeof(StartupServiceSetup).Assembly.GetManifestResourceInfo(HostResource)!=null;
    internal static string Prepare(string? isolatedRoot=null)
    {
        string installed=InstallPaths.Registered??throw new IOException("Install MayBi before preparing its startup service.");
        string executable=Path.Combine(installed,"MayBi.exe");
        RequireLocalFile(executable);
        using var identity=WindowsIdentity.GetCurrent();
        string sid=identity.User?.Value??throw new IOException("Windows account identity is unavailable.");
        string root=isolatedRoot??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MayBi","StartupServiceSetup");
        RequireNoLinks(root);
        Directory.CreateDirectory(root);
        RequireNoLinks(root);
        string directory=Path.Combine(root,Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        RequireNoLinks(directory);
        WriteResource(HostResource,Path.Combine(directory,"MayBi.StartupService.exe"));
        WriteResource("MayBi.InstallStartupService.ps1",Path.Combine(directory,"Install-MayBiStartupService.ps1"));
        WriteResource("MayBi.UninstallStartupService.ps1",Path.Combine(directory,"Uninstall-MayBiStartupService.ps1"));
        foreach(string name in new[]{"LICENSE","DOTNET-LICENSE.txt","DOTNET-ThirdPartyNotices.txt"})
            WriteResource("MayBi."+name,Path.Combine(directory,name));
        string hash;
        using(var host=File.OpenRead(Path.Combine(directory,"MayBi.StartupService.exe")))hash=Convert.ToHexString(SHA256.HashData(host));
        string command="& "+Quote(Path.Combine(directory,"Install-MayBiStartupService.ps1"))+" -PublishedHost "+Quote(Path.Combine(directory,"MayBi.StartupService.exe"))+" -MayBiExecutable "+Quote(executable)+" -UserSid "+Quote(sid)+" -ExpectedHostSha256 "+Quote(hash);
        string instructions=Localization.Text("MayBi startup service setup")+Environment.NewLine+Environment.NewLine+
            Localization.Text("These files are prepared for review. The service has not been installed and startup settings have not changed.")+Environment.NewLine+
            Localization.Text("Review the PowerShell scripts. In PowerShell opened as administrator, first run the validation command. If it succeeds, run the installation command. Approve elevation only when you choose to install.")+Environment.NewLine+Environment.NewLine+
            command+" -ValidateOnly"+Environment.NewLine+Environment.NewLine+command+Environment.NewLine+Environment.NewLine+
            Localization.Text("After installation, return to MayBi, refresh the service status and apply your settings draft. Verify automatic launch at the next Windows sign-in.")+Environment.NewLine+
            Localization.Text("Switching to another startup method or turning startup off removes this account's consent; it leaves the service installed. To remove the service, review and run Uninstall-MayBiStartupService.ps1 as administrator.")+Environment.NewLine+Environment.NewLine+
            "SHA256 MayBi.StartupService.exe: "+hash+Environment.NewLine;
        using(var file=new FileStream(Path.Combine(directory,"README.txt"),FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var writer=new StreamWriter(file,new UTF8Encoding(true)))writer.Write(instructions);
        return directory;
    }
    internal static string Quote(string value)=>"'"+value.Replace("'","''",StringComparison.Ordinal)+"'";
    private static void WriteResource(string resource,string path)
    {
        using var input=typeof(StartupServiceSetup).Assembly.GetManifestResourceStream(resource)??throw new IOException("The bundled startup service setup is incomplete.");
        RequireNoLinks(Path.GetDirectoryName(path)!);
        using var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        input.CopyTo(output);output.Flush(true);
    }
    internal static void RequireNoLinks(string path)
    {
        for(var directory=new DirectoryInfo(path);directory!=null;directory=directory.Parent)
            if(directory.Exists&&(directory.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Startup service setup cannot use links or junctions.");
    }
    private static void RequireLocalFile(string path)
    {
        RequireNoLinks(Path.GetDirectoryName(path)!);
        var file=new FileInfo(path);
        if(!file.Exists||(file.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("The installed MayBi executable is unavailable.");
    }
}

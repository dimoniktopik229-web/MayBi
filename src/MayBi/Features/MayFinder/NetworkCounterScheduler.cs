using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Xml.Linq;

namespace MayBi;
internal sealed record NetworkCounterAutomaticState(bool Installed,bool Ready,bool NeedsConsent,bool Starting,string Status)
{
    internal bool ServiceInstalled {get;init;}
    internal bool ServiceRunning {get;init;}
    // The installed service starts a different MayBi executable at logon (an older build or another copy).
    internal bool ServiceLaunchesOtherCopy {get;init;}
}
internal sealed record NetworkCounterSetupResult(bool Success,string Status);
internal static class NetworkCounterScheduler
{
    internal static Func<object>? TestServiceFactory;
    internal static string CurrentSid(){using var user=WindowsIdentity.GetCurrent();return user.User?.Value??"";}
    internal static string Arguments=>NetworkCounterProtection.ProtectedSwitch+" $(Arg0) $(Arg1) $(Arg2)";
    internal static string Definition(string sid)
    {
        XNamespace ns="http://schemas.microsoft.com/windows/2004/02/mit/task";
        return new XDocument(new XElement(ns+"Task",new XAttribute("version","1.2"),
            new XElement(ns+"RegistrationInfo",new XElement(ns+"Description","MayBi: bounded TCP data counter collection; no application UI or login trigger.")),
            new XElement(ns+"Triggers"),new XElement(ns+"Principals",new XElement(ns+"Principal",new XAttribute("id","User"),new XElement(ns+"UserId",sid),new XElement(ns+"LogonType","InteractiveToken"),new XElement(ns+"RunLevel","HighestAvailable"))),
            new XElement(ns+"Settings",new XElement(ns+"MultipleInstancesPolicy","IgnoreNew"),new XElement(ns+"DisallowStartIfOnBatteries",false),new XElement(ns+"StopIfGoingOnBatteries",false),new XElement(ns+"AllowHardTerminate",true),new XElement(ns+"AllowStartOnDemand",true),new XElement(ns+"Enabled",true),new XElement(ns+"Hidden",true),new XElement(ns+"ExecutionTimeLimit","PT0S")),
            new XElement(ns+"Actions",new XAttribute("Context","User"),new XElement(ns+"Exec",new XElement(ns+"Command",NetworkCounterProtection.WorkerPath),new XElement(ns+"Arguments",Arguments),new XElement(ns+"WorkingDirectory",NetworkCounterProtection.DirectoryPath))))).ToString(SaveOptions.DisableFormatting);
    }
    internal static bool DefinitionValid(string xml,string sid)
    {
        try
        {
            XNamespace ns="http://schemas.microsoft.com/windows/2004/02/mit/task";var root=XDocument.Parse(xml).Root;
            var actions=root?.Element(ns+"Actions")?.Elements().ToArray();var principal=root?.Element(ns+"Principals")?.Element(ns+"Principal");
            return actions?.Length==1&&actions[0].Name==ns+"Exec"&&
                string.Equals(actions[0].Element(ns+"Command")?.Value,NetworkCounterProtection.WorkerPath,StringComparison.OrdinalIgnoreCase)&&actions[0].Element(ns+"Arguments")?.Value==Arguments&&
                string.Equals(actions[0].Element(ns+"WorkingDirectory")?.Value,NetworkCounterProtection.DirectoryPath,StringComparison.OrdinalIgnoreCase)&&
                principal?.Element(ns+"UserId")?.Value==sid&&principal.Element(ns+"LogonType")?.Value=="InteractiveToken"&&principal.Element(ns+"RunLevel")?.Value=="HighestAvailable"&&
                root?.Element(ns+"Triggers")?.Elements().Any()!=true;
        }
        catch(System.Xml.XmlException){return false;}
    }
    internal static bool SecurityValid(string sddl,string sid)
    {
        try
        {
            var descriptor=new RawSecurityDescriptor(sddl);
            if(descriptor.Owner?.Value is not "S-1-5-32-544" and not "S-1-5-18"||descriptor.DiscretionaryAcl==null)return false;
            bool userCanRun=false;
            foreach(GenericAce raw in descriptor.DiscretionaryAcl)
            {
                if(raw is not CommonAce ace||ace.AceQualifier!=AceQualifier.AccessAllowed)continue;
                string account=ace.SecurityIdentifier.Value;if(account is "S-1-5-18" or "S-1-5-32-544")continue;
                if(account!=sid||(ace.AccessMask&unchecked((int)0x500d0116))!=0)return false;
                userCanRun|=(ace.AccessMask&unchecked((int)0xa0000000))==unchecked((int)0xa0000000)||(ace.AccessMask&0x21)==0x21;
            }
            return userCanRun;
        }
        catch(ArgumentException){return false;}
    }
    internal static bool Inspect()
    {
        try
        {
            string sid=CurrentSid();if(!NetworkCounterProtection.TryRead(out var configuration)||configuration?.UserSid!=sid||
                !string.Equals(configuration.ClientPath,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase))return false;
            dynamic service=Service();dynamic? folder=null,task=null;try{folder=service.GetFolder(NetworkCounterProtection.TaskFolder);task=folder.GetTask(NetworkCounterProtection.TaskName(sid));
                return DefinitionValid((string)task.Xml,sid)&&SecurityValid((string)task.GetSecurityDescriptor(7),sid)&&(bool)task.Enabled;}
            finally{Release(task);Release(folder);Release(service);}
        }
        catch(Exception error)when(error is COMException or InvalidOperationException or UnauthorizedAccessException or IOException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException){return false;}
    }
    internal static bool Run(NetworkCounterWorkerArgs args)
    {
        if(!NetworkCounterWorker.TryParse(new[]{NetworkCounterProtection.ProtectedSwitch,args.ParentPid.ToString(CultureInfo.InvariantCulture),args.ParentCreated.ToString(CultureInfo.InvariantCulture),args.Nonce},NetworkCounterProtection.ProtectedSwitch,out _))return false;
        if(!Inspect())return false;
        dynamic service=Service();dynamic? folder=null,task=null,running=null;try{folder=service.GetFolder(NetworkCounterProtection.TaskFolder);task=folder.GetTask(NetworkCounterProtection.TaskName(CurrentSid()));
            running=task.Run(new[]{args.ParentPid.ToString(CultureInfo.InvariantCulture),args.ParentCreated.ToString(CultureInfo.InvariantCulture),args.Nonce});return true;}
        finally{Release(running);Release(task);Release(folder);Release(service);}
    }
    internal static void Register(string sid)
    {
        dynamic service=Service();dynamic? root=null,folder=null,previous=null,installed=null,registration=null;string? previousXml=null,previousSecurity=null;bool changed=false;
        try
        {
            root=service.GetFolder("\\");
            try{folder=service.GetFolder(NetworkCounterProtection.TaskFolder);if(!SecurityValid((string)folder.GetSecurityDescriptor(7),sid))throw new InvalidOperationException("Task folder permissions are not protected.");}
            catch(Exception error)when(Missing(error)){folder=root.CreateFolder("MayBi",NetworkCounterProtection.Security(sid));}
            try
            {
                previous=folder.GetTask(NetworkCounterProtection.TaskName(sid));previousXml=(string)previous.Xml;previousSecurity=(string)previous.GetSecurityDescriptor(7);
                if(!DefinitionValid(previousXml,sid)||!SecurityValid(previousSecurity,sid))throw new InvalidOperationException("Refusing to replace an unrecognized task.");
            }
            catch(Exception error)when(Missing(error)){}
            registration=folder.RegisterTask(NetworkCounterProtection.TaskName(sid),Definition(sid),0x16,sid,null,3,NetworkCounterProtection.Security(sid));changed=true;
            installed=folder.GetTask(NetworkCounterProtection.TaskName(sid));installed.SetSecurityDescriptor(NetworkCounterProtection.Security(sid),0x10);
            if(!DefinitionValid((string)installed.Xml,sid)||!SecurityValid((string)installed.GetSecurityDescriptor(7),sid))throw new InvalidOperationException("Task registration verification failed.");
        }
        catch
        {
            if(changed&&folder!=null)
            {
                try{if(previousXml==null)folder!.DeleteTask(NetworkCounterProtection.TaskName(sid),0);else{object restored=folder!.RegisterTask(NetworkCounterProtection.TaskName(sid),previousXml,0x16,sid,null,3,previousSecurity);Release(restored);}}
                catch(COMException){}
            }
            throw;
        }
        finally{Release(installed);Release(registration);Release(previous);Release(folder);Release(root);Release(service);}
    }
    internal static void Remove(string sid)
        =>StopOrRemove(sid,true);
    internal static void Stop(string sid)=>StopOrRemove(sid,false);
    private static void StopOrRemove(string sid,bool remove)
    {
        dynamic service=Service();dynamic? folder=null,task=null;try{folder=service.GetFolder(NetworkCounterProtection.TaskFolder);task=folder.GetTask(NetworkCounterProtection.TaskName(sid));
            if(!DefinitionValid((string)task.Xml,sid)||!SecurityValid((string)task.GetSecurityDescriptor(7),sid))throw new InvalidOperationException("Refusing to remove an unrecognized task.");
            try{task.Stop(0);}catch(COMException error)when(unchecked((uint)error.HResult)==0x8004130b){}if(remove)folder.DeleteTask(NetworkCounterProtection.TaskName(sid),0);}
        catch(Exception error)when(Missing(error)){}
        finally{Release(task);Release(folder);Release(service);}
    }
    // COM interop maps these HRESULTs to IO exceptions on the real scheduler.
    private static bool Missing(Exception error)=>(error is COMException or FileNotFoundException or DirectoryNotFoundException)&&
        unchecked((uint)error.HResult) is 0x80070002 or 0x80070003;
    private static void Release(object? value){if(value!=null&&Marshal.IsComObject(value)){try{Marshal.FinalReleaseComObject(value);}catch(InvalidComObjectException){}}}
    private static object Service(){if(TestServiceFactory!=null)return TestServiceFactory();var type=Type.GetTypeFromProgID("Schedule.Service")??throw new InvalidOperationException("Task Scheduler is unavailable.");dynamic service=Activator.CreateInstance(type)!;service.Connect();return service;}
}

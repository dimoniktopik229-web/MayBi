using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Threading;

namespace MayBi;
internal static class NetworkCounterAutomaticTests
{
    private const string Sid="S-1-5-21-111-222-333-1001";
    internal sealed class FakeTask
    {
        public string Xml {get;set;}="";public string Security {get;set;}="";public bool Enabled=>true;
        public bool FailSet;
        public string GetSecurityDescriptor(int flags)=>Security;
        public void SetSecurityDescriptor(string value,int flags){if(FailSet){FailSet=false;throw new COMException("Synthetic verification failure");}Security=value;}
        public void Stop(int flags){}
    }
    internal sealed class FakeFolder
    {
        internal FakeTask? Task;internal int Registrations,Deletions;internal bool FailNextSet;internal Exception? MissingTask;
        public string GetSecurityDescriptor(int flags)=>NetworkCounterProtection.Security(Sid);
        public object GetTask(string name)=>Task??throw (MissingTask??new COMException("Synthetic not found",unchecked((int)0x80070002)));
        public object CreateFolder(string name,string security)=>this;
        public object RegisterTask(string name,string xml,int flags,string user,object? password,int logon,string security)
        {Registrations++;Task=new(){Xml=xml,Security=security,FailSet=FailNextSet};FailNextSet=false;return Task;}
        public void DeleteTask(string name,int flags){Deletions++;Task=null;}
    }
    internal sealed class FakeService
    {internal readonly FakeFolder Folder=new();internal Exception? MissingFolder;public object GetFolder(string path)=>path!="\\"&&MissingFolder!=null?throw MissingFolder:Folder;}
    internal static void Run(Action<string,bool> test)
    {
        bool backgroundEnabled=true;int demands=0,launches=0;long now=0;NetworkCounterLease? backgroundLease=null;
        using(var background=new NetworkCounterBackgroundDemand(false,()=>backgroundEnabled,()=>{demands++;if(backgroundLease==null||backgroundLease.Expired(now)){launches++;backgroundLease=new(now);}else backgroundLease.Demand(now);}))
        {
            background.Refresh();
            test("Network automatic startup requests the bounded worker without an open panel",demands==1&&launches==1);
            for(now=2000;now<=40000;now+=2000)background.Refresh();
            test("Network automatic existing refresh keeps the worker lease active without launching again",demands==21&&launches==1&&backgroundLease!=null&&!backgroundLease.Expired(69999));
            backgroundEnabled=false;background.Refresh();
            test("Network automatic disabled setting stops renewals and permits the bounded idle expiry",demands==21&&backgroundLease!=null&&backgroundLease.Expired(70000));
            backgroundEnabled=true;now=72000;background.Refresh();
            test("Network automatic demand can restart an expired worker without a new consent action",launches==2&&demands==22);
            background.Dispose();background.Refresh();
            test("Network automatic disposal stops all future background demand",demands==22);
        }
        using(var background=new NetworkCounterBackgroundDemand(true,()=>true,()=>demands++))background.Refresh();
        test("Network automatic diagnostic refresh never requests even an injected worker",demands==22);
        string xml=NetworkCounterScheduler.Definition(Sid),security=NetworkCounterProtection.Security(Sid);
        test("Network automatic task action is only the fixed protected worker and typed three arguments",NetworkCounterScheduler.DefinitionValid(xml,Sid)&&!NetworkCounterScheduler.DefinitionValid(xml.Replace(NetworkCounterScheduler.Arguments,"--network-counter-setup $(Arg0) $(Arg1) $(Arg2)"),Sid)&&!NetworkCounterScheduler.DefinitionValid(xml.Replace(NetworkCounterProtection.WorkerPath,"C:\\Users\\example\\editable.exe"),Sid));
        test("Network automatic task grants the configured user read execute but no edit and requires admin owner",NetworkCounterScheduler.SecurityValid(security,Sid)&&!NetworkCounterScheduler.SecurityValid(security.Replace("GRGX","FA"),Sid)&&!NetworkCounterScheduler.SecurityValid(security.Replace("O:BA","O:"+Sid),Sid)&&!NetworkCounterScheduler.SecurityValid(security+"(A;;GW;;;WD)",Sid));
        var acl=new DirectorySecurity();acl.SetSecurityDescriptorSddlForm(security);
        var unsafeAcl=new DirectorySecurity();unsafeAcl.SetSecurityDescriptorSddlForm(security.Replace("GRGX","GA"));
        test("Network automatic worker ACL rejects user writable code and user owned directories",NetworkCounterProtection.SafeAcl(acl,true)&&!NetworkCounterProtection.SafeAcl(unsafeAcl,true));
        var config=new NetworkCounterConfiguration(1,Sid,"C:\\Users\\example\\MayBi.exe");
        test("Network automatic immutable client configuration preserves path without pinning UI file hashes",NetworkCounterProtection.Parse(NetworkCounterProtection.Serialize(config))==config&&NetworkCounterProtection.Parse("1\n"+Sid+"\nC:\\MayBi.exe\nextra") ==null);
        test("Network automatic protected and malformed setup roles cannot enter normal application startup",NetworkCounterSetup.TryHandle(new[]{NetworkCounterProtection.ProtectedSwitch,"1","1",new string('A',64)},out int protectedRole)&&protectedRole==2&&NetworkCounterSetup.TryHandle(new[]{NetworkCounterSetup.SetupSwitch+"-invalid","--self-test"},out int invalid)&&invalid==2);
        int factories=0;NetworkCounterScheduler.TestServiceFactory=()=>{factories++;throw new Exception("Native scheduler must not be opened");};
        try
        {
            using var diagnostic=new NetworkCounterAccess(true,automaticEnabled:()=>true);var state=diagnostic.AutomaticState;diagnostic.Demand();
            test("Network automatic diagnostics never inspect scheduler or launch setup even when enabled",!state.Installed&&!state.NeedsConsent&&!diagnostic.RequestSetup().GetAwaiter().GetResult().Success&&!diagnostic.RequestRemove().GetAwaiter().GetResult().Success&&factories==0);
        }
        finally{NetworkCounterScheduler.TestServiceFactory=null;}
        foreach(Exception missing in new Exception[]{new COMException("Synthetic not found",unchecked((int)0x80070002)),new FileNotFoundException("Synthetic not found"),new DirectoryNotFoundException("Synthetic not found")})
        {
            var absentFolder=new FakeService{MissingFolder=missing};NetworkCounterScheduler.TestServiceFactory=()=>absentFolder;
            try
            {
                NetworkCounterScheduler.Stop(Sid);NetworkCounterScheduler.Register(Sid);
                test("Network automatic first setup handles absent scheduler folder as "+missing.GetType().Name,absentFolder.Folder.Task!=null&&absentFolder.Folder.Registrations==1);
            }
            finally{NetworkCounterScheduler.TestServiceFactory=null;}
            var absentTask=new FakeService();absentTask.Folder.MissingTask=missing;NetworkCounterScheduler.TestServiceFactory=()=>absentTask;
            try
            {
                NetworkCounterScheduler.Stop(Sid);NetworkCounterScheduler.Register(Sid);
                test("Network automatic first setup handles absent scheduler task as "+missing.GetType().Name,absentTask.Folder.Task!=null&&absentTask.Folder.Registrations==1);
            }
            finally{NetworkCounterScheduler.TestServiceFactory=null;}
        }
        var fresh=new FakeService();fresh.Folder.FailNextSet=true;NetworkCounterScheduler.TestServiceFactory=()=>fresh;
        try{try{NetworkCounterScheduler.Register(Sid);}catch(COMException){}test("Network automatic failed post registration verification removes the newly created task",fresh.Folder.Task==null&&fresh.Folder.Deletions==1);}
        finally{NetworkCounterScheduler.TestServiceFactory=null;}
        string previous=xml.Replace("bounded TCP","previous bounded TCP");var update=new FakeService();update.Folder.Task=new(){Xml=previous,Security=security};update.Folder.FailNextSet=true;NetworkCounterScheduler.TestServiceFactory=()=>update;
        try{try{NetworkCounterScheduler.Register(Sid);}catch(COMException){}test("Network automatic failed update restores the previous task definition and security",update.Folder.Task?.Xml==previous&&update.Folder.Task.Security==security&&update.Folder.Registrations==2);}
        finally{NetworkCounterScheduler.TestServiceFactory=null;}
        long time=0;int attempts=0;NetworkCounterSetup.SharingRetry(()=>{if(attempts++<2)throw new IOException("Synthetic sharing violation",unchecked((int)0x80070020));},()=>time,delay=>time+=delay);
        test("Network automatic fixed file replacement retries bounded asynchronous task stop locks",attempts==3&&time==200);
        string nonce=Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));using var map=NetworkCounterHandshake.Create(Environment.ProcessId,nonce);
        bool empty=NetworkCounterHandshake.Read(map)==null;var identity=new NetworkCounterIdentity(4242,638000000000000000,1);NetworkCounterHandshake.Write(Environment.ProcessId,nonce,identity);
        test("Network automatic ready handshake carries actual worker identity rather than scheduler engine PID",empty&&NetworkCounterHandshake.Read(map)==identity&&!NetworkCounterWorker.VerifyIdentity(identity with{Version=0},"ignored",Sid));
    }
}

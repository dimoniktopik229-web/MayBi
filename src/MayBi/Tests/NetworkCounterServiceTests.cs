using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace MayBi;
internal static class NetworkCounterServiceTests
{
    private sealed class Fake:INetworkCounterServiceApi
    {
        internal NetworkCounterServiceDefinition? Definition;
        internal bool Running,FailStart;internal int Creates,Starts,Stops,Deletes;
        public NetworkCounterServiceDefinition? Read()=>Definition;
        public NetworkCounterServiceState State()=>new(Definition!=null,Running,Running?123u:0,Running?4u:1);
        public void Create(string command,string security){Creates++;Definition=new(0x10,2,1,command,"LocalSystem","MayBi",security);}
        public void Start(){Starts++;if(FailStart){FailStart=false;throw new Win32Exception(5);}Running=true;}
        public void Stop(){Stops++;Running=false;}
        public void Delete(){Deletes++;Definition=null;}
    }
    private sealed class Counter:INetworkCounterApi
    {
        internal bool Denied;internal int Enables;
        public IReadOnlyList<NetworkTcpConnection> Connections()=>new[]{new NetworkTcpConnection(1,5,1,1,2,2)};
        public NetworkTcpSample Read(NetworkTcpConnection connection)=>throw new InvalidOperationException();
        public NetworkTcpSample CollectionEnabled(NetworkTcpConnection connection)=>new(0,false);
        public uint Enable(NetworkTcpConnection connection){Enables++;return Denied?5u:0;}
    }
    internal static void Run(Action<string,bool> test)
    {
        test("Network service subscribes only to SCM stop and shutdown controls",NetworkCounterServiceHost.RunningControls==0x05);
        int repairs=0;bool repaired=NetworkCounterServiceClient.TryHandle(new[]{NetworkCounterServiceClient.RepairSwitch},out int repairExit,()=>new(true,true),()=>{repairs++;return System.Threading.Tasks.Task.FromResult(new NetworkCounterSetupResult(true,"synthetic"));});
        test("Network service explicit repair refreshes an existing service through the validated setup request",repaired&&repairExit==0&&repairs==1);
        int inspections=0,requests=0;
        NetworkCounterServiceState InspectClient(){inspections++;return new(false,false);}
        System.Threading.Tasks.Task<NetworkCounterSetupResult> RequestClient(){requests++;return System.Threading.Tasks.Task.FromResult(new NetworkCounterSetupResult(true,"synthetic"));}
        bool refused=true;
        foreach(var args in new[]{new[]{NetworkCounterServiceClient.Switch+"-invalid"},new[]{NetworkCounterServiceClient.Switch,"--self-test"},new[]{"--diagnostics",NetworkCounterServiceClient.Switch},new[]{NetworkCounterServiceClient.Switch,"--network-counter-setup"}})
            refused&=NetworkCounterServiceClient.TryHandle(args,out int exit,InspectClient,RequestClient)&&exit==2;
        test("Network service standalone client rejects prefixes and mixed roles before inspection or UAC",refused&&inspections==0&&requests==0);
        bool handled=NetworkCounterServiceClient.TryHandle(new[]{NetworkCounterServiceClient.Switch},out int clientExit,InspectClient,RequestClient);
        test("Network service standalone client invokes only the existing fixed setup request",handled&&clientExit==0&&inspections==1&&requests==1);
        NetworkCounterServiceClient.TryHandle(new[]{NetworkCounterServiceClient.Switch},out int noopExit,()=>new(true,true),RequestClient);
        test("Network service standalone client is a read only no-op when the verified service runs",noopExit==0&&requests==1);
        NetworkCounterServiceClient.TryHandle(new[]{NetworkCounterServiceClient.Switch},out int failedExit,InspectClient,()=>System.Threading.Tasks.Task.FromResult(new NetworkCounterSetupResult(false,"synthetic cancellation")));
        test("Network service standalone client reports denied or cancelled setup as failure",failedExit==3);
        int removals=0;System.Threading.Tasks.Task<NetworkCounterSetupResult> RemoveService(bool success){removals++;return System.Threading.Tasks.Task.FromResult(new NetworkCounterSetupResult(success,"synthetic"));}
        test("Uninstall removes the MayBi service only when it is installed and reports a refusal",
            NetworkCounterSetup.RemoveForUninstall(()=>false,()=>RemoveService(true)).GetAwaiter().GetResult()==0&&removals==0&&
            NetworkCounterSetup.RemoveForUninstall(()=>true,()=>RemoveService(true)).GetAwaiter().GetResult()==0&&removals==1&&
            NetworkCounterSetup.RemoveForUninstall(()=>true,()=>RemoveService(false)).GetAwaiter().GetResult()==1&&removals==2);
        test("Network service accepts only its exact isolated SCM role",NetworkCounterServiceHost.ArgumentsValid(new[]{"--service"})&&!NetworkCounterServiceHost.ArgumentsValid(new[]{"--service","--network-counter-setup"})&&!NetworkCounterServiceHost.ArgumentsValid(new[]{"--service-invalid"})&&NetworkCounterSetup.TryHandle(new[]{"--service"},out int rejected)&&rejected==2);
        var definition=new NetworkCounterServiceDefinition(0x10,2,1,NetworkCounterService.Command,"LocalSystem","MayBi",NetworkCounterService.Security);
        test("Network service requires automatic own process LocalSystem and the fixed protected AOT role",NetworkCounterService.DefinitionValid(definition)&&!NetworkCounterService.DefinitionValid(definition with{Command="C:\\Users\\example\\MayBi.exe --service"})&&!NetworkCounterService.DefinitionValid(definition with{Start=3})&&!NetworkCounterService.DefinitionValid(definition with{Type=0x110})&&!NetworkCounterService.DefinitionValid(definition with{Account="LocalService"}));
        test("Network service grants authenticated users query only and rejects change start or stop",NetworkCounterService.SecurityValid(NetworkCounterService.Security)&&!NetworkCounterService.SecurityValid(NetworkCounterService.Security.Replace("0x20005","GA"))&&!NetworkCounterService.SecurityValid(NetworkCounterService.Security.Replace("0x20005","0x20025"))&&!NetworkCounterService.SecurityValid(NetworkCounterService.Security.Replace("O:BA","O:AU")));
        var fresh=new Fake{FailStart=true};NetworkCounterService.TestFactory=()=>fresh;string payload="old payload and immutable configuration";bool retired=false;int fallbackStops=0;
        try
        {
            try{NetworkCounterService.Migrate(()=>fallbackStops++,()=>payload="new",()=>payload="old payload and immutable configuration",()=>retired=true);}catch(Win32Exception){}
            test("Network failed service migration restores payload configuration and preserves the working task",fresh.Definition==null&&fresh.Deletes==1&&payload=="old payload and immutable configuration"&&!retired&&fallbackStops==1);
        }
        finally{NetworkCounterService.TestFactory=null;}
        var update=new Fake{Definition=definition,Running=true,FailStart=true};NetworkCounterService.TestFactory=()=>update;payload="old";
        try
        {
            try{NetworkCounterService.Migrate(()=>{},()=>payload="new",()=>payload="old",()=>retired=true);}catch(Win32Exception){}
            test("Network failed service update restores the old bytes and restarts the unchanged service",payload=="old"&&update.Running&&update.Definition==definition&&update.Deletes==0&&update.Starts==2);
        }
        finally{NetworkCounterService.TestFactory=null;}
        var success=new Fake();NetworkCounterService.TestFactory=()=>success;bool retiredAfterRunning=false;
        try
        {
            NetworkCounterService.Migrate(()=>{},()=>{},()=>throw new InvalidOperationException(),()=>retiredAfterRunning=success.Running);
            test("Network service retires its legacy task only after verified running",success.Running&&retiredAfterRunning&&success.Creates==1);
            NetworkCounterService.Remove();test("Network service remove stops and deletes only the verified fixed service",success.Definition==null&&success.Stops==1&&success.Deletes==1);
        }
        finally{NetworkCounterService.TestFactory=null;}
        var foreign=new Fake{Definition=definition with{Command="other"}};NetworkCounterService.TestFactory=()=>foreign;
        try{try{NetworkCounterService.Remove();}catch(InvalidOperationException){}test("Network service refuses to mutate an unrelated name collision",foreign.Stops==0&&foreign.Deletes==0);}
        finally{NetworkCounterService.TestFactory=null;}
        int nativeFactories=0;NetworkCounterService.TestFactory=()=>{nativeFactories++;throw new InvalidOperationException();};
        try{using var access=new NetworkCounterAccess(true,automaticEnabled:()=>true);var state=access.AutomaticState;access.Demand();access.RequestSetup().GetAwaiter().GetResult();test("Network service diagnostics never open SCM or request setup",nativeFactories==0&&!state.ServiceInstalled&&!state.ServiceRunning);}
        finally{NetworkCounterService.TestFactory=null;}
        var serviceState=new NetworkCounterAutomaticState(true,true,false,false,"fixture"){ServiceInstalled=true,ServiceRunning=true};
        test("Network service that starts another MayBi copy offers updating instead of removal",MayFinderWidgets.NetworkServiceAction(serviceState with{ServiceLaunchesOtherCopy=true})=="Update MayBi service"&&MayFinderWidgets.NetworkServiceAction(serviceState)=="Remove MayBi service");
        test("Network service client path comparison ignores case and flags another copy",NetworkCounterAccess.LaunchesOtherCopy(@"D:\old\MayBi.exe",@"D:\new\MayBi.exe")&&!NetworkCounterAccess.LaunchesOtherCopy(@"D:\New\MayBi.exe",@"d:\new\mayBi.EXE")&&!NetworkCounterAccess.LaunchesOtherCopy(@"D:\new\MayBi.exe",null));
        foreach(bool denied in new[]{false,true})
        {
            var counter=new Counter{Denied=denied};var waits=new List<int>();bool stopped=false;
            NetworkCounterServiceHost.RunLoop(counter,milliseconds=>{waits.Add(milliseconds);if(milliseconds>0)stopped=true;return stopped;},()=>0);
            test(denied?"Network service access denial backs off without a busy loop":"Network service uses a finite pass and a stop-aware two second wait",counter.Enables==1&&waits[^1]==(denied?30000:2000));
        }
    }
}

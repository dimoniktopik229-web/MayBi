using MayBi;

if(args.Contains("--probe"))
{
    var state=WindowsStartupRegistration.ReadServiceState();
    Console.WriteLine("Observed service state: "+state);
    Console.WriteLine(StartupServiceAvailability.Message(state));
    return;
}
int failures=0;
void Test(string name,Action run){try{run();Console.WriteLine("PASS "+name);}catch(Exception ex){failures++;Console.WriteLine("FAIL "+name+": "+ex.Message);}}
void Assert(bool condition,string reason){if(!condition)throw new Exception(reason);}
Test("Unavailable service is rejected before capturing or writing registrations",()=>
{
    var registration=new Registration{RejectValidation=true};bool saved=false,failed=false;
    try{StartupTransition.Apply(registration,true,"Service",()=>saved=true);}catch(InvalidOperationException){failed=true;}
    Assert(failed,"Missing service was accepted");
    Assert(!saved&&registration.Captures==0&&registration.Changes==0&&registration.Restores==0,"Preflight changed a registration or persisted settings");
});
Test("Persistence failure rolls back the prior startup registration",()=>
{
    var registration=new Registration();bool failed=false;
    try{StartupTransition.Apply(registration,true,"Registry",()=>throw new IOException("synthetic save failure"));}catch(IOException){failed=true;}
    Assert(failed&&registration.Captures==1&&registration.Changes==1&&registration.Restores==1,"Registration did not roll back");
});
Test("Successful transition validates then changes and persists once",()=>
{
    var registration=new Registration();int saves=0;
    StartupTransition.Apply(registration,true,"unknown",()=>saves++);
    Assert(registration.Validations==1&&registration.LastMode=="StartupFolder"&&saves==1&&registration.Restores==0,"Transition order or normalization is wrong");
});
Test("Missing service keeps its actionable failure through preflight",()=>
{
    var expected=new StartupServiceUnavailableException(StartupServiceState.Missing);
    var registration=new Registration{ValidationFailure=expected};Exception? actual=null;
    try{StartupTransition.Apply(registration,true,"Service",()=>throw new Exception("Unexpected save"));}catch(Exception error){actual=error;}
    Assert(ReferenceEquals(actual,expected)&&registration.Restores==0,"The service failure was replaced by rollback or a generic exception");
    Assert(expected.Message.Contains("Prepare")&&expected.Message.Contains("draft"),"The failure has no action or draft status");
});
Test("Denied service inspection explains the required permissions",()=>
{
    var denied=Enum.Parse<StartupServiceState>("AccessDenied");
    string message=StartupServiceAvailability.Message(denied);
    Assert(message.Contains("Windows denied access")&&message.Contains("administrator")&&message.Contains("draft"),"Denied access has no actionable permission explanation");
});
Test("Rollback failures preserve both errors instead of claiming a clean restore",()=>
{
    var registration=new Registration{FailRestore=true};AggregateException? actual=null;
    try{StartupTransition.Apply(registration,true,"Registry",()=>throw new IOException("save"));}catch(AggregateException error){actual=error;}
    Assert(actual?.InnerExceptions.Count==2&&actual.InnerExceptions[0].Message=="save"&&actual.InnerExceptions[1].Message=="rollback","Lost rollback diagnostics");
});
Test("Setup preparation writes reviewable files to a synthetic folder without executing the host",()=>
{
    string fixture=Path.Combine(Path.GetTempPath(),"MayBi-startup-setup-fixture-"+Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(fixture);
    try
    {
        File.WriteAllText(Path.Combine(fixture,"MayBi.exe"),"synthetic app");InstallPaths.Registered=fixture;
        string prepared=StartupServiceSetup.Prepare(Path.Combine(fixture,"prepared"));
        string[] expected={"MayBi.StartupService.exe","Install-MayBiStartupService.ps1","Uninstall-MayBiStartupService.ps1","LICENSE","DOTNET-LICENSE.txt","DOTNET-ThirdPartyNotices.txt","README.txt"};
        Assert(expected.All(file=>File.Exists(Path.Combine(prepared,file))),"The review package is incomplete");
        Assert(File.ReadAllText(Path.Combine(prepared,"MayBi.StartupService.exe")).Contains("Synthetic startup host fixture"),"The synthetic host was replaced");
        string readme=File.ReadAllText(Path.Combine(prepared,"README.txt"));
        string hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(Path.Combine(prepared,"MayBi.StartupService.exe"))));
        Assert(readme.Contains("-ValidateOnly")&&readme.Contains("-ExpectedHostSha256 '"+hash+"'")&&readme.Contains("-MayBiExecutable "+StartupServiceSetup.Quote(Path.Combine(fixture,"MayBi.exe"))),"The instructions lost validation, payload hash or the exact app path");
        Assert(StartupServiceSetup.Quote("D:\\O'Brien\\$x`tool.exe")=="'D:\\O''Brien\\$x`tool.exe'","PowerShell literal escaping is unsafe");
    }
    finally
    {
        InstallPaths.Registered=null;
        string resolved=Path.GetFullPath(fixture),allowed=Path.GetFullPath(Path.GetTempPath());
        if(!resolved.StartsWith(Path.TrimEndingDirectorySeparator(allowed)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new Exception("Refused fixture cleanup outside Temp");
        StartupServiceSetup.RequireNoLinks(resolved);
        Directory.Delete(resolved,true);
    }
});
Environment.ExitCode=failures==0?0:1;

sealed class Registration:IStartupRegistration
{
    public bool RejectValidation,FailRestore;public Exception? ValidationFailure;public int Validations,Captures,Changes,Restores;public string? LastMode;
    public void Validate(bool enabled,string mode){Validations++;LastMode=mode;if(ValidationFailure!=null)throw ValidationFailure;if(RejectValidation)throw new InvalidOperationException("synthetic unavailable service");}
    public object Capture(){Captures++;return new object();}
    public void Change(bool enabled,string mode){Changes++;LastMode=mode;}
    public void Restore(object snapshot){Restores++;if(FailRestore)throw new IOException("rollback");}
}

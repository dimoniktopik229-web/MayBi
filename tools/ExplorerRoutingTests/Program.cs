using MayBi;
using Microsoft.Win32;
using System.Diagnostics;

var registry = new MemoryRegistry();
var routing = new ExplorerRoutingTransaction(registry);
Require(routing.TryEnable(@"D:\MayBi\MayBi.exe", out string error), "Enable failed: " + error);
Require(registry.ReadValue(@"Software\Classes\Directory\shell\open\command", "") ==
    ExplorerRoutingValue.From("\"D:\\MayBi\\MayBi.exe\" --open-folder-from-shell \"%1\"", RegistryValueKind.String),
    "A directory launch must route to the explicit folder switch.");
Console.WriteLine("PASS: directory routing (in memory only).");

// These checks exercise the real journal/rollback code over a fake HKCU storage.
Require(routing.IsEnabled(@"D:\MayBi\MayBi.exe"), "Enabled state must verify every installed route.");
Require(routing.ResolveSavedPreference(@"D:\MayBi\MayBi.exe", false),
    "An owned registration must be shown after a restart even if settings were not committed.");
Require(!routing.IsEnabled(@"D:\Other\MayBi.exe"), "A backup for another executable must not claim enabled state.");
Require(registry.ReadValue(@"Software\Classes\Drive\shell\open\command", "") ==
    ExplorerRoutingValue.From("\"D:\\MayBi\\MayBi.exe\" --open-folder-from-shell \"%1\"", RegistryValueKind.String),
    "A drive must carry its shell pathname to MayBi.");
Require(registry.ReadValue(@"Software\Classes\Folder\shell\explore\command", "DelegateExecute") ==
    ExplorerRoutingValue.From("", RegistryValueKind.String), "Delegate execution must not bypass our explicit explore command.");
Require(registry.ReadValue(@"Software\Classes\CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}\shell\opennewwindow\command", "") ==
    ExplorerRoutingValue.From("\"D:\\MayBi\\MayBi.exe\" --open-folder-from-shell", RegistryValueKind.String),
    "Win+E must launch without a shell path placeholder.");
Require(routing.TryDisable(out error), "Disable failed: " + error);
Require(!routing.ResolveSavedPreference(@"D:\MayBi\MayBi.exe", true),
    "Reinstall after command-line recovery must not present a stale opt-in.");
Require(!registry.KeyExists(@"Software\Classes"), "Originally absent association ancestors must be removed when empty.");
registry.Keys.Add(@"Software\Classes\Drive\shell\open\command", new(StringComparer.OrdinalIgnoreCase));
Require(routing.TryEnable(@"D:\MayBi\MayBi.exe", out error), error);
Require(routing.TryEnable(@"D:\New Version\MayBi.exe", out error), "Changing the executable must retain the pre-MayBi original backup: " + error);
Require(routing.IsEnabled(@"D:\New Version\MayBi.exe"), "The new executable must own every route after relocation.");
Require(routing.TryDisable(out error), error);
Require(registry.KeyExists(@"Software\Classes\Drive\shell\open\command"), "An originally existing empty key must survive restore.");

string commandPath = @"Software\Classes\Folder\shell\open\command";
registry.WriteValue(commandPath, "", ExplorerRoutingValue.From(@"%SystemRoot%\Explorer.exe", RegistryValueKind.ExpandString));
registry.WriteValue(commandPath, "DelegateExecute", ExplorerRoutingValue.From("original delegate", RegistryValueKind.String));
registry.WriteValue(commandPath, "Unrelated", ExplorerRoutingValue.From(new byte[] { 0, 1, 255 }, RegistryValueKind.Binary));
Require(routing.TryEnable(@"D:\MayBi\MayBi.exe", out error), error);
Require(routing.TryEnable(@"D:\MayBi\MayBi.exe", out error), "Repeated enable must preserve the first backup.");
Require(new ExplorerRoutingTransaction(registry).TryDisable(out error), "A new process must restore the persisted journal: " + error);
Require(registry.ReadValue(commandPath, "") == ExplorerRoutingValue.From(@"%SystemRoot%\Explorer.exe", RegistryValueKind.ExpandString),
    "Restore must retain raw unexpanded REG_EXPAND_SZ contents and original kind.");
Require(registry.ReadValue(commandPath, "DelegateExecute") == ExplorerRoutingValue.From("original delegate", RegistryValueKind.String),
    "Restore must retain the original delegate.");
Require(registry.ReadValue(commandPath, "Unrelated") == ExplorerRoutingValue.From(new byte[] { 0, 1, 255 }, RegistryValueKind.Binary),
    "Unrelated values must survive enable and restore.");

foreach (var original in new[]
{
    ExplorerRoutingValue.From(new byte[] { 0, 7, 255 }, RegistryValueKind.Binary),
    ExplorerRoutingValue.From(new byte[] { 1, 2 }, RegistryValueKind.None),
    ExplorerRoutingValue.From(-1, RegistryValueKind.DWord),
    ExplorerRoutingValue.From(long.MinValue, RegistryValueKind.QWord),
    ExplorerRoutingValue.From(new[] { "Первый", "", "Second" }, RegistryValueKind.MultiString),
    ExplorerRoutingValue.From("", RegistryValueKind.String)
})
{
    registry.WriteValue(commandPath, "", original);
    Require(routing.TryEnable(@"D:\MayBi\MayBi.exe", out error), error);
    Require(routing.TryDisable(out error), error);
    Require(registry.ReadValue(commandPath, "") == original, "Restore must retain value type/data: " + original.Kind);
    Require(original.ToObject() is not null, "Original kinds must round-trip to RegistryKey-compatible objects.");
}
Require((string)ExplorerRoutingValue.From(@"%SystemRoot%\Explorer.exe", RegistryValueKind.ExpandString).ToObject() == @"%SystemRoot%\Explorer.exe",
    "Decoding EXPAND_SZ must not expand variables.");
Require(((byte[])ExplorerRoutingValue.From(new byte[] { 0, 7, 255 }, RegistryValueKind.Binary).ToObject()).SequenceEqual(new byte[] { 0, 7, 255 }),
    "The RegistryKey write boundary must receive the exact original binary bytes.");
Require(((byte[])ExplorerRoutingValue.From(new byte[] { 1, 2 }, RegistryValueKind.None).ToObject()).SequenceEqual(new byte[] { 1, 2 }),
    "REG_NONE must retain its byte-array representation.");
Require((int)ExplorerRoutingValue.From(-1, RegistryValueKind.DWord).ToObject() == -1 &&
    (long)ExplorerRoutingValue.From(long.MinValue, RegistryValueKind.QWord).ToObject() == long.MinValue,
    "Numeric restoration must preserve the original signed bit patterns and CLR types.");
Require(((string[])ExplorerRoutingValue.From(new[] { "Первый", "", "Second" }, RegistryValueKind.MultiString).ToObject())
    .SequenceEqual(new[] { "Первый", "", "Second" }), "MULTI_SZ decoding must preserve item order, Unicode and empty elements.");

Require(routing.TryEnable(@"D:\MayBi\MayBi.exe", out error), error);
registry.WriteValue(commandPath, "", ExplorerRoutingValue.From("external manager", RegistryValueKind.String));
var beforeConflict = registry.Snapshot();
Require(!routing.TryDisable(out error) && error.Length > 0, "Concurrent external changes must refuse restore.");
Require(registry.Snapshot() == beforeConflict, "A restore conflict must not partially change other routes or delete its backup.");
Require(!routing.IsEnabled(@"D:\MayBi\MayBi.exe"), "A modified route must invalidate enabled state.");
Require(routing.ResolveSavedPreference(@"D:\MayBi\MayBi.exe", true),
    "A conflicted backup must preserve the visible opt-in so recovery remains discoverable.");
registry.WriteValue(commandPath, "", ExplorerRoutingValue.From("\"D:\\MayBi\\MayBi.exe\" --open-folder-from-shell \"%1\"", RegistryValueKind.String));
Require(routing.TryDisable(out error), "Restoring our expected value must make recovery possible: " + error);

var failureRegistry = new MemoryRegistry { FailRouteWriteAt = 4 };
var failureRouting = new ExplorerRoutingTransaction(failureRegistry);
Require(!failureRouting.TryEnable(@"D:\MayBi\MayBi.exe", out error), "A failed write must not report success.");
Require(!failureRegistry.KeyExists(@"Software\Classes"), "Failed enable must roll back successfully written values and empty keys.");
Require(failureRouting.TryEnable(@"D:\MayBi\MayBi.exe", out error), "A safe rollback must allow a fresh enable: " + error);
failureRegistry.FailRouteWriteAt = failureRegistry.RouteWrites + 3;
Require(!failureRouting.TryDisable(out error), "A failed restore must retain recovery state.");
Require(new ExplorerRoutingTransaction(failureRegistry).TryDisable(out error), "Retry must recover an interrupted restore: " + error);

var journalFailure = new MemoryRegistry { FailJournalWrite = true };
Require(!new ExplorerRoutingTransaction(journalFailure).TryEnable(@"D:\MayBi\MayBi.exe", out error), "Backup failure must refuse installation.");
Require(journalFailure.RouteWrites == 0 && !journalFailure.KeyExists(@"Software\Classes"), "No association may change before the durable backup.");

var raceRegistry = new MemoryRegistry();
var raceRouting = new ExplorerRoutingTransaction(raceRegistry);
raceRegistry.AfterRouteMutation = (path, name) =>
{
    if (raceRegistry.RouteWrites == 5)
        raceRegistry.Keys[@"Software\Classes\Folder\shell\open\command"][""] = ExplorerRoutingValue.From("external during enable", RegistryValueKind.String);
};
Require(!raceRouting.TryEnable(@"D:\MayBi\MayBi.exe", out error), "A concurrent registration change must fail final verification.");
Require(raceRegistry.ReadValue(commandPath, "") == ExplorerRoutingValue.From("external during enable", RegistryValueKind.String),
    "Failure rollback must preserve the external replacement.");
Require(raceRegistry.ReadValue(ExplorerRoutingTransaction.JournalPath, ExplorerRoutingTransaction.JournalName).Exists,
    "A conflict during failure rollback must retain the recovery backup.");
Require(!raceRegistry.ReadValue(@"Software\Classes\Drive\shell\open\command", "").Exists,
    "Failure rollback must remove safely owned commands despite a conflict elsewhere.");
Require(!raceRouting.TryDisable(out error), "A retained conflict must remain visible on retry.");

var siblingRegistry = new MemoryRegistry();
var siblingRouting = new ExplorerRoutingTransaction(siblingRegistry);
Require(siblingRouting.TryEnable(@"D:\MayBi\MayBi.exe", out error), error);
siblingRegistry.WriteValue(commandPath, "External", ExplorerRoutingValue.From("keep", RegistryValueKind.String));
Require(siblingRouting.TryDisable(out error), error);
Require(siblingRegistry.KeyExists(commandPath) && siblingRegistry.ReadValue(commandPath, "External").Exists,
    "A new unrelated value in an originally absent key must prevent key deletion.");
Require(!siblingRegistry.ReadValue(commandPath, "").Exists, "Our originally absent command must still be removed.");

var malformed = new MemoryRegistry();
malformed.WriteValue(ExplorerRoutingTransaction.JournalPath, ExplorerRoutingTransaction.JournalName,
    ExplorerRoutingValue.From("{broken", RegistryValueKind.String));
string beforeMalformed = malformed.Snapshot();
Require(!new ExplorerRoutingTransaction(malformed).TryDisable(out error) && malformed.Snapshot() == beforeMalformed,
    "A corrupt journal must be preserved and must not modify associations.");
Require(!new ExplorerRoutingTransaction(new MemoryRegistry()).TryEnable("relative.exe", out error),
    "Relative executable paths must be rejected.");
Require(!new ExplorerRoutingTransaction(new MemoryRegistry()).TryEnable("D:\\quote\"\\MayBi.exe", out error),
    "Executable quotes must be rejected instead of becoming command syntax.");

var stableRegistry = new MemoryRegistry();
var stableRouting = new ExplorerRoutingTransaction(stableRegistry);
const string launcher = @"D:\Профиль MayBi\ExplorerIntegration\MayBi.ExplorerLauncher.exe";
const string originalApp = @"D:\Первая установка\MayBi.exe";
const string relocatedApp = @"D:\Новая установка\MayBi.exe";
var stockCommand = ExplorerRoutingValue.From(@"%SystemRoot%\Explorer.exe", RegistryValueKind.ExpandString);
stableRegistry.WriteValue(commandPath, "", stockCommand);
Require(stableRouting.TryEnable(originalApp, out error), "A prior direct-to-app registration is valid: " + error);
Require(stableRouting.ResolveLauncherTarget(launcher) == null, "A v1 journal must not launch through an unregistered helper.");
Require(stableRouting.TryEnable(originalApp, out error, launcher), "A v1 route must migrate to the stable launcher: " + error);
Require(stableRouting.IsEnabled(originalApp), "A stable registration must recognize the application behind its independent launcher.");
Require(stableRouting.ResolveLauncherTarget(launcher) == originalApp, "The exact launcher path resolves the executable.");
Require(stableRouting.ResolveLauncherTarget(@"D:\Other\MayBi.ExplorerLauncher.exe") == null, "An unrelated copy must fall back to Windows.");
Require(stableRegistry.ReadValue(commandPath, "") == ExplorerRoutingValue.From(
    "\"" + launcher + "\" --open-folder-from-shell \"%1\"", RegistryValueKind.String), "Shell opens the independent launcher.");
int originalWrites = stableRegistry.RouteWrites;
Require(stableRouting.TryEnable(relocatedApp, out error, launcher), "Moving MayBi behind the same launcher must work: " + error);
Require(stableRegistry.RouteWrites == originalWrites && stableRouting.ResolveLauncherTarget(launcher) == relocatedApp,
    "Relocation must update only the launcher's application target.");
stableRegistry.FailJournalWrite = true;
Require(!stableRouting.TryEnable(originalApp, out error, launcher) && stableRouting.ResolveLauncherTarget(launcher) == relocatedApp,
    "A failed relocation journal update must preserve the working route.");
stableRegistry.FailJournalWrite = false;
Require(stableRouting.TryDisable(out error), "The independent process must restore a launcher-based journal: " + error);
Require(stableRegistry.ReadValue(commandPath, "") == stockCommand, "Restoring a launcher registration must retain the original command type and data.");
Require(!stableRouting.TryEnable(launcher, out error, launcher), "A launcher must not be configured to launch itself.");

string shellSwitch = ExplorerShellCommand.ShellSwitch;
Require(ExplorerShellCommand.TryReadShellTarget([shellSwitch], out string? shellTarget) && shellTarget == null,
    "Win+E must have no directory argument.");
Require(ExplorerShellCommand.TryReadShellTarget([shellSwitch, "D:\""], out shellTarget) && shellTarget == @"D:\",
    "The trailing separator in a Shell-provided drive root must be restored.");
Require(ExplorerShellCommand.TryReadShellTarget([shellSwitch, "\\\\host\\Общий ресурс\""], out shellTarget) &&
    shellTarget == @"\\host\Общий ресурс\", "A trailing UNC separator and Unicode must survive the Shell command line.");
Require(!ExplorerShellCommand.TryReadShellTarget([shellSwitch, "--exit"], out _),
    "A target must not be forwarded as an untrusted command option.");
Require(!ExplorerShellCommand.TryReadShellTarget([shellSwitch, @"\\.\PhysicalDrive0"], out _),
    "A Windows device namespace is outside the folder handler.");
Require(ExplorerShellCommand.TryReadShellTarget([shellSwitch, "shell:Libraries"], out shellTarget) && shellTarget == "shell:Libraries",
    "A Windows virtual folder must be available for explicit fallback.");
Require(ExplorerShellCommand.IsThisPc("::{20d04fe0-3aea-1069-a2d8-08002b30309d}") &&
    ExplorerShellCommand.IsRecycleBin("shell:RecycleBinFolder") && !ExplorerShellCommand.IsThisPc("shell:Libraries"),
    "Only recognized virtual locations are hosted by MayBi.");
var dispatches = new List<ProcessStartInfo>();
Require(ExplorerShellCommand.Dispatch(relocatedApp, shellTarget, command =>
    {
        dispatches.Add(command);
        return !command.FileName.Equals(relocatedApp, StringComparison.OrdinalIgnoreCase);
    }), "A missing MayBi executable must use the system Explorer fallback.");
Require(dispatches is [var primary, var fallback] && primary.FileName == relocatedApp &&
    primary.ArgumentList.SequenceEqual([shellSwitch, "shell:Libraries"]) &&
    Path.GetFileName(fallback.FileName) == "explorer.exe" && Path.IsPathFullyQualified(fallback.FileName) &&
    !fallback.UseShellExecute && fallback.Arguments == "\"shell:Libraries\"",
    "Fallback must run the Windows binary explicitly instead of re-invoking the registered folder verb.");
Require(ExplorerShellCommand.WindowsProcess(@"D:\Синтетика\файл,1.txt", reveal: true).Arguments == "/select,\"D:\\Синтетика\\файл,1.txt\"",
    "The explicit Windows reveal command must preserve the selected item's Unicode path and comma.");
Console.WriteLine("PASS: all synthetic routing, typed restore, conflicts, failure rollback, recovery and backup checks.");

foreach (string provider in new[] { "MayFiles", "Files" })
{
    var launches = new List<ProcessStartInfo>();
    string executable = provider == "MayFiles" ? @"D:\Apps\mayfiles.exe" : @"D:\Apps\files-stable.exe";
    const string syntheticFile = @"D:\Синтетика с пробелом\файл,1.txt";
    Require(ExplorerShellCommand.DispatchProvider(provider, executable, syntheticFile, true, command => { launches.Add(command); return true; }), "Selected provider must start.");
    Require(launches.Count == 1 && launches[0].ArgumentList.SequenceEqual(["-select", syntheticFile]) && !launches[0].UseShellExecute,
        "Selection must be passed as exact argv to each provider.");
    launches.Clear();
    Require(ExplorerShellCommand.DispatchProvider(provider, executable, @"D:\Folder", false, command => { launches.Add(command); return launches.Count > 1; }), "Failed provider must fall back.");
    Require(launches.Count == 2 && launches[0].ArgumentList.SequenceEqual(["-directory", @"D:\Folder"]) && Path.GetFileName(launches[1].FileName) == "explorer.exe", "Folder launch fallback must use the system binary.");
    launches.Clear();
    Require(ExplorerShellCommand.DispatchProvider(provider, executable, "shell:Libraries", false, command => { launches.Add(command); return true; }) &&
        launches.Count == 1 && Path.GetFileName(launches[0].FileName) == "explorer.exe", "Unsupported virtual folders must go straight to Windows.");
    Require(!ExplorerShellCommand.DispatchProvider(provider, executable, "--exit", false, _ => throw new Exception("Invalid target launched")), "Command-like targets must be rejected.");
    Require(ExplorerShellCommand.DispatchProvider(provider, null, null, false, command => Path.GetFileName(command.FileName) == "explorer.exe"), "Missing installation must preserve Win+E fallback.");
}
foreach (string target in new[]
{
    "shell:MyComputerFolder", "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}", "shell:::{20d04fe0-3aea-1069-a2d8-08002b30309d}",
    "shell:RecycleBinFolder", "::{645FF040-5081-101B-9F08-00AA002F954E}", "shell:::{645ff040-5081-101b-9f08-00aa002f954e}"
})
{
    foreach (string provider in new[] { "MayFiles", "Files", "Explorer" })
    {
        string executable = provider == "MayFiles" ? @"D:\Apps\mayfiles.exe" : @"D:\Apps\files-stable.exe";
        var launches = new List<ProcessStartInfo>();
        Require(ExplorerShellCommand.DispatchProvider(provider, executable, target, false, command => { launches.Add(command); return true; }),
            "Known virtual folder must open: " + provider + " " + target);
        Require(launches.Count == 1 && (provider == "Explorer"
            ? Path.GetFileName(launches[0].FileName) == "explorer.exe" && launches[0].Arguments == "\"" + target + "\""
            : launches[0].FileName == executable && launches[0].ArgumentList.SequenceEqual(["-directory", target])),
            "This PC and Recycle Bin must open in the selected provider with the exact target: " + provider + " " + target);
        launches.Clear();
        Require(ExplorerShellCommand.DispatchProvider(provider, null, target, false, command => { launches.Add(command); return true; }) &&
            launches.Count == 1 && Path.GetFileName(launches[0].FileName) == "explorer.exe",
            "Missing provider must use Windows for known virtual folders.");
        launches.Clear();
        Require(ExplorerShellCommand.DispatchProvider(provider, executable, target, false, command =>
            { launches.Add(command); return Path.GetFileName(command.FileName) == "explorer.exe"; }) &&
            launches.Count == (provider == "Explorer" ? 1 : 2) && launches[^1].Arguments == "\"" + target + "\"",
            "Failed provider must preserve the known virtual target in Windows fallback.");
        Require(!ExplorerShellCommand.DispatchProvider(provider, executable, target, true,
            _ => throw new Exception("Namespace reveal launched")), "Virtual folder reveal must remain unsupported.");
    }
}
foreach (string target in new[] { "shell:Libraries", "::{11111111-1111-1111-1111-111111111111}" })
    foreach (string provider in new[] { "MayFiles", "Files", "Explorer" })
    {
        var launches = new List<ProcessStartInfo>();
        Require(ExplorerShellCommand.DispatchProvider(provider, @"D:\Apps\provider.exe", target, false,
            command => { launches.Add(command); return true; }) && launches.Count == 1 &&
            Path.GetFileName(launches[0].FileName) == "explorer.exe" && launches[0].Arguments == "\"" + target + "\"",
            "Other namespaces must retain direct Windows fallback.");
    }
Require(ExplorerShellCommand.NormalizeProvider(null) == "MayFiles" && ExplorerShellCommand.NormalizeProvider("MayBi") == "MayFiles" &&
    ExplorerShellCommand.NormalizeProvider("Files") == "Files" && ExplorerShellCommand.NormalizeProvider("Explorer") == "Explorer", "Legacy and missing providers must normalize without changing supported choices.");
Console.WriteLine("PASS: MayFiles/Files exact argv, fallback, virtual folders and provider normalization.");

const string mediaExecutable = @"D:\Test папка\MayBi\MayBi.exe";
const string movedMediaExecutable = @"D:\New MayBi\MayBi\MayBi.exe";
const string mediaRegistered = @"Software\RegisteredApplications";
const string mediaName = "MayBi Media";
const string mediaCapabilities = @"Software\MayBi\Media\Capabilities";
const string mediaAssociations = mediaCapabilities + @"\FileAssociations";
const string mediaProgId = @"Software\Classes\MayBi.Media";
const string mediaCommand = mediaProgId + @"\shell\open\command";
const string mediaUserChoice = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\.jpg\UserChoice";
var mediaRegistry = new MemoryRegistry();
var media = new LocalMediaAssociation(mediaRegistry, mediaExecutable, [".jpg", ".mp4", ".wav"]);
Require(!media.IsRegistered(), "The Windows media entry must start inactive.");
media.RememberPreviousDefaults(extension => extension switch
{
    ".jpg" => "AppXPhotosExample",
    ".mp4" => @"Applications\Alternate.exe",
    _ => null
});
Require(media.PreviousDefault(".jpg") == "AppXPhotosExample" &&
    media.PreviousDefault(".mp4") == @"Applications\Alternate.exe" && media.PreviousDefault(".wav") == null,
    "The previous association must preserve packaged and classic applications by extension.");
Require(media.HasPreviousDefaultsSnapshot(), "A completed snapshot must be recorded even when a format has no handler.");
media.RememberPreviousDefaults(extension => extension == ".wav" ? "Legacy.Wave" : "Other.Media", fillMissingOnly: true);
Require(media.PreviousDefault(".jpg") == "AppXPhotosExample" && media.PreviousDefault(".wav") == "Legacy.Wave",
    "An upgraded installation must fill previously unknown defaults and preserve saved choices.");
media.Register();
Require(media.IsRegistered(), "A complete MayBi media candidate must be available in Windows.");
var openMediaCommand = TextValue("\"" + mediaExecutable + "\" --open-media \"%1\"");
Require(mediaRegistry.ReadValue(mediaCommand, "") == openMediaCommand, "The media handler must quote the installed executable and exact file argument.");
mediaRegistry.WriteValue(mediaUserChoice, "ProgId", TextValue("MayBi.Media"));
mediaRegistry.WriteValue(mediaAssociations, ".mp4", TextValue("Other.Media"));
Require(media.HasCandidate() && !media.IsRegistered(), "A candidate with a changed format mapping must be reported as incomplete.");
mediaRegistry.WriteValue(mediaAssociations, ".wav", ExplorerRoutingValue.From("MayBi.Media", RegistryValueKind.ExpandString));
mediaRegistry.WriteValue(mediaAssociations, ".other", TextValue("MayBi.Media"));
mediaRegistry.WriteValue(mediaCommand, "ExternalValue", TextValue("Keep"));
media.RememberPreviousDefaults(extension => extension switch
{
    ".jpg" => "MAYBI.MEDIA",
    ".mp4" => @"Applications\maybi.exe",
    _ => @"Unrelated\Registry\Path"
});
media.WithdrawCandidate();
Require(media.PreviousDefault(".jpg") == "AppXPhotosExample" &&
    media.PreviousDefault(".mp4") == @"Applications\Alternate.exe" && media.PreviousDefault(".wav") == "Legacy.Wave",
    "Disable must retain the prior external choices and reject MayBi aliases and registry paths.");
Require(!media.IsRegistered(), "A retained ProgID alone must not be reported as a registered candidate.");
Require(!mediaRegistry.ReadValue(mediaRegistered, mediaName).Exists, "Disable must withdraw MayBi from the Windows candidate list.");
Require(!mediaRegistry.ReadValue(mediaAssociations, ".jpg").Exists, "Disable must remove the format entries MayBi still owns.");
Require(mediaRegistry.ReadValue(mediaCommand, "") == openMediaCommand &&
    mediaRegistry.ReadValue(mediaUserChoice, "ProgId") == TextValue("MayBi.Media"),
    "Disable must keep a working ProgID for the file association Windows already selected.");
Require(mediaRegistry.ReadValue(mediaAssociations, ".mp4") == TextValue("Other.Media") &&
    mediaRegistry.ReadValue(mediaAssociations, ".wav").Kind == RegistryValueKind.ExpandString &&
    mediaRegistry.ReadValue(mediaAssociations, ".other").Exists, "Disable must preserve changed values, changed types and unknown extensions.");
var movedMedia = new LocalMediaAssociation(mediaRegistry, movedMediaExecutable, [".jpg", ".mp4", ".wav"]);
movedMedia.Repoint(mediaExecutable);
Require(mediaRegistry.ReadValue(mediaCommand, "") == TextValue("\"" + movedMediaExecutable + "\" --open-media \"%1\""),
    "Moving the installation must keep a still-used media command working after candidate withdrawal.");
mediaRegistry.WriteValue(mediaCommand, "", TextValue("External handler"));
movedMedia.Repoint(mediaExecutable);
Require(mediaRegistry.ReadValue(mediaCommand, "") == TextValue("External handler"), "Moving the installation must preserve a changed open command.");
var collisionState = mediaRegistry.Snapshot();
try { movedMedia.Register(); throw new InvalidOperationException("Register must refuse a conflicting media handler."); }
catch (IOException) { }
movedMedia.Remove();
Require(mediaRegistry.Snapshot() == collisionState, "Both register and uninstall must leave a conflicting media handler intact.");

mediaRegistry.DeleteValue(mediaCommand, "");
movedMedia.Register();
mediaRegistry.WriteValue(mediaRegistered, mediaName, TextValue(@"Software\DifferentApp\Capabilities"));
Require(!movedMedia.IsRegistered(), "Registration pointing to another application must not use the MayBi-specific Defaults page.");
mediaRegistry.WriteValue(mediaProgId + @"\shell\inspect\command", "", TextValue("External verb"));
movedMedia.Remove();
Require(movedMedia.PreviousDefault(".jpg") == null && movedMedia.PreviousDefault(".mp4") == null &&
    !movedMedia.HasPreviousDefaultsSnapshot(),
    "Uninstall must remove MayBi's previous-media snapshot.");
Require(!mediaRegistry.ReadValue(mediaCommand, "").Exists && mediaRegistry.ReadValue(mediaCommand, "ExternalValue") == TextValue("Keep"),
    "Uninstall must remove its own open command and preserve unrelated command values.");
Require(mediaRegistry.ReadValue(mediaProgId + @"\shell\inspect\command", "") == TextValue("External verb") &&
    mediaRegistry.ReadValue(mediaRegistered, mediaName) == TextValue(@"Software\DifferentApp\Capabilities") &&
    mediaRegistry.ReadValue(mediaUserChoice, "ProgId") == TextValue("MayBi.Media"),
    "Uninstall must preserve third-party data and the Windows default choice.");
Require(mediaRegistry.ReadValue(mediaAssociations, ".other") == TextValue("MayBi.Media") &&
    mediaRegistry.ReadValue(mediaAssociations, ".mp4") == TextValue("Other.Media") &&
    mediaRegistry.ReadValue(mediaAssociations, ".wav").Kind == RegistryValueKind.ExpandString,
    "Uninstall must preserve foreign file extensions, changed mappings and changed value types.");
var removedState = mediaRegistry.Snapshot();
movedMedia.Remove();
Require(mediaRegistry.Snapshot() == removedState, "Uninstall retry must leave unrelated values untouched.");
Console.WriteLine("PASS: media withdrawal, preserved Windows choice, install relocation and uninstall with exact ownership.");

static ExplorerRoutingValue TextValue(string value) => ExplorerRoutingValue.From(value, RegistryValueKind.String);

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class MemoryRegistry : IExplorerRoutingRegistry
{
    internal readonly Dictionary<string, Dictionary<string, ExplorerRoutingValue>> Keys = new(StringComparer.OrdinalIgnoreCase);
    internal int FailRouteWriteAt;
    internal int RouteWrites;
    internal bool FailJournalWrite;
    internal Action<string, string>? AfterRouteMutation;
    internal string Snapshot() => string.Join("\n", Keys.OrderBy(pair => pair.Key).SelectMany(pair =>
        new[] { pair.Key }.Concat(pair.Value.OrderBy(value => value.Key).Select(value => value.Key + "=" + value.Value))));
    public bool KeyExists(string path) => Keys.ContainsKey(path);
    public ExplorerRoutingValue ReadValue(string path, string name) =>
        Keys.TryGetValue(path, out var values) && values.TryGetValue(name, out var value) ? value : ExplorerRoutingValue.Missing;
    public void WriteValue(string path, string name, ExplorerRoutingValue value)
    {
        if (path == ExplorerRoutingTransaction.JournalPath && FailJournalWrite) throw new IOException("Synthetic journal failure.");
        if (path.StartsWith(@"Software\Classes\", StringComparison.OrdinalIgnoreCase) && ++RouteWrites == FailRouteWriteAt)
            throw new IOException("Synthetic route write failure.");
        string parent = path;
        while (parent.Length > 0)
        {
            Keys.TryAdd(parent, new(StringComparer.OrdinalIgnoreCase));
            int separator = parent.LastIndexOf('\\');
            parent = separator < 0 ? "" : parent[..separator];
        }
        Keys[path][name] = value;
        if (path.StartsWith(@"Software\Classes\", StringComparison.OrdinalIgnoreCase)) AfterRouteMutation?.Invoke(path, name);
    }
    public void DeleteValue(string path, string name)
    {
        if (path.StartsWith(@"Software\Classes\", StringComparison.OrdinalIgnoreCase) && ++RouteWrites == FailRouteWriteAt)
            throw new IOException("Synthetic route delete failure.");
        if (Keys.TryGetValue(path, out var values)) values.Remove(name);
    }
    public void DeleteKeyIfEmpty(string path)
    {
        if (Keys.TryGetValue(path, out var values) && values.Count == 0 &&
            !Keys.Keys.Any(key => key.StartsWith(path + "\\", StringComparison.OrdinalIgnoreCase))) Keys.Remove(path);
    }
    public void Flush() { }
}

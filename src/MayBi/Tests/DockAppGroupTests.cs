using System;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class DockAppGroupTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
        static Shortcut App(string name,string path)=>new(){Name=name,Target=path};
        test("MayDock app groups persist real shortcuts without moving or sharing original app lists",()=>
        {
            var first=App("Editor",@"C:\Fixture\Editor.exe");var second=App("Browser",@"C:\Fixture\Browser.exe");
            var settings=new Settings{MayDockPins=[first],MayDockLibraryApps=[second],MayDockLibraryPersonalInitialized=true};
            var draft=new MayDockAppGroup{Name="Work",Kind=MayDockAppGroupKind.LaunchSet,Items=[first,second]};
            Assert(DockAppGroupPolicy.Save(settings,draft),"Group was not saved.");
            first.Name="Original changed";draft.Items.Clear();
            var saved=settings.MayDockAppGroups.Single();
            Assert(saved.Items.Select(x=>x.Name).SequenceEqual(new[]{"Editor","Browser"}),"Group retained mutable original app references.");
            Assert(settings.MayDockPins.Single()==first&&settings.MayDockLibraryApps.Single()==second,"Creating a group moved originals.");
            string id=DockAppGroupPolicy.Identity(saved);settings.MayDockItemOrder=[id];settings.MayDockCustomNames[id]="My work";
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;restored.Normalize();
            Assert(restored.MayDockAppGroups.Single().Items.Select(a=>a.Target).SequenceEqual(new[]{@"C:\Fixture\Editor.exe",@"C:\Fixture\Browser.exe"}),"Group launch targets did not round trip.");
            Assert(restored.MayDockItemOrder.Contains(id)&&restored.MayDockCustomNames[id]=="My work","Typed group display metadata was stripped.");
            restored.MayDockLibraryCatalog.Clear();restored.MayDockLibraryApps.Clear();
            Assert(DockAppGroupPolicy.Members(restored,restored.MayDockAppGroups.Single()).Count==2,"Catalog refresh removed saved group members.");
            Assert(DockAppGroupPolicy.Remove(restored,id)&&restored.MayDockPins.Count==1,"Removing group changed original pins.");
        });
        test("MayDock app group normalization rejects fake destinations and deduplicates real members",()=>
        {
            var valid=App("Editor",@"C:\Fixture\Editor.exe");
            var group=new MayDockAppGroup{Name="Folder",Items=[valid,App("Duplicate",@"c:\fixture\editor.exe"),App("Nested","group:01234567890123456789012345678901"),App("Script","javascript:run()"),App("Network",@"\\server\share\app.exe")]};
            var settings=new Settings{MayDockAppGroups=[group,new(){Id="invalid",Name="Bad"},new(){Name="Bad kind",Kind=(MayDockAppGroupKind)99}]};settings.Normalize();
            Assert(settings.MayDockAppGroups.Count==1&&group.Items.Count==1,"Invalid or duplicate group members survived.");
            string id=DockAppGroupPolicy.Identity(group);
            Assert(DockAppGroupPolicy.IsGroupId(id)&&!DockAppGroupPolicy.IsGroupId("group:invalid")&&!DockAppGroupPolicy.IsGroupId(id+"/launch"),"Group ID is not strongly bounded.");
            Assert(!DockPinPolicy.Valid(App("Fake",id))&&MayDockLibraryPolicy.Find(settings,id)==null,"A group became a shell shortcut.");
            Assert(!DockAppGroupPolicy.Add(settings,id,valid)&&!DockAppGroupPolicy.Add(settings,id,App("Nested",id)),"Duplicate or nested member was accepted.");
        });
        test("MayDock file drop passes spaced and metacharacter paths as separate arguments without a shell",()=>
        {
            var shortcut=App("Editor",@"C:\Fixture\Editor.exe");
            string[] files=[@"C:\Documents\notes and ideas.txt",@"C:\Documents\report & draft.txt",@"C:\Documents\$(literal).txt"];
            var info=DockFileDropPolicy.CreateStartInfo(shortcut,files,path=>path,_=>true)??throw new Exception("A desktop app rejected existing local files.");
            Assert(!info.UseShellExecute&&info.Arguments==""&&info.ArgumentList.SequenceEqual(files),"File paths were converted to shell text or lost argument boundaries.");
            Assert(info.FileName==shortcut.Target&&info.WorkingDirectory==@"C:\Fixture","Target executable changed.");
            var link=App("Editor shortcut",@"C:\Fixture\Editor.lnk");
            var linked=DockFileDropPolicy.CreateStartInfo(link,files,_=>shortcut.Target,_=>true);
            Assert(linked?.FileName==shortcut.Target&&linked.ArgumentList.Count==files.Length,"Shortcut did not resolve to its executable.");
        });
        test("MayDock file drop rejects commands protocols packaged apps missing files and network destinations",()=>
        {
            string[] files=[@"C:\Fixture\file.txt"];
            foreach(string target in new[]{"https://example.test",@"C:\Windows\System32\cmd.exe",@"C:\Fixture\powershell.exe",@"C:\Fixture\script.cmd",@"\\server\share\app.exe"})
                Assert(DockFileDropPolicy.CreateStartInfo(App("Unsupported",target),files,path=>path,_=>true)==null,"Unsupported target accepted: "+target);
            var packaged=new Shortcut{Name="Packaged",Target="shell:AppsFolder\\Fixture.App!Main",AppId="Fixture.App!Main"};
            Assert(DockFileDropPolicy.CreateStartInfo(packaged,files,path=>path,_=>true)==null,"Packaged app used desktop executable fallback.");
            var desktop=App("Editor",@"C:\Fixture\Editor.exe");
            Assert(DockFileDropPolicy.CreateStartInfo(desktop,[],path=>path,_=>true)==null,"An empty drop launched an app.");
            Assert(DockFileDropPolicy.CreateStartInfo(desktop,files,path=>path,_=>false)==null,"Missing file accepted.");
            Assert(DockFileDropPolicy.CreateStartInfo(desktop,[@"\\server\share\file.txt"],path=>path,_=>true)==null,"Network file accepted.");
            Assert(DockFileDropPolicy.CreateStartInfo(desktop,[@"C:\Fixture\file.txt:stream"],path=>path,_=>true)==null,"Alternate file stream accepted.");
            Assert(DockFileDropPolicy.CreateStartInfo(App("Link",@"C:\Fixture\Editor.lnk"),files,_=>@"C:\Windows\System32\cmd.exe",_=>true)==null,"Shortcut resolved into a command interpreter.");
            Assert(DockFileDropPolicy.CreateStartInfo(desktop,Enumerable.Repeat(files[0],61),path=>path,_=>true)==null,"Unbounded file drop accepted.");
        });
    }
}

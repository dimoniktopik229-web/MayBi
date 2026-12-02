using System;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class DockLayoutTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string reason){if(!ok)throw new Exception(reason);}
        test("MayDock freely interleaves utilities, running apps and pins without changing pin membership",()=>
        {
            string[] visible=["utility:start","target:C:\\Fixture\\Pinned.exe","target:C:\\Fixture\\Running.exe","utility:recycle","utility:settings"];
            var settings=new Settings{MayDockPins=[new(){Name="Pinned",Target=@"C:\Fixture\Pinned.exe"}]};
            settings.MayDockItemOrder=DockLayoutPolicy.Move([],visible,visible[2],0);
            var next=DockLayoutPolicy.Arrange(settings.MayDockItemOrder,visible);
            Assert(next[0]==visible[2]&&settings.MayDockPins.Count==1,"Moving a running app changed its pin state or failed to cross a utility.");
            settings.MayDockItemOrder=DockLayoutPolicy.Move(settings.MayDockItemOrder,next,"utility:settings",1);
            Assert(DockLayoutPolicy.Arrange(settings.MayDockItemOrder,visible).Take(3).SequenceEqual(new[]{visible[2],"utility:settings","utility:start"}),"A utility could not move between app and utility slots.");
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;restored.Normalize();
            Assert(DockLayoutPolicy.Arrange(restored.MayDockItemOrder,visible).SequenceEqual(DockLayoutPolicy.Arrange(settings.MayDockItemOrder,visible)),"Unified order did not survive settings serialization.");
        });
        test("MayDock stopped apps and hidden utilities retain their position during other moves",()=>
        {
            string[] saved=["utility:start","target:C:\\Fixture\\Stopped.exe","utility:library","utility:recycle"];
            string[] visible=["utility:start","utility:recycle"];
            var moved=DockLayoutPolicy.Move(saved,visible,"utility:recycle",0);
            Assert(DockLayoutPolicy.Arrange(moved,visible).SequenceEqual(new[]{"utility:recycle","utility:start"}),"Visible move failed.");
            Assert(DockLayoutPolicy.Arrange(moved,saved).SequenceEqual(new[]{"utility:recycle",saved[1],"utility:library","utility:start"}),"Temporarily absent entries lost their slots.");
            Assert(DockLayoutPolicy.Arrange(moved,[]).Length==0,"Empty dock created a phantom icon.");
        });
        test("MayDock drop slots handle forward moves, edge moves and new external entries",()=>
        {
            string[] visible=["utility:start","target:C:\\Fixture\\A.exe","utility:recycle"];
            var same=DockLayoutPolicy.Move(visible,visible,visible[1],2);
            Assert(DockLayoutPolicy.Arrange(same,visible).SequenceEqual(visible),"Dropping immediately after itself shifted the icon.");
            var forward=DockLayoutPolicy.Move(visible,visible,visible[0],3);
            Assert(DockLayoutPolicy.Arrange(forward,visible).SequenceEqual(new[]{visible[1],visible[2],visible[0]}),"Forward drop did not adjust for removal.");
            const string added="target:C:\\Fixture\\New.exe";
            var external=DockLayoutPolicy.Move(visible,visible,added,1);
            Assert(DockLayoutPolicy.Arrange(external,visible.Append(added)).SequenceEqual(new[]{visible[0],added,visible[1],visible[2]}),"External pin did not land in the requested unified slot.");
            Assert(DockLayoutPolicy.Arrange(["UTILITY:START","utility:start"],visible).Length==visible.Length,"Case-insensitive duplicate identity produced duplicate tiles.");
        });
    }
}

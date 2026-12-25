using System;
using System.IO;

namespace MayBi;

internal static class LocalMediaPortableTests
{
    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    internal static void Run(Action<string, Action> test)
    {
        test("A portable copy can be a media app only from a permanent place", () =>
        {
            const string temp = @"C:\Temp\";
            bool Home(string path, bool fixedDrive = true) => LocalMediaRegistration.IsPortableHome(path, _ => fixedDrive, temp);
            Assert(Home(@"D:\Programs\MayBi\MayBi.exe"), "A portable copy on a fixed disk was refused.");
            Assert(!Home(@"D:\Programs\MayBi\MayBi.exe", false), "A removable disk was accepted.");
            Assert(!Home(@"C:\temp\MayBi\MayBi.exe") && Home(@"C:\Temporary\MayBi.exe"), "The temporary folder was not recognized.");
            Assert(!Home(@"\\server\share\MayBi.exe") && !Home(@"MayBi.exe") && !Home(@"D:\Programs\Other.exe"), "An unsuitable path was accepted.");
        });
        test("Copies of MayBi share the media registration without breaking each other", () =>
        {
            Assert(LocalMediaRegistration.TakesOver(false, true, false) && LocalMediaRegistration.TakesOver(true, false, true),
                "A missing or portable owner kept its place.");
            Assert(!LocalMediaRegistration.TakesOver(false, true, true) && !LocalMediaRegistration.TakesOver(false, false, true) &&
                !LocalMediaRegistration.TakesOver(true, true, true), "A working owner lost its place.");

            var registry = new SteamExplorerLibraryTests.MemoryRegistry();
            const string first = @"D:\Old folder\MayBi.exe", second = @"D:\New\MayBi.exe";
            var old = new LocalMediaAssociation(registry, first, [".mp3", ".mp4"]);
            var moved = new LocalMediaAssociation(registry, second, [".mp3", ".mp4"]);
            Assert(old.Owner() == null, "An empty registry has an owner.");
            old.Register();
            Assert(moved.Owner() == first && !moved.IsRegistered(), "The registered copy was not recognized.");
            bool refused = false;
            try { moved.Register(); } catch (IOException) { refused = true; }
            Assert(refused && old.IsRegistered(), "Another copy replaced the owner by itself.");
            moved.Repoint(first); moved.Register();
            Assert(moved.IsRegistered() && moved.Owner() == second, "The moved copy did not take its place back.");
            old.WithdrawCandidate();
            Assert(moved.IsRegistered(), "The old copy removed the new registration.");
            // After switching off, only the file type is left; a moved copy still finds its former place.
            moved.WithdrawCandidate();
            Assert(!moved.HasCandidate() && old.Owner() == second, "The former owner was lost.");
            old.Repoint(second); old.Register();
            Assert(old.IsRegistered(), "Registration after switching off failed.");
        });
    }
}

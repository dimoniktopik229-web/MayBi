using System;
using System.Linq;

namespace MayBi;

// List view, library shortcut, utility filtering, New labels and themes.
internal static class MayDockLibraryEverydayTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
        test("Library view and shortcut preferences recover from damaged values",()=>
        {
            var s=new Settings{MayDockLibraryView="Table",MayDockLibraryHotkeyModifiers="Win",MayDockLibraryHotkeyKey="7"};
            MayDockLibraryPreferences.Normalize(s);
            Assert(s.MayDockLibraryView=="Grid"&&s.MayDockLibraryHotkeyModifiers=="Ctrl+Alt"&&s.MayDockLibraryHotkeyKey=="L","Damaged view or shortcut values survived.");
            s.MayDockLibraryView="List";MayDockLibraryPreferences.Normalize(s);Assert(s.MayDockLibraryView=="List","A valid list view was reset.");
        });
        test("Library shortcut takes part in MayBi shortcut conflict checks",()=>
        {
            var s=new Settings();
            Assert(HotkeyPolicy.ConflictTarget(s,"Library")==null,"The default library shortcut collides with another MayBi shortcut.");
            s.MayDockLibraryHotkeyKey=s.HotkeyKey;s.MayDockLibraryHotkeyModifiers=s.HotkeyModifiers;s.HotkeyEnabled=true;
            Assert(HotkeyPolicy.ConflictTarget(s,"Library")=="Panel"&&HotkeyPolicy.ConflictTarget(s,"Panel")=="Library","A shared combination was not reported on both sides.");
            s.MayDockLibraryHotkeyEnabled=false;Assert(HotkeyPolicy.ConflictTarget(s,"Panel")==null,"A turned-off library shortcut still blocks the island.");
            s.MayDockLibraryHotkeyEnabled=true;s.MayDockLibraryHotkeyKey=s.WindowsTaskbarHotkeyKey;s.MayDockLibraryHotkeyModifiers=s.WindowsTaskbarHotkeyModifiers;s.WindowsTaskbarHideEnabled=true;
            Assert(WindowsShellHotkeyPolicy.Conflicts(s),"The taskbar shortcut ignored the library shortcut.");
        });
    }
}

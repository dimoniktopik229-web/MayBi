using System;
using System.Threading.Tasks;
namespace MayBi;
internal static class MayFinderControlTests
{
    internal static void Run(Action<string,bool> check)
    {
        var fixture=new MayFinderSystem(true);int writes=0;check("MayFinder diagnostic writes blocked",!fixture.Write(()=>writes++) && writes==0);
        check("MayFinder fixture addresses reserved",Array.TrueForAll(fixture.Networks(),n=>n.Address.StartsWith("192.0.2.",StringComparison.Ordinal)));
        check("MayFinder fixture wireless read avoids hardware",fixture.Wifi().GetAwaiter().GetResult().Length==2);
        check("MayFinder fixture bluetooth read avoids hardware",fixture.Bluetooth().GetAwaiter().GetResult().Length==2);
        using var display=new MayFinderDisplay(true);var mode=display.Modes("fixture")[0];bool restored=false;
        check("MayFinder diagnostic display mode has no rollback or write",display.Preview(mode,()=>restored=true).GetAwaiter().GetResult().Contains("отключено",StringComparison.Ordinal) && !restored);
    }
}

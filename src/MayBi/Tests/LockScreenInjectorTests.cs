using System;

namespace MayBi;
internal static class LockScreenInjectorTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool pass,string reason){if(!pass)throw new Exception(reason);}
        test("Lock screen crash guard counts late crashes, ignores processes without the host and resets on a normal exit",()=>
        {
            const uint AccessViolation=0xC0000005,FastFail=0xC0000409;
            Assert(LockScreenInjector.NextFailures(0,true,AccessViolation)==1,"first crash");
            Assert(LockScreenInjector.NextFailures(1,true,FastFail)==2,"second crash reaches the limit");
            Assert(LockScreenInjector.NextFailures(1,true,0)==0,"normal exit resets");
            Assert(LockScreenInjector.NextFailures(1,false,AccessViolation)==1,"LogonUI without the host is not counted");
            Assert(LockScreenInjector.NextFailures(1,false,0)==1,"LogonUI without the host does not reset");
            Assert(LockScreenInjector.NextFailures(-3,true,AccessViolation)==1,"a damaged counter starts again");
        });
        test("Lock screen guard counts a reset only when the host was loaded in an earlier boot",()=>
        {
            Assert(LockScreenInjector.UncleanEnd(41,42),"reset in an earlier boot counts");
            Assert(!LockScreenInjector.UncleanEnd(42,42),"service restart in the same boot does not count");
            Assert(!LockScreenInjector.UncleanEnd(null,42),"nothing pending");
            Assert(!LockScreenInjector.UncleanEnd(41,null),"unknown boot id is not counted");
        });
    }
}

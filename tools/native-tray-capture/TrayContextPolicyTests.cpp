#include "TrayContextPolicy.h"
#include <cstdio>
using namespace MayBiTrayMenuPolicy;
int main() {
    int failed=0;
    auto check=[&](bool pass,const char* name){std::printf("%s %s\n",pass?"PASS":"FAIL",name);if(!pass)failed++;};
    const RECT icon{100,100,124,124};
    check(Corresponds(icon,icon),"exact registered icon rectangle");
    check(Corresponds(icon,RECT{98,98,126,126}),"slightly different UIA hit bounds");
    check(!Corresponds(icon,RECT{124,100,148,124}),"adjacent icon rejected");
    check(!Corresponds(icon,RECT{120,100,144,124}),"overlap alone rejected");
    check(!Corresponds(icon,RECT{0,0,1920,1080}),"broad taskbar container rejected");
    check(!Corresponds(RECT{948,528,972,552},RECT{0,0,1920,1080}),"broad container rejected even when centers coincide");
    check(!Corresponds(icon,RECT{}),"unrealized overflow bounds rejected");
    check(Corresponds(RECT{-500,-400,-476,-376},RECT{-501,-401,-475,-375}),"negative monitor coordinates");
    check(CanRetry(Searching,UIA_E_ELEMENTNOTAVAILABLE,1,10,100),"fresh search after stale element");
    check(CanRetry(Searching,UIA_E_TIMEOUT,1,10,100),"fresh search after search timeout");
    check(!CanRetry(Searching,UIA_E_TIMEOUT,2,10,100),"at most two searches");
    check(!CanRetry(Searching,UIA_E_TIMEOUT,1,100,100),"shared deadline retained");
    check(!CanRetry(Menu,UIA_E_TIMEOUT,1,10,100),"menu timeout is never replayed");
    check(!CanRetry(Menu,S_OK,1,10,100),"successful menu is never replayed");
    check(!CanRetry(Searching,UIA_E_NOTSUPPORTED,1,10,100),"unsupported provider not retried");
    return failed?1:0;
}

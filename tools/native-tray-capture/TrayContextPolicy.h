// MIT, MayBi contributors. Pure policy shared by the native menu search and
// synthetic tests. It does not enumerate windows, invoke providers or send input.
#pragma once
#include <windows.h>
#include <UIAutomation.h>
namespace MayBiTrayMenuPolicy {
enum Stage { None,InvalidSelection,Initialization,Searching,NotFound,Ambiguous,Interface,Menu,Deadline,RegistrationChanged,Unavailable };
inline bool Corresponds(const RECT& icon,const RECT& control) {
    if(IsRectEmpty(&icon)||IsRectEmpty(&control))return false;
    const LONGLONG iw=static_cast<LONGLONG>(icon.right)-icon.left,ih=static_cast<LONGLONG>(icon.bottom)-icon.top;
    const LONGLONG cw=static_cast<LONGLONG>(control.right)-control.left,ch=static_cast<LONGLONG>(control.bottom)-control.top;
    if(cw>iw*2||ch>ih*2||iw>cw*2||ih>ch*2)return false;
    POINT a{icon.left+(icon.right-icon.left)/2,icon.top+(icon.bottom-icon.top)/2};
    POINT b{control.left+(control.right-control.left)/2,control.top+(control.bottom-control.top)/2};
    return PtInRect(&control,a)&&PtInRect(&icon,b);
}
inline bool CanRetry(Stage stage,HRESULT value,int attempt,ULONGLONG now,ULONGLONG end) {
    return stage==Searching&&attempt<2&&now<end&&(value==UIA_E_ELEMENTNOTAVAILABLE||value==UIA_E_TIMEOUT);
}
}

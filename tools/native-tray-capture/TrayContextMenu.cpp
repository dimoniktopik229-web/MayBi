// MIT, MayBi contributors. Documented UI Automation fallback for an existing
// notification icon; never creates or shows Windows' overflow/taskbar window.
#include <windows.h>
#include <UIAutomation.h>
#include <shellapi.h>
#include <vector>
#include <cwchar>
#include <algorithm>
#include "TrayContextPolicy.h"

namespace {
using namespace MayBiTrayMenuPolicy;
struct Root { HWND window; bool overflow; };
struct Search { DWORD pid; std::vector<Root> roots; bool overflow=false; };
bool SameProcess(HWND window,DWORD pid) { DWORD owner=0;GetWindowThreadProcessId(window,&owner);return owner==pid; }
BOOL CALLBACK Child(HWND window,LPARAM data) {
    auto& search=*reinterpret_cast<Search*>(data);wchar_t name[128]{};GetClassNameW(window,name,128);
    if(search.roots.size()<64&&SameProcess(window,search.pid)&&(!wcscmp(name,L"Windows.UI.Composition.DesktopWindowContentBridge")||!wcscmp(name,L"Windows.UI.Input.InputSite.WindowClass")))search.roots.push_back({window,search.overflow});
    return TRUE;
}
BOOL CALLBACK Top(HWND window,LPARAM data) {
    auto& search=*reinterpret_cast<Search*>(data);if(!SameProcess(window,search.pid))return TRUE;
    wchar_t name[128]{};GetClassNameW(window,name,128);
    bool overflow=!wcscmp(name,L"TopLevelWindowForOverflowXamlIsland")||!wcscmp(name,L"NotifyIconOverflowWindow");
    if(overflow||!wcscmp(name,L"Shell_TrayWnd")||!wcscmp(name,L"Shell_SecondaryTrayWnd")){
        if(search.roots.size()<64)search.roots.push_back({window,overflow});search.overflow=overflow;EnumChildWindows(window,Child,data);
    }
    return TRUE;
}
template<class T>struct Ref { T* value=nullptr;~Ref(){if(value)value->Release();}T** Out(){return &value;}T* operator->()const{return value;} };
struct Result { int stage;HRESULT result;int attempts;int matches; };
bool SameRect(const RECT& a,const RECT& b) { return EqualRect(&a,&b)!=FALSE; }
}
// Resolves only an existing element whose fresh public rectangle belongs to the
// selected live registration. No saved tooltip, guessed callback or input replay.
extern "C" __declspec(dllexport) HRESULT WINAPI MayBiShowRegisteredTrayMenu(const NOTIFYICONIDENTIFIER* identity,DWORD shellPid,DWORD milliseconds,Result* report) {
    if(!report)return E_INVALIDARG;*report={InvalidSelection,E_INVALIDARG,0,0};
    if(!identity||identity->cbSize!=sizeof(NOTIFYICONIDENTIFIER)||!shellPid||shellPid==GetCurrentProcessId()||!milliseconds)return E_INVALIDARG;
    DWORD actual=0;GetWindowThreadProcessId(GetShellWindow(),&actual);if(actual!=shellPid){report->result=E_ABORT;return E_ABORT;}
    ULONGLONG end=GetTickCount64()+std::min<DWORD>(milliseconds,1200);
    report->stage=Initialization;report->result=E_FAIL;
    HRESULT initialized=CoInitializeEx(nullptr,COINIT_MULTITHREADED);if(FAILED(initialized)&&initialized!=RPC_E_CHANGED_MODE){report->result=initialized;return initialized;}
    {
        Ref<IUIAutomation> automation;
        report->result=CoCreateInstance(__uuidof(CUIAutomation),nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(automation.Out()));
        if(SUCCEEDED(report->result)){
            Ref<IUIAutomation2> settings;if(SUCCEEDED(automation->QueryInterface(IID_PPV_ARGS(settings.Out())))){settings->put_ConnectionTimeout(350);settings->put_TransactionTimeout(500);}
            VARIANT type;VariantInit(&type);type.vt=VT_I4;type.lVal=UIA_ButtonControlTypeId;
            Ref<IUIAutomationCondition> condition;
            report->result=automation->CreatePropertyCondition(UIA_ControlTypePropertyId,type,condition.Out());
            for(int attempt=1;SUCCEEDED(report->result)&&attempt<=2;attempt++){
                report->attempts=attempt;report->matches=0;report->stage=Searching;
                if(GetTickCount64()>=end){report->stage=Deadline;report->result=UIA_E_TIMEOUT;break;}
                RECT expected{};report->result=Shell_NotifyIconGetRect(identity,&expected);
                if(FAILED(report->result)||IsRectEmpty(&expected)){report->stage=RegistrationChanged;report->result=E_ABORT;break;}
                Search search{shellPid,{}};EnumWindows(Top,reinterpret_cast<LPARAM>(&search));
                Ref<IUIAutomationElement> selected;bool ambiguous=false;HRESULT searchFailure=S_OK;
                for(const auto& root:search.roots){
                    if(GetTickCount64()>=end)break;
                    Ref<IUIAutomationElement> element;Ref<IUIAutomationElementArray> matches;
                    HRESULT current=automation->ElementFromHandle(root.window,element.Out());
                    if(SUCCEEDED(current))current=element->FindAll(TreeScope_Subtree,condition.value,matches.Out());
                    if(FAILED(current)){searchFailure=current;break;}
                    int count=0;current=matches->get_Length(&count);if(FAILED(current)){searchFailure=current;break;}
                    if(count>512){searchFailure=E_ABORT;break;}
                    for(int i=0;i<count&&GetTickCount64()<end;i++){
                        Ref<IUIAutomationElement> candidate;current=matches->GetElement(i,candidate.Out());if(FAILED(current)){searchFailure=current;break;}
                        int pid=0;BOOL enabled=FALSE;BSTR cls=nullptr,id=nullptr;RECT bounds{};
                        current=candidate->get_CurrentProcessId(&pid);
                        if(SUCCEEDED(current))current=candidate->get_CurrentIsEnabled(&enabled);
                        if(SUCCEEDED(current))current=candidate->get_CurrentClassName(&cls);
                        if(SUCCEEDED(current))current=candidate->get_CurrentAutomationId(&id);
                        if(SUCCEEDED(current))current=candidate->get_CurrentBoundingRectangle(&bounds);
                        bool icon=cls&&(!wcscmp(cls,L"SystemTray.NotifyIconView")||(root.overflow&&!wcscmp(cls,L"SystemTray.NormalButton")&&id&&!wcscmp(id,L"SystemTrayIcon")));
                        SysFreeString(cls);SysFreeString(id);
                        if(FAILED(current)){searchFailure=current;break;}
                        if(!icon||!enabled||static_cast<DWORD>(pid)!=shellPid||!Corresponds(expected,bounds))continue;
                        if(selected.value){BOOL same=FALSE;if(FAILED(automation->CompareElements(selected.value,candidate.value,&same))||!same){ambiguous=true;break;}}
                        else{selected.value=candidate.value;candidate.value=nullptr;}
                    }
                    if(ambiguous||FAILED(searchFailure))break;
                }
                report->matches=ambiguous?2:selected.value?1:0;
                if(FAILED(searchFailure)){
                    report->result=searchFailure;
                    // A fresh search may recover a stale provider. Never retry a
                    // menu invocation: a timeout there might already have acted.
                    if(CanRetry(Searching,searchFailure,attempt,GetTickCount64(),end)){report->result=S_OK;continue;}
                    break;
                }
                if(GetTickCount64()>=end){report->stage=Deadline;report->result=UIA_E_TIMEOUT;break;}
                if(ambiguous||!selected.value){report->stage=ambiguous?Ambiguous:NotFound;report->result=UIA_E_NOTSUPPORTED;break;}
                RECT confirmed{},bounds{};DWORD currentShell=0;GetWindowThreadProcessId(GetShellWindow(),&currentShell);
                if(currentShell!=shellPid||FAILED(Shell_NotifyIconGetRect(identity,&confirmed))||!SameRect(expected,confirmed)){
                    report->stage=RegistrationChanged;report->result=E_ABORT;break;
                }
                report->result=selected->get_CurrentBoundingRectangle(&bounds);
                if(FAILED(report->result)){
                    if(CanRetry(Searching,report->result,attempt,GetTickCount64(),end)){report->result=S_OK;continue;}
                    break;
                }
                if(!Corresponds(confirmed,bounds)){report->stage=RegistrationChanged;report->result=E_ABORT;break;}
                report->stage=Interface;Ref<IUIAutomationElement3> context;report->result=selected->QueryInterface(IID_PPV_ARGS(context.Out()));
                if(SUCCEEDED(report->result)){
                    if(GetTickCount64()>=end){report->stage=Deadline;report->result=UIA_E_TIMEOUT;break;}
                    report->stage=Menu;report->result=context->ShowContextMenu();
                }
                break;
            }
            VariantClear(&type);
        }
    }
    if(SUCCEEDED(initialized))CoUninitialize();return report->result;
}

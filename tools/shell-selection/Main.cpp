// MayBi shell selection helper. MIT License; see LICENSE-Files-MIT for the bridge.
#include "OpenInFolder.h"
#include <shellapi.h>
#include <vector>
#include <cwchar>

static std::wstring Quote(const std::wstring& arg)
{
    std::wstring result = L"\"";
    size_t slashes = 0;
    for (wchar_t ch : arg) {
        if (ch == L'\\') { ++slashes; continue; }
        result.append(ch == L'"' ? slashes * 2 + 1 : slashes, L'\\');
        result += ch;
        slashes = 0;
    }
    result.append(slashes * 2, L'\\');
    return result + L"\"";
}

static bool Absolute(const std::wstring& path)
{
    return (path.size() > 2 && iswalpha(path[0]) && path[1] == L':' && path[2] == L'\\') ||
        (path.size() > 2 && path[0] == L'\\' && path[1] == L'\\');
}

static bool Dispatch(const std::wstring& exe, const wchar_t* verb, const std::wstring& target)
{
    std::wstring cmd = Quote(exe) + L" " + verb + L" " + Quote(target);
    STARTUPINFOW startup{ sizeof(startup) };
    PROCESS_INFORMATION process{};
    // Explicit application path avoids PATH searches or interpreting a target as code.
    if (!CreateProcessW(exe.c_str(), cmd.data(), nullptr, nullptr, FALSE,
        CREATE_UNICODE_ENVIRONMENT, nullptr, nullptr, &startup, &process)) return false;
    CloseHandle(process.hThread);
    CloseHandle(process.hProcess);
    return true;
}

static LRESULT CALLBACK Procedure(HWND hwnd, UINT msg, WPARAM wp, LPARAM lp)
{
    auto* bridge = reinterpret_cast<OpenInFolder*>(GetWindowLongPtrW(hwnd, GWLP_USERDATA));
    if (msg == WM_NCCREATE) {
        bridge = static_cast<OpenInFolder*>(reinterpret_cast<CREATESTRUCTW*>(lp)->lpCreateParams);
        SetWindowLongPtrW(hwnd, GWLP_USERDATA, reinterpret_cast<LONG_PTR>(bridge));
        bridge->SetWindow(hwnd);
    }
    return bridge ? bridge->WindowProcedure(hwnd, msg, wp, lp) : DefWindowProcW(hwnd, msg, wp, lp);
}

int WINAPI wWinMain(HINSTANCE instance, HINSTANCE, PWSTR, int)
{
    int count = 0;
    auto** argv = CommandLineToArgvW(GetCommandLineW(), &count);
    if (!argv) return 2;
    std::wstring exe = count == 3 ? argv[1] : L"";
    std::wstring folder = count == 3 ? argv[2] : L"";
    LocalFree(argv);
    if (!Absolute(exe) || !Absolute(folder)) return 2;
    const auto slash = exe.find_last_of(L"\\/");
    if (_wcsicmp(exe.c_str() + slash + 1, L"MayBi.exe") != 0) return 2;
    DWORD attributes = GetFileAttributesW(exe.c_str());
    if (attributes == INVALID_FILE_ATTRIBUTES || (attributes & FILE_ATTRIBUTE_DIRECTORY)) return 2;
    attributes = GetFileAttributesW(folder.c_str());
    if (attributes == INVALID_FILE_ATTRIBUTES || !(attributes & FILE_ATTRIBUTE_DIRECTORY)) return 2;
    if (FAILED(CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED))) return 3;
    bool dispatched = false;
    {
        Microsoft::WRL::ComPtr<OpenInFolder> bridge;
        bridge.Attach(new OpenInFolder());
        WNDCLASSW cls{};
        cls.lpfnWndProc = Procedure;
        cls.hInstance = instance;
        cls.lpszClassName = L"MayBi.ExplorerSelection.Window";
        RegisterClassW(&cls);
        HWND window = CreateWindowExW(WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE, cls.lpszClassName,
            L"MayBi Explorer Selection", WS_POPUP, 0, 0, 0, 0, nullptr, nullptr, instance, bridge.Get());
        const bool registered = window && SUCCEEDED(bridge->Initialize(folder));
        const ULONGLONG start = GetTickCount64();
        bool initialSent = false;
        while (registered && bridge->GetResult().empty() && IsWindow(window) && GetTickCount64() - start < 10000) {
            MSG message;
            while (PeekMessageW(&message, nullptr, 0, 0, PM_REMOVE)) {
                if (message.message != WM_QUIT) {
                    TranslateMessage(&message);
                    DispatchMessageW(&message);
                }
            }
            if (!bridge->GetResult().empty() || !IsWindow(window)) break;
            if (!initialSent && GetTickCount64() - start >= 475) {
                dispatched = Dispatch(exe, L"--open-folder-from-shell", folder);
                initialSent = true;
            }
            MsgWaitForMultipleObjectsEx(0, nullptr, 25, QS_ALLINPUT, MWMO_INPUTAVAILABLE);
        }
        // COM registration itself can reenter and deliver SelectItem before the pump.
        // Consume the result here even when the window has already been closed.
        const auto selected = bridge->GetResult();
        if (!selected.empty()) dispatched = Dispatch(exe, L"--show-item", selected) || dispatched;
        if (!dispatched) dispatched = Dispatch(exe, L"--open-folder-from-shell", folder);
        bridge->RevokeShellWindow();
        if (window && IsWindow(window)) DestroyWindow(window);
        UnregisterClassW(cls.lpszClassName, instance);
    }
    CoUninitialize();
    return dispatched ? 0 : 4;
}

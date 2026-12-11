#include <windhawk_utils.h>
#include <atomic>
#include <cstdarg>
#include <cstring>
#include <memory>
#include <new>
#include <string>
#include <string_view>
#include <shlobj.h>

// The build verifies the complete, unmodified author source before including it.
#include <windows-11-settings-styler.wh.cpp>

// The author builds with clang, which honours __declspec(dllexport) on these two definitions.
// MSVC ignores it in that position (C4518), so export them for the XAML diagnostics connection.
#pragma comment(linker, "/EXPORT:DllGetClassObject,PRIVATE")
#pragma comment(linker, "/EXPORT:DllCanUnloadNow,PRIVATE")

// Privacy: the adapter contains no network code. Wh_GetUrlContent below always fails, and the
// author's once-a-day statistics request is switched off through the stored statistics marker, so
// neither a request nor a timer exists. Nothing is sent from this PC.
//
// Settings: the author's "theme" setting is read from
// HKCU\Software\MayBi\WindowsIntegration\SettingsStyler (value "Theme"). The array settings
// (controlStyles, styleConstants, themeResourceVariables) are not stored, so they read as empty
// strings, which is how the author's loops detect the end of an array.

namespace {
constexpr wchar_t kMayBiPreferencesPath[] = L"Software\\MayBi\\WindowsIntegration\\SettingsStyler";
constexpr wchar_t kMayBiAuthorDataPath[] = L"Software\\MayBi\\WindowsIntegration\\SettingsStyler\\AuthorData";
constexpr wchar_t kMayBiAppliedProperty[] = L"MayBi.SettingsStyler.Applied.v1";
constexpr wchar_t kMayBiCoreWindowClass[] = L"Windows.UI.Core.CoreWindow";

struct MayBiControlMessages {
    UINT apply = RegisterWindowMessageW(L"MayBi.SettingsStyler.Apply.v1");
    UINT reload = RegisterWindowMessageW(L"MayBi.SettingsStyler.Reload.v1");
    UINT reset = RegisterWindowMessageW(L"MayBi.SettingsStyler.Reset.v1");
};

std::atomic<bool> g_mayBiLogging{false};
bool g_mayBiActive = false;

bool MayBiReadString(PCWSTR path, PCWSTR key, PWSTR value, size_t characters) {
    if (!value || characters == 0 || characters > MAXDWORD / sizeof(wchar_t)) return false;
    DWORD bytes = static_cast<DWORD>(characters * sizeof(wchar_t));
    return RegGetValueW(HKEY_CURRENT_USER, path, key, RRF_RT_REG_SZ | RRF_ZEROONFAILURE,
                        nullptr, value, &bytes) == ERROR_SUCCESS;
}

bool MayBiReadNumber(PCWSTR path, PCWSTR key, DWORD& value) {
    DWORD bytes = sizeof(value);
    return RegGetValueW(HKEY_CURRENT_USER, path, key, RRF_RT_REG_DWORD,
                        nullptr, &value, &bytes) == ERROR_SUCCESS;
}

// The author's theme identifiers contain only letters, digits and underscores.
bool MayBiIsThemeIdentifier(PCWSTR value) {
    if (!value || !*value) return false;
    for (const wchar_t* c = value; *c; ++c) {
        const bool allowed = (*c >= L'0' && *c <= L'9') || (*c >= L'A' && *c <= L'Z') ||
                             (*c >= L'a' && *c <= L'z') || *c == L'_';
        if (!allowed) return false;
    }
    return true;
}

void MayBiRefreshLogging() {
    DWORD enabled = 0;
    g_mayBiLogging.store(MayBiReadNumber(kMayBiPreferencesPath, L"DebugLog", enabled) && enabled == 1,
                         std::memory_order_relaxed);
}

bool MayBiIsSettingsProcess() {
    DWORD session = 0;
    if (!ProcessIdToSessionId(GetCurrentProcessId(), &session) || session == 0) return false;

    wchar_t imagePath[MAX_PATH]{};
    const DWORD imageLength = GetModuleFileNameW(nullptr, imagePath, ARRAYSIZE(imagePath));
    wchar_t windowsPath[MAX_PATH]{};
    const UINT windowsLength = GetSystemWindowsDirectoryW(windowsPath, ARRAYSIZE(windowsPath));
    if (!imageLength || imageLength >= ARRAYSIZE(imagePath) ||
        !windowsLength || windowsLength >= ARRAYSIZE(windowsPath)) return false;
    const std::wstring settingsPath =
        std::wstring(windowsPath) + L"\\ImmersiveControlPanel\\SystemSettings.exe";
    return CompareStringOrdinal(imagePath, -1, settingsPath.c_str(), -1, TRUE) == CSTR_EQUAL;
}

bool MayBiIsOwnedCoreWindow(HWND window) {
    DWORD ownerProcess = 0;
    if (!window || GetWindowThreadProcessId(window, &ownerProcess) != GetCurrentThreadId() ||
        ownerProcess != GetCurrentProcessId()) return false;
    wchar_t className[64]{};
    if (!GetClassNameW(window, className, ARRAYSIZE(className)) ||
        _wcsicmp(className, kMayBiCoreWindowClass) != 0) return false;
    return MayBiIsSettingsProcess();
}

bool MayBiPinModule() {
    // The author's runtime keeps timers, a registered COM class and visual-tree callbacks in this
    // module. Windows must keep it mapped after the controller removes its thread hook.
    HMODULE pinnedModule = nullptr;
    return GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_PIN,
                              reinterpret_cast<PCWSTR>(&MayBiPinModule), &pinnedModule) != FALSE;
}

void MayBiApply(HWND window) {
    if (!MayBiPinModule()) return;
    MayBiRefreshLogging();
    if (g_mayBiActive) {
        Wh_ModSettingsChanged();
    } else {
        if (!Wh_ModInit()) return;
        g_mayBiActive = true;
        Wh_ModAfterInit();
    }
    SetPropW(window, kMayBiAppliedProperty, reinterpret_cast<HANDLE>(static_cast<INT_PTR>(1)));
}

void MayBiReload(HWND window) {
    if (!g_mayBiActive || !GetPropW(window, kMayBiAppliedProperty)) return;
    MayBiRefreshLogging();
    Wh_ModSettingsChanged();
}

void MayBiReset(HWND window) {
    if (g_mayBiActive) {
        // The author's teardown restores every property it changed on this thread.
        g_mayBiActive = false;
        Wh_ModUninit();
    }
    RemovePropW(window, kMayBiAppliedProperty);
}

bool MayBiWriteAuthorValue(PCWSTR key, DWORD type, const void* data, DWORD bytes) {
    HKEY authorData = nullptr;
    if (RegCreateKeyExW(HKEY_CURRENT_USER, kMayBiAuthorDataPath, 0, nullptr, REG_OPTION_NON_VOLATILE,
                        KEY_SET_VALUE, nullptr, &authorData, nullptr) != ERROR_SUCCESS) return false;
    const LSTATUS status = RegSetValueExW(authorData, key, 0, type, static_cast<const BYTE*>(data), bytes);
    RegCloseKey(authorData);
    return status == ERROR_SUCCESS;
}
}

void Wh_Log(PCWSTR format, ...) {
    // The author logs for every element mutation. Formatting and debugger output happen only when
    // the DebugLog DWORD under the preferences key is 1.
    if (!g_mayBiLogging.load(std::memory_order_relaxed)) return;
    wchar_t message[512]{};
    va_list args;
    va_start(args, format);
    _vsnwprintf_s(message, ARRAYSIZE(message), _TRUNCATE, format, args);
    va_end(args);

    OutputDebugStringW(L"MayBi Windows 11 Settings Styler: ");
    OutputDebugStringW(message);
    OutputDebugStringW(L"\n");
}

PCWSTR Wh_GetStringSetting(PCWSTR format, ...) {
    wchar_t key[128]{};
    va_list args;
    va_start(args, format);
    _vsnwprintf_s(key, ARRAYSIZE(key), _TRUNCATE, format, args);
    va_end(args);

    // A missing string setting is an empty string, never null.
    constexpr size_t characters = 64;
    auto value = std::make_unique<wchar_t[]>(characters);
    if (std::wstring_view(key) == L"theme") {
        if (!MayBiReadString(kMayBiPreferencesPath, L"Theme", value.get(), characters) ||
            !MayBiIsThemeIdentifier(value.get())) value[0] = L'\0';
    }
    return value.release();
}

void Wh_FreeStringSetting(PCWSTR string) {
    delete[] const_cast<wchar_t*>(string);
}

size_t Wh_GetBinaryValue(PCWSTR valueName, void* buffer, size_t bufferSize) {
    if (!valueName || !buffer || bufferSize == 0 || bufferSize > MAXDWORD) return 0;
    if (wcscmp(valueName, L"statsTimerLastTime") == 0) {
        // All bits set is the author's documented marker for "never send statistics".
        memset(buffer, 0xFF, bufferSize);
        return bufferSize;
    }
    DWORD bytes = static_cast<DWORD>(bufferSize);
    return RegGetValueW(HKEY_CURRENT_USER, kMayBiAuthorDataPath, valueName, RRF_RT_REG_BINARY,
                        nullptr, buffer, &bytes) == ERROR_SUCCESS ? bytes : 0;
}

BOOL Wh_SetBinaryValue(PCWSTR valueName, const void* buffer, size_t bufferSize) {
    if (!valueName || !buffer || bufferSize > MAXDWORD) return FALSE;
    return MayBiWriteAuthorValue(valueName, REG_BINARY, buffer, static_cast<DWORD>(bufferSize));
}

size_t Wh_GetModStoragePath(PWSTR pathBuffer, size_t bufferChars) {
    if (!pathBuffer) return 0;
    PWSTR knownFolder = nullptr;
    if (FAILED(SHGetKnownFolderPath(FOLDERID_LocalAppData, KF_FLAG_DEFAULT, nullptr, &knownFolder))) return 0;
    std::unique_ptr<wchar_t, decltype(&CoTaskMemFree)> folder(knownFolder, CoTaskMemFree);
    const std::wstring mayBi = std::wstring(folder.get()) + L"\\MayBi";
    const std::wstring authorFolder = mayBi + L"\\SettingsStyler";
    if (bufferChars <= authorFolder.size()) return 0;
    if (!CreateDirectoryW(mayBi.c_str(), nullptr) && GetLastError() != ERROR_ALREADY_EXISTS) return 0;
    if (!CreateDirectoryW(authorFolder.c_str(), nullptr) && GetLastError() != ERROR_ALREADY_EXISTS) return 0;
    wcscpy_s(pathBuffer, bufferChars, authorFolder.c_str());
    return authorFolder.size();
}

const WH_URL_CONTENT* Wh_GetUrlContent(PCWSTR, const WH_GET_URL_CONTENT_OPTIONS*) {
    // Intentionally offline. The author's code treats a null result as a failed download.
    return nullptr;
}

void Wh_FreeUrlContent(const WH_URL_CONTENT*) {
}

extern "C" __declspec(dllexport)
LRESULT CALLBACK MayBiSettingsStylerHook(int code, WPARAM wParam, LPARAM lParam) noexcept {
    if (code == HC_ACTION && lParam) {
        const auto& request = *reinterpret_cast<const CWPSTRUCT*>(lParam);
        static const MayBiControlMessages messages;
        if (request.message && (request.message == messages.apply || request.message == messages.reload ||
                                request.message == messages.reset) && !request.wParam && !request.lParam) {
            try {
                if (MayBiIsOwnedCoreWindow(request.hwnd)) {
                    if (request.message == messages.apply) MayBiApply(request.hwnd);
                    else if (request.message == messages.reload) MayBiReload(request.hwnd);
                    else MayBiReset(request.hwnd);
                }
            } catch (...) {
                Wh_Log(L"Author Settings callback failed (message %u)", request.message);
            }
        }
    }
    return CallNextHookEx(nullptr, code, wParam, lParam);
}

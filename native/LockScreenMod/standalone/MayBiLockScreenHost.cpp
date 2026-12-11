// MayBi lock screen host: runs MayBi's lock screen mod without Windhawk.
//
// The MayBi service (LocalSystem) loads this DLL into LogonUI.exe. Here the few
// Windhawk API functions the mod uses are provided by MayBi itself:
//   settings  HKLM\SOFTWARE\MayBi\LockScreen\Settings (defaults below when absent)
//   values    HKLM\SOFTWARE\MayBi\LockScreen\State
//   storage   <folder of this DLL>\LockScreenData (protected Program Files folder)
// Only LogonUI.exe is handled; in any other process the DLL does nothing.
//
// This file and the mod it includes are GPL-3.0 (see ../LICENSE).

#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <cstdarg>
#include <cstdio>
#include <cwchar>

#define WH_MOD_ID L"maybi-lock-screen-live-wallpaper"
#define MAYBI_STANDALONE 1
typedef BOOL WINBOOL;

namespace maybi_host {
static HMODULE g_module = nullptr;
static const wchar_t kSettingsKey[] = L"SOFTWARE\\MayBi\\LockScreen\\Settings";
static const wchar_t kStateKey[] = L"SOFTWARE\\MayBi\\LockScreen\\State";

struct Default { const wchar_t* name; const wchar_t* text; int number; };
// Mirrors the ==WindhawkModSettings== block of the mod (MayBi defaults).
static const Default kDefaults[] = {
    {L"general.source", L"maybi", 0},
    {L"general.videoPath", L"", 0},
    {L"general.folderOrder", L"random", 0},
    {L"general.fitMode", L"auto", 0},
    {L"general.audioVolume", nullptr, 0},
    {L"general.speed", nullptr, 100},
    {L"colorAdjustments.hue", nullptr, 0},
    {L"colorAdjustments.saturation", nullptr, 100},
    {L"colorAdjustments.brightness", nullptr, 0},
    {L"colorAdjustments.contrast", nullptr, 100},
    {L"colorAdjustments.gamma", nullptr, 100},
    {L"colorAdjustments.dim", nullptr, 0},
    {L"performance.width", nullptr, 1920},
    {L"performance.hwDecode", nullptr, 1},
    {L"power.paused", nullptr, 0},
    {L"power.idlePauseSeconds", nullptr, 300},
    {L"power.lowBatteryPercent", nullptr, 0},
    {L"power.lowBatteryLevel", L"balanced", 0},
    {L"power.lowBatteryOnAC", nullptr, 0},
    {L"screens.playOnPasswordScreen", nullptr, 1},
    {L"screens.showOnShutdown", nullptr, 0},
    {L"screens.bootMode", L"play", 0},
    {L"screens.bootStillSeconds", nullptr, 180},
    {L"preview.enabled", nullptr, 0},
    {L"preview.hotkey", L"", 0},
    {L"preview.trayIcon", nullptr, 0},
    {L"preview.alwaysOnTop", nullptr, 1},
    {L"preview.showOverlay", nullptr, 0},
    {L"debugLog", nullptr, 0},
};

static const Default* FindDefault(PCWSTR name) {
    for (const auto& d : kDefaults)
        if (_wcsicmp(d.name, name) == 0) return &d;
    return nullptr;
}

static bool ReadDword(const wchar_t* key, PCWSTR name, DWORD& out) {
    DWORD size = sizeof(out), type = 0;
    return RegGetValueW(HKEY_LOCAL_MACHINE, key, name, RRF_RT_REG_DWORD, &type, &out, &size) == ERROR_SUCCESS;
}
}  // namespace maybi_host

static void Wh_Log(PCWSTR format, ...) {
    wchar_t text[1024];
    va_list args;
    va_start(args, format);
    _vsnwprintf_s(text, ARRAYSIZE(text), _TRUNCATE, format, args);
    va_end(args);
    OutputDebugStringW(L"[MayBi lock screen] ");
    OutputDebugStringW(text);
    OutputDebugStringW(L"\n");
}

static int Wh_GetIntSetting(PCWSTR name, ...) {
    DWORD value = 0;
    if (maybi_host::ReadDword(maybi_host::kSettingsKey, name, value)) return (int)value;
    const auto* d = maybi_host::FindDefault(name);
    return d && !d->text ? d->number : 0;
}

static PCWSTR Wh_GetStringSetting(PCWSTR name, ...) {
    wchar_t buffer[2048];
    DWORD size = sizeof(buffer), type = 0;
    const wchar_t* text = nullptr;
    if (RegGetValueW(HKEY_LOCAL_MACHINE, maybi_host::kSettingsKey, name, RRF_RT_REG_SZ, &type, buffer, &size) == ERROR_SUCCESS) {
        text = buffer;
    } else {
        const auto* d = maybi_host::FindDefault(name);
        text = d && d->text ? d->text : L"";
    }
    size_t n = wcslen(text) + 1;
    wchar_t* copy = (wchar_t*)HeapAlloc(GetProcessHeap(), 0, n * sizeof(wchar_t));
    if (!copy) return nullptr;   // the mod treats a null setting as empty
    memcpy(copy, text, n * sizeof(wchar_t));
    return copy;
}

static void Wh_FreeStringSetting(PCWSTR text) {
    if (text) HeapFree(GetProcessHeap(), 0, (void*)text);
}

static int Wh_GetIntValue(PCWSTR name, int defaultValue) {
    DWORD value = 0;
    return maybi_host::ReadDword(maybi_host::kStateKey, name, value) ? (int)value : defaultValue;
}

static BOOL Wh_SetIntValue(PCWSTR name, int value) {
    HKEY key = nullptr;
    if (RegCreateKeyExW(HKEY_LOCAL_MACHINE, maybi_host::kStateKey, 0, nullptr, 0, KEY_SET_VALUE, nullptr, &key, nullptr) != ERROR_SUCCESS)
        return FALSE;
    DWORD v = (DWORD)value;
    LSTATUS s = RegSetValueExW(key, name, 0, REG_DWORD, (const BYTE*)&v, sizeof(v));
    RegCloseKey(key);
    return s == ERROR_SUCCESS;
}

// <folder of this DLL>\LockScreenData. The MayBi service creates it inside its
// protected Program Files folder; nothing is created here.
static size_t Wh_GetModStoragePath(PWSTR buffer, size_t chars) {
    wchar_t path[MAX_PATH];
    DWORD n = GetModuleFileNameW(maybi_host::g_module, path, MAX_PATH);
    if (n == 0 || n >= MAX_PATH) return 0;
    wchar_t* slash = wcsrchr(path, L'\\');
    if (!slash) return 0;
    *slash = 0;
    if (wcscat_s(path, L"\\LockScreenData") != 0) return 0;
    DWORD attributes = GetFileAttributesW(path);
    if (attributes == INVALID_FILE_ATTRIBUTES || !(attributes & FILE_ATTRIBUTE_DIRECTORY) ||
        (attributes & FILE_ATTRIBUTE_REPARSE_POINT))
        return 0;
    size_t len = wcslen(path);
    if (len + 1 > chars) return 0;
    memcpy(buffer, path, (len + 1) * sizeof(wchar_t));
    return len;
}

// The tool-mod (preview window) part of the mod is Windhawk only.
static BOOL Wh_SetFunctionHook(void*, void*, void**) { return FALSE; }

#include "../maybi-lock-screen-live-wallpaper.wh.cpp"

namespace maybi_host {
static DWORD WINAPI InitThread(LPVOID) {
    wchar_t exe[MAX_PATH] = L"";
    GetModuleFileNameW(nullptr, exe, MAX_PATH);
    const wchar_t* base = wcsrchr(exe, L'\\');
    base = base ? base + 1 : exe;
    if (_wcsicmp(base, L"LogonUI.exe") != 0) return 0;
    DWORD disabled = 0;
    if (ReadDword(L"SOFTWARE\\MayBi\\LockScreen", L"Disabled", disabled) && disabled) return 0;
    if (Wh_ModInit()) Wh_ModAfterInit();
    return 0;
}
}  // namespace maybi_host

BOOL WINAPI DllMain(HINSTANCE instance, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) {
        maybi_host::g_module = instance;
        DisableThreadLibraryCalls(instance);
        // Never initialize under the loader lock. The module stays loaded for
        // the life of LogonUI (it is never unloaded), so no uninit path is needed.
        HANDLE thread = CreateThread(nullptr, 0, maybi_host::InitThread, nullptr, 0, nullptr);
        if (thread) CloseHandle(thread);
    }
    return TRUE;
}

// Called by the service after loading, so it can tell the host is ours.
extern "C" __declspec(dllexport) DWORD WINAPI MayBiLockScreenVersion(LPVOID) { return 1; }

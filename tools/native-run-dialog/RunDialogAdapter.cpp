#include <windhawk_utils.h>
#include <cstdarg>
#include <string_view>

// The build verifies the complete, unmodified author source before including it.
#include <modern-run-dialog-ui.wh.cpp>

namespace {
constexpr wchar_t preferencesPath[] = L"Software\\MayBi\\WindowsIntegration\\ModernRunDialog";
constexpr wchar_t authorDataPath[] = L"Software\\MayBi\\WindowsIntegration\\ModernRunDialog\\AuthorData";
constexpr wchar_t appliedProperty[] = L"MayBi.NativeRun.Applied.v1";
constexpr wchar_t authorStateProperty[] = L"WindhawkModernRunState";
constexpr UINT_PTR markerSubclassId = 1;

struct ControlMessages {
    UINT apply = RegisterWindowMessageW(L"MayBi.NativeRun.Apply.v1");
    UINT reload = RegisterWindowMessageW(L"MayBi.NativeRun.Reload.v1");
    UINT reset = RegisterWindowMessageW(L"MayBi.NativeRun.Reset.v1");
};

thread_local HWND settingsWindow = nullptr;

class UseSettingsForWindow {
public:
    explicit UseSettingsForWindow(HWND window) noexcept
        : previous_(std::exchange(settingsWindow, window)) {}
    ~UseSettingsForWindow() { settingsWindow = previous_; }

private:
    HWND previous_;
};

bool IsPreviewWindow() {
    const HWND window = settingsWindow ? settingsWindow : g_hTrackedRunDlg.load();
    if (!window || GetWindowThreadProcessId(window, nullptr) != GetCurrentThreadId()) return false;
    ULONGLONG previewWindow = 0;
    DWORD bytes = sizeof(previewWindow);
    return RegGetValueW(HKEY_CURRENT_USER, preferencesPath, L"PreviewWindow", RRF_RT_REG_QWORD,
                        nullptr, &previewWindow, &bytes) == ERROR_SUCCESS &&
           previewWindow == reinterpret_cast<UINT_PTR>(window);
}

bool ReadString(PCWSTR path, PCWSTR key, PWSTR value, size_t characters) {
    if (!value || characters == 0 || characters > MAXDWORD / sizeof(wchar_t)) return false;
    DWORD bytes = static_cast<DWORD>(characters * sizeof(wchar_t));
    return RegGetValueW(HKEY_CURRENT_USER, path, key, RRF_RT_REG_SZ | RRF_ZEROONFAILURE,
                        nullptr, value, &bytes) == ERROR_SUCCESS;
}

bool ReadNumber(PCWSTR path, PCWSTR key, DWORD& value) {
    DWORD bytes = sizeof(value);
    return RegGetValueW(HKEY_CURRENT_USER, path, key, RRF_RT_REG_DWORD,
                        nullptr, &value, &bytes) == ERROR_SUCCESS;
}

bool ReadPreferenceString(PCWSTR key, PCWSTR previewKey, PWSTR value, size_t characters) {
    return (IsPreviewWindow() && ReadString(preferencesPath, previewKey, value, characters)) ||
           ReadString(preferencesPath, key, value, characters);
}

bool ReadPreferenceNumber(PCWSTR key, PCWSTR previewKey, DWORD& value) {
    return (IsPreviewWindow() && ReadNumber(preferencesPath, previewKey, value)) ||
           ReadNumber(preferencesPath, key, value);
}

bool WriteAuthorValue(PCWSTR key, DWORD type, const void* data, DWORD bytes) {
    if (IsPreviewWindow()) return true;
    HKEY authorData = nullptr;
    if (RegCreateKeyExW(HKEY_CURRENT_USER, authorDataPath, 0, nullptr, REG_OPTION_NON_VOLATILE,
                        KEY_SET_VALUE, nullptr, &authorData, nullptr) != ERROR_SUCCESS) return false;
    const LSTATUS status = RegSetValueExW(authorData, key, 0, type, static_cast<const BYTE*>(data), bytes);
    RegCloseKey(authorData);
    return status == ERROR_SUCCESS;
}

bool IsInteractiveExplorer() {
    const DWORD currentProcess = GetCurrentProcessId();
    DWORD shellProcess = 0;
    const HWND shell = GetShellWindow();
    if (!shell || !GetWindowThreadProcessId(shell, &shellProcess) || shellProcess != currentProcess) return false;

    DWORD session = 0;
    if (!ProcessIdToSessionId(currentProcess, &session) || session == 0) return false;

    wchar_t imagePath[MAX_PATH]{};
    const DWORD imageLength = GetModuleFileNameW(nullptr, imagePath, ARRAYSIZE(imagePath));
    wchar_t windowsPath[MAX_PATH]{};
    const UINT windowsLength = GetSystemWindowsDirectoryW(windowsPath, ARRAYSIZE(windowsPath));
    if (!imageLength || imageLength >= ARRAYSIZE(imagePath) ||
        !windowsLength || windowsLength >= ARRAYSIZE(windowsPath)) return false;
    const std::wstring explorerPath = std::wstring(windowsPath) + L"\\explorer.exe";
    return CompareStringOrdinal(imagePath, -1, explorerPath.c_str(), -1, TRUE) == CSTR_EQUAL;
}

bool IsOwnedRunDialog(HWND window) {
    DWORD ownerProcess = 0;
    return window && GetWindowThreadProcessId(window, &ownerProcess) == GetCurrentThreadId() &&
           ownerProcess == GetCurrentProcessId() &&
           (GetWindowLongPtrW(window, GWL_STYLE) & WS_CHILD) == 0 &&
           IsInteractiveExplorer() && IsRunDialogWindow(window);
}

bool InitializeAuthorRuntime() {
    static std::once_flag initFlag;
    static bool initialized = false;
    std::call_once(initFlag, [] {
        // A controller crash can remove the system hook while a dialog is still open.
        // Explorer must keep the subclass, menu class and worker code mapped until it exits.
        HMODULE pinnedModule = nullptr;
        if (!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_PIN,
                                reinterpret_cast<PCWSTR>(GetModInstanceHandle()), &pinnedModule)) return;

        g_msgUninit = RegisterWindowMessageW(L"MayBi.NativeRun.AuthorUninit.v1");
        g_msgToggle = RegisterWindowMessageW(L"MayBi.NativeRun.AuthorToggle.v1");
        g_msgTaskbarButtonCreated = RegisterWindowMessageW(L"TaskbarButtonCreated");
        if (!g_msgUninit || !g_msgToggle) return;
        ShowWindow_Orig = ShowWindow;
        SetForegroundWindow_Orig = SetForegroundWindow;
        g_glassCpuSupported = DetectGlassCpuSupport();

        WNDCLASSEXW menuClass{};
        menuClass.cbSize = sizeof(menuClass);
        menuClass.lpfnWndProc = FluentMenuWndProc;
        menuClass.hInstance = GetModInstanceHandle();
        menuClass.hCursor = LoadCursorW(nullptr, IDC_ARROW);
        menuClass.lpszClassName = kFluentMenuClassName;
        g_fluentMenuClassRegistered = RegisterClassExW(&menuClass) != 0;
        initialized = true;
    });
    return initialized;
}

RunDialogState* GetAttachedState(HWND window) {
    if (g_hTrackedRunDlg.load() != window) return nullptr;
    return reinterpret_cast<RunDialogState*>(GetPropW(window, authorStateProperty));
}

LRESULT CALLBACK MarkerSubclass(HWND window, UINT message, WPARAM wParam, LPARAM lParam,
                               UINT_PTR subclassId, DWORD_PTR) {
    if (message == WM_NCDESTROY) {
        RemovePropW(window, appliedProperty);
        RemoveWindowSubclass(window, MarkerSubclass, subclassId);
    }
    return DefSubclassProc(window, message, wParam, lParam);
}

void ResetTrackedDialog(HWND window) {
    if (GetAttachedState(window)) {
        // The author's subclass handles nested modal callbacks and calls PerformDialogUninit.
        SendMessageW(window, g_msgUninit, 0, 0);
    }
    if (!GetAttachedState(window) && IsWindow(window)) {
        RemovePropW(window, appliedProperty);
        RemoveWindowSubclass(window, MarkerSubclass, markerSubclassId);
    }
}

void ApplyToDialog(HWND window) {
    if (GetAttachedState(window) || !InitializeAuthorRuntime()) return;
    if (!SetWindowSubclass(window, MarkerSubclass, markerSubclassId, 0)) return;

    const UseSettingsForWindow context(window);
    try {
        if (TransformRunDialog(window) && GetAttachedState(window) &&
            SetPropW(window, appliedProperty, reinterpret_cast<HANDLE>(static_cast<INT_PTR>(1)))) return;
    } catch (...) {
        RemoveWindowSubclass(window, MarkerSubclass, markerSubclassId);
        throw;
    }
    ResetTrackedDialog(window);
}

void ReloadDialog(HWND window) {
    auto* state = GetAttachedState(window);
    if (!state || !GetPropW(window, appliedProperty)) return;

    const UseSettingsForWindow context(window);
    // The original fast path omits width. A sentinel outside the author's scale range
    // makes the authoritative reload branch refresh geometry even when only width changed.
    state->settings.uiScalePercent = 0;
    SendMessageW(window, g_msgToggle, kActionReloadSettings, 0);
}
}

size_t Wh_GetStringValue(PCWSTR key, PWSTR value, size_t characters) {
    return ReadString(authorDataPath, key, value, characters) ? wcslen(value) : 0;
}

int Wh_GetIntValue(PCWSTR key, int defaultValue) {
    DWORD value = 0;
    return ReadNumber(authorDataPath, key, value) ? static_cast<int>(value) : defaultValue;
}

bool Wh_DeleteValue(PCWSTR key) {
    if (IsPreviewWindow()) return true;
    const LSTATUS result = RegDeleteKeyValueW(HKEY_CURRENT_USER, authorDataPath, key);
    return result == ERROR_SUCCESS || result == ERROR_FILE_NOT_FOUND;
}

bool Wh_SetStringValue(PCWSTR key, PCWSTR value) {
    const size_t bytes = (wcslen(value) + 1) * sizeof(wchar_t);
    return bytes <= MAXDWORD && WriteAuthorValue(key, REG_SZ, value, static_cast<DWORD>(bytes));
}

bool Wh_SetIntValue(PCWSTR key, int value) {
    const DWORD data = static_cast<DWORD>(value);
    return WriteAuthorValue(key, REG_DWORD, &data, sizeof(data));
}

size_t Wh_GetModStoragePath(PWSTR path, size_t characters) {
    PWSTR knownFolder = nullptr;
    if (FAILED(SHGetKnownFolderPath(FOLDERID_LocalAppData, KF_FLAG_DEFAULT, nullptr, &knownFolder))) return 0;
    std::unique_ptr<wchar_t, decltype(&CoTaskMemFree)> folder(knownFolder, CoTaskMemFree);
    const std::wstring mayBi = std::wstring(folder.get()) + L"\\MayBi";
    const std::wstring authorFolder = mayBi + L"\\ModernRunDialog";
    if (characters <= authorFolder.size()) return 0;
    if (!CreateDirectoryW(mayBi.c_str(), nullptr) && GetLastError() != ERROR_ALREADY_EXISTS) return 0;
    if (!CreateDirectoryW(authorFolder.c_str(), nullptr) && GetLastError() != ERROR_ALREADY_EXISTS) return 0;
    wcscpy_s(path, characters, authorFolder.c_str());
    return authorFolder.size();
}

int Wh_GetIntSetting(PCWSTR format, ...) {
    wchar_t key[128]{};
    va_list args;
    va_start(args, format);
    _vsnwprintf_s(key, ARRAYSIZE(key), _TRUNCATE, format, args);
    va_end(args);

    const std::wstring_view setting(key);
    if (setting == L"appearanceGroup.customCornerRadius") {
        DWORD value = 0;
        if (!ReadPreferenceNumber(L"CustomCornerRadius", L"PreviewCustomCornerRadius", value)) return -1;
        return std::clamp(static_cast<int>(value), -1, 28);
    }
    if (setting == L"historyBehaviorGroup.maxHistoryItems") return 20;
    if (setting == L"historyBehaviorGroup.showTimestamp") return 1;
    if (setting == L"experimentalGroup.macOsGlassTint") return 20;
    if (setting == L"actionButtonsGroup.hideSettings") return 1;
    return 0;
}

std::unique_ptr<wchar_t[]> WindhawkUtils::StringSetting::make(PCWSTR format, ...) {
    wchar_t key[128]{};
    va_list args;
    va_start(args, format);
    _vsnwprintf_s(key, ARRAYSIZE(key), _TRUNCATE, format, args);
    va_end(args);

    const std::wstring_view setting(key);
    constexpr size_t characters = 64;
    auto value = std::make_unique<wchar_t[]>(characters);
    if (setting == L"layoutGroup.dialogLayout") {
        ReadPreferenceString(L"Layout", L"PreviewLayout", value.get(), characters);
    } else if (setting == L"appearanceGroup.themePreset") {
        ReadPreferenceString(L"Theme", L"PreviewTheme", value.get(), characters);
    } else if (setting == L"layoutGroup.dialogWidthPreset") {
        ReadPreferenceString(L"Width", L"PreviewWidth", value.get(), characters);
    } else if (setting == L"appearanceGroup.customBgColor") {
        ReadPreferenceString(L"CustomBackground", L"PreviewCustomBackground", value.get(), characters);
    }
    return value;
}

void Wh_Log(PCWSTR format, ...) {
    wchar_t message[512]{};
    va_list args;
    va_start(args, format);
    _vsnwprintf_s(message, ARRAYSIZE(message), _TRUNCATE, format, args);
    va_end(args);

    OutputDebugStringW(L"MayBi Modern Run Dialog UI: ");
    OutputDebugStringW(message);
    OutputDebugStringW(L"\n");
}

extern "C" __declspec(dllexport)
LRESULT CALLBACK MayBiRunDialogHook(int code, WPARAM wParam, LPARAM lParam) noexcept {
    if (code == HC_ACTION && lParam) {
        const auto& request = *reinterpret_cast<const CWPSTRUCT*>(lParam);
        static const ControlMessages messages;
        if (request.message && (request.message == messages.apply || request.message == messages.reload ||
                                request.message == messages.reset) && !request.wParam && !request.lParam) {
            try {
                if (IsOwnedRunDialog(request.hwnd)) {
                    if (request.message == messages.apply) ApplyToDialog(request.hwnd);
                    else if (request.message == messages.reload) ReloadDialog(request.hwnd);
                    else ResetTrackedDialog(request.hwnd);
                }
            } catch (...) {
                Wh_Log(L"Author dialog callback failed (message %u)", request.message);
                try {
                    if (GetAttachedState(request.hwnd)) ResetTrackedDialog(request.hwnd);
                } catch (...) {
                    Wh_Log(L"Author dialog cleanup failed (message %u)", request.message);
                }
            }
        }
    }
    return CallNextHookEx(nullptr, code, wParam, lParam);
}

#pragma once

#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>
#include <memory>

// The Windows SDK RPC headers use this macro; upstream uses it as a local name.
#undef small

#define WH_MOD_ID L"modern-run-dialog-ui"
#define WH_MOD_VERSION L"7.0.1.0"
using WINBOOL = BOOL;

size_t Wh_GetStringValue(PCWSTR key, PWSTR value, size_t characters);
int Wh_GetIntValue(PCWSTR key, int defaultValue);
bool Wh_DeleteValue(PCWSTR key);
bool Wh_SetStringValue(PCWSTR key, PCWSTR value);
bool Wh_SetIntValue(PCWSTR key, int value);
size_t Wh_GetModStoragePath(PWSTR path, size_t characters);
int Wh_GetIntSetting(PCWSTR format, ...);
void Wh_Log(PCWSTR format, ...);

// The upstream entry points compile unchanged. The MayBi adapter never calls them.
inline bool Wh_SetFunctionHook(void*, void*, void** = nullptr) noexcept { return false; }

namespace WindhawkUtils {
struct StringSetting {
    static std::unique_ptr<wchar_t[]> make(PCWSTR format, ...);
};

template<typename Function, typename Hook>
bool SetFunctionHook(Function, Hook, Function*) noexcept { return false; }
}

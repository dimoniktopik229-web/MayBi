#pragma once

#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>
#include <cstddef>

// The Windows SDK RPC headers use this macro; upstream uses it as a local name.
#undef small

#define WH_MOD_ID L"windows-11-settings-styler"
#define WH_MOD_VERSION L"1.2.1"
using WINBOOL = BOOL;

// Minimal stand-ins for the Windhawk mod API used by the unmodified upstream source.
// MayBi supplies the settings and storage (see SettingsStylerAdapter.cpp). No network
// access exists: Wh_GetUrlContent always fails, so nothing leaves the PC.
struct WH_URL_CONTENT {
    const char* data;
    size_t length;
    int statusCode;
};

struct WH_GET_URL_CONTENT_OPTIONS {
    size_t optionsSize;
    PCWSTR targetFilePath;
};

void Wh_Log(PCWSTR format, ...);
PCWSTR Wh_GetStringSetting(PCWSTR valueName, ...);
void Wh_FreeStringSetting(PCWSTR string);
size_t Wh_GetBinaryValue(PCWSTR valueName, void* buffer, size_t bufferSize);
BOOL Wh_SetBinaryValue(PCWSTR valueName, const void* buffer, size_t bufferSize);
size_t Wh_GetModStoragePath(PWSTR pathBuffer, size_t bufferChars);
const WH_URL_CONTENT* Wh_GetUrlContent(PCWSTR url, const WH_GET_URL_CONTENT_OPTIONS* options);
void Wh_FreeUrlContent(const WH_URL_CONTENT* content);

// MayBi has no function-hook engine. The upstream entry points tolerate a failed hook:
// Wh_ModAfterInit finds the existing Settings window and styles it directly.
inline BOOL Wh_SetFunctionHook(void*, void*, void**) noexcept { return FALSE; }

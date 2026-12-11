#pragma once

#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>
#include <initializer_list>

#define WH_MOD_VERSION L"1.5.0"

PCWSTR Wh_GetStringSetting(PCWSTR key);
int Wh_GetIntSetting(PCWSTR key);
inline void Wh_FreeStringSetting(PCWSTR) noexcept {}
inline void Wh_Log(PCWSTR, ...) noexcept {}

// The author source is compiled verbatim. Its hook entry points cannot install
// hooks in this isolated renderer, just as in the author's standalone tests.
namespace WindhawkUtils
{
    struct SYMBOL_HOOK
    {
        template<typename Function>
        SYMBOL_HOOK(std::initializer_list<PCWSTR>, Function*, std::nullptr_t, bool) noexcept {}
    };

    inline bool HookSymbols(HMODULE, SYMBOL_HOOK*, size_t) noexcept { return false; }

    template<typename Function, typename Hook>
    bool SetFunctionHook(Function, Hook, Function*) noexcept { return false; }
}

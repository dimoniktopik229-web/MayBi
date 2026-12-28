#pragma once

#include <windows.h>
#include <commctrl.h>
#include <array>
#include <cstdint>
#include <cwchar>
#include <string>
#include <vector>

namespace maybi::explorer {

// The caller must authorize this exact Explorer root (image/user/session/version).
// This class never discovers or authorizes top-level windows on its own. Call on
// one controller thread. No item/selection/scroll/expansion messages are sent.
class NavigationStyle final {
public:
    explicit NavigationStyle(HWND authorizedRoot, DWORD processId)
        : root_(authorizedRoot), pid_(processId),
          property_(L"MayBi.Explorer.Navigation." + std::to_wstring(GetCurrentProcessId()) + L"." +
                    std::to_wstring(GetTickCount64()) + L"." +
                    std::to_wstring(reinterpret_cast<std::uintptr_t>(this)))
    {
        changes_.reserve(maxTrees);
        DWORD actual = 0;
        rootThread_ = GetWindowThreadProcessId(root_, &actual);
        if (!pid_ || actual != pid_ || !rootThread_ || !classIs(root_, L"CabinetWClass"))
            return;
        process_ = OpenProcess(SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid_);
        if (!alive() || GetPropW(root_, property_.c_str()) ||
            !SetPropW(root_, property_.c_str(), marker()))
            return;
        markedRoot_ = true;
    }

    NavigationStyle(const NavigationStyle&) = delete;
    NavigationStyle& operator=(const NavigationStyle&) = delete;
    NavigationStyle(NavigationStyle&&) = delete;
    NavigationStyle& operator=(NavigationStyle&&) = delete;

    ~NavigationStyle()
    {
        restore();
        if (process_) CloseHandle(process_);
    }

    // True means all discovered eligible trees were read back exactly. It does
    // not imply a tree exists. No-tree layouts can be checked via trackedCount().
    // On failure, call restore() and treat a false restore as unconfirmed.
    bool refresh() noexcept
    {
        if (stopped_ || !rootIdentity(true)) return false;
        Scan scan{this};
        EnumChildWindows(root_, collect, reinterpret_cast<LPARAM>(&scan));
        if (scan.overflow) return false;
        for (std::size_t index = 0; index != scan.count; ++index) {
            const HWND tree = scan.handles[index];
            auto existing = changes_.end();
            for (auto it = changes_.begin(); it != changes_.end(); ++it) {
                if (it->tree == tree) { existing = it; break; }
            }
            if (existing != changes_.end()) {
                COLORREF current = 0;
                if (!owned(*existing) || !read(tree, current) || current != targetColor)
                    return false; // Another writer won; do not fight it.
                continue;
            }
            // Remove only demonstrably destroyed windows. Same-value/reused
            // handles with missing markers are never assumed to be ours.
            for (auto it = changes_.begin(); it != changes_.end();) {
                if (!IsWindow(it->tree)) it = changes_.erase(it);
                else ++it;
            }
            if (changes_.size() == maxTrees || !treeIdentity(tree, true)) return false;
            COLORREF original = 0;
            if (!read(tree, original) || !treeIdentity(tree, true)) return false;
            if (original == targetColor) continue; // Pre-existing style is not ours.
            if (GetPropW(tree, property_.c_str()) ||
                !SetPropW(tree, property_.c_str(), marker())) return false;
            // reserve() above makes this insertion allocation-free. Record before
            // sending a mutation, since timeout is not proof it was not processed.
            changes_.push_back({tree, GetParent(tree), original});
            auto& change = changes_.back();
            COLORREF confirmed = 0;
            if (!owned(change) || !read(tree, confirmed) || confirmed != original)
                return false;
            DWORD_PTR previous = 0;
            if (!send(tree, TVM_SETBKCOLOR, static_cast<LPARAM>(targetColor), previous))
                return false;
            // SET returns the actual previous value, including CLR_NONE (-1).
            // Preserve that exact value even if a race changed it after GET.
            change.original = static_cast<COLORREF>(previous);
            if (!owned(change) || !read(tree, confirmed) || confirmed != targetColor)
                return false;
            InvalidateRect(tree, nullptr, FALSE);
        }
        return true;
    }

    // Idempotent. Restores hidden tab trees too, but never overwrites a color
    // installed by somebody else. Failed/uncertain records remain for a retry.
    bool restore() noexcept
    {
        stopped_ = true;
        bool result = true;
        for (auto it = changes_.begin(); it != changes_.end();) {
            if ((process_ && WaitForSingleObject(process_, 0) == WAIT_OBJECT_0) ||
                !IsWindow(it->tree)) {
                it = changes_.erase(it);
                continue;
            }
            COLORREF current = 0;
            bool restored = owned(*it) && read(it->tree, current);
            if (restored && current != it->original) {
                if (current != targetColor) restored = false;
                else {
                    DWORD_PTR ignored = 0;
                    restored = send(it->tree, TVM_SETBKCOLOR,
                                    static_cast<LPARAM>(it->original), ignored);
                    restored = restored && owned(*it) && read(it->tree, current) &&
                               current == it->original;
                }
            }
            if (!restored) { result = false; ++it; continue; }
            InvalidateRect(it->tree, nullptr, FALSE);
            if (GetPropW(it->tree, property_.c_str()) == marker())
                restored = RemovePropW(it->tree, property_.c_str()) == marker();
            if (!restored) { result = false; ++it; continue; }
            it = changes_.erase(it);
        }
        if (changes_.empty() && markedRoot_) {
            if (IsWindow(root_) && GetPropW(root_, property_.c_str()) == marker()) {
                if (RemovePropW(root_, property_.c_str()) != marker()) result = false;
                else markedRoot_ = false;
            } else markedRoot_ = false;
        }
        return result;
    }

    std::size_t trackedCount() const noexcept { return changes_.size(); }
    static constexpr COLORREF targetColor = RGB(60, 64, 68);

private:
    static constexpr std::size_t maxTrees = 64;
    static constexpr UINT timeoutMilliseconds = 200;
    struct Change { HWND tree; HWND parent; COLORREF original; };
    struct Scan {
        NavigationStyle* owner;
        std::array<HWND, maxTrees> handles{};
        std::size_t count = 0;
        std::size_t visited = 0;
        bool overflow = false;
    };

    HANDLE marker() const noexcept { return const_cast<NavigationStyle*>(this); }
    bool alive() const noexcept
    {
        // Holding the process handle prevents PID reuse from passing this test.
        return process_ && WaitForSingleObject(process_, 0) == WAIT_TIMEOUT;
    }
    static bool classIs(HWND window, const wchar_t* expected) noexcept
    {
        wchar_t name[96]{};
        return GetClassNameW(window, name, ARRAYSIZE(name)) && !wcscmp(name, expected);
    }
    bool sameProcess(HWND window, DWORD thread) const noexcept
    {
        DWORD process = 0;
        return GetWindowThreadProcessId(window, &process) == thread && process == pid_;
    }
    bool rootIdentity(bool visible) const noexcept
    {
        return markedRoot_ && alive() && IsWindow(root_) &&
               (!visible || IsWindowVisible(root_)) && !GetWindow(root_, GW_OWNER) &&
               classIs(root_, L"CabinetWClass") && sameProcess(root_, rootThread_) &&
               GetPropW(root_, property_.c_str()) == marker();
    }
    bool treeIdentity(HWND tree, bool visible) const noexcept
    {
        if (!rootIdentity(visible) || (visible && !IsWindowVisible(tree))) return false;
        constexpr const wchar_t* classes[] = {
            L"SysTreeView32", L"NamespaceTreeControl", L"CtrlNotifySink", L"DirectUIHWND",
            L"DUIViewWndClassName", L"ShellTabWindowClass"
        };
        HWND current = tree;
        for (const auto expected : classes) {
            if (!current || !classIs(current, expected) || !sameProcess(current, rootThread_))
                return false;
            current = GetParent(current);
        }
        return current == root_;
    }
    bool owned(const Change& change) const noexcept
    {
        return treeIdentity(change.tree, false) && GetParent(change.tree) == change.parent &&
               GetPropW(change.tree, property_.c_str()) == marker();
    }
    static bool send(HWND tree, UINT message, LPARAM value, DWORD_PTR& response) noexcept
    {
        // Scalar-only TVM messages; no target-process pointers or custom marshal.
        return SendMessageTimeoutW(tree, message, 0, value,
                   SMTO_ABORTIFHUNG | SMTO_BLOCK | SMTO_ERRORONEXIT,
                   timeoutMilliseconds, &response) != 0;
    }
    static bool read(HWND tree, COLORREF& color) noexcept
    {
        DWORD_PTR response = 0;
        if (!send(tree, TVM_GETBKCOLOR, 0, response)) return false;
        color = static_cast<COLORREF>(response);
        return true;
    }
    static BOOL CALLBACK collect(HWND window, LPARAM context) noexcept
    {
        auto& scan = *reinterpret_cast<Scan*>(context);
        if (++scan.visited > 4096) { scan.overflow = true; return FALSE; }
        if (scan.owner->treeIdentity(window, true)) {
            if (scan.count == maxTrees) { scan.overflow = true; return FALSE; }
            scan.handles[scan.count++] = window;
        }
        return TRUE;
    }

    HWND root_ = nullptr;
    DWORD pid_ = 0;
    DWORD rootThread_ = 0;
    std::wstring property_;
    HANDLE process_ = nullptr;
    bool markedRoot_ = false;
    bool stopped_ = false;
    std::vector<Change> changes_;
};

} // namespace maybi::explorer

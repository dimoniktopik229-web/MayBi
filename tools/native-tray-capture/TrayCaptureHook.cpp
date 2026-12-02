// MIT, MayBi contributors. Passive, thread-specific documented return hook.
#include "TrayCaptureProtocol.h"
#include <cwchar>
#include <cstring>

namespace {
using namespace MayBiTray;
struct OpenChannel {
    HANDLE mapping = nullptr, wake = nullptr, parent = nullptr;
    Channel* view = nullptr;
    void Close() {
        if (view) UnmapViewOfFile(view);
        if (parent) CloseHandle(parent);
        if (wake) CloseHandle(wake);
        if (mapping) CloseHandle(mapping);
        view = nullptr; parent = wake = mapping = nullptr;
    }
};
thread_local bool inside = false;

bool Unelevated(HANDLE process) {
    HANDLE token = nullptr;
    if (!OpenProcessToken(process, TOKEN_QUERY, &token)) return false;
    TOKEN_ELEVATION value{}; DWORD length = 0;
    bool ok = GetTokenInformation(token, TokenElevation, &value, sizeof(value), &length) && !value.TokenIsElevated;
    CloseHandle(token); return ok;
}
uint64_t Created(HANDLE process) {
    FILETIME created{}, exited{}, kernel{}, user{};
    if (!GetProcessTimes(process, &created, &exited, &kernel, &user)) return 0;
    return (uint64_t(created.dwHighDateTime) << 32) | created.dwLowDateTime;
}
bool Connect(OpenChannel& channel, HWND window) {
    const DWORD pid = GetCurrentProcessId(), tid = GetCurrentThreadId();
    wchar_t name[96]{};
    swprintf_s(name, L"Local\\MayBi.TrayCapture.%lu.%lu", pid, tid);
    channel.mapping = OpenFileMappingW(FILE_MAP_READ | FILE_MAP_WRITE, FALSE, name);
    if (!channel.mapping) return false;
    channel.view = static_cast<Channel*>(MapViewOfFile(channel.mapping, FILE_MAP_READ | FILE_MAP_WRITE, 0, 0, sizeof(Channel)));
    if (!channel.view) { channel.Close(); return false; }
    const Header& h = channel.view->header;
    if (h.magic != Magic || h.version != Version || h.headerSize != sizeof(Header) ||
        h.recordSize != sizeof(Record) || h.capacity != Capacity || h.targetPid != pid || h.targetTid != tid ||
        h.targetHwnd != reinterpret_cast<uintptr_t>(window) || !h.active || !h.parentPid ||
        !h.parentCreated || h.targetCreated != Created(GetCurrentProcess()) || !Unelevated(GetCurrentProcess())) {
        channel.Close(); return false;
    }
    DWORD windowPid = 0;
    if (GetWindowThreadProcessId(window, &windowPid) != tid || windowPid != pid) { channel.Close(); return false; }
    channel.parent = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | SYNCHRONIZE, FALSE, h.parentPid);
    if (!channel.parent || Created(channel.parent) != h.parentCreated || !Unelevated(channel.parent) ||
        WaitForSingleObject(channel.parent, 0) != WAIT_TIMEOUT) { channel.Close(); return false; }
    wcscat_s(name, L".Wake");
    channel.wake = OpenEventW(EVENT_MODIFY_STATE, FALSE, name);
    if (!channel.wake) { channel.Close(); return false; }
    return true;
}
bool Decode(const COPYDATASTRUCT* copy, Record& record) {
    // The only supported wire prefix is the existing MayBi TrayCapturePacket.
    // Never retain pointers, text, image handles, or opaque trailing bytes.
    if (!copy || copy->dwData != 1 || copy->cbData < 32 || copy->cbData > 1024 * 1024 || !copy->lpData) return false;
    auto bytes = static_cast<const uint8_t*>(copy->lpData);
    uint32_t fields[7]{}; memcpy(fields, bytes, sizeof(fields));
    if (fields[0] != 0x34753423 || fields[1] > 4 || fields[2] < 24 || fields[3] == 0) return false;
    record.operation = fields[1];
    // Shell's wire prefix carries a signed 32-bit HWND even in a 64-bit process.
    record.ownerHwnd = static_cast<uint64_t>(static_cast<int64_t>(static_cast<int32_t>(fields[3])));
    record.uid = fields[4]; record.flags = fields[5]; record.callback = fields[6];
    if (record.flags & 0x20) {
        if (copy->cbData < 960) return false;
        memcpy(&record.iconGuid, bytes + 944, sizeof(GUID));
    }
    if (record.operation == 4) {
        if (copy->cbData < 812) return false;
        memcpy(&record.version, bytes + 808, 4); record.hasVersion = 1;
    }
    return true;
}
void StampOwner(Record& record) {
    HWND owner = reinterpret_cast<HWND>(static_cast<uintptr_t>(record.ownerHwnd));
    DWORD pid = 0;
    DWORD tid = GetWindowThreadProcessId(owner, &pid);
    if (!tid || !pid) return;
    HANDLE process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | SYNCHRONIZE, FALSE, pid);
    if (!process) return;
    uint64_t created = Created(process);
    DWORD verifiedPid = 0;
    DWORD verifiedTid = GetWindowThreadProcessId(owner, &verifiedPid);
    if (created && verifiedPid == pid && verifiedTid == tid && WaitForSingleObject(process, 0) == WAIT_TIMEOUT) {
        record.ownerPid = pid; record.ownerTid = tid; record.ownerCreated = created; record.ownerValid = 1;
    }
    CloseHandle(process);
}
void Observe(OpenChannel& channel, const CWPRETSTRUCT* returned) {
    if (!returned || returned->message != WM_COPYDATA) return;
    // Do not retain remote kernel handles after a callback: unhook then disposing
    // the parent channel must permit immediate, collision-free reattachment.
    if (!Connect(channel, returned->hwnd)) return;
    Header& h = channel.view->header;
    if (!h.active || WaitForSingleObject(channel.parent, 0) != WAIT_TIMEOUT) { channel.Close(); return; }
    if (h.targetHwnd != reinterpret_cast<uintptr_t>(returned->hwnd)) return;
    Record value{};
    if (!Decode(reinterpret_cast<const COPYDATASTRUCT*>(returned->lParam), value)) return;
    value.result = static_cast<int64_t>(returned->lResult);
    StampOwner(value);
    const LONG64 previous = InterlockedCompareExchange64(&h.writeSequence, 0, 0);
    if (previous < 0 || previous == INT64_MAX || !h.active) return;
    const LONG64 next = previous + 1;
    // One writer: this exact target thread. Invalidate a reused slot before copying.
    Record& slot = channel.view->records[(next - 1) % Capacity];
    InterlockedExchange64(&slot.sequence, 0);
    memcpy(reinterpret_cast<uint8_t*>(&slot) + sizeof(LONG64), reinterpret_cast<const uint8_t*>(&value) + sizeof(LONG64), sizeof(Record) - sizeof(LONG64));
    InterlockedExchange64(&slot.sequence, next);
    InterlockedExchange64(&h.writeSequence, next);
    SetEvent(channel.wake);
}
}

extern "C" __declspec(dllexport) LRESULT CALLBACK MayBiTrayReturnHook(int code, WPARAM wParam, LPARAM lParam) {
    if (code >= 0 && !inside) {
        OpenChannel channel;
        inside = true;
        // Treat malformed marshalled input or a retiring mapping as a dropped
        // observation. Never let observer faults alter the target WndProc result.
        __try {
            __try { Observe(channel, reinterpret_cast<const CWPRETSTRUCT*>(lParam)); }
            __finally { channel.Close(); inside = false; }
        }
        __except (EXCEPTION_EXECUTE_HANDLER) {}
    }
    return CallNextHookEx(nullptr, code, wParam, lParam);
}

BOOL WINAPI DllMain(HINSTANCE, DWORD, LPVOID) { return TRUE; }

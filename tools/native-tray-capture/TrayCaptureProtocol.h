#pragma once
#include <windows.h>
#include <cstdint>
#include <cstddef>

namespace MayBiTray {
constexpr uint32_t Magic = 0x4D425443; // MBTC, numeric registrations only
constexpr uint32_t Version = 2;
constexpr uint32_t Capacity = 256;
struct alignas(8) Header {
    uint32_t magic, version, headerSize, recordSize, capacity, reserved0;
    uint32_t parentPid, targetPid, targetTid, reserved1;
    uint64_t targetHwnd, parentCreated, targetCreated;
    volatile LONG64 writeSequence;
    volatile LONG active;
    uint8_t reserved[52];
};
struct alignas(8) Record {
    volatile LONG64 sequence;
    int64_t result;
    uint64_t ownerHwnd;
    uint32_t operation, uid, flags, callback, version, hasVersion;
    GUID iconGuid;
    uint32_t ownerPid, ownerTid;
    uint64_t ownerCreated;
    uint32_t ownerValid;
    uint8_t reserved[12];
};
struct Channel { Header header; Record records[Capacity]; };
static_assert(sizeof(Header) == 128 && offsetof(Header, writeSequence) == 64);
static_assert(sizeof(Record) == 96 && offsetof(Record, iconGuid) == 48);
static_assert(offsetof(Record, ownerPid) == 64 && offsetof(Record, ownerCreated) == 72 && offsetof(Record, ownerValid) == 80);
static_assert(sizeof(Channel) == 24704);
}

#pragma once

#include <cstdint>
#include <functional>
#include <map>
#include <string>

#include "core/UcBackend.h"

namespace metasec::core
{

    // SVC 跳板内存：在 [0xfffe0000, 0xffff0000) 内分配 `svc #N; ret` 桩，
    // 把 svc 立即数 N 映射到 C++ 回调。so 通过 `blr` 调用这些桩时，
    // Unicorn 触发 UC_HOOK_INTR，由 SyscallHandler 分发到对应回调。
    class SvcMemory final
    {
    public:
        using SvcHandler = std::function<void(UcBackend &)>;

        explicit SvcMemory(UcBackend &backend);

        [[nodiscard]] bool Initialize(std::string *error);

        // 注册一个 svc 跳板，返回其 guest 代码地址（`svc #N; ret`）。
        [[nodiscard]] uint64_t Register(SvcHandler handler);

        // 在跳板区分配一块可写数据（JNIEnv/JavaVM 表等），返回 guest 地址。
        [[nodiscard]] uint64_t Allocate(uint64_t size, uint64_t align = 8);

        // 由 SyscallHandler 在 swi != 0 时调用。
        bool Invoke(uint32_t svc_number, UcBackend &backend);

        [[nodiscard]] uint64_t base() const { return base_; }

    private:
        UcBackend &backend_;
        uint64_t base_ = 0xfffe0000ULL;
        uint64_t size_ = 0x10000ULL;
        uint64_t cursor_ = 0;
        uint32_t next_svc_ = 0x100;
        std::map<uint32_t, SvcHandler> table_;
    };

} // namespace metasec::core

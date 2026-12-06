#pragma once

#include <cstdint>
#include <map>
#include <string>
#include <string_view>

#include "core/UcBackend.h"

namespace metasec::core
{

    // 虚拟内存布局常量（源自 unidbg：Memory.java / Task.java）。
    // 注意：这些是"客户机(guest)虚拟地址"。64 位宿主可用高位；32 位(win-x86)宿主
    // 下 Unicorn 对 >4GB 的 guest 地址支持不完善，故改用低位布局。
    inline constexpr uint64_t kPageSize = 0x1000;
#if defined(_M_IX86)
    inline constexpr uint64_t kStackBase = 0x4e000000ULL;
    inline constexpr uint64_t kMmapBase = 0x12000000ULL;
    inline constexpr uint64_t kHeapBase = 0x8048000ULL;
    inline constexpr uint64_t kReturnAddress = 0x3f000000ULL;
#else
    inline constexpr uint64_t kStackBase = 0xe5000000ULL;
    inline constexpr uint64_t kMmapBase = 0x12000000ULL;
    inline constexpr uint64_t kHeapBase = 0x8048000ULL;
    // LR 返回哨兵：整页填 svc #0，emu_start 到此处停止即"函数返回"。
    inline constexpr uint64_t kReturnAddress = 0x7ffff0000ULL;
#endif
    inline constexpr int kMaxThreads = 16;
    inline constexpr int kThreadStackPage = 64;
    inline constexpr int kMainStackPage = 256;

    [[nodiscard]] constexpr uint64_t AlignUp(uint64_t x, uint64_t a)
    {
        return (x + a - 1) & ~(a - 1);
    }
    [[nodiscard]] constexpr uint64_t AlignDown(uint64_t x, uint64_t a)
    {
        return x & ~(a - 1);
    }

    struct MemoryRegion
    {
        uint64_t size = 0;
        uint32_t prot = 0;
    };

    // 虚拟内存管理：记录已映射区域、mmap 游标、栈指针，统一走 UcBackend。
    class Memory final
    {
    public:
        explicit Memory(UcBackend &backend);

        // 映射整块栈区并设置初始 SP。TLS 初始化留待 JNI 阶段细化。
        [[nodiscard]] bool Initialize(std::string *error);

        // 初始化 bionic 风格 TLS（thread/stack-guard/errno/TPIDR_EL0），运行 so 代码前调用。
        [[nodiscard]] bool InitializeTls(std::string_view process_name, std::string *error);
        [[nodiscard]] uint64_t tls() const { return tls_; }

        [[nodiscard]] uc_err MapRegion(uint64_t addr, uint64_t size, uint32_t prot);
        [[nodiscard]] uc_err UnmapRegion(uint64_t addr, uint64_t size);

        // 在已映射区域间找空洞（或使用游标），返回分配到的地址，并推进 mmap 游标。
        // mask 为对齐掩码（如 0xfff 表示 4K 对齐）；0 表示仅按页对齐。
        [[nodiscard]] uint64_t AllocateMapAddress(uint64_t mask, uint64_t size);

        [[nodiscard]] uint64_t mmap_base() const { return mmap_base_; }
        void set_mmap_base(uint64_t value) { mmap_base_ = value; }

        [[nodiscard]] uint64_t sp() const { return sp_; }
        void set_sp(uint64_t value) { sp_ = value; }

        // 从当前 SP 向下分配 size 字节，返回新块起始地址（16 对齐）。
        [[nodiscard]] uint64_t AllocateStack(uint64_t size);
        [[nodiscard]] uint64_t WriteStackBytes(const void *data, uint64_t size);
        [[nodiscard]] uint64_t WriteStackString(std::string_view text);

        [[nodiscard]] const std::map<uint64_t, MemoryRegion> &regions() const
        {
            return regions_;
        }

    private:
        UcBackend &backend_;
        std::map<uint64_t, MemoryRegion> regions_;
        uint64_t mmap_base_ = kMmapBase;
        uint64_t sp_ = kStackBase;
        uint64_t stack_low_ = 0;
        uint64_t tls_ = 0;
    };

} // namespace metasec::core

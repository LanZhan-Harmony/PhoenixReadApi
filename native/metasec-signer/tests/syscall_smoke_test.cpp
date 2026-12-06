// syscall_smoke_test: 直接构造 svc #0 调用，验证 UC_HOOK_INTR 分发与关键 syscall。

#include "core/Memory.h"
#include "core/UcBackend.h"
#include "linux/SyscallHandler.h"

#include <cstdint>
#include <cstdio>

namespace
{

    metasec::core::UcBackend *g_uc = nullptr;

    uint64_t CallSvc(uint64_t code_base, uint32_t nr, uint64_t x0, uint64_t x1, uint64_t x2,
                     uint64_t x3, uint64_t x4, uint64_t x5)
    {
        const uint32_t svc = 0xD4000001u; // svc #0
        (void)g_uc->Write(code_base, &svc, sizeof(svc));
        (void)g_uc->RegWrite(UC_ARM64_REG_X8, nr);
        (void)g_uc->RegWrite(UC_ARM64_REG_X0, x0);
        (void)g_uc->RegWrite(UC_ARM64_REG_X1, x1);
        (void)g_uc->RegWrite(UC_ARM64_REG_X2, x2);
        (void)g_uc->RegWrite(UC_ARM64_REG_X3, x3);
        (void)g_uc->RegWrite(UC_ARM64_REG_X4, x4);
        (void)g_uc->RegWrite(UC_ARM64_REG_X5, x5);
        const uc_err err = g_uc->EmuStart(code_base, code_base + 4, 0, 1);
        if (err != UC_ERR_OK)
        {
            std::printf("[warn] emu err=%s\n", metasec::core::UcBackend::ErrorName(err));
        }
        return g_uc->RegReadOr(UC_ARM64_REG_X0, 0);
    }

} // namespace

int main()
{
    metasec::core::UcBackend uc;
    std::string error;
    if (!uc.Open(UC_ARCH_ARM64, UC_MODE_ARM, &error))
    {
        std::printf("[FAIL] open: %s\n", error.c_str());
        return 1;
    }
    g_uc = &uc;

    metasec::core::Memory memory(uc);
    if (!memory.Initialize(&error))
    {
        std::printf("[FAIL] memory: %s\n", error.c_str());
        return 1;
    }

    metasec::linux::SyscallHandler handler(uc, memory);
    if (!handler.Install(&error))
    {
        std::printf("[FAIL] install: %s\n", error.c_str());
        return 1;
    }

    constexpr uint64_t kCode = 0x30000000;
    constexpr uint64_t kBuf = 0x31000000;
    if (uc.Map(kCode, 0x1000, UC_PROT_ALL) != UC_ERR_OK ||
        uc.Map(kBuf, 0x1000, UC_PROT_READ | UC_PROT_WRITE) != UC_ERR_OK)
    {
        std::printf("[FAIL] map scratch\n");
        return 1;
    }

    int failures = 0;
    const auto check = [&](const char *name, uint64_t got, uint64_t expect, bool exact)
    {
        const bool ok = exact ? (got == expect) : (got != 0);
        std::printf("%s %-16s got=0x%llx expect=0x%llx\n", ok ? "[ OK ]" : "[FAIL]",
                    name, static_cast<unsigned long long>(got),
                    static_cast<unsigned long long>(expect));
        if (!ok)
        {
            ++failures;
        }
    };

    check("getpid(172)", CallSvc(kCode, 172, 0, 0, 0, 0, 0, 0), 0x1234, true);
    check("getuid(174)", CallSvc(kCode, 174, 0, 0, 0, 0, 0, 0), 0, true);
    check("gettid(178)", CallSvc(kCode, 178, 0, 0, 0, 0, 0, 0), 0x1234, true);

    const uint64_t clk = CallSvc(kCode, 113, 0, kBuf, 0, 0, 0, 0);
    check("clock_gettime(113)", clk, 0, true);

    const uint64_t gtod = CallSvc(kCode, 169, kBuf, 0, 0, 0, 0, 0);
    check("gettimeofday(169)", gtod, 0, true);

    const uint64_t si = CallSvc(kCode, 179, kBuf, 0, 0, 0, 0, 0);
    check("sysinfo(179)", si, 0, true);

    // mmap: 匿名 0x2000 RW
    const uint64_t mmap_addr = CallSvc(kCode, 222, 0, 0x2000, 3, 0x22,
                                       static_cast<uint64_t>(-1), 0);
    check("mmap(222)", mmap_addr, 0, false);

    // brk(0) -> heap base
    check("brk(0) initial", CallSvc(kCode, 214, 0, 0, 0, 0, 0, 0),
          metasec::core::kHeapBase, true);
    // brk 增长
    check("brk(grow)", CallSvc(kCode, 214, metasec::core::kHeapBase + 0x2000, 0, 0, 0, 0, 0),
          metasec::core::kHeapBase + 0x2000, true);

    const uint64_t mprot_rc = CallSvc(kCode, 226, mmap_addr, 0x1000, 1, 0, 0, 0);
    check("mprotect(226)", mprot_rc, 0, true);

    const uint64_t munmap_rc = CallSvc(kCode, 215, mmap_addr, 0x2000, 0, 0, 0, 0);
    check("munmap(215)", munmap_rc, 0, true);

    std::printf(failures == 0 ? "ALL OK\n" : "FAILURES=%d\n", failures);
    return failures == 0 ? 0 : 1;
}

// svc_trampoline_test: 验证 SvcMemory 的 `svc #N; ret` 跳板机制——
// 注册回调 -> 执行桩代码 -> 回调被调用并写回 X0。

#include "core/Memory.h"
#include "core/SvcMemory.h"
#include "core/UcBackend.h"
#include "linux/SyscallHandler.h"

#include <cstdint>
#include <cstdio>
#include <string>

int main()
{
    metasec::core::UcBackend uc;
    std::string error;
    if (!uc.Open(UC_ARCH_ARM64, UC_MODE_ARM, &error))
    {
        std::printf("[FAIL] open: %s\n", error.c_str());
        return 1;
    }
    metasec::core::Memory memory(uc);
    if (!memory.Initialize(&error))
    {
        std::printf("[FAIL] memory: %s\n", error.c_str());
        return 1;
    }
    metasec::core::SvcMemory svc(uc);
    if (!svc.Initialize(&error))
    {
        std::printf("[FAIL] svc mem: %s\n", error.c_str());
        return 1;
    }
    metasec::linux::SyscallHandler handler(uc, memory);
    if (!handler.Install(&error))
    {
        std::printf("[FAIL] install: %s\n", error.c_str());
        return 1;
    }
    handler.set_svc_memory(&svc);

    // 注册一个跳板：把 X0 设为 0xDEAD。
    const uint64_t stub = svc.Register([](metasec::core::UcBackend &backend)
                                       { (void)backend.RegWrite(UC_ARM64_REG_X0, 0xDEAD); });
    if (stub == 0)
    {
        std::printf("[FAIL] register stub\n");
        return 1;
    }
    std::printf("stub addr = 0x%llx\n", static_cast<unsigned long long>(stub));

    constexpr uint64_t kSentinel = 0x30000000;
    if (uc.Map(kSentinel, 0x1000, UC_PROT_ALL) != UC_ERR_OK)
    {
        std::printf("[FAIL] map sentinel\n");
        return 1;
    }
    (void)uc.RegWrite(UC_ARM64_REG_X0, 0);
    (void)uc.RegWrite(UC_ARM64_REG_LR, kSentinel);
    // 执行桩的 `svc #N` 与 `ret` 两条指令。
    const uc_err err = uc.EmuStart(stub, stub + 8, 0, 2);
    if (err != UC_ERR_OK)
    {
        std::printf("[warn] emu err=%s\n", metasec::core::UcBackend::ErrorName(err));
    }
    const uint64_t x0 = uc.RegReadOr(UC_ARM64_REG_X0, 0);
    const bool ok = (x0 == 0xDEAD);
    std::printf("%s x0=0x%llx expect=0xdead\n", ok ? "[ OK ]" : "[FAIL]",
                static_cast<unsigned long long>(x0));
    std::printf(ok ? "ALL OK\n" : "FAILURES=1\n");
    return ok ? 0 : 1;
}

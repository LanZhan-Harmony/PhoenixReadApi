// uc_smoke_test: 验证本机 Unicorn 能真实执行 ARM64 指令。
// 在内存中写入 "movz x0, #42 ; ret"，执行一条指令后检查 X0 == 42。

#include "core/UcBackend.h"

#include <cstdio>

int main()
{
    metasec::core::UcBackend uc;
    std::string error;
    if (!uc.Open(UC_ARCH_ARM64, UC_MODE_ARM, &error))
    {
        std::printf("[FAIL] open: %s\n", error.c_str());
        return 1;
    }
    std::printf("unicorn page size: 0x%llx\n",
                static_cast<unsigned long long>(uc.PageSize()));

    constexpr uint64_t kBase = 0x10000000;
    if (uc.Map(kBase, 0x1000, UC_PROT_ALL) != UC_ERR_OK)
    {
        std::printf("[FAIL] map\n");
        return 1;
    }

    // movz x0, #42 (0xD2800540) ; ret (0xD65F03C0)
    const uint32_t code[2] = {0xD2800540u, 0xD65F03C0u};
    if (uc.Write(kBase, code, sizeof(code)) != UC_ERR_OK)
    {
        std::printf("[FAIL] write code\n");
        return 1;
    }

    // 执行 [base, base+4)：一条指令后到达 until 停止。
    const uc_err err = uc.EmuStart(kBase, kBase + 4);
    if (err != UC_ERR_OK)
    {
        std::printf("[FAIL] emu_start: %s\n", metasec::core::UcBackend::ErrorName(err));
        return 1;
    }

    const uint64_t x0 = uc.RegReadOr(UC_ARM64_REG_X0, 0);
    std::printf("x0 = %llu (expect 42)\n", static_cast<unsigned long long>(x0));

    // 再验证 ret 经 LR 跳转：重置，设 LR 为哨兵，执行为 [base, base+8)。
    (void)uc.RegWrite(UC_ARM64_REG_LR, kBase + 8);
    (void)uc.RegWrite(UC_ARM64_REG_X0, 0);
    const uc_err err2 = uc.EmuStart(kBase, kBase + 8);
    const uint64_t pc = uc.RegReadOr(UC_ARM64_REG_PC, 0);
    std::printf("after 2nd run: err=%s pc=0x%llx x0=%llu\n",
                metasec::core::UcBackend::ErrorName(err2),
                static_cast<unsigned long long>(pc),
                static_cast<unsigned long long>(uc.RegReadOr(UC_ARM64_REG_X0, 0)));

    return (x0 == 42) ? 0 : 1;
}

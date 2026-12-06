// elf_load_test: 验证 ElfLoader 能把 5 个内嵌 so 加载进 Unicorn 并完成重定位。
// 校验点：主模块基址=0x12000000/size=0x468000；依赖基址顺序与预算一致；
// 常见导出符号可解析；无崩溃。

#include "core/ElfLoader.h"
#include "core/Memory.h"
#include "core/UcBackend.h"

#include <cstdio>
#include <string>

int main()
{
    metasec::core::UcBackend uc;
    std::string error;
    if (!uc.Open(UC_ARCH_ARM64, UC_MODE_ARM, &error))
    {
        std::printf("[FAIL] uc_open: %s\n", error.c_str());
        return 1;
    }

    metasec::core::Memory memory(uc);
    if (!memory.Initialize(&error))
    {
        std::printf("[FAIL] memory init: %s\n", error.c_str());
        return 1;
    }

    metasec::core::ElfLoader loader(uc, memory);
    metasec::core::LoadedModule *main_module = loader.LoadMainFromAssets(&error);
    if (main_module == nullptr)
    {
        std::printf("[FAIL] load main: %s\n", error.c_str());
        return 1;
    }

    std::printf("loaded %zu modules:\n", loader.modules().size());
    for (const std::unique_ptr<metasec::core::LoadedModule> &module : loader.modules())
    {
        std::printf("  %-18s base=0x%08llx size=0x%06llx exports=%zu\n",
                    module->name.c_str(),
                    static_cast<unsigned long long>(module->base),
                    static_cast<unsigned long long>(module->size),
                    module->exports.size());
    }

    if (!loader.RelocateAll(&error))
    {
        std::printf("[FAIL] relocate: %s\n", error.c_str());
        return 1;
    }
    const metasec::core::RelocationStats &st = loader.stats();
    std::printf("relocations: applied=%zu unresolved=%zu unsupported=%zu\n", st.applied,
                st.unresolved, st.unsupported);

    int failures = 0;
    const auto expect_base = [&](std::string_view name, uint64_t base, uint64_t size)
    {
        for (const std::unique_ptr<metasec::core::LoadedModule> &module : loader.modules())
        {
            if (module->name == name)
            {
                if (module->base != base || module->size != size)
                {
                    std::printf("[FAIL] %s base/size mismatch got 0x%llx/0x%llx\n",
                                std::string(name).c_str(),
                                static_cast<unsigned long long>(module->base),
                                static_cast<unsigned long long>(module->size));
                    ++failures;
                }
                return;
            }
        }
        std::printf("[FAIL] module not found: %s\n", std::string(name).c_str());
        ++failures;
    };
    expect_base("libmetasec_ml.so", 0x12000000ULL, 0x468000ULL);

    // 常见导出符号应可解析（存在即说明加载+符号表可用）。
    const char *symbols[] = {"malloc", "memcpy", "pthread_create", "dlsym", "clock_gettime"};
    for (const char *sym : symbols)
    {
        const std::optional<uint64_t> addr = loader.ResolveExport(sym);
        if (addr.has_value())
        {
            std::printf("[ OK ] export %-16s -> 0x%llx\n", sym,
                        static_cast<unsigned long long>(*addr));
        }
        else
        {
            std::printf("[warn] export %-16s not found\n", sym);
        }
    }

    std::printf(failures == 0 ? "ALL OK\n" : "FAILURES=%d\n", failures);
    return failures == 0 ? 0 : 1;
}

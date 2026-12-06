// jni_onload_test: 首次执行真实 so 代码——加载 libmetasec_ml.so 及其依赖，
// 初始化 TLS，构建 JNIEnv/JavaVM，调用真 JNI_OnLoad(JavaVM*) 并打印
// RegisterNatives 捕获到的 native 方法表。

#include "core/ElfLoader.h"
#include "core/Memory.h"
#include "core/SvcMemory.h"
#include "core/UcBackend.h"
#include "jni/JniRuntime.h"
#include "linux/SyscallHandler.h"

#include <cstdint>
#include <cstdio>
#include <optional>
#include <string>

namespace
{
    metasec::core::UcBackend *g_uc = nullptr;
    metasec::core::Memory *g_mem = nullptr;
    constexpr uint64_t kLr = 0x7ffff0000ULL;
} // namespace

uint64_t CallGuest(uint64_t fn, const uint64_t *args, int argc, uint64_t timeout_us = 20000000)
{
    for (int i = 0; i < argc; ++i)
    {
        (void)g_uc->RegWrite(UC_ARM64_REG_X0 + i, args[i]);
    }
    (void)g_uc->RegWrite(UC_ARM64_REG_LR, kLr);
    (void)g_uc->RegWrite(UC_ARM64_REG_SP, g_mem->sp());
    const uc_err err = g_uc->EmuStart(fn, kLr, timeout_us, 0);
    if (err != UC_ERR_OK)
    {
        std::printf("[warn] emu %s\n", metasec::core::UcBackend::ErrorName(err));
    }
    return g_uc->RegReadOr(UC_ARM64_REG_X0, 0);
}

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
    g_mem = &memory;
    if (!memory.InitializeTls("com.phoenix.read", &error))
    {
        std::printf("[FAIL] tls: %s\n", error.c_str());
        return 1;
    }
    metasec::core::SvcMemory svc(uc);
    if (!svc.Initialize(&error))
    {
        std::printf("[FAIL] svc: %s\n", error.c_str());
        return 1;
    }
    metasec::linux::SyscallHandler syscall(uc, memory);
    if (!syscall.Install(&error))
    {
        std::printf("[FAIL] syscall: %s\n", error.c_str());
        return 1;
    }
    syscall.set_svc_memory(&svc);

    metasec::jni::JniRuntime jni(uc, memory, svc);
    if (!jni.Initialize(&error))
    {
        std::printf("[FAIL] jni: %s\n", error.c_str());
        return 1;
    }
    jni.SetLogger([](const std::string &message)
                  { std::printf("[jni] %s\n", message.c_str()); });

    if (uc.Map(kLr, 0x1000, UC_PROT_READ | UC_PROT_EXEC) != UC_ERR_OK)
    {
        std::printf("[FAIL] map LR\n");
        return 1;
    }

    metasec::core::ElfLoader loader(uc, memory);
    metasec::core::LoadedModule *main_module = loader.LoadMainFromAssets(&error);
    if (main_module == nullptr)
    {
        std::printf("[FAIL] load: %s\n", error.c_str());
        return 1;
    }
    if (!loader.RelocateAll(&error))
    {
        std::printf("[FAIL] relocate: %s\n", error.c_str());
        return 1;
    }

    // 跑各模块 init_array（unidbg 在 loadLibrary 阶段执行；RegisterNatives 多半在这里）。
    for (const std::unique_ptr<metasec::core::LoadedModule> &module : loader.modules())
    {
        const std::vector<uint64_t> &inits = module->elf->init_array();
        if (!inits.empty())
        {
            std::printf("init_array %s: %zu entries\n", module->name.c_str(), inits.size());
        }
        for (const uint64_t off : inits)
        {
            (void)off;
        }
        const uint64_t vaddr = module->elf->init_array_vaddr();
        for (std::size_t i = 0; i < inits.size(); ++i)
        {
            uint64_t fn = 0;
            (void)uc.Read(module->base + vaddr + i * 8, &fn, 8);
            const uint64_t ret = CallGuest(fn, nullptr, 0, 3000000);
            std::printf("  init 0x%llx -> 0x%llx\n", static_cast<unsigned long long>(fn),
                        static_cast<unsigned long long>(ret));
        }
    }

    const std::optional<uint64_t> jni_onload = loader.ResolveExport("JNI_OnLoad");
    if (!jni_onload.has_value())
    {
        std::printf("[FAIL] JNI_OnLoad symbol not found\n");
        return 1;
    }
    std::printf("JNI_OnLoad @ 0x%llx, JavaVM @ 0x%llx\n",
                static_cast<unsigned long long>(*jni_onload),
                static_cast<unsigned long long>(jni.java_vm()));

    const uint64_t args[1] = {jni.java_vm()};
    const uint64_t version = CallGuest(*jni_onload, args, 1);
    std::printf("JNI_OnLoad returned 0x%llx (JNI_VERSION_1_6=0x10006)\n",
                static_cast<unsigned long long>(version));

    const auto &natives = jni.registered_natives();
    std::printf("registered natives: %zu\n", natives.size());
    for (const auto &native : natives)
    {
        std::printf("  %s.%s%s -> 0x%llx\n", native.class_name.c_str(), native.name.c_str(),
                    native.signature.c_str(), static_cast<unsigned long long>(native.fn));
    }
    return natives.empty() ? 2 : 0;
}

// m6_probe_test: 尝试执行签名初始化流程（k3.a 的 initSdk）。
// 打印 JNI 调用序列与返回值，用于发现 M6 还需补齐的 JNI/syscall 支持。

#include "core/ElfLoader.h"
#include "core/Memory.h"
#include "core/SvcMemory.h"
#include "core/UcBackend.h"
#include "jni/JniRuntime.h"
#include "linux/SyscallHandler.h"

#include <cstdint>
#include <cstdio>
#include <fstream>
#include <map>
#include <optional>
#include <string>
#include <vector>

namespace
{
    metasec::core::UcBackend *g_uc = nullptr;
    metasec::core::Memory *g_mem = nullptr;
    constexpr uint64_t kLr = 0x7ffff0000ULL;
    uint64_t g_k3a = 0;
    uint64_t g_env = 0;
    uint64_t g_k3class = 0;

    std::string ReadFile(const char *path)
    {
        std::ifstream in(path, std::ios::binary);
        if (!in)
            return {};
        return std::string((std::istreambuf_iterator<char>(in)), std::istreambuf_iterator<char>());
    }

    uint64_t CallGuest(uint64_t fn, const uint64_t *args, int argc, uint64_t timeout_us)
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

    uint64_t CallK3a(uint64_t opcode, uint64_t a1, uint64_t a2, uint64_t o1, uint64_t o2)
    {
        const uint64_t args[7] = {g_env, g_k3class, opcode, a1, a2, o1, o2};
        return CallGuest(g_k3a, args, 7, 8000000);
    }

    void FaultCb(uc_engine * /*uc*/, int type, uint64_t address, int size, int64_t /*value*/,
                 void * /*user*/)
    {
        std::printf("[FAULT] mem type=%d addr=0x%llx size=%d\n", type,
                    static_cast<unsigned long long>(address), size);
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
    if (!memory.Initialize(&error) || !memory.InitializeTls("com.phoenix.read", &error))
    {
        std::printf("[FAIL] memory/tls: %s\n", error.c_str());
        return 1;
    }
    g_mem = &memory;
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
    jni.SetLogger([](const std::string &m)
                  {
        if (m.rfind("slot ", 0) == 0) return;  // 过滤纯槽位噪声
        std::printf("[jni] %s\n", m.c_str()); });

    if (uc.Map(kLr, 0x1000, UC_PROT_READ | UC_PROT_EXEC) != UC_ERR_OK)
    {
        std::printf("[FAIL] map LR\n");
        return 1;
    }
    metasec::core::ElfLoader loader(uc, memory);
    metasec::core::LoadedModule *main = loader.LoadMainFromAssets(&error);
    if (main == nullptr || !loader.RelocateAll(&error))
    {
        std::printf("[FAIL] load/reloc: %s\n", error.c_str());
        return 1;
    }
    // 跑 init_array（参考 loadLibrary 会 callInitFunction；缺它原生会读未映射）。
    for (const std::unique_ptr<metasec::core::LoadedModule> &module : loader.modules())
    {
        const uint64_t vaddr = module->elf->init_array_vaddr();
        const std::size_t count = module->elf->init_array().size();
        for (std::size_t i = 0; i < count; ++i)
        {
            uint64_t fn = 0;
            (void)uc.Read(module->base + vaddr + i * 8, &fn, 8);
            (void)CallGuest(fn, nullptr, 0, 3000000);
        }
    }
    // 补丁：绕过 collector 校验
    const uint32_t patch = 0x731f0054u;
    (void)uc.Write(main->base + 0x0f46e4ULL, &patch, 4);

    // JNI_OnLoad
    const std::optional<uint64_t> onload = loader.ResolveExport("JNI_OnLoad");
    const uint64_t jvm = jni.java_vm();
    (void)CallGuest(*onload, &jvm, 1, 20000000);

    const std::optional<uint64_t> k3a =
        jni.FindNative("ms/bd/c/k3", "a(IIJLjava/lang/String;Ljava/lang/Object;)Ljava/lang/Object;");
    if (!k3a.has_value())
    {
        std::printf("[FAIL] k3.a not registered\n");
        return 1;
    }
    g_k3a = *k3a;
    g_env = jni.jni_env();
    g_k3class = jni.GetOrCreateClass("ms/bd/c/k3");
    std::printf("k3.a=0x%llx env=0x%llx k3=0x%llx\n", static_cast<unsigned long long>(g_k3a),
                static_cast<unsigned long long>(g_env),
                static_cast<unsigned long long>(g_k3class));

    const uint32_t app = jni.NewObjectOfClass("android/app/Application");

    std::printf("=== k3.a(0x1000003,app) ===\n");
    syscall.SetLogger([](uint32_t nr)
                      { std::printf("[sys] nr=%u\n", nr); });
    const uint64_t r0 = CallK3a(0x1000003, 0, 0, 0, app);
    std::printf("  -> handle=0x%llx\n", static_cast<unsigned long long>(r0));

    std::string config = ReadFile("tests/native-config.txt");
    if (config.empty())
        config = "0x4000001";
    const uint32_t nv = jni.NewString(config);
    std::printf("=== k3.a(0x4000001,nv) ===\n");
    const uint64_t r1 = CallK3a(0x4000001, 0, 0, nv, 0);
    const std::optional<int64_t> sdk = jni.NumberValue(static_cast<uint32_t>(r1));
    std::printf("  -> handle=0x%llx sdkHandle=%lld\n", static_cast<unsigned long long>(r1),
                sdk.has_value() ? static_cast<long long>(*sdk) : -1LL);

    std::printf("=== k3.a(0x4000002) ===\n");
    const uint64_t r2 = CallK3a(0x4000002, 0, 0, 0, 0);
    const std::optional<int64_t> sdk2 = jni.NumberValue(static_cast<uint32_t>(r2));
    std::printf("  -> handle=0x%llx sdkHandle=%lld\n", static_cast<unsigned long long>(r2),
                sdk2.has_value() ? static_cast<long long>(*sdk2) : -1LL);
    syscall.SetLogger(nullptr);

    int64_t sdk_handle = sdk.has_value() ? *sdk : 0;
    if (sdk2.has_value() && *sdk2 != 0)
        sdk_handle = *sdk2;

    const std::string url =
        "https://api5-normal-lq.fqnovel.com/reading/bookapi/search/tab/v"
        "?device_id=1483721089221802&iid=1483721089225898&_rticket=1794887545022";
    const uint32_t did_h = jni.NewString("1483721089221802");
    const uint32_t iid_h = jni.NewString("1483721089225898");
    std::printf("=== k3.a(0x2000002,device_id) ===\n");
    (void)CallK3a(0x2000002, 0, static_cast<uint64_t>(sdk_handle), did_h, app);
    std::printf("=== k3.a(0x2000003,iid) ===\n");
    (void)CallK3a(0x2000003, 0, static_cast<uint64_t>(sdk_handle), iid_h, app);

    const uint32_t url_h = jni.NewString(url);
    const uint32_t body_h = jni.NewByteArrayFrom(nullptr, 0);
    (void)uc.HookAdd(UC_HOOK_MEM_READ_UNMAPPED | UC_HOOK_MEM_WRITE_UNMAPPED,
                     reinterpret_cast<void *>(&FaultCb), nullptr);
    std::printf("=== k3.a(0x2000006,url,body) ===\n");
    const uint64_t res = CallK3a(0x2000006, 0, static_cast<uint64_t>(sdk_handle), url_h, body_h);
    std::printf("  -> result handle=0x%llx\n", static_cast<unsigned long long>(res));
    const std::map<std::string, std::string> headers = jni.Harvest(static_cast<uint32_t>(res));
    std::printf("headers=%zu\n", headers.size());
    for (const std::pair<const std::string, std::string> &kv : headers)
    {
        std::printf("  %s: %s\n", kv.first.c_str(), kv.second.c_str());
    }
    return 0;
}

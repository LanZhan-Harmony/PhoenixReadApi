// jni_unit_test: 直接驱动 JNIEnv 槽位跳板，验证对象模型与关键 JNI 函数。

#include "core/Memory.h"
#include "core/SvcMemory.h"
#include "core/UcBackend.h"
#include "jni/JniRuntime.h"
#include "linux/SyscallHandler.h"

#include <cstdint>
#include <cstdio>
#include <cstring>
#include <string>

namespace
{

    metasec::core::UcBackend *g_uc = nullptr;
    metasec::jni::JniRuntime *g_jni = nullptr;
    uint64_t g_sentinel = 0x31000000;

    // 设置寄存器并执行某槽位跳板（svc #N; ret 两条指令）。
    uint64_t CallSlot(uint64_t byte_offset, uint64_t x0, uint64_t x1, uint64_t x2, uint64_t x3,
                      uint64_t x4)
    {
        const std::optional<uint64_t> stub = g_jni->SlotStub(byte_offset);
        if (!stub.has_value())
        {
            return 0xFFFFFFFFFFFFFFFFULL;
        }
        (void)g_uc->RegWrite(UC_ARM64_REG_X0, x0);
        (void)g_uc->RegWrite(UC_ARM64_REG_X1, x1);
        (void)g_uc->RegWrite(UC_ARM64_REG_X2, x2);
        (void)g_uc->RegWrite(UC_ARM64_REG_X3, x3);
        (void)g_uc->RegWrite(UC_ARM64_REG_X4, x4);
        (void)g_uc->RegWrite(UC_ARM64_REG_LR, g_sentinel);
        (void)g_uc->EmuStart(*stub, *stub + 8, 0, 2);
        return g_uc->RegReadOr(UC_ARM64_REG_X0, 0);
    }

    std::string ReadCStr(uint64_t addr)
    {
        std::string s;
        for (int i = 0; i < 256; ++i)
        {
            uint8_t c = 0;
            (void)g_uc->Read(addr + i, &c, 1);
            if (c == 0)
                break;
            s.push_back(static_cast<char>(c));
        }
        return s;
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
    metasec::core::SvcMemory svc(uc);
    if (!svc.Initialize(&error))
    {
        std::printf("[FAIL] svc mem: %s\n", error.c_str());
        return 1;
    }
    metasec::linux::SyscallHandler syscall(uc, memory);
    if (!syscall.Install(&error))
    {
        std::printf("[FAIL] syscall install: %s\n", error.c_str());
        return 1;
    }
    syscall.set_svc_memory(&svc);

    metasec::jni::JniRuntime jni(uc, memory, svc);
    if (!jni.Initialize(&error))
    {
        std::printf("[FAIL] jni init: %s\n", error.c_str());
        return 1;
    }
    g_jni = &jni;
    const uint64_t env = jni.jni_env();

    // 暂存区：0x30000000 放字符串/原生方法表。
    constexpr uint64_t kData = 0x30000000;
    if (uc.Map(kData, 0x1000, UC_PROT_ALL) != UC_ERR_OK ||
        uc.Map(g_sentinel, 0x1000, UC_PROT_ALL) != UC_ERR_OK)
    {
        std::printf("[FAIL] map data\n");
        return 1;
    }

    int failures = 0;
    const auto check = [&](const char *name, bool ok, const char *detail)
    {
        std::printf("%s %-22s %s\n", ok ? "[ OK ]" : "[FAIL]", name, detail);
        if (!ok)
            ++failures;
    };

    // 1) NewStringUTF("hello")
    const char *hello = "hello";
    (void)uc.Write(kData, hello, 6);
    const uint64_t str = CallSlot(0x538, env, kData, 0, 0, 0);
    check("NewStringUTF", str != 0, "");

    // 2) GetStringUTFLength == 5
    const uint64_t len = CallSlot(0x540, env, str, 0, 0, 0);
    check("GetStringUTFLength", len == 5, "");

    // 3) GetStringUTFChars -> "hello"
    const uint64_t chars = CallSlot(0x548, env, str, 0, 0, 0);
    const std::string roundtrip = ReadCStr(chars);
    check("GetStringUTFChars", roundtrip == "hello", roundtrip.c_str());

    // 4) NewByteArray(4) + GetArrayLength == 4
    const uint64_t arr = CallSlot(0x580, env, 4, 0, 0, 0);
    const uint64_t alen = CallSlot(0x558, env, arr, 0, 0, 0);
    check("NewByteArray/Length", alen == 4, "");

    // 5) FindClass("ms/bd/c/k3")
    constexpr uint64_t kName = 0x30000200;
    const char *k3name = "ms/bd/c/k3";
    (void)uc.Write(kName, k3name, 11);
    const uint64_t k3 = CallSlot(0x30, env, kName, 0, 0, 0);
    check("FindClass(k3)", k3 != 0, "");

    // 6) RegisterNatives(k3, [{a, sig, 0x1234}], 1)
    constexpr uint64_t kMethodName = 0x30000300;
    constexpr uint64_t kSig = 0x30000400;
    constexpr uint64_t kMethods = 0x30000500;
    const char *mname = "a";
    const char *sig = "(IIJLjava/lang/String;Ljava/lang/Object;)Ljava/lang/Object;";
    (void)uc.Write(kMethodName, mname, 2);
    (void)uc.Write(kSig, sig, std::strlen(sig) + 1);
    const uint64_t fn = 0x1234;
    (void)uc.Write(kMethods, &kMethodName, 8);
    (void)uc.Write(kMethods + 8, &kSig, 8);
    (void)uc.Write(kMethods + 16, &fn, 8);
    (void)CallSlot(0x6b8, env, k3, kMethods, 1, 0);
    const std::optional<uint64_t> native_fn = jni.FindNative("ms/bd/c/k3", std::string(mname) + sig);
    check("RegisterNatives->find", native_fn.has_value() && *native_fn == 0x1234, "");

    std::printf(failures == 0 ? "ALL OK\n" : "FAILURES=%d\n", failures);
    return failures == 0 ? 0 : 1;
}

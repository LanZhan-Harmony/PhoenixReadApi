#pragma once

#include <cstdint>
#include <map>
#include <string>
#include <string_view>
#include <vector>

#include "core/ElfLoader.h"
#include "core/Memory.h"
#include "core/SvcMemory.h"
#include "core/UcBackend.h"
#include "jni/JniRuntime.h"
#include "linux/SyscallHandler.h"

namespace metasec::signer
{

    // 一次 emulator 会话：加载 libmetasec_ml.so + 依赖、初始化 JNI、执行 JNI_OnLoad
    // 与 initSdk，并对外提供 Sign(url, body) -> 6 个签名头。
    class SignerEngine final
    {
    public:
        SignerEngine();
        ~SignerEngine();

        SignerEngine(const SignerEngine &) = delete;
        SignerEngine &operator=(const SignerEngine &) = delete;

        [[nodiscard]] bool Initialize(std::string_view config, std::string *error);
        [[nodiscard]] bool Sign(std::string_view url, const std::vector<uint8_t> &body,
                                std::map<std::string, std::string> *headers, std::string *error);

    private:
        uint64_t CallGuest(uint64_t fn, const uint64_t *args, int argc, uint64_t timeout_us);
        uint64_t CallK3a(uint64_t opcode, uint64_t a1, uint64_t a2, uint64_t o1, uint64_t o2);

        static void MemcpyHookCb(uc_engine *uc, uint64_t address, uint32_t size, void *user);
        void OnMemcpyHook();
        int PatchEmulatorStatus();

        core::UcBackend uc_;
        core::Memory memory_;
        core::SvcMemory svc_;
        linux::SyscallHandler syscall_;
        jni::JniRuntime jni_;
        core::ElfLoader loader_;

        bool initialized_ = false;
        uint64_t k3a_ = 0;
        uint64_t env_ = 0;
        uint64_t k3class_ = 0;
        uint64_t app_ = 0;
        int64_t sdk_handle_ = 0;
        uint64_t main_base_ = 0;
        uint64_t main_size_ = 0;
        bool signing_active_ = false;

        // A1：device_id/iid 未变化时跳过重复的 0x2000002/0x2000003 设备上下文设置。
        // 默认开启（省约 20% 耗时）；设环境变量 METASEC_SKIP_REDUNDANT_SET=0 可回退为每轮都设置。
        bool skip_redundant_set_ = true;
        bool device_context_set_ = false;
        std::string last_device_id_;
        std::string last_iid_;
    };

} // namespace metasec::signer

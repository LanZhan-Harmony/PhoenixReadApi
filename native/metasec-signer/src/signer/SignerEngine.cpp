#include "signer/SignerEngine.h"

#include <cstdlib>
#include <cstring>
#include <optional>
#include <string>

#include "core/Memory.h"
#include "core/Profile.h"
#include "unicorn.h"

namespace metasec::signer
{
    namespace
    {

        constexpr uint64_t kLr = core::kReturnAddress; // 0x7ffff0000
        constexpr const char *kK3aSignature = "a(IIJLjava/lang/String;Ljava/lang/Object;)Ljava/lang/Object;";

        // medusa device-status patch 常量（对齐参考 installDeviceStatusPatch）。
        constexpr uint8_t kSignKeyTail[4] = {0x26, 0xe9, 0x48, 0x9d};
        constexpr uint8_t kEmuStatus[] = {0xa2, 0x01, 0x04, 'n', 'o', 'n', 'e',
                                          0xa8, 0x01, 0xf2, 0x05};
        constexpr std::size_t kStatusByte = 9;
        constexpr uint8_t kDeviceStatusByte = 0xe2; // zigzag(369)

        std::size_t FindPattern(const std::vector<uint8_t> &data, const uint8_t *pattern,
                                std::size_t pattern_len, std::size_t from)
        {
            if (pattern_len == 0 || data.size() < pattern_len)
            {
                return std::string::npos;
            }
            for (std::size_t i = from; i + pattern_len <= data.size(); ++i)
            {
                if (std::memcmp(data.data() + i, pattern, pattern_len) == 0)
                {
                    return i;
                }
            }
            return std::string::npos;
        }

        std::string PercentSafe(std::string_view url, std::string_view key)
        {
            const std::size_t q = url.find('?');
            if (q == std::string_view::npos)
            {
                return {};
            }
            std::string_view query = url.substr(q + 1);
            std::size_t pos = 0;
            while (pos <= query.size())
            {
                const std::size_t amp = query.find('&', pos);
                std::string_view pair = query.substr(pos, amp == std::string_view::npos ? std::string_view::npos : amp - pos);
                const std::size_t eq = pair.find('=');
                if (eq != std::string_view::npos && pair.substr(0, eq) == key)
                {
                    return std::string(pair.substr(eq + 1));
                }
                if (amp == std::string_view::npos)
                {
                    break;
                }
                pos = amp + 1;
            }
            return {};
        }

    } // namespace

    SignerEngine::SignerEngine()
        : memory_(uc_),
          svc_(uc_),
          syscall_(uc_, memory_),
          jni_(uc_, memory_, svc_),
          loader_(uc_, memory_)
    {
        const char *skip = std::getenv("METASEC_SKIP_REDUNDANT_SET");
        skip_redundant_set_ = !(skip != nullptr && skip[0] == '0' && skip[1] == '\0');
    }

    SignerEngine::~SignerEngine() = default;

    uint64_t SignerEngine::CallGuest(uint64_t fn, const uint64_t *args, int argc,
                                     uint64_t timeout_us)
    {
        for (int i = 0; i < argc; ++i)
        {
            (void)uc_.RegWrite(UC_ARM64_REG_X0 + i, args[i]);
        }
        (void)uc_.RegWrite(UC_ARM64_REG_LR, kLr);
        (void)uc_.RegWrite(UC_ARM64_REG_SP, memory_.sp());
        (void)uc_.EmuStart(fn, kLr, timeout_us, 0);
        return uc_.RegReadOr(UC_ARM64_REG_X0, 0);
    }

    uint64_t SignerEngine::CallK3a(uint64_t opcode, uint64_t a1, uint64_t a2, uint64_t o1,
                                   uint64_t o2)
    {
        const uint64_t args[7] = {env_, k3class_, opcode, a1, a2, o1, o2};
        if (core::profile::enabled)
        {
            const uint64_t t0 = core::profile::NowNs();
            const uint64_t result = CallGuest(k3a_, args, 7, 20000000);
            core::profile::RecordCall(static_cast<uint32_t>(opcode),
                                      core::profile::NowNs() - t0);
            return result;
        }
        return CallGuest(k3a_, args, 7, 20000000);
    }

    void SignerEngine::MemcpyHookCb(uc_engine * /*uc*/, uint64_t /*address*/, uint32_t /*size*/,
                                    void *user)
    {
        static_cast<SignerEngine *>(user)->OnMemcpyHook();
    }

    void SignerEngine::OnMemcpyHook()
    {
        if (!signing_active_)
        {
            return;
        }
        uint64_t x2 = 0;
        uint64_t x1 = 0;
        (void)uc_.RegRead(UC_ARM64_REG_X2, &x2);
        if (x2 != 4)
        {
            return;
        }
        (void)uc_.RegRead(UC_ARM64_REG_X1, &x1);
        uint8_t tail[4] = {0};
        if (uc_.Read(x1, tail, sizeof(tail)) != UC_ERR_OK)
        {
            return;
        }
        if (std::memcmp(tail, kSignKeyTail, sizeof(kSignKeyTail)) != 0)
        {
            return;
        }
        (void)PatchEmulatorStatus();
    }

    int SignerEngine::PatchEmulatorStatus()
    {
        int patched = 0;
        for (const auto &[base, region] : memory_.regions())
        {
            if ((region.prot & UC_PROT_WRITE) == 0 || region.size == 0 ||
                region.size > (64ULL << 20))
            {
                continue;
            }
            bool in_module = false;
            for (const std::unique_ptr<core::LoadedModule> &module : loader_.modules())
            {
                if (base >= module->base && base < module->base + module->size)
                {
                    in_module = true;
                    break;
                }
            }
            if (in_module)
            {
                continue;
            }
            std::vector<uint8_t> buffer(region.size);
            if (uc_.Read(base, buffer.data(), region.size) != UC_ERR_OK)
            {
                continue;
            }
            std::size_t at = 0;
            while ((at = FindPattern(buffer, kEmuStatus, sizeof(kEmuStatus), at)) !=
                   std::string::npos)
            {
                const uint8_t device = kDeviceStatusByte;
                (void)uc_.Write(base + at + kStatusByte, &device, 1);
                ++patched;
                ++at;
            }
        }
        return patched;
    }

    bool SignerEngine::Initialize(std::string_view config, std::string *error)
    {
        const auto fail = [error](const std::string &message)
        {
            if (error != nullptr)
            {
                *error = message;
            }
            return false;
        };

        std::string err;
        if (!uc_.Open(UC_ARCH_ARM64, UC_MODE_ARM, &err))
        {
            return fail("uc_open: " + err);
        }
        if (!memory_.Initialize(&err) || !memory_.InitializeTls("com.phoenix.read", &err))
        {
            return fail("memory/tls: " + err);
        }
        if (!svc_.Initialize(&err))
        {
            return fail("svc: " + err);
        }
        if (!syscall_.Install(&err))
        {
            return fail("syscall: " + err);
        }
        syscall_.set_svc_memory(&svc_);
        if (!jni_.Initialize(&err))
        {
            return fail("jni: " + err);
        }
        if (uc_.Map(kLr, 0x1000, UC_PROT_READ | UC_PROT_EXEC) != UC_ERR_OK)
        {
            return fail("map lr");
        }

        core::LoadedModule *main = loader_.LoadMainFromAssets(&err);
        if (main == nullptr || !loader_.RelocateAll(&err))
        {
            return fail("load/relocate: " + err);
        }

        // 跑各模块 init_array（缺它原生会读未映射内存）。
        for (const std::unique_ptr<core::LoadedModule> &module : loader_.modules())
        {
            const uint64_t vaddr = module->elf->init_array_vaddr();
            const std::size_t count = module->elf->init_array().size();
            for (std::size_t i = 0; i < count; ++i)
            {
                uint64_t fn = 0;
                (void)uc_.Read(module->base + vaddr + i * 8, &fn, 8);
                (void)CallGuest(fn, nullptr, 0, 3000000);
            }
        }

        // 补丁：绕过 collector 校验，强制走签名头生成分支。
        const uint32_t patch = 0x731f0054u;
        (void)uc_.Write(main->base + 0x0f46e4ULL, &patch, 4);
        main_base_ = main->base;
        main_size_ = main->size;
        // 注册 medusa device-status 补丁的 memcpy 代码钩子。
        const uint64_t memcpy_addr = main->base + 0x3a0840ULL;
        (void)uc_.HookAdd(UC_HOOK_CODE, reinterpret_cast<void *>(&SignerEngine::MemcpyHookCb), this,
                          memcpy_addr, memcpy_addr);

        const std::optional<uint64_t> onload = loader_.ResolveExport("JNI_OnLoad");
        if (!onload.has_value())
        {
            return fail("JNI_OnLoad symbol not found");
        }
        const uint64_t jvm = jni_.java_vm();
        (void)CallGuest(*onload, &jvm, 1, 20000000);

        const std::optional<uint64_t> k3a = jni_.FindNative("ms/bd/c/k3", kK3aSignature);
        if (!k3a.has_value())
        {
            return fail("k3.a native not registered");
        }
        k3a_ = *k3a;
        env_ = jni_.jni_env();
        k3class_ = jni_.GetOrCreateClass("ms/bd/c/k3");
        app_ = jni_.NewObjectOfClass("android/app/Application");

        // initSdk：0x1000003 绑定 app 上下文；0x4000001 处理 config；0x4000002 取 sdkHandle。
        (void)CallK3a(0x1000003, 0, 0, 0, app_);
        const uint32_t nv = jni_.NewString(config);
        const uint64_t r1 = CallK3a(0x4000001, 0, 0, nv, 0);
        const uint64_t r2 = CallK3a(0x4000002, 0, 0, 0, 0);
        const std::optional<int64_t> s2 = jni_.NumberValue(static_cast<uint32_t>(r2));
        const std::optional<int64_t> s1 = jni_.NumberValue(static_cast<uint32_t>(r1));
        if (s2.has_value() && *s2 != 0)
        {
            sdk_handle_ = *s2;
        }
        else if (s1.has_value())
        {
            sdk_handle_ = *s1;
        }
        if (sdk_handle_ == 0)
        {
            return fail("initSdk failed: sdkHandle == 0");
        }
        initialized_ = true;
        return true;
    }

    bool SignerEngine::Sign(std::string_view url, const std::vector<uint8_t> &body,
                            std::map<std::string, std::string> *headers, std::string *error)
    {
        if (!initialized_)
        {
            if (error != nullptr)
            {
                *error = "engine not initialized";
            }
            return false;
        }
        jni_.ResetScratch();

        std::string device_id = PercentSafe(url, "device_id");
        std::string iid = PercentSafe(url, "iid");
        // A1：仅当首签或 device_id/iid 变化时才重复设置设备上下文（0x2000002/0x2000003）。
        const bool need_set = !skip_redundant_set_ || !device_context_set_ ||
                              device_id != last_device_id_ || iid != last_iid_;
        if (need_set)
        {
            const uint32_t did = jni_.NewString(device_id);
            const uint32_t iid_h = jni_.NewString(iid);
            (void)CallK3a(0x2000002, 0, static_cast<uint64_t>(sdk_handle_), did, app_);
            (void)CallK3a(0x2000003, 0, static_cast<uint64_t>(sdk_handle_), iid_h, app_);
            last_device_id_ = device_id;
            last_iid_ = iid;
            device_context_set_ = true;
        }

        const uint32_t url_h = jni_.NewString(url);
        const uint32_t body_h = jni_.NewByteArrayFrom(body.data(), static_cast<int>(body.size()));
        signing_active_ = true;
        const uint64_t result =
            CallK3a(0x2000006, 0, static_cast<uint64_t>(sdk_handle_), url_h, body_h);
        signing_active_ = false;

        *headers = jni_.Harvest(static_cast<uint32_t>(result));
        if (headers->empty())
        {
            if (error != nullptr)
            {
                *error = "getFeatureHash returned no headers";
            }
            return false;
        }
        return true;
    }

} // namespace metasec::signer

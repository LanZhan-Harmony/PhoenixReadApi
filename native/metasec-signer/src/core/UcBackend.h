#pragma once

#include <cstddef>
#include <cstdint>
#include <string>
#include <vector>

#include "unicorn.h"

namespace metasec::core
{

    // Unicorn 引擎的 RAII 封装：统一收敛 uc_* 调用、错误处理与生命周期。
    // 线程安全由上层（Signer 实例锁）保证，本类自身不做同步。
    class UcBackend final
    {
    public:
        UcBackend() = default;
        ~UcBackend();

        UcBackend(const UcBackend &) = delete;
        UcBackend &operator=(const UcBackend &) = delete;
        UcBackend(UcBackend &&) noexcept;
        UcBackend &operator=(UcBackend &&) noexcept;

        [[nodiscard]] bool Open(uc_arch arch, uc_mode mode, std::string *error);
        void Close();

        [[nodiscard]] uc_engine *raw() const { return engine_; }
        [[nodiscard]] bool valid() const { return engine_ != nullptr; }

        [[nodiscard]] uc_err Map(uint64_t addr, uint64_t size, uint32_t prot);
        [[nodiscard]] uc_err Protect(uint64_t addr, uint64_t size, uint32_t prot);
        [[nodiscard]] uc_err Unmap(uint64_t addr, uint64_t size);
        [[nodiscard]] uc_err Read(uint64_t addr, void *out, uint64_t size);
        [[nodiscard]] uc_err Write(uint64_t addr, const void *in, uint64_t size);

        [[nodiscard]] uc_err RegRead(int regid, uint64_t *out);
        [[nodiscard]] uc_err RegWrite(int regid, uint64_t value);
        [[nodiscard]] uint64_t RegReadOr(int regid, uint64_t fallback);

        [[nodiscard]] uc_err EmuStart(uint64_t begin, uint64_t until, uint64_t timeout = 0,
                                      uint64_t count = 0);
        void Stop();

        // 通用 hook 注册（callback 以 void* 传入，符合 uc_hook_add 签名）。
        [[nodiscard]] uc_err HookAdd(int type, void *callback, void *user, uint64_t begin = 1,
                                     uint64_t end = 0);

        [[nodiscard]] uc_context *ContextAlloc();
        [[nodiscard]] uc_err ContextSave(uc_context *context);
        [[nodiscard]] uc_err ContextRestore(uc_context *context);
        void ContextFree(uc_context *context);

        // ARM64 页大小固定 4KB。
        [[nodiscard]] uint64_t PageSize() const { return 0x1000; }

        static const char *ErrorName(uc_err err);

    private:
        uc_engine *engine_ = nullptr;
        std::vector<uc_hook> hooks_;
    };

} // namespace metasec::core

#include "core/UcBackend.h"

#include <utility>

#include "core/Profile.h"

namespace metasec::core
{

    UcBackend::~UcBackend() { Close(); }

    UcBackend::UcBackend(UcBackend &&other) noexcept
        : engine_(other.engine_), hooks_(std::move(other.hooks_))
    {
        other.engine_ = nullptr;
    }

    UcBackend &UcBackend::operator=(UcBackend &&other) noexcept
    {
        if (this != &other)
        {
            Close();
            engine_ = other.engine_;
            hooks_ = std::move(other.hooks_);
            other.engine_ = nullptr;
        }
        return *this;
    }

    bool UcBackend::Open(uc_arch arch, uc_mode mode, std::string *error)
    {
        Close();
        uc_engine *engine = nullptr;
        const uc_err err = uc_open(arch, mode, &engine);
        if (err != UC_ERR_OK)
        {
            if (error != nullptr)
            {
                *error = std::string("uc_open failed: ") + ErrorName(err);
            }
            return false;
        }
        engine_ = engine;
        return true;
    }

    void UcBackend::Close()
    {
        if (engine_ != nullptr)
        {
            uc_close(engine_);
            engine_ = nullptr;
        }
        hooks_.clear();
    }

    uc_err UcBackend::Map(uint64_t addr, uint64_t size, uint32_t prot)
    {
        return uc_mem_map(engine_, addr, size, prot);
    }

    uc_err UcBackend::Protect(uint64_t addr, uint64_t size, uint32_t prot)
    {
        return uc_mem_protect(engine_, addr, size, prot);
    }

    uc_err UcBackend::Unmap(uint64_t addr, uint64_t size)
    {
        return uc_mem_unmap(engine_, addr, size);
    }

    uc_err UcBackend::Read(uint64_t addr, void *out, uint64_t size)
    {
        return uc_mem_read(engine_, addr, out, size);
    }

    uc_err UcBackend::Write(uint64_t addr, const void *in, uint64_t size)
    {
        return uc_mem_write(engine_, addr, in, size);
    }

    uc_err UcBackend::RegRead(int regid, uint64_t *out)
    {
        return uc_reg_read(engine_, regid, out);
    }

    uc_err UcBackend::RegWrite(int regid, uint64_t value)
    {
        return uc_reg_write(engine_, regid, &value);
    }

    uint64_t UcBackend::RegReadOr(int regid, uint64_t fallback)
    {
        uint64_t value = 0;
        if (uc_reg_read(engine_, regid, &value) != UC_ERR_OK)
        {
            return fallback;
        }
        return value;
    }

    uc_err UcBackend::EmuStart(uint64_t begin, uint64_t until, uint64_t timeout, uint64_t count)
    {
        if (profile::enabled)
        {
            const uint64_t t0 = profile::NowNs();
            const uc_err err = uc_emu_start(engine_, begin, until, timeout, count);
            profile::emu_ns += profile::NowNs() - t0;
            ++profile::emu_calls;
            return err;
        }
        return uc_emu_start(engine_, begin, until, timeout, count);
    }

    void UcBackend::Stop() { uc_emu_stop(engine_); }

    uc_err UcBackend::HookAdd(int type, void *callback, void *user, uint64_t begin,
                              uint64_t end)
    {
        uc_hook hook = 0;
        const uc_err err =
            uc_hook_add(engine_, &hook, type, callback, user, begin, end);
        if (err == UC_ERR_OK)
        {
            hooks_.push_back(hook);
        }
        return err;
    }

    uc_context *UcBackend::ContextAlloc()
    {
        uc_context *context = nullptr;
        if (uc_context_alloc(engine_, &context) != UC_ERR_OK)
        {
            return nullptr;
        }
        return context;
    }

    uc_err UcBackend::ContextSave(uc_context *context)
    {
        return uc_context_save(engine_, context);
    }

    uc_err UcBackend::ContextRestore(uc_context *context)
    {
        return uc_context_restore(engine_, context);
    }

    void UcBackend::ContextFree(uc_context *context)
    {
        if (context != nullptr)
        {
            uc_context_free(context);
        }
    }

    const char *UcBackend::ErrorName(uc_err err)
    {
        switch (err)
        {
        case UC_ERR_OK:
            return "OK";
        case UC_ERR_NOMEM:
            return "NOMEM";
        case UC_ERR_ARCH:
            return "ARCH";
        case UC_ERR_HANDLE:
            return "HANDLE";
        case UC_ERR_MODE:
            return "MODE";
        case UC_ERR_VERSION:
            return "VERSION";
        case UC_ERR_READ_UNMAPPED:
            return "READ_UNMAPPED";
        case UC_ERR_WRITE_UNMAPPED:
            return "WRITE_UNMAPPED";
        case UC_ERR_FETCH_UNMAPPED:
            return "FETCH_UNMAPPED";
        case UC_ERR_HOOK:
            return "HOOK";
        case UC_ERR_INSN_INVALID:
            return "INSN_INVALID";
        case UC_ERR_MAP:
            return "MAP";
        case UC_ERR_WRITE_PROT:
            return "WRITE_PROT";
        case UC_ERR_READ_PROT:
            return "READ_PROT";
        case UC_ERR_FETCH_PROT:
            return "FETCH_PROT";
        case UC_ERR_ARG:
            return "ARG";
        default:
            return "UC_ERR";
        }
    }

} // namespace metasec::core

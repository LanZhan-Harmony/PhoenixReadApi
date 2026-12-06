#include "core/Memory.h"

#include <cstring>

#include "core/Profile.h"
#include "unicorn.h"

namespace metasec::core
{

    Memory::Memory(UcBackend &backend) : backend_(backend) {}

    bool Memory::Initialize(std::string *error)
    {
        const uint64_t stack_size =
            static_cast<uint64_t>(kMainStackPage + kMaxThreads * kThreadStackPage) * kPageSize;
        const uint64_t stack_start = kStackBase - stack_size;
        if (backend_.Map(stack_start, stack_size, UC_PROT_READ | UC_PROT_WRITE) != UC_ERR_OK)
        {
            if (error != nullptr)
            {
                *error = "failed to map stack region";
            }
            return false;
        }
        regions_[stack_start] = MemoryRegion{stack_size, UC_PROT_READ | UC_PROT_WRITE};
        sp_ = kStackBase;
        // 主线程栈下界：栈区顶部的主线程切片。
        stack_low_ = kStackBase - static_cast<uint64_t>(kMainStackPage) * kPageSize;
        return true;
    }

    uc_err Memory::MapRegion(uint64_t addr, uint64_t size, uint32_t prot)
    {
        const uc_err err = backend_.Map(addr, size, prot);
        if (err == UC_ERR_OK)
        {
            regions_[addr] = MemoryRegion{size, prot};
            if (profile::enabled)
            {
                profile::mapped_bytes += size;
            }
        }
        return err;
    }

    uc_err Memory::UnmapRegion(uint64_t addr, uint64_t size)
    {
        const uc_err err = backend_.Unmap(addr, size);
        if (err != UC_ERR_OK)
        {
            return err;
        }
        if (profile::enabled && profile::mapped_bytes >= size)
        {
            profile::mapped_bytes -= size;
        }
        // 简化：删除被完全覆盖/精确匹配的区域条目。部分重叠在 M3 细化。
        for (auto it = regions_.begin(); it != regions_.end();)
        {
            const uint64_t base = it->first;
            const uint64_t end = base + it->second.size;
            if (base >= addr && end <= addr + size)
            {
                it = regions_.erase(it);
            }
            else
            {
                ++it;
            }
        }
        return UC_ERR_OK;
    }

    uint64_t Memory::AllocateMapAddress(uint64_t mask, uint64_t size)
    {
        const uint64_t alignment = mask != 0 ? (mask + 1) : kPageSize;
        uint64_t addr = AlignUp(mmap_base_, kPageSize);
        // 在已有区域之间寻找足够大的空洞。
        for (const auto &entry : regions_)
        {
            const uint64_t base = entry.first;
            const uint64_t end = base + entry.second.size;
            if (addr + size <= base)
            {
                break; // 当前候选在区域之前，可容纳
            }
            if (addr < end)
            {
                addr = AlignUp(end, kPageSize);
            }
        }
        addr = AlignUp(addr, alignment);
        mmap_base_ = addr + size;
        return addr;
    }

    uint64_t Memory::AllocateStack(uint64_t size)
    {
        uint64_t aligned = AlignUp(size, 16);
        if (aligned == 0)
        {
            aligned = 16;
        }
        if (sp_ < stack_low_ + aligned)
        {
            // 越界，返回 0 表示失败（调用方应处理）。
            return 0;
        }
        sp_ -= aligned;
        return sp_;
    }

    uint64_t Memory::WriteStackBytes(const void *data, uint64_t size)
    {
        const uint64_t addr = AllocateStack(size);
        if (addr == 0)
        {
            return 0;
        }
        (void)backend_.Write(addr, data, size);
        return addr;
    }

    uint64_t Memory::WriteStackString(std::string_view text)
    {
        const uint64_t need = text.size() + 1;
        const uint64_t addr = AllocateStack(AlignUp(need, 16));
        if (addr == 0)
        {
            return 0;
        }
        (void)backend_.Write(addr, text.data(), text.size());
        const uint8_t zero = 0;
        (void)backend_.Write(addr + text.size(), &zero, 1);
        return addr;
    }

    bool Memory::InitializeTls(std::string_view process_name, std::string *error)
    {
        (void)error;
        const auto write_long = [this](uint64_t addr, uint64_t value)
        {
            (void)backend_.Write(addr, &value, sizeof(value));
        };
        // pthread_internal_t（此处只需 tid 字段）
        const uint64_t thread = AllocateStack(0x400);
        const uint32_t pid = 0x1234;
        (void)backend_.Write(thread + 16, &pid, sizeof(pid));
        // __stack_chk_guard（0 即可：读写同一值，栈保护校验通过）
        const uint64_t guard = AllocateStack(16);
        const uint64_t zero = 0;
        (void)backend_.Write(guard, &zero, sizeof(zero));
        // program name
        const uint64_t program_name = WriteStackString(process_name);
        const uint64_t program_name_ptr = AllocateStack(8);
        write_long(program_name_ptr, program_name);
        // auxv: [AT_RANDOM=25 -> guard][AT_PAGESZ=6 -> 0x1000][AT_NULL=0]
        const uint64_t auxv = AllocateStack(0x100);
        write_long(auxv + 0, 25);
        write_long(auxv + 8, guard);
        write_long(auxv + 16, 6);
        write_long(auxv + 24, kPageSize);
        write_long(auxv + 32, 0);
        write_long(auxv + 40, 0);
        // environ
        const char *env_strings[] = {"ANDROID_DATA=/data", "ANDROID_ROOT=/system",
                                     "PATH=/sbin:/vendor/bin:/system/bin"};
        const int env_count = 3;
        const uint64_t env_block = AllocateStack(static_cast<uint64_t>(env_count + 1) * 8);
        for (int i = 0; i < env_count; ++i)
        {
            write_long(env_block + static_cast<uint64_t>(i) * 8, WriteStackString(env_strings[i]));
        }
        write_long(env_block + static_cast<uint64_t>(env_count) * 8, 0);
        // argv
        const uint64_t argv_block = AllocateStack(0x100);
        write_long(argv_block + 0, 0);
        write_long(argv_block + 8, program_name_ptr);
        write_long(argv_block + 16, env_block);
        write_long(argv_block + 24, auxv);
        // TLS block：thread / errno / argv
        tls_ = AllocateStack(0x200);
        write_long(tls_ + 8, thread);
        write_long(tls_ + 16, 0); // errno
        write_long(tls_ + 24, argv_block);
        (void)backend_.RegWrite(UC_ARM64_REG_TPIDR_EL0, tls_);
        sp_ &= ~static_cast<uint64_t>(15);
        return true;
    }

} // namespace metasec::core

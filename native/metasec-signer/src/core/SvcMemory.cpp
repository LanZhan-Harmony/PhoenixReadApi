#include "core/SvcMemory.h"

#include <utility>

#include "core/Memory.h" // AlignUp

namespace metasec::core
{

    SvcMemory::SvcMemory(UcBackend &backend) : backend_(backend) {}

    bool SvcMemory::Initialize(std::string *error)
    {
        // 代码桩与数据表都要可读/可写/可执行。
        if (backend_.Map(base_, size_, UC_PROT_READ | UC_PROT_WRITE | UC_PROT_EXEC) != UC_ERR_OK)
        {
            if (error != nullptr)
            {
                *error = "failed to map SVC memory region";
            }
            return false;
        }
        cursor_ = base_;
        return true;
    }

    uint64_t SvcMemory::Allocate(uint64_t size, uint64_t align)
    {
        cursor_ = AlignUp(cursor_, align);
        const uint64_t addr = cursor_;
        cursor_ += AlignUp(size, 8);
        if (cursor_ > base_ + size_)
        {
            return 0; // 越界
        }
        return addr;
    }

    uint64_t SvcMemory::Register(SvcHandler handler)
    {
        const uint32_t svc_number = next_svc_++;
        const uint64_t stub = Allocate(8, 8);
        if (stub == 0)
        {
            return 0;
        }
        const uint32_t code[2] = {
            0xd4000001u | (svc_number << 5), // svc #svc_number
            0xd65f03c0u                      // ret
        };
        (void)backend_.Write(stub, code, sizeof(code));
        table_[svc_number] = std::move(handler);
        return stub;
    }

    bool SvcMemory::Invoke(uint32_t svc_number, UcBackend &backend)
    {
        const auto it = table_.find(svc_number);
        if (it == table_.end())
        {
            return false;
        }
        it->second(backend);
        return true;
    }

} // namespace metasec::core

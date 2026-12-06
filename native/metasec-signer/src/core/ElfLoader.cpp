#include "core/ElfLoader.h"

#include <utility>

#include "core/EmbeddedAssets.h"

namespace metasec::core
{

    ElfLoader::ElfLoader(UcBackend &backend, Memory &memory)
        : backend_(backend), memory_(memory) {}

    std::optional<std::span<const uint8_t>> ElfLoader::ResolveAsset(
        std::string_view name) const
    {
        if (name == "libc.so")
        {
            return assets::Libc();
        }
        if (name == "libm.so")
        {
            return assets::Libm();
        }
        if (name == "libdl.so")
        {
            return assets::Libdl();
        }
        if (name == "liblog.so")
        {
            return assets::Liblog();
        }
        if (name == "libmetasec_ml.so")
        {
            return assets::LibmetasecMl();
        }
        return std::nullopt; // libandroid.so / libc++.so 等资源缺失，跳过
    }

    LoadedModule *ElfLoader::LoadLibrary(std::string_view name, std::span<const uint8_t> data,
                                         std::string *error)
    {
        const auto found = by_name_.find(name);
        if (found != by_name_.end())
        {
            return found->second;
        }

        std::expected<ElfFile, std::string> parsed = ElfFile::Parse(data, name);
        if (!parsed.has_value())
        {
            if (error != nullptr)
            {
                *error = parsed.error();
            }
            return nullptr;
        }

        uint64_t bound_high = 0;
        uint64_t max_align = kPageSize;
        for (const ProgramHeader &ph : parsed->program_headers())
        {
            if (ph.type == kPtLoad && ph.memsz > 0)
            {
                const uint64_t high = ph.vaddr + ph.memsz;
                if (high > bound_high)
                {
                    bound_high = high;
                }
                if (ph.align > max_align)
                {
                    max_align = ph.align;
                }
            }
        }
        const uint64_t base_align = max_align > kPageSize ? max_align : kPageSize;
        const uint64_t base = AlignUp(memory_.mmap_base(), base_align);
        const uint64_t size = AlignUp(bound_high, base_align);
        memory_.set_mmap_base(base + size);

        // 整模块一次性映射（RWX），随后写文件内容；bss 因新映射天然为 0。
        if (memory_.MapRegion(base, size, UC_PROT_ALL) != UC_ERR_OK)
        {
            if (error != nullptr)
            {
                *error = std::string("map failed for ") + std::string(name);
            }
            return nullptr;
        }
        for (const ProgramHeader &ph : parsed->program_headers())
        {
            if (ph.type != kPtLoad || ph.filesz == 0)
            {
                continue;
            }
            if (ph.offset + ph.filesz > data.size())
            {
                continue;
            }
            (void)backend_.Write(base + ph.vaddr, data.data() + ph.offset, ph.filesz);
        }

        auto module = std::make_unique<LoadedModule>();
        module->name = std::string(name);
        module->base = base;
        module->size = size;
        module->elf = std::make_shared<ElfFile>(std::move(*parsed));
        for (const Symbol &sym : module->elf->symbols())
        {
            if (!sym.IsUndefined() && !sym.name.empty())
            {
                module->exports.emplace(sym.name, &sym);
            }
        }

        LoadedModule *raw = module.get();
        modules_.push_back(std::move(module));
        by_name_.emplace(std::string(name), raw);

        // DFS 递归加载依赖（已加载自动复用）。
        for (const std::string &needed : raw->elf->needed())
        {
            if (!by_name_.contains(needed))
            {
                const std::optional<std::span<const uint8_t>> dep = ResolveAsset(needed);
                if (dep.has_value())
                {
                    (void)LoadLibrary(needed, *dep, error);
                }
            }
        }
        return raw;
    }

    LoadedModule *ElfLoader::LoadMainFromAssets(std::string *error)
    {
        return LoadLibrary("libmetasec_ml.so", assets::LibmetasecMl(), error);
    }

    const std::pair<LoadedModule *, const Symbol *> *ElfLoader::FindExport(
        std::string_view name) const
    {
        static thread_local std::pair<LoadedModule *, const Symbol *> hit;
        for (const std::unique_ptr<LoadedModule> &module : modules_)
        {
            const auto it = module->exports.find(std::string(name));
            if (it != module->exports.end())
            {
                hit = {module.get(), it->second};
                return &hit;
            }
        }
        return nullptr;
    }

    bool ElfLoader::RelocateAll(std::string *error)
    {
        (void)error;
        stats_ = RelocationStats{};
        for (const std::unique_ptr<LoadedModule> &module : modules_)
        {
            const uint64_t base = module->base;
            for (const Relocation &rel : module->elf->relocations())
            {
                const uint64_t target = base + rel.offset;
                const uint32_t type = rel.Type();
                switch (type)
                {
                case kR_AArch64Relative:
                {
                    uint64_t value = base + static_cast<uint64_t>(rel.addend);
                    (void)backend_.Write(target, &value, sizeof(value));
                    ++stats_.applied;
                    break;
                }
                case kR_AArch64GlobDat:
                case kR_AArch64JumpSlot:
                case kR_AArch64Abs64:
                {
                    const Symbol *sym = module->elf->SymbolAt(rel.SymIndex());
                    uint64_t symbase = 0;
                    uint64_t st = 0;
                    if (sym != nullptr)
                    {
                        if (!sym->IsUndefined())
                        {
                            symbase = base;
                            st = sym->value;
                        }
                        else
                        {
                            const std::pair<LoadedModule *, const Symbol *> *exp =
                                FindExport(sym->name);
                            if (exp != nullptr)
                            {
                                symbase = exp->first->base;
                                st = exp->second->value;
                            }
                            else
                            {
                                ++stats_.unresolved;
                            }
                        }
                    }
                    uint64_t value = symbase + st + static_cast<uint64_t>(rel.addend);
                    if (type == kR_AArch64Abs64)
                    {
                        uint64_t old = 0;
                        if (backend_.Read(target, &old, sizeof(old)) == UC_ERR_OK)
                        {
                            value += old;
                        }
                    }
                    (void)backend_.Write(target, &value, sizeof(value));
                    ++stats_.applied;
                    break;
                }
                default:
                    ++stats_.unsupported;
                    break;
                }
            }
        }
        return true;
    }

    std::optional<uint64_t> ElfLoader::ResolveExport(std::string_view name) const
    {
        const std::pair<LoadedModule *, const Symbol *> *exp = FindExport(name);
        if (exp == nullptr)
        {
            return std::nullopt;
        }
        return exp->first->base + exp->second->value;
    }

} // namespace metasec::core

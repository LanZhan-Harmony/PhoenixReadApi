#include "core/ElfFile.h"

#include <cstring>

namespace metasec::core
{
    namespace
    {

        // 越界安全的小端读取：越界返回 0（解析期对畸形输入保持健壮）。
        template <typename T>
        [[nodiscard]] T ReadAt(std::span<const uint8_t> data, uint64_t offset)
        {
            T value{};
            if (offset <= data.size() && sizeof(T) <= data.size() - offset)
            {
                std::memcpy(&value, data.data() + offset, sizeof(T));
            }
            return value;
        }

        [[nodiscard]] std::size_t CStrLen(const uint8_t *ptr, std::size_t max_len)
        {
            std::size_t len = 0;
            while (len < max_len && ptr[len] != 0)
            {
                ++len;
            }
            return len;
        }

    } // namespace

    std::expected<ElfFile, std::string> ElfFile::Parse(std::span<const uint8_t> data,
                                                       std::string_view debug_name)
    {
        if (data.size() < 64 || data[0] != 0x7f || data[1] != 'E' || data[2] != 'L' ||
            data[3] != 'F')
        {
            return std::unexpected(std::string("not an ELF file: ") + std::string(debug_name));
        }
        if (data[4] != kElfClass64)
        {
            return std::unexpected(std::string("not ELF64: ") + std::string(debug_name));
        }
        if (data[5] != kElfDataLsb)
        {
            return std::unexpected(std::string("not little-endian: ") + std::string(debug_name));
        }

        ElfFile elf;
        elf.data_ = data;
        elf.debug_name_ = std::string(debug_name);

        elf.type_ = ReadAt<uint16_t>(data, 16);
        elf.machine_ = ReadAt<uint16_t>(data, 18);
        elf.entry_ = ReadAt<uint64_t>(data, 24);
        if (elf.machine_ != kEmAarch64)
        {
            return std::unexpected(std::string("not AArch64: ") + std::string(debug_name));
        }
        const uint64_t phoff = ReadAt<uint64_t>(data, 32);
        const uint16_t phentsize = ReadAt<uint16_t>(data, 54);
        const uint16_t phnum = ReadAt<uint16_t>(data, 56);
        if (phentsize < 56)
        {
            return std::unexpected(std::string("bad e_phentsize: ") + std::string(debug_name));
        }

        for (uint16_t i = 0; i < phnum; ++i)
        {
            const uint64_t base = phoff + static_cast<uint64_t>(i) * phentsize;
            ProgramHeader ph;
            ph.type = ReadAt<uint32_t>(data, base + 0);
            ph.flags = ReadAt<uint32_t>(data, base + 4);
            ph.offset = ReadAt<uint64_t>(data, base + 8);
            ph.vaddr = ReadAt<uint64_t>(data, base + 16);
            ph.paddr = ReadAt<uint64_t>(data, base + 24);
            ph.filesz = ReadAt<uint64_t>(data, base + 32);
            ph.memsz = ReadAt<uint64_t>(data, base + 40);
            ph.align = ReadAt<uint64_t>(data, base + 48);
            elf.phdrs_.push_back(ph);
        }

        // ---- PT_DYNAMIC ----
        for (const ProgramHeader &ph : elf.phdrs_)
        {
            if (ph.type != kPtDynamic)
            {
                continue;
            }
            elf.has_dynamic_ = true;
            const uint64_t count = ph.filesz / 16;
            for (uint64_t i = 0; i < count; ++i)
            {
                const int64_t tag = ReadAt<int64_t>(data, ph.offset + i * 16);
                const uint64_t val = ReadAt<uint64_t>(data, ph.offset + i * 16 + 8);
                if (tag == kDtNull)
                {
                    break;
                }
                switch (tag)
                {
                case kDtNeeded:
                    elf.needed_indices_.push_back(val);
                    break;
                case kDtStrtab:
                    elf.strtab_vaddr_ = val;
                    break;
                case kDtStrsz:
                    elf.strsz_ = val;
                    break;
                case kDtSymtab:
                    elf.symtab_vaddr_ = val;
                    break;
                case kDtSyment:
                    elf.syment_ = val;
                    break;
                case kDtRela:
                    elf.rela_vaddr_ = val;
                    break;
                case kDtRelaSz:
                    elf.rela_size_ = val;
                    break;
                case kDtRelaEnt:
                    elf.rela_ent_ = val;
                    break;
                case kDtJmpRel:
                    elf.jmprel_vaddr_ = val;
                    break;
                case kDtPltRelSz:
                    elf.jmprel_size_ = val;
                    break;
                case kDtHash:
                    elf.hash_vaddr_ = val;
                    break;
                case kDtGnuHash:
                    elf.gnu_hash_vaddr_ = val;
                    break;
                case kDtInit:
                    elf.init_ = val;
                    break;
                case kDtInitArray:
                    elf.init_array_vaddr_ = val;
                    break;
                case kDtInitArraySz:
                    elf.init_array_size_ = val;
                    break;
                case kDtSoname:
                    elf.soname_index_ = val;
                    break;
                default:
                    break;
                }
            }
            break;
        }

        // strtab 读取器（依赖已填充的 strtab_vaddr_）。
        const auto read_cstr = [&](uint64_t index) -> std::string
        {
            const std::optional<uint64_t> off =
                elf.VirtualToFileOffset(elf.strtab_vaddr_ + index);
            if (!off || *off >= data.size())
            {
                return {};
            }
            const uint8_t *ptr = data.data() + *off;
            return std::string(reinterpret_cast<const char *>(ptr),
                               CStrLen(ptr, data.size() - *off));
        };

        for (const uint64_t idx : elf.needed_indices_)
        {
            elf.needed_.push_back(read_cstr(idx));
        }
        if (elf.soname_index_ != 0)
        {
            elf.soname_ = read_cstr(elf.soname_index_);
        }

        // ---- 符号数量：DT_HASH 的 nchain 或 DT_GNU_HASH 推算 ----
        uint64_t symbol_count = 0;
        if (elf.hash_vaddr_ != 0)
        {
            const std::optional<uint64_t> off = elf.VirtualToFileOffset(elf.hash_vaddr_);
            if (off)
            {
                symbol_count = ReadAt<uint32_t>(data, *off + 4); // nbucket,nchain
            }
        }
        else if (elf.gnu_hash_vaddr_ != 0)
        {
            const std::optional<uint64_t> off = elf.VirtualToFileOffset(elf.gnu_hash_vaddr_);
            if (off)
            {
                const uint64_t base = *off;
                const uint32_t nbuckets = ReadAt<uint32_t>(data, base + 0);
                const uint32_t symoffset = ReadAt<uint32_t>(data, base + 4);
                const uint32_t bloom_size = ReadAt<uint32_t>(data, base + 8);
                const uint64_t buckets_off = base + 16 + static_cast<uint64_t>(bloom_size) * 8;
                uint32_t max_bucket = 0;
                for (uint32_t i = 0; i < nbuckets; ++i)
                {
                    const uint32_t b = ReadAt<uint32_t>(data, buckets_off + i * 4);
                    if (b > max_bucket)
                    {
                        max_bucket = b;
                    }
                }
                if (max_bucket < symoffset)
                {
                    symbol_count = symoffset;
                }
                else
                {
                    const uint64_t chains_off = buckets_off + static_cast<uint64_t>(nbuckets) * 4;
                    uint64_t idx = max_bucket;
                    while (true)
                    {
                        const uint32_t chain =
                            ReadAt<uint32_t>(data, chains_off + (idx - symoffset) * 4);
                        ++idx;
                        if ((chain & 1u) != 0)
                        {
                            break;
                        }
                    }
                    symbol_count = idx;
                }
            }
        }

        // ---- 符号表 ----
        if (elf.symtab_vaddr_ != 0 && symbol_count > 0)
        {
            const std::optional<uint64_t> sym_off = elf.VirtualToFileOffset(elf.symtab_vaddr_);
            if (sym_off)
            {
                elf.symbols_.resize(symbol_count);
                for (uint64_t i = 0; i < symbol_count; ++i)
                {
                    const uint64_t base = *sym_off + i * elf.syment_;
                    Symbol &sym = elf.symbols_[i];
                    const uint32_t name_off = ReadAt<uint32_t>(data, base + 0);
                    sym.info = ReadAt<uint8_t>(data, base + 4);
                    sym.other = ReadAt<uint8_t>(data, base + 5);
                    sym.shndx = ReadAt<uint16_t>(data, base + 6);
                    sym.value = ReadAt<uint64_t>(data, base + 8);
                    sym.size = ReadAt<uint64_t>(data, base + 16);
                    if (name_off != 0)
                    {
                        sym.name = read_cstr(name_off);
                    }
                }
            }
        }

        // ---- 重定位（.rela.dyn + .rela.plt）----
        const auto read_rela = [&](uint64_t vaddr, uint64_t size)
        {
            if (vaddr == 0 || size == 0)
            {
                return;
            }
            const std::optional<uint64_t> off = elf.VirtualToFileOffset(vaddr);
            if (!off)
            {
                return;
            }
            const uint64_t ent = elf.rela_ent_ != 0 ? elf.rela_ent_ : 24;
            const uint64_t count = size / ent;
            for (uint64_t i = 0; i < count; ++i)
            {
                const uint64_t base = *off + i * ent;
                Relocation rel;
                rel.offset = ReadAt<uint64_t>(data, base + 0);
                rel.info = ReadAt<uint64_t>(data, base + 8);
                rel.addend = ReadAt<int64_t>(data, base + 16);
                elf.relocations_.push_back(rel);
            }
        };
        read_rela(elf.rela_vaddr_, elf.rela_size_);
        read_rela(elf.jmprel_vaddr_, elf.jmprel_size_);

        // ---- init_array ----
        if (elf.init_array_vaddr_ != 0 && elf.init_array_size_ != 0)
        {
            const std::optional<uint64_t> off =
                elf.VirtualToFileOffset(elf.init_array_vaddr_);
            if (off)
            {
                const uint64_t count = elf.init_array_size_ / 8;
                for (uint64_t i = 0; i < count; ++i)
                {
                    elf.init_array_.push_back(ReadAt<uint64_t>(data, *off + i * 8));
                }
            }
        }

        return elf;
    }

    const Symbol *ElfFile::FindSymbol(std::string_view name) const
    {
        for (const Symbol &sym : symbols_)
        {
            if (std::string_view(sym.name) == name)
            {
                return &sym;
            }
        }
        return nullptr;
    }

    const Symbol *ElfFile::SymbolAt(uint32_t index) const
    {
        if (index < symbols_.size())
        {
            return &symbols_[index];
        }
        return nullptr;
    }

    std::optional<uint64_t> ElfFile::VirtualToFileOffset(uint64_t vaddr) const
    {
        for (const ProgramHeader &ph : phdrs_)
        {
            if (ph.type == kPtLoad && ph.filesz > 0)
            {
                if (vaddr >= ph.vaddr && vaddr < ph.vaddr + ph.filesz)
                {
                    return ph.offset + (vaddr - ph.vaddr);
                }
            }
        }
        return std::nullopt;
    }

} // namespace metasec::core

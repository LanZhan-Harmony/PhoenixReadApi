#pragma once

#include <cstdint>
#include <expected>
#include <optional>
#include <span>
#include <string>
#include <string_view>
#include <vector>

namespace metasec::core
{

    // ---- ELF64 原生结构（ARM64 / little-endian）----
    // 自行定义以避免依赖平台 <elf.h>（MSVC 不提供）。

    inline constexpr uint8_t kElfClass64 = 2;
    inline constexpr uint8_t kElfDataLsb = 1;
    inline constexpr uint16_t kEmAarch64 = 0xB7;

    inline constexpr uint32_t kPtLoad = 1;
    inline constexpr uint32_t kPtDynamic = 2;
    inline constexpr uint32_t kPtInterp = 3;

    inline constexpr int64_t kDtNull = 0;
    inline constexpr int64_t kDtNeeded = 1;
    inline constexpr int64_t kDtPltRelSz = 2;
    inline constexpr int64_t kDtHash = 4;
    inline constexpr int64_t kDtStrtab = 5;
    inline constexpr int64_t kDtSymtab = 6;
    inline constexpr int64_t kDtRela = 7;
    inline constexpr int64_t kDtRelaSz = 8;
    inline constexpr int64_t kDtRelaEnt = 9;
    inline constexpr int64_t kDtStrsz = 10;
    inline constexpr int64_t kDtSyment = 11;
    inline constexpr int64_t kDtInit = 12;
    inline constexpr int64_t kDtSoname = 14;
    inline constexpr int64_t kDtJmpRel = 23;
    inline constexpr int64_t kDtInitArray = 25;
    inline constexpr int64_t kDtInitArraySz = 27;
    inline constexpr int64_t kDtGnuHash = 0x6ffffef5;

    inline constexpr uint32_t kR_AArch64Abs64 = 257;
    inline constexpr uint32_t kR_AArch64Copy = 1024;
    inline constexpr uint32_t kR_AArch64GlobDat = 1025;
    inline constexpr uint32_t kR_AArch64JumpSlot = 1026;
    inline constexpr uint32_t kR_AArch64Relative = 1027;

    inline constexpr uint8_t kStbLocal = 0;
    inline constexpr uint8_t kStbGlobal = 1;
    inline constexpr uint8_t kStbWeak = 2;

    struct ProgramHeader
    {
        uint32_t type = 0;
        uint32_t flags = 0;
        uint64_t offset = 0;
        uint64_t vaddr = 0;
        uint64_t paddr = 0;
        uint64_t filesz = 0;
        uint64_t memsz = 0;
        uint64_t align = 0;
    };

    struct Symbol
    {
        std::string name;
        uint8_t info = 0;
        uint8_t other = 0;
        uint16_t shndx = 0;
        uint64_t value = 0;
        uint64_t size = 0;

        [[nodiscard]] bool IsUndefined() const { return shndx == 0; }
        [[nodiscard]] uint8_t Binding() const { return static_cast<uint8_t>(info >> 4); }
        [[nodiscard]] uint8_t Type() const { return static_cast<uint8_t>(info & 0x0f); }
    };

    struct Relocation
    {
        uint64_t offset = 0; // 相对模块基址的虚拟地址
        uint64_t info = 0;
        int64_t addend = 0;

        [[nodiscard]] uint32_t SymIndex() const
        {
            return static_cast<uint32_t>(info >> 32);
        }
        [[nodiscard]] uint32_t Type() const
        {
            return static_cast<uint32_t>(info & 0xffffffffu);
        }
    };

    // 解析一个只读内存中的 ELF64/ARM64 共享库（不加载、不重定位）。
    // 数据由调用方保证在 ElfFile 生命周期内有效（内嵌资产为静态存储）。
    class ElfFile final
    {
    public:
        [[nodiscard]] static std::expected<ElfFile, std::string> Parse(
            std::span<const uint8_t> data, std::string_view debug_name);

        [[nodiscard]] uint16_t type() const { return type_; }
        [[nodiscard]] uint16_t machine() const { return machine_; }
        [[nodiscard]] uint64_t entry() const { return entry_; }
        [[nodiscard]] const std::vector<ProgramHeader> &program_headers() const
        {
            return phdrs_;
        }

        [[nodiscard]] bool has_dynamic() const { return has_dynamic_; }
        [[nodiscard]] const std::vector<std::string> &needed() const { return needed_; }
        [[nodiscard]] std::string_view soname() const { return soname_; }
        [[nodiscard]] uint64_t init() const { return init_; }
        [[nodiscard]] const std::vector<uint64_t> &init_array() const
        {
            return init_array_;
        }
        // init_array 段的虚拟地址（调用方应从"重定位后的内存"读取真实函数指针）。
        [[nodiscard]] uint64_t init_array_vaddr() const { return init_array_vaddr_; }

        [[nodiscard]] const std::vector<Symbol> &symbols() const { return symbols_; }
        // 仅按名字在 .dynsym 中线性查找（一次性加载，性能非关键）。
        [[nodiscard]] const Symbol *FindSymbol(std::string_view name) const;
        [[nodiscard]] const Symbol *SymbolAt(uint32_t index) const;

        [[nodiscard]] const std::vector<Relocation> &relocations() const
        {
            return relocations_;
        }

        // 把虚拟地址映射到文件内偏移（用于读 strtab/symtab 等）；失败返回 nullopt。
        [[nodiscard]] std::optional<uint64_t> VirtualToFileOffset(uint64_t vaddr) const;

        [[nodiscard]] std::string_view debug_name() const { return debug_name_; }

    private:
        ElfFile() = default;

        std::span<const uint8_t> data_;
        std::string debug_name_;

        uint16_t type_ = 0;
        uint16_t machine_ = 0;
        uint64_t entry_ = 0;
        std::vector<ProgramHeader> phdrs_;

        bool has_dynamic_ = false;
        std::vector<std::string> needed_;
        std::string soname_;
        uint64_t init_ = 0;
        std::vector<uint64_t> init_array_;

        std::vector<Symbol> symbols_;
        std::vector<Relocation> relocations_;

        // 动态段原始信息（解析期临时使用）。
        uint64_t strtab_vaddr_ = 0;
        uint64_t strsz_ = 0;
        uint64_t symtab_vaddr_ = 0;
        uint64_t syment_ = 24;
        uint64_t rela_vaddr_ = 0;
        uint64_t rela_size_ = 0;
        uint64_t rela_ent_ = 24;
        uint64_t jmprel_vaddr_ = 0;
        uint64_t jmprel_size_ = 0;
        uint64_t hash_vaddr_ = 0;
        uint64_t gnu_hash_vaddr_ = 0;
        uint64_t init_array_vaddr_ = 0;
        uint64_t init_array_size_ = 0;
        uint64_t soname_index_ = 0;
        std::vector<uint64_t> needed_indices_;
    };

} // namespace metasec::core

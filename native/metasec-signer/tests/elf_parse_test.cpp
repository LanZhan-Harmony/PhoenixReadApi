// elf_parse_test: 独立验证 ElfFile 对 5 个内嵌 so 的解析结果。
// 直接链接 core/ElfFile.cpp 与内嵌资产静态库，不经过 C ABI。

#include "core/ElfFile.h"
#include "core/EmbeddedAssets.h"

#include <cstdio>
#include <span>
#include <string>
#include <vector>

namespace
{

    struct LibEntry
    {
        const char *name;
        std::span<const unsigned char> data;
    };

    int CheckLib(const LibEntry &lib)
    {
        const std::expected<metasec::core::ElfFile, std::string> parsed =
            metasec::core::ElfFile::Parse(lib.data, lib.name);
        if (!parsed.has_value())
        {
            std::printf("[FAIL] %-20s parse error: %s\n", lib.name, parsed.error().c_str());
            return 1;
        }
        const metasec::core::ElfFile &elf = *parsed;

        uint64_t bound_high = 0;
        uint64_t max_align = 0;
        int load_segments = 0;
        for (const metasec::core::ProgramHeader &ph : elf.program_headers())
        {
            if (ph.type == metasec::core::kPtLoad && ph.memsz > 0)
            {
                ++load_segments;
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

        std::string needed;
        for (const std::string &n : elf.needed())
        {
            if (!needed.empty())
            {
                needed += ",";
            }
            needed += n;
        }

        std::printf("[ OK ] %-20s soname=%-16s PT_LOAD=%d bound_high=0x%llx maxalign=0x%llx "
                    "syms=%zu relocs=%zu init_array=%zu\n",
                    lib.name, std::string(elf.soname()).c_str(), load_segments,
                    static_cast<unsigned long long>(bound_high),
                    static_cast<unsigned long long>(max_align), elf.symbols().size(),
                    elf.relocations().size(), elf.init_array().size());
        std::printf("       needed=[%s] init=0x%llx\n", needed.c_str(),
                    static_cast<unsigned long long>(elf.init()));

        bool ok = load_segments > 0 && elf.symbols().size() > 1;
        if (!ok)
        {
            std::printf("[FAIL] %s: empty symbols/segments\n", lib.name);
            return 1;
        }
        return 0;
    }

} // namespace

int main()
{
    const std::vector<LibEntry> libs = {
        {"libmetasec_ml.so", metasec::assets::LibmetasecMl()},
        {"libc.so", metasec::assets::Libc()},
        {"libm.so", metasec::assets::Libm()},
        {"libdl.so", metasec::assets::Libdl()},
        {"liblog.so", metasec::assets::Liblog()},
    };

    int failures = 0;
    for (const LibEntry &lib : libs)
    {
        failures += CheckLib(lib);
    }
    std::printf(failures == 0 ? "ALL OK\n" : "FAILURES=%d\n", failures);
    return failures == 0 ? 0 : 1;
}

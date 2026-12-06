#pragma once

#include <cstdint>
#include <map>
#include <memory>
#include <optional>
#include <span>
#include <string>
#include <string_view>
#include <unordered_map>
#include <vector>

#include "core/ElfFile.h"
#include "core/Memory.h"
#include "core/UcBackend.h"

namespace metasec::core
{

    struct LoadedModule
    {
        std::string name;
        uint64_t base = 0;
        uint64_t size = 0;
        std::shared_ptr<ElfFile> elf;
        // 本模块导出的已定义符号（name -> Symbol），用于跨模块符号解析。
        std::unordered_map<std::string, const Symbol *> exports;
    };

    struct RelocationStats
    {
        std::size_t applied = 0;
        std::size_t unresolved = 0;
        std::size_t unsupported = 0;
    };

    // 把只读内存中的 ELF 共享库加载进 Unicorn：分配基址、映射段、写入内容，
    // 并做两阶段（全部映射后统一）重定位与跨模块符号解析。
    class ElfLoader final
    {
    public:
        ElfLoader(UcBackend &backend, Memory &memory);

        // 用内嵌资产加载 libmetasec_ml.so 及其全部依赖，返回主模块。
        [[nodiscard]] LoadedModule *LoadMainFromAssets(std::string *error);

        // 对所有已加载模块执行重定位。
        [[nodiscard]] bool RelocateAll(std::string *error);

        // 按名字查导出符号，返回其绝对地址（base + st_value）。
        [[nodiscard]] std::optional<uint64_t> ResolveExport(std::string_view name) const;

        [[nodiscard]] const std::vector<std::unique_ptr<LoadedModule>> &modules() const
        {
            return modules_;
        }
        [[nodiscard]] const RelocationStats &stats() const { return stats_; }

    private:
        [[nodiscard]] LoadedModule *LoadLibrary(std::string_view name,
                                                std::span<const uint8_t> data,
                                                std::string *error);
        [[nodiscard]] std::optional<std::span<const uint8_t>> ResolveAsset(
            std::string_view name) const;
        [[nodiscard]] const std::pair<LoadedModule *, const Symbol *> *FindExport(
            std::string_view name) const;

        UcBackend &backend_;
        Memory &memory_;
        std::vector<std::unique_ptr<LoadedModule>> modules_;
        std::map<std::string, LoadedModule *, std::less<>> by_name_;
        RelocationStats stats_;
    };

} // namespace metasec::core

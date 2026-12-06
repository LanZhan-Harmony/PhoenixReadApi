#pragma once

#include <cstddef>
#include <span>

namespace metasec::assets
{

    // 由 scripts/embed_assets.ps1 生成的字节数组（定义在 build/generated 下）。
    extern const unsigned char kLibmetasecMlData[];
    extern const unsigned long kLibmetasecMlSize;

    extern const unsigned char kLibcData[];
    extern const unsigned long kLibcSize;

    extern const unsigned char kLibmData[];
    extern const unsigned long kLibmSize;

    extern const unsigned char kLibdlData[];
    extern const unsigned long kLibdlSize;

    extern const unsigned char kLiblogData[];
    extern const unsigned long kLiblogSize;

    // 便捷只读视图。
    inline std::span<const unsigned char> LibmetasecMl()
    {
        return {kLibmetasecMlData, static_cast<std::size_t>(kLibmetasecMlSize)};
    }
    inline std::span<const unsigned char> Libc()
    {
        return {kLibcData, static_cast<std::size_t>(kLibcSize)};
    }
    inline std::span<const unsigned char> Libm()
    {
        return {kLibmData, static_cast<std::size_t>(kLibmSize)};
    }
    inline std::span<const unsigned char> Libdl()
    {
        return {kLibdlData, static_cast<std::size_t>(kLibdlSize)};
    }
    inline std::span<const unsigned char> Liblog()
    {
        return {kLiblogData, static_cast<std::size_t>(kLiblogSize)};
    }

} // namespace metasec::assets

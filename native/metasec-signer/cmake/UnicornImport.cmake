# UnicornImport.cmake
# 依据目标平台 RID 绑定 third_party/unicorn/lib/<rid>/ 下的静态库，
# 暴露统一的 INTERFACE 目标 unicorn::unicorn。
#
# 可用 -DMETASEC_UNICORN_RID=win-x64 手动覆盖；否则按平台/架构自动推断。

set(_uc_root ${CMAKE_CURRENT_LIST_DIR}/../third_party/unicorn)

if (METASEC_UNICORN_RID)
    set(_uc_rid ${METASEC_UNICORN_RID})
elseif (WIN32)
    set(_uc_win_arch "${CMAKE_VS_PLATFORM_NAME}")
    if (NOT _uc_win_arch)
        set(_uc_win_arch "${CMAKE_CXX_COMPILER_ARCHITECTURE_ID}")
    endif()
    if (NOT _uc_win_arch)
        set(_uc_win_arch "${CMAKE_GENERATOR_PLATFORM}")
    endif()
    if (NOT _uc_win_arch)
        set(_uc_win_arch "${CMAKE_SYSTEM_PROCESSOR}")
    endif()
    if (CMAKE_SIZEOF_VOID_P EQUAL 8 OR _uc_win_arch MATCHES "^(ARM64|arm64|aarch64|x64|AMD64|amd64|x86_64)$")
        if (_uc_win_arch MATCHES "ARM64|arm64|aarch64")
            set(_uc_rid win-arm64)
        else()
            set(_uc_rid win-x64)
        endif()
    else()
        set(_uc_rid win-x86)
    endif()
elseif (APPLE)
    if (CMAKE_SYSTEM_PROCESSOR MATCHES "arm64|aarch64")
        set(_uc_rid osx-arm64)
    else()
        set(_uc_rid osx-x64)
    endif()
elseif (UNIX)
    if (CMAKE_SYSTEM_PROCESSOR MATCHES "arm64|aarch64")
        set(_uc_rid linux-arm64)
    else()
        set(_uc_rid linux-x64)
    endif()
else()
    message(FATAL_ERROR "UnicornImport: unsupported platform")
endif()

set(_uc_dir ${_uc_root}/lib/${_uc_rid})

if (NOT EXISTS ${_uc_dir})
    message(FATAL_ERROR "UnicornImport: unicorn lib dir not found: ${_uc_dir}")
endif()

add_library(unicorn_bundled INTERFACE)
add_library(unicorn::unicorn ALIAS unicorn_bundled)
# SYSTEM：让 GCC/Clang（含 zig 交叉）把第三方头按系统头处理，抑制其内部警告。
target_include_directories(unicorn_bundled SYSTEM INTERFACE ${_uc_root}/include)

if (WIN32)
    target_link_libraries(unicorn_bundled INTERFACE
        ${_uc_dir}/unicorn.lib
        ws2_32
        bcrypt)
else()
    target_link_libraries(unicorn_bundled INTERFACE
        ${_uc_dir}/libunicorn.a)
    if (NOT APPLE)
        target_link_libraries(unicorn_bundled INTERFACE pthread m)
    endif()
endif()

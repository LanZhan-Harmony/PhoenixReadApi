cmake_minimum_required(VERSION 3.28)
project(metasec_signer VERSION 0.1.0 LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 23)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

if (MSVC)
    # 源文件为 UTF-8（含中文注释），强制按 UTF-8 编译，避免 C4819 及代码页乱码。
    # /wd4505：third_party/unicorn 的 platform.h 定义了未引用的静态 usleep，属第三方头噪音。
    add_compile_options(/utf-8 /wd4505)
    # 库内使用标准 C 的 std::getenv（读环境变量开关），属标准库函数，非不安全调用。
    add_compile_definitions(_CRT_SECURE_NO_WARNINGS)
endif()

option(METASEC_BUILD_CLI "Build the signer_cli smoke-test executable" ON)
option(METASEC_EMBED_ASSETS "Embed assets/ into the library (required for runtime)" OFF)

# --- Unicorn static import (per-RID) ---
include(${CMAKE_CURRENT_SOURCE_DIR}/cmake/UnicornImport.cmake)

# --- Source discovery ---
file(GLOB_RECURSE METASEC_SOURCES CONFIGURE_DEPENDS
     ${CMAKE_CURRENT_SOURCE_DIR}/src/*.cpp)
# generated/ is produced by embed_assets.ps1; exclude from manual GLOB, added below
list(FILTER METASEC_SOURCES EXCLUDE REGEX "/generated/")

add_library(metasec_signer SHARED ${METASEC_SOURCES})
add_library(metasec::signer ALIAS metasec_signer)
target_include_directories(metasec_signer
    PUBLIC ${CMAKE_CURRENT_SOURCE_DIR}/include
    PRIVATE ${CMAKE_CURRENT_SOURCE_DIR}/src)
target_compile_definitions(metasec_signer PRIVATE METASEC_SIGNER_EXPORTS)
target_link_libraries(metasec_signer PRIVATE unicorn::unicorn)
set_target_properties(metasec_signer PROPERTIES OUTPUT_NAME metasec_signer)

if (MSVC)
    target_compile_options(metasec_signer PRIVATE /W4 /permissive- /utf-8)
else()
    target_compile_options(metasec_signer PRIVATE -Wall -Wextra -Wpedantic)
endif()

# --- Embed assets (M2+) ---
if (METASEC_EMBED_ASSETS)
    find_program(POWERSHELL_EXECUTABLE NAMES powershell pwsh REQUIRED)
    set(_gen_dir ${CMAKE_CURRENT_BINARY_DIR}/generated)
    add_custom_command(
        OUTPUT ${_gen_dir}/embedded_assets.cpp
        COMMAND ${POWERSHELL_EXECUTABLE}
                -NoProfile
                -ExecutionPolicy Bypass
                -File ${CMAKE_CURRENT_SOURCE_DIR}/scripts/embed_assets.ps1
                -AssetsDir ${CMAKE_CURRENT_SOURCE_DIR}/assets
                -OutFile ${_gen_dir}/embedded_assets.cpp
        DEPENDS ${CMAKE_CURRENT_SOURCE_DIR}/scripts/embed_assets.ps1
        COMMENT "Embedding assets into C++ byte arrays")
    # 编成静态库，供 dll 与测试共用，只编译一次（30MB 源）。
    add_library(metasec_assets STATIC ${_gen_dir}/embedded_assets.cpp)
    target_include_directories(metasec_assets PUBLIC ${CMAKE_CURRENT_SOURCE_DIR}/src)
    target_link_libraries(metasec_signer PRIVATE metasec_assets)

    # ELF 解析自检（仅当内嵌资产可用时构建）。
    add_executable(elf_parse_test tests/elf_parse_test.cpp src/core/ElfFile.cpp)
    target_include_directories(elf_parse_test PRIVATE
        ${CMAKE_CURRENT_SOURCE_DIR}/include
        ${CMAKE_CURRENT_SOURCE_DIR}/src)
    target_link_libraries(elf_parse_test PRIVATE metasec_assets)
    if (MSVC)
        target_compile_options(elf_parse_test PRIVATE /W4 /permissive- /utf-8)
    endif()

    # 加载器自检：把 5 个 so 加载进 Unicorn 并重定位。
    add_executable(elf_load_test
        tests/elf_load_test.cpp
        src/core/ElfFile.cpp
        src/core/UcBackend.cpp
        src/core/Memory.cpp
        src/core/ElfLoader.cpp)
    target_include_directories(elf_load_test PRIVATE
        ${CMAKE_CURRENT_SOURCE_DIR}/include
        ${CMAKE_CURRENT_SOURCE_DIR}/src)
    target_link_libraries(elf_load_test PRIVATE metasec_assets unicorn::unicorn)
    if (MSVC)
        target_compile_options(elf_load_test PRIVATE /W4 /permissive- /utf-8)
    endif()

    # JNI_OnLoad 探针：加载真实 so + TLS + 调用 JNI_OnLoad，打印 native 表。
    add_executable(jni_onload_test
        tests/jni_onload_test.cpp
        src/jni/JniRuntime.cpp
        src/linux/SyscallHandler.cpp
        src/core/SvcMemory.cpp
        src/core/Memory.cpp
        src/core/UcBackend.cpp
        src/core/ElfFile.cpp
        src/core/ElfLoader.cpp)
    target_include_directories(jni_onload_test PRIVATE
        ${CMAKE_CURRENT_SOURCE_DIR}/include
        ${CMAKE_CURRENT_SOURCE_DIR}/src)
    target_link_libraries(jni_onload_test PRIVATE metasec_assets unicorn::unicorn)
    if (MSVC)
        target_compile_options(jni_onload_test PRIVATE /W4 /permissive- /utf-8)
    endif()

    # 性能剖析探针：把耗时拆分到 纯ARM模拟 / JNI回调 / syscall / memcpy-hook，并统计映射字节与句柄增长。
    # 仅静态链接引擎源码（排除 C ABI 的 api/，避免定义时 dllimport/dllexport 冲突 C4273）。
    set(_metasec_profile_sources ${METASEC_SOURCES})
    list(FILTER _metasec_profile_sources EXCLUDE REGEX "/src/api/")
    add_executable(profile_test tests/profile_test.cpp ${_metasec_profile_sources})
    target_include_directories(profile_test PRIVATE
        ${CMAKE_CURRENT_SOURCE_DIR}/include
        ${CMAKE_CURRENT_SOURCE_DIR}/src)
    target_link_libraries(profile_test PRIVATE metasec_assets unicorn::unicorn)
    if (MSVC)
        target_compile_options(profile_test PRIVATE /W4 /permissive- /utf-8)
        target_compile_definitions(profile_test PRIVATE _CRT_SECURE_NO_WARNINGS)
    endif()

    # M6 签名主流程探针。
    add_executable(m6_probe_test
        tests/m6_probe_test.cpp
        src/jni/JniRuntime.cpp
        src/linux/SyscallHandler.cpp
        src/core/SvcMemory.cpp
        src/core/Memory.cpp
        src/core/UcBackend.cpp
        src/core/ElfFile.cpp
        src/core/ElfLoader.cpp)
    target_include_directories(m6_probe_test PRIVATE
        ${CMAKE_CURRENT_SOURCE_DIR}/include
        ${CMAKE_CURRENT_SOURCE_DIR}/src)
    target_link_libraries(m6_probe_test PRIVATE metasec_assets unicorn::unicorn)
    if (MSVC)
        target_compile_options(m6_probe_test PRIVATE /W4 /permissive- /utf-8)
    endif()
endif()

# --- CLI smoke test / stress tool ---
if (METASEC_BUILD_CLI)
    add_executable(signer_cli tests/signer_cli.cpp)
    target_link_libraries(signer_cli PRIVATE metasec::signer)
    if (MSVC)
        target_compile_options(signer_cli PRIVATE /W4 /permissive- /utf-8)
        target_compile_definitions(signer_cli PRIVATE _CRT_SECURE_NO_WARNINGS)
    endif()
endif()

# --- Unicorn ARM64 执行冒烟测试（不依赖内嵌资产）---
add_executable(uc_smoke_test tests/uc_smoke_test.cpp src/core/UcBackend.cpp)
target_include_directories(uc_smoke_test PRIVATE
    ${CMAKE_CURRENT_SOURCE_DIR}/include
    ${CMAKE_CURRENT_SOURCE_DIR}/src)
target_link_libraries(uc_smoke_test PRIVATE unicorn::unicorn)
if (MSVC)
    target_compile_options(uc_smoke_test PRIVATE /W4 /permissive- /utf-8)
endif()

# --- Syscall 分发冒烟测试（不依赖内嵌资产）---
add_executable(syscall_smoke_test
    tests/syscall_smoke_test.cpp
    src/linux/SyscallHandler.cpp
    src/core/SvcMemory.cpp
    src/core/Memory.cpp
    src/core/UcBackend.cpp)
target_include_directories(syscall_smoke_test PRIVATE
    ${CMAKE_CURRENT_SOURCE_DIR}/include
    ${CMAKE_CURRENT_SOURCE_DIR}/src)
target_link_libraries(syscall_smoke_test PRIVATE unicorn::unicorn)
if (MSVC)
    target_compile_options(syscall_smoke_test PRIVATE /W4 /permissive- /utf-8)
endif()

# --- SVC 跳板冒烟测试（SvcMemory + SyscallHandler swi!=0 分发）---
add_executable(svc_trampoline_test
    tests/svc_trampoline_test.cpp
    src/core/SvcMemory.cpp
    src/core/Memory.cpp
    src/core/UcBackend.cpp
    src/linux/SyscallHandler.cpp)
target_include_directories(svc_trampoline_test PRIVATE
    ${CMAKE_CURRENT_SOURCE_DIR}/include
    ${CMAKE_CURRENT_SOURCE_DIR}/src)
target_link_libraries(svc_trampoline_test PRIVATE unicorn::unicorn)
if (MSVC)
    target_compile_options(svc_trampoline_test PRIVATE /W4 /permissive- /utf-8)
endif()

# --- JNI 运行时单元测试（对象模型 + JNIEnv 槽位）---
add_executable(jni_unit_test
    tests/jni_unit_test.cpp
    src/jni/JniRuntime.cpp
    src/core/SvcMemory.cpp
    src/core/Memory.cpp
    src/core/UcBackend.cpp
    src/linux/SyscallHandler.cpp)
target_include_directories(jni_unit_test PRIVATE
    ${CMAKE_CURRENT_SOURCE_DIR}/include
    ${CMAKE_CURRENT_SOURCE_DIR}/src)
target_link_libraries(jni_unit_test PRIVATE unicorn::unicorn)
if (MSVC)
    target_compile_options(jni_unit_test PRIVATE /W4 /permissive- /utf-8)
endif()

# metasec-signer (C++23) 开发规范与架构设计

本文档是 `D:\code\C#\PhoenixReadApi\native\metasec-signer` 的项目级规范与架构设计，供开发及 AI 编码代理遵循。

---

## 1. 项目定位与参考仓库

`metasec-signer` 是为宿主 C# 项目 `PhoenixReadApi`（`.NET 11 / NativeAOT`）提供的**原生 C++23 签名引擎动态库**（编译为单个共享库：`metasec_signer.dll` / `libmetasec_signer.so` / `libmetasec_signer.dylib`），通过静态链接仅含 `aarch64` 的 Unicorn 2.1.4 引擎，在内存中模拟执行 Android ARM64 原生库 `libmetasec_ml.so`（4.50 MB），产出 6 个签名请求头（`X-Argus`、`X-Gorgon`、`X-Helios`、`X-Khronos`、`X-Ladon`、`X-Medusa`）。

### 参考项目地址

- **宿主 C# 项目**：`D:\code\C#\PhoenixReadApi`（参见其根目录 `AGENTS.md`，注意 NativeAOT 与零反射约束）
- **Java 参考实现（已验证精简版 unidbg）**：`D:\code\Android\unidbg`
  - 核心参考文件：
    - `unidbg-signer/src/main/java/com/openhongguo/signer/MetasecEmulator.java`
    - `unidbg-signer/src/main/java/com/openhongguo/signer/SignerApp.java`
    - `unidbg-api/src/main/java/com/github/unidbg/arm/backend/Backend.java`
    - `unidbg-api/src/main/java/com/github/unidbg/thread/Task.java`
    - `unidbg-android/src/main/java/com/github/unidbg/linux/ARM64SyscallHandler.java`
    - `unidbg-android/src/main/java/com/github/unidbg/linux/AndroidElfLoader.java`
    - `unidbg-android/src/main/java/com/github/unidbg/linux/android/dvm/VM.java`
    - `unidbg-android/src/main/java/net/fornwall/jelf/ElfFile.java`
- **Go 协议与真实联网测试基准**：`D:\code\Go\openhongguo`
  - 参考 `cmd/ohg`（支持 `OHG_SIGNER_URL` 接入外部签名器跑真实联网测试）及 `internal/protocol/sign/`
- **Unicorn 2.1.4 源码**：`D:\code\Android\unicorn`

---

## 2. 目录结构与现有资产

```text
native/metasec-signer/
├── AGENTS.md                   # 本文件
├── CMakeLists.txt              # 顶层构建：SHARED 库 metasec_signer + 测试可执行文件 signer_cli
├── CMakePresets.json           # 7 平台预设
├── cmake/
│   ├── UnicornImport.cmake     # 按目标 RID 绑定 third_party/unicorn/lib/<rid>/
│   └── zig-toolchain.cmake     # 封装 zig cc / zig c++ 供 linux-* / osx-* 交叉编译
├── scripts/
│   ├── embed_assets.ps1        # 构建前将 assets/ 转为 C++ 字节数组（单库零外部文件依赖）
│   └── build-all.ps1           # 编完 7 平台并拷贝产物到 ../../PhoenixReadApi/runtimes/<rid>/native/
├── third_party/
│   └── unicorn/                # 已就绪
│       ├── include/            # unicorn.h, arm64.h, platform.h（已裁剪掉非 arm64 引用，代码写 #include "unicorn.h"）
│       └── lib/<rid>/          # win-x64, win-arm64, linux-x64, linux-arm64, osx-x64, osx-arm64
├── assets/                     # 已就绪（原始只读二进制，运行时直接从内存加载，不写临时文件）
│   ├── arm64-v8a/libmetasec_ml.so
│   └── sdk23/lib64/            # libc.so, libdl.so, liblog.so, libm.so
├── include/
│   └── metasec_signer.h        # 唯一对外纯 C ABI 头文件
├── src/
│   ├── api/                    # C ABI 实现、错误信息、实例锁
│   ├── core/                   # uc_engine 封装、ELF64 加载器、虚拟内存与 SVC 跳板
│   ├── linux/                  # ARM64 syscall、MarshmallowThread 协作调度、虚拟 FD
│   ├── jni/                    # 最小 JNIEnv 表、MS.b 回调分发、核心补丁
└── tests/
    ├── native-config.txt       # 仅供 CLI 冒烟测试使用的初始化配置，不打入最终动态库
    └── signer_cli.cpp          # CLI 冒烟测试与性能/压测工具（支持 --json）
```

> 注：`libmetasec_ml.so` 调用 `0x4000001` (`initSdk`) 时必须由调用方传入初始化配置 JSON 字符串（`config`）。`assets/` 中不内嵌默认设备配置；`ms_signer_create` 要求 `config` 非空且非空串，传入 `nullptr` 或空串时直接返回错误码。`tests/native-config.txt` 仅供 `signer_cli` 测试使用。

---

## 3. 架构与接口设计

### 3.1 单库静态链接原则

- **必须静态链接 Unicorn**，编译为单个原生库（`metasec_signer.dll` / `libmetasec_signer.so` / `libmetasec_signer.dylib`），禁止在运行时依赖外部 `unicorn.dll` / `libunicorn.so` / `libunicorn.dylib`。
- 将 `assets/` 全部内嵌进二进制，运行时直接从只读内存解析 ELF，禁止写临时文件到磁盘。

### 3.2 纯 C ABI（兼容 .NET 11 `[LibraryImport]` 与 NativeAOT）

为了配合宿主项目的 NativeAOT 与零 JSON 解析原则，**不要**在 C ABI 层返回 JSON 字符串让 C# 解析，而是直接返回固定结构化的 6 个签名头字段：

```c
#pragma once
#include <stddef.h>
#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

typedef struct ms_signer ms_signer_t;

typedef struct ms_sign_headers {
    const char* x_argus;
    const char* x_gorgon;
    const char* x_helios;
    const char* x_khronos;
    const char* x_ladon;
    const char* x_medusa;
} ms_sign_headers_t;

// config 为调用方必需传入的 SDK 初始化 JSON 字符串（不能为 NULL 或空串）；返回 0 成功，非 0 失败。
int32_t ms_signer_create(const char* config, ms_signer_t** out_signer, char* err_buf, size_t err_cap);

// 对 url（自动提取 query 中的 device_id / iid）和可选 body 签名。内部需加锁保证线程安全。
int32_t ms_signer_sign(
    ms_signer_t* signer,
    const char* url,
    const uint8_t* body,
    size_t body_len,
    ms_sign_headers_t* out_headers,
    char* err_buf,
    size_t err_cap);

void ms_signer_free_headers(ms_sign_headers_t* headers);
void ms_signer_destroy(ms_signer_t* signer);

#ifdef __cplusplus
}
#endif
```

### 3.3 必须迁移的运行时白名单（源自 `D:\code\Android\unidbg` 实测）

1. **ELF64 加载（不调用 `.init_array`）**：
   - 加载 `sdk23/lib64/` 下的 `libc.so`、`libm.so`、`libdl.so`、`liblog.so` 及 `libmetasec_ml.so`，随后执行 `JNI_OnLoad`。
   - 处理 `PT_LOAD`、`PT_DYNAMIC`、`R_AARCH64_RELATIVE`、`R_AARCH64_JUMP_SLOT`、`R_AARCH64_GLOB_DAT`、`R_AARCH64_ABS64`。
2. **ARM64 Syscall 白名单**：
   - 仅需覆盖已验证命中的 syscall：`25 (fcntl)`、`43 (statfs64)`、`48 (faccessat)`、`56 (openat)`、`57 (close)`、`59 (pipe2)`、`62 (lseek)`、`63 (read)`、`64 (write)`、`79 (fstatat64)`、`80 (fstat)`、`98 (futex)`、`113 (clock_gettime)`、`132 (sigaltstack)`、`134 (sigaction)`、`135 (sigprocmask)`、`167 (prctl)`、`169 (gettimeofday)`、`172 (getpid)`、`173 (getppid)`、`174 (getuid)`、`178 (gettid)`、`179 (sysinfo)`、`198 (socket)`、`214 (brk)`、`215 (munmap)`、`220 (clone)`、`222 (mmap)`、`226 (mprotect)`、`233 (madvise)`、`260 (wait4)`。
   - `clone` 需处理 `flags == 0x4111`（返回假子进程 pid `14399` 配合 `wait4`）及线程创建（`MarshmallowThread`）；`futex` 需处理 `timeout <= 0` 返回 `-110 (ETIMEDOUT)`；`NR 131 sig 64` 执行 `sig64` longjmp（`JMP_BUF_OFF = 0x45ba10`、`SIG64_FLAG_OFF = 0x3f1280`）。
3. **最小 JNIEnv（22 个槽位）与 `MS.b` 回调**：
   - 按 `MetasecEmulator.java` 与 `VM.java` 保留实际命中的 JNI 槽位与 Android 桩（`Application`/`PackageManager`/`Bundle`/`System.getProperty` 等）。
   - `MS.b` 的 `default:` 分支**必须返回 `nullptr`（Java `null`）**，严禁返回 `"0"`。
4. **原生内存与 Hook 补丁**：
   - `JNI_OnLoad` 前将 `module_base + 0x0f46e4` 的 4 字节指令覆写为 `0x731f0054`；
   - 在 `module_base + 0x3a0840`（`memcpy`）挂 `UC_HOOK_CODE`，当签名前拷贝 `SIGN_KEY_TAIL`（`{0x26, 0xe9, 0x48, 0x9d}`）时，将可写内存中 `X-Medusa` 明文模板 `{0xa2, 0x01, 0x04, 'n', 'o', 'n', 'e', 0xa8, 0x01, 0xf2, 0x05}` 偏移 9 处字节从 `0xf2`（377）改为 `0xe2`（369）。

---

## 4. C++23 编码规范

1. **语言标准**：强制 `C++23`（`CMAKE_CXX_STANDARD 23`、`CMAKE_CXX_EXTENSIONS OFF`、`CMAKE_CXX_STANDARD_REQUIRED ON`）。
2. **严格限制 `auto`**：
   - **少用 `auto`**，优先显式写出具体类型，保证阅读代码时无需鼠标悬停即可看清类型。
   - 仅允许在极少数极其冗长的 STL 迭代器或 lambda 局部变量上使用 `auto`；禁止用于基础类型、指针、引用、结构体、函数返回类型或 `uint64_t`/`int32_t` 等场景。
3. **定宽整数与跨平台类型**：
   - 统一使用 `<cstdint>`（`uint8_t`、`int32_t`、`uint64_t`、`uintptr_t`），禁止在跨平台逻辑中使用裸 `long` / `unsigned long`（Windows LLP64 为 32 位，Linux/macOS LP64 为 64 位）。
4. **现代 C++23 特性与内存安全**：
   - 使用 `std::span<const uint8_t>` 传递二进制缓冲区，使用 `std::string_view` 传递只读字符串；
   - 使用 `[[nodiscard]]` 标注所有错误码或资源分配函数；内部错误处理优先使用 `std::expected<T, Error>`；
   - 严格 RAII：`uc_engine*`、`uc_context*`、`uc_hook` 必须由 `std::unique_ptr`（配自定义 deleter）或专有封装类托管，禁止裸 `new` / `delete`；
   - 枚举一律用 `enum class`；单参数构造函数加 `explicit`；不需要继承的类加 `final`。
5. **线程安全与日志边界**：
   - 每个 `ms_signer_t` 实例内部通过 `std::mutex` 串行化访问 `uc_engine*`；
   - 库代码（`src/`）内禁止使用 `printf` / `std::cout` / `std::cerr` 打印日志，错误信息统一写入调用方传入的 `err_buf`。
6. **头文件风格**：
   - 公开 C ABI 用 `include/metasec_signer.h`；`src/` 内部统一用 `.h`/`.cpp`。

---

## 5. 编译、打包与测试

### 5.1 7 平台编译策略

- **Windows（`win-x64`、`win-arm64`）**：使用 **MSVC + Ninja + CMake**，静态链接 `third_party/unicorn/lib/<rid>/unicorn.lib`（及依赖的 `aarch64-softmmu.lib`、`unicorn-common.lib`、`unicorn_static.lib`、系统库 `ws2_32`、`bcrypt`）。`win-x86` 不支持（32 位宿主 Unicorn 无法模拟 64 位 ARM64 guest，已移除构建与分发）。
- **Linux / macOS（`linux-x64`、`linux-arm64`、`osx-x64`、`osx-arm64`）**：在 Windows 上使用 **`zig cc` / `zig c++` + Ninja + CMake** 交叉编译，静态链接 `third_party/unicorn/lib/<rid>/libunicorn.a`（及 `libaarch64-softmmu.a`、`libunicorn-common.a`）。
  - 注意：若现有 Linux/macOS `.a` 编译时未开启 `-fPIC` 导致链接 `.so`/`.dylib` 失败，需在 `D:\code\Android\unicorn` 用 `-DCMAKE_POSITION_INDEPENDENT_CODE=ON` 重编该平台静态库。
  - 注意：`win-x86` 已不支持（见上）；如需 32 位宿主，采用进程外置（32 位代理 + 独立 64 位 helper 进程）。

### 5.2 验证标准

1. **CLI 冒烟与压测**：`signer_cli` 对默认 URL 生成全部 6 个签名头，循环签名 1000 次无内存增长或崩溃。
2. **C# 集成测试**：`PhoenixReadApi.Tests` 在 `x64` 下通过 `[LibraryImport]` P/Invoke 测试（x86 不支持，见 5.1）。
3. **真实联网验证**：`signer_cli --json` 临时接入 `D:\code\Go\openhongguo` 的 `ohg` CLI（或直接由 `PhoenixReadApi` 发请求），验证 `search` 与 `play`（含加密视频流列表）均返回正常响应。

# metasec-signer (C++ 精简 unidbg)

纯 **C++23 + Unicorn** 复刻的「精简版 unidbg」：加载真实 `libmetasec_ml.so`（含 libc/libm/libdl/liblog）并在 Unicorn 中模拟执行，产出红果六神签名头：

`X-Argus` / `X-Gorgon` / `X-Helios` / `X-Khronos` / `X-Ladon` / `X-Medusa`

**不依赖 JVM**。对外是稳定的 C ABI（`metasec_signer.dll/.so/.dylib`）。

---

## 目录结构

```
native/metasec-signer/
├── include/metasec_signer.h      # C ABI（唯一对外头文件）
├── src/
│   ├── core/                     # UcBackend(Unicorn封装)/Memory/ElfFile/ElfLoader/SvcMemory/EmbeddedAssets
│   ├── linux/SyscallHandler.*    # ARM64 syscall 白名单 + 虚拟 FD
│   ├── jni/JniRuntime.*          # 精简 JNI 运行时（对象模型/JavaVM/JNIEnv 表/回调）
│   ├── signer/SignerEngine.*     # 会话编排：加载→补丁→JNI_OnLoad→initSdk→Sign
│   └── api/metasec_signer.cpp    # C ABI 实现
├── tests/                        # signer_cli + 各单元/冒烟测试
├── assets/                       # 内嵌用的 so（libmetasec_ml.so + 系统 so）
├── third_party/unicorn/          # Unicorn 2.1.4 头 + 7 平台静态库
├── cmake/                        # UnicornImport + zig 交叉工具链
├── scripts/
│   ├── build-all.ps1             # 一键构建 7 平台并拷贝到 PhoenixReadApi/runtimes/
│   └── embed_assets.ps1          # 资产内嵌脚本
└── CMakeLists.txt
```

---

## 依赖

- CMake ≥ 3.28、Ninja
- Windows：Visual Studio 2022/2026（MSVC）
- 交叉编译 Linux/macOS：**zig**（用 `zig cc/c++` 作为交叉编译器）
- PowerShell

---

## 构建

### 一键全平台构建并导出到 C# 项目（推荐）

```PowerShell
cd native/metasec-signer

# 默认 Release 构建全部 7 平台并拷贝到 ../../PhoenixReadApi/runtimes/<rid>/native/
.\scripts\build-all.ps1

# 仅构建指定平台
.\scripts\build-all.ps1 -Rids win-x64,win-arm64,linux-x64,linux-arm64,osx-x64,osx-arm64

# 清理后重编
.\scripts\build-all.ps1 -Clean

# 连同测试可执行文件一并构建
.\scripts\build-all.ps1 -AllTargets
```

> 说明：因开启了 `METASEC_EMBED_ASSETS=ON` 且静态链接了 Unicorn，每个平台只需导出单个原生动态库（`metasec_signer.dll` / `libmetasec_signer.so` / `libmetasec_signer.dylib`）供 C# `LibraryImport`/`DllImport` 调用。

### Windows x64（主力，已验证可用）

```PowerShell
cd native/metasec-signer
& "C:\Program Files\Microsoft Visual Studio\18\Enterprise\Common7\Tools\Launch-VsDevShell.ps1" -Arch amd64 -SkipAutomaticLocation
cmake -S . -B build/win-x64 -G Ninja -DCMAKE_BUILD_TYPE=Release -DMETASEC_EMBED_ASSETS=ON
cmake --build build/win-x64
# 产物: build/win-x64/metasec_signer.dll, build/win-x64/signer_cli.exe
```

### Windows ARM64（已在 Windows on ARM64 机器验证可用）

```PowerShell
& "C:\Program Files\Microsoft Visual Studio\18\Enterprise\Common7\Tools\Launch-VsDevShell.ps1" -Arch arm64 -HostArch amd64 -SkipAutomaticLocation
cmake -S . -B build/win-arm64 -G Ninja -DCMAKE_BUILD_TYPE=Release -DMETASEC_EMBED_ASSETS=ON
cmake --build build/win-arm64
:: 产物: build/win-arm64/metasec_signer.dll, build/win-arm64/signer_cli.exe
```

### Windows x86（不支持 / 不构建 / 不分发）

win-x86 需要在 32 位进程内让 Unicorn 模拟 64 位 ARM64 guest，而 Unicorn（QEMU TCG）在 32 位宿主下软 MMU 的 TLB `addend` 为宿主字长（32 位），64 位 guest 地址在换算宿主指针时被截断，运行真实 `libmetasec_ml.so` 必然段错误（139）。此限制无法通过调整 guest 地址布局绕过，上游 QEMU 也不支持"宿主窄于 guest"。因此本项目**不再构建、也不分发 win-x86 目标**；需要 32 位宿主时请改用进程外置方案（32 位代理 + 独立 64 位 helper 进程），或改为 x64 运行。

### Linux x64 / arm64（zig 交叉，已验证产出 .so）

```PowerShell
# linux-x64
cmake -S . -B build/linux-x64 -G Ninja "-DCMAKE_TOOLCHAIN_FILE=cmake/Toolchain-zig-linux-x64.cmake" "-DMETASEC_EMBED_ASSETS=ON"
cmake --build build/linux-x64

# linux-arm64
cmake -S . -B build/linux-arm64 -G Ninja "-DCMAKE_TOOLCHAIN_FILE=cmake/Toolchain-zig-linux-arm64.cmake" "-DMETASEC_EMBED_ASSETS=ON"
cmake --build build/linux-arm64
```

### macOS x64 / arm64（zig 交叉，已验证产出 .dylib）

```PowerShell
# osx-x64
cmake -S . -B build/osx-x64 -G Ninja "-DCMAKE_TOOLCHAIN_FILE=cmake/Toolchain-zig-osx-x64.cmake" "-DMETASEC_EMBED_ASSETS=ON"
cmake --build build/osx-x64

# osx-arm64
cmake -S . -B build/osx-arm64 -G Ninja "-DCMAKE_TOOLCHAIN_FILE=cmake/Toolchain-zig-osx-arm64.cmake" "-DMETASEC_EMBED_ASSETS=ON"
cmake --build build/osx-arm64
```

---

## 测试

```PowerShell
# 单次签名（打印 6 头）
./build/win-x64/signer_cli.exe tests/native-config.txt

# 多次压测（复用同一 emulator，验证稳定/无泄漏）
SIGN_ROUNDS=1000 ./build/win-x64/signer_cli.exe tests/native-config.txt

# 机器可读模式（给桥接程序用）：仅输出每行 "Key=Value"
SIGNER_KV=1 ./build/win-x64/signer_cli.exe tests/native-config.txt "<url>"

# KV 模式下先预热 N 次（同一实例复用设备上下文）再输出第 N+1 次头，用于联网验收稳态第 2 签
SIGNER_KV=1 SIGNER_WARMUP=1 ./build/win-x64/signer_cli.exe tests/native-config.txt "<url>"

# 性能剖析：把耗时拆分到 纯ARM模拟/JNI/syscall/hook，并统计映射字节与 JNI 对象存活（PROFILE_ROUNDS=N）
PROFILE_ROUNDS=200 ./build/win-x64/profile_test.exe tests/native-config.txt

# 单元/冒烟测试（各自独立可执行）
./build/win-x64/signer_cli.exe     # ELF 解析
./build/win-x64/signer_cli.exe      # 5-so 加载 + 重定位
./build/win-x64/signer_cli.exe      # Unicorn ARM64 执行
./build/win-x64/signer_cli.exe # syscall 分发
./build/win-x64/signer_cli.exe# SVC 跳板
./build/win-x64/jni_unit_test.exe      # JNI 运行时
./build/win-x64/jni_onload_test.exe    # 真 JNI_OnLoad + RegisterNatives
./build/win-x64/m6_probe_test.exe      # 完整 initSdk + getFeatureHash 探针
./build/win-x64/profile_test.exe       # 性能剖析探针（耗时拆分 + 对象存活统计）
```

参考实现（Java unidbg）可对照：`D:\code\Android\unidbg`；金标准 verbose 序列见构建目录下的 `jverbose/verbose.log`（由 `build/jverbose/VerboseRunner.java` 生成）。

---

## C ABI（`include/metasec_signer.h`）

```c
typedef struct ms_signer ms_signer_t;   // 不透明会话句柄（= 我们把 emulator 会话包成的对象地址）

int32_t ms_signer_create(const char* config, ms_signer_t** out, char* err, size_t cap);
int32_t ms_signer_sign(ms_signer_t*, const char* url, const uint8_t* body, size_t len,
                       ms_sign_headers_t* out, char* err, size_t cap);
int32_t ms_signer_sign_text(ms_signer_t*, const char* url, const uint8_t* body, size_t len,
                            char* out_text, size_t out_cap, char* err, size_t cap); // 友好：写调用方缓冲区
void ms_signer_free_headers(ms_sign_headers_t*);
void ms_signer_destroy(ms_signer_t*);
```

- **初始化只做一次**（`ms_signer_create`：加载/重定位/init_array/JNI_OnLoad/initSdk）；之后 `sign` 复用同一会话。
- `config` 必须是 `tests/native-config.txt` 那类设备 JSON 字符串。
- `url` 里需带 `device_id` 和 `iid`（签名器从 query 提取）。
- 同一实例内部加锁，线程安全。

### 运行开销（win-x64 实测）

- `create`（初始化）：约 **560–660 ms**（约 98% 是 Unicorn 模拟 init_array / JNI_OnLoad / initSdk），常驻约 **27 MB**，运行后峰值约 **40 MB**。
- `sign`：稳定态约 **95 ms/次**（默认已启用 A1）；若每轮都重设设备上下文（`METASEC_SKIP_REDUNDANT_SET=0`）约 **121 ms/次**。
- **性能剖析（实测）**：耗时 >99% 在 **Unicorn 解释执行 `libmetasec_ml.so` 的 ARM64 指令**；C++ 侧 JNI 回调 + syscall 合计 <0.3%（JNI 约 0.19ms/op/105 次、syscall 约 0.035ms/op）。单次 `sign` 中 `0x2000006`（getFeatureHash 核心计算）约 ~95ms，`0x2000002/0x2000003` 各约 13ms（A1 后仅首轮执行）。

---

## C# 调用示例（强类型 + LibraryImport）

```csharp
internal static partial class Native {
  const string Dll = ".../metasec_signer.dll";
  [LibraryImport(Dll, StringMarshalling = StringMarshalling.Utf8)]
  static partial int ms_signer_create(string config, out nint signer,
      [MarshalAs(UnmanagedType.LPArray)] byte[] err, nuint cap);
  [LibraryImport(Dll, StringMarshalling = StringMarshalling.Utf8)]
  static partial int ms_signer_sign_text(nint signer, string url,
      [MarshalAs(UnmanagedType.LPArray)] byte[] body, nuint bodyLen,
      [Out, MarshalAs(UnmanagedType.LPArray)] byte[] outText, nuint outCap,
      [Out, MarshalAs(UnmanagedType.LPArray)] byte[] err, nuint errCap);
  [LibraryImport(Dll)] static partial void ms_signer_destroy(nint signer);
}

public sealed record SignHeaders(
    string Khronos, string Gorgon, string Ladon, string Argus, string Helios, string Medusa);

public sealed class MetasecSigner : IDisposable
{
    private nint _handle;

    public MetasecSigner(string config)
    {
        var err = new byte[512];
        int rc = Native.ms_signer_create(config, out _handle, err, (nuint)err.Length);
        if (rc != 0)
        {
            throw new InvalidOperationException($"create failed ({rc}): {Text(err)}");
        }
    }

    public SignHeaders Sign(string url, byte[]? body = null)
    {
        byte[] bodyArr = body ?? Array.Empty<byte>();
        var err = new byte[512];
        var outText = new byte[8192];
        int rc = Native.ms_signer_sign_text(_handle, url, bodyArr, (nuint)bodyArr.Length,
                                            outText, (nuint)outText.Length, err, (nuint)err.Length);
        if (rc != 0)
        {
            throw new InvalidOperationException($"sign failed ({rc}): {Text(err)}");
        }
        var map = new Dictionary<string, string>();
        foreach (string line in Text(outText).Split('\n'))
        {
            int eq = line.IndexOf('=');
            if (eq > 0)
            {
                map[line[..eq]] = line[(eq + 1)..];
            }
        }
        string Get(string k) => map.TryGetValue(k, out string? v) ? v : "";
        return new SignHeaders(Get("X-Khronos"), Get("X-Gorgon"), Get("X-Ladon"),
                               Get("X-Argus"), Get("X-Helios"), Get("X-Medusa"));
    }

    private static string Text(byte[] buf)
    {
        int len = Array.IndexOf(buf, (byte)0);
        if (len < 0)
        {
            len = buf.Length;
        }
        return Encoding.UTF8.GetString(buf, 0, len);
    }

    public void Dispose()
    {
        if (_handle != 0)
        {
            Native.ms_signer_destroy(_handle);
            _handle = 0;
        }
    }
}
```

- 输入一律 `string`（自动 marshal）；输出走 `byte[]` 缓冲区；**无 `Marshal.*`**。
- 唯一 `nint` 是不透明句柄，封在 `sealed class MetasecSigner : IDisposable` 里，业务代码看不到。
- `nint` = 原生指针/句柄；`nuint` = C 的 `size_t`。

---

## 联网验证（openhongguo 接入）

`D:\code\Go\openhongguo` 原生支持 `OHG_SIGNER_URL`：请求发出前交给外部 signer 重新签名（协议 `POST {url}/feature-hash`，JSON `{url, body_hex}` → `{headers:{...}}`）。

本仓库为此提供了两个 Go 小工具（在 openhongguo 仓库内）：

- `cmd/signerbridge`：实现 `/feature-hash`，内部 `exec` 调用 `signer_cli`（`SIGNER_KV=1`）生成头。
- `cmd/ohgprobe`：用 `sdk.Client` + `SignerURL=桥接` 发一次只读搜索，验证服务端是否接受。

```bash
cd /d/code/Go/openhongguo
go build -o build/signerbridge.exe ./cmd/signerbridge
go build -o build/ohgprobe.exe ./cmd/ohgprobe
SIGNER_CLI="D:/code/C#/PhoenixReadApi/native/metasec-signer/build/win-x64/Release/signer_cli.exe" \
SIGNER_CONFIG="D:/code/C#/PhoenixReadApi/native/metasec-signer/tests/native-config.txt" \
SIGNER_BRIDGE_ADDR=127.0.0.1:18080 ./build/signerbridge.exe &
OHG_SIGNER_URL=http://127.0.0.1:18080 ./build/ohgprobe.exe
```

**实测结果：`SUGGEST OK: 10 suggestions`** —— C++ 签名被红果服务端接受。（注意风控，请勿高频请求。）

---

## 架构支持矩阵（本机实测）

| 目标        | 构建                                        | 运行/验证                                       | 说明                                                                                                  |
| ----------- | ------------------------------------------- | ----------------------------------------------- | ----------------------------------------------------------------------------------------------------- |
| win-x64     | ✅                                          | ✅ 出 6 头 + 联网被接受 + 1000 轮压测 + C# 调用 | 主力交付                                                                                              |
| win-x86     | ⛔ 不构建                                   | ⛔ 不分发                                       | 32 位宿主 Unicorn 无法模拟 64 位 ARM64 guest（TLB addend 为宿主字长导致地址截断），已从构建与分发移除 |
| win-arm64   | ✅                                          | ✅ 编译通过，出 6 头 + 全部单元/冒烟测试通过    |                                                                                                       |
| linux-x64   | ✅ `libmetasec_signer.so`(ELF x86-64)       | 需在 Linux 上运行                               | zig 交叉编译                                                                                          |
| linux-arm64 | ✅ `libmetasec_signer.so`(ELF aarch64)      | 需在 Linux/ARM 上运行                           | zig 交叉编译                                                                                          |
| osx-x64     | ✅ `libmetasec_signer.dylib`(Mach-O x86_64) | 需在 macOS 上运行                               | zig 交叉编译（已配置 `zig ar`/`zig ranlib`）                                                          |
| osx-arm64   | ✅ `libmetasec_signer.dylib`(Mach-O arm64)  | 需在 macOS/ARM 上运行                           | zig 交叉编译（已配置 `zig ar`/`zig ranlib`）                                                          |

> 结论：**win-x64 / win-arm64 端到端验证通过**；linux-x64/arm64 已产出 `.so`、osx-x64/arm64 已产出 `.dylib`（均未在对应目标系统本机运行）。

---

## 已知限制 / 后续

- 仅实现了签名链路所需的 syscall 白名单与 JNI 最小集，未实现线程调度（clone/futex/wait4/sig64 longjmp）；当前签名通过是因为该 so 版本未强制走多线程路径。
- 未做确定性对齐（固定时间/随机源）；联网功能验证已通过。
- **性能（已做两项优化，单次 `sign` 从 ~121ms 降至 ~95ms）**：
  - **A1**：`0x2000002/0x2000003`（设置 device_id/iid）仅在首签或参数变化时执行，省约 20% 耗时；`METASEC_SKIP_REDUNDANT_SET=0` 可回退为每轮都设置。
  - **B1**：JNI 对象表按签名轮次回收临时对象（ByteArray/Object/Map/String），保留 Class/Method 稳定句柄，修复了原先每轮约 2.5 个句柄只增不减的泄漏（实测存活对象恒定）。
  - 剩余耗时几乎全在 Unicorn 模拟 so 核心计算（`0x2000006`，约 95ms）；进一步提速需减少模拟指令或替换算法，风险与工作量陡增。

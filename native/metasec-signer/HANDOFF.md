# HANDOFF：给接手优化本项目的 AI

本文档写给后续接手 `native/metasec-signer` 的 AI/工程师。目标：让你快速理解**已经做了什么、为什么这么做、哪里容易踩坑、怎么验证**，避免重复踩坑。

---

## 0. 一句话现状

用 **C++23 + Unicorn** 从零复刻了一个「精简 unidbg」，加载真实 `libmetasec_ml.so` 并模拟执行，**不依赖 JVM**，产出红果六神签名 6 头：`X-Argus/X-Gorgon/X-Helios/X-Khronos/X-Ladon/X-Medusa`。

- **win-x64 / win-arm64：端到端验证通过**（win-x64 已出 6 头、1000 轮稳定、C# 调用、且经 openhongguo 接入被服务端接受；win-arm64 已修复 `UnicornImport.cmake` 架构判断，在 Windows on ARM64 本机使用 `vcvarsarm64.bat` + Ninja 编译通过并稳定输出 6 头）。
- linux-x64 / linux-arm64：已交叉编译出 `.so`（未在本机运行）。
- osx-x64 / osx-arm64：已通过 zig 交叉编译出 `.dylib`（未在 macOS 本机运行）。
- win-x86：不支持，已从构建与分发移除（32 位宿主 Unicorn 无法模拟 64 位 ARM64 guest，详见第 6 节）。

---

## 1. 最重要的认知：为什么 Java 能跑、C++ 曾经跑不通

**unidbg 的 Java 版并不是"纯模拟一切"——它把"Java 侧运行时"外包给了真实 HotSpot JVM。** 它只模拟原生 ARM64 so 的执行与 syscall；而 JNI 回调里的每个 `String`/`HashMap`/`Boolean.valueOf`/`getPackageName`/对象 hash 都是**真 JVM**在跑。

C++ 版没有 JVM，就**必须自己重建这套"Java 运行时语义"**。本项目已重建到"够签名用"的程度。之前卡住的原因几乎都在这层语义没对齐，而不是 ELF/Unicorn。

**所以：后续优化请继续"对齐行为"，不要试图逐行翻译 unidbg 的 Java 代码；也不要以为有源码就该"照抄能成"。**

### 已定位并修复的关键语义坑（务必保留 / 深刻理解）

1. **类继承链必须正确**。参考构造里：
   `Object ← ms/bd/c/k3 ← ms/bd/c/q2 ← com/bytedance/mobsec/metasec/ml/MS`，
   `Object ← Context ← ContextWrapper ← Application`。
   `JNI_OnLoad` 会沿 superclass 遍历校验；**链条错了它就不调用 `RegisterNatives`，于是 `k3.a` 永远拿不到**。见 `JniRuntime::Initialize()` 里的 `define()`。

2. **JNI 对象必须带"所属类"（class_handle）**。`NewString`→`java/lang/String`、`byte[]`→`[B`、`Object[]`→`[Ljava/lang/Object;`、Wrapper→`Boolean/Integer/Long`。
   否则原生 `GetObjectClass(str)` 得到 0，`getBytes()` 等直接走错分支、`sdkHandle=0`、`0x2000006` 空指针解引用（历史上崩在 `0x48`）。**这是打通 initSdk 的关键一击。**

3. **引用/方法 ID 要"稳定"**（对齐 JVM 语义）：
   - class 按名字去重；
   - `jmethodID` 按 `class->name+sig` 去重（`method_intern_`）；
   - String 按内容 intern（`string_intern_`）。
     原生可能缓存/比较 methodID，自增句柄不稳定会导致错误分支。

4. **`MS.b` 回调 + AAPCS64 `va_list` 解析**。签名 `(IIJLjava/lang/String;Ljava/lang/Object;)`，参数按 `I,I,J,L,L` 从 va_list 读（`mask_integer` 判寄存器区/栈）。见 `VaListReader` 与 `HandleMSbCallback`。各 opcode 返回值对照参考 `MetasecEmulator.handleMSbCallback`。

5. **两处内存补丁**（缺了会拿不到头 / 头被识别为模拟器）：
   - `module.base + 0x0f46e4` 写 `uint32 0x731f0054`：绕过 collector 校验，强制走签名头生成。
   - `module.base + 0x3a0840` 处 memcpy **code-hook**：当 `X2==4 && *(X1) == {0x26,0xe9,0x48,0x9d}` 时，在可写内存里把 medusa 明文标记 `a2 01 04 'none' a8 01 f2 05` 的第 10 字节 `0xf2→0xe2`（状态 377→369，伪装真机）。见 `SignerEngine::OnMemcpyHook/PatchEmulatorStatus`。

6. **必须跑各模块 `init_array`**。参考 `loadLibrary` 会 `callInitFunction`；不跑会导致原生读未映射内存。注意：用"重定位后的内存"读 init 函数指针（不要用 ELF 文件里的 raw 值）。第一个 metasec init 可能报一次 `READ_UNMAPPED`（历史现象），可继续。

7. **`sdkHandle` 是原生返回的"guest 指针 Long"**。`initSdk`：`k3.a(0x1000003, app)` → `k3.a(0x4000001, nv配置)` → `k3.a(0x4000002)`，从 `0x4000002` 的返回 `NumberValue` 取指针（本项目实测约 `0x12xxxxxx`）。`sign` 时把它作为 long 参数传给 `0x2000002/3/0x2000006`。

8. **getFeatureHash**：`k3.a(0x2000002, device_id)` → `k3.a(0x2000003, iid)` → `k3.a(0x2000006, url, body)` → 从返回的 `java/util/HashMap` / `Object[]` harvest 6 头。`signingActive` 只在 `0x2000006` 期间为真（memcpy hook 依赖它）。

---

## 2. 源码地图（职责）

| 文件                                 | 职责                                                                                             |
| ------------------------------------ | ------------------------------------------------------------------------------------------------ |
| `include/metasec_signer.h`           | 唯一对外 C ABI。`ms_signer_create/sign/sign_text/free_headers/destroy`                           |
| `src/core/UcBackend.*`               | Unicorn C API 的 RAII 封装（map/reg/emu/hook/context）                                           |
| `src/core/ElfFile.*` / `ElfLoader.*` | ELF64 解析（PT_LOAD/DYNAMIC/符号/重定位/init_array）+ 5 so DFS 加载与 4 类重定位                 |
| `src/core/Memory.*`                  | 客户机内存布局常量、栈/TLS(bionic)、mmap 游标、区域表                                            |
| `src/core/SvcMemory.*`               | `svc #N; ret` 跳板分配，N→C++ 回调表（JNI 用）                                                   |
| `src/linux/SyscallHandler.*`         | SVC 分发 + syscall 白名单（mmap/brk/openat/read/clock_gettime/futex 占位…）                      |
| `src/jni/JniRuntime.*`               | 精简 JNI：对象模型、JNIEnv/JavaVM 表、约 40 个 JNI 函数、`MS.b` 回调、类继承链、harvest          |
| `src/signer/SignerEngine.*`          | 会话编排：Open→Memory/TLS→Svc→Syscall→JNI→load/relocate→init_array→patch→JNI_OnLoad→initSdk→Sign |
| `src/api/metasec_signer.cpp`         | C ABI 实现（互斥锁 + `SignerEngine` + 友好 `sign_text`）                                         |
| `scripts/embed_assets.ps1`           | 把 `assets/*.so` 内嵌为字节数组（30MB 生成源，CMake 编成静态库 metasec_assets，无需 Python）     |
| `tests/*`                            | signer_cli + 各单元测试（见第 4 节）                                                             |

关键常量在 `src/core/Memory.h`（`kStackBase`/`kMmapBase`/`kHeapBase`/`kReturnAddress`），32 位有 `#if _M_IX86` 低位分支。

---

## 3. 构建

见 `README.md`。要点：

- **win-x64**：VS generator，`-A x64`。
- **linux / osx 交叉**：zig + Ninja + `cmake/Toolchain-zig-{linux,osx}-*.cmake`。**必须关闭 C++ 模块扫描**（zig 被识别为 Clang，会找 `clang-scan-deps`；工具链里已设 `CMAKE_CXX_SCAN_FOR_MODULES OFF`）。对于 macOS，还必须在工具链里显式将归档/索引工具设为 `zig ar` / `zig ranlib`（`CMAKE_C_ARCHIVE_*` / `CMAKE_CXX_ARCHIVE_*`），避免 Windows 下 CMake 默认调用 MinGW `ar.exe` / `ranlib.exe` 打包 `libmetasec_assets.a` 导致 `lld` 报 `unknown cpu architecture`。
- 交叉产物：`build/linux-x64/libmetasec_signer.so`（ELF x86-64）、`build/linux-arm64/libmetasec_signer.so`（ELF aarch64）、`build/osx-x64/libmetasec_signer.dylib`（Mach-O x86_64）、`build/osx-arm64/libmetasec_signer.dylib`（Mach-O arm64）。
- 内嵌资产（`metasec_assets`）会把构建变慢（30MB 源），每个架构各自重编一次。

---

## 4. 测试与调试方法论

### 单元/冒烟（全部独立可执行）

- `elf_parse_test`：5 so 解析（对照 unidbg 的 bound_high/align/needed/syms/relocs）。
- `elf_load_test`：DFS 加载、基址（metasec 0x12000000…）、重定位统计（应 unresolved=0）。
- `uc_smoke_test`：Unicorn ARM64 执行（x0=42）。
- `syscall_smoke_test` / `svc_trampoline_test` / `jni_unit_test`：分发/跳板/JNI。
- `jni_onload_test`：真 `JNI_OnLoad` + 捕获 `k3.a`（应 `registered natives: 1` → `k3.a(...)->0x12297890`）。
- `m6_probe_test`：完整 initSdk + getFeatureHash，打印 JNI/syscall 序列与最终头（调试主线）。
- `profile_test`：性能剖析探针。把单次 `sign` 耗时拆分到「纯 ARM 模拟 / JNI 回调 / syscall / memcpy-hook」，并统计 guest 映射字节、JNI 对象存活与各 `k3.a` opcode 耗时（`PROFILE_ROUNDS=N` 控制轮数）。

### 调试技巧

- `JniRuntime::SetLogger(fn)` / `SyscallHandler::SetLogger(fn)`：开启 JNI/syscall 序列（默认关闭，零开销）。
- **取 Java 金标准**：`build/jverbose/VerboseRunner.java` 反射把 `MetasecEmulator.vm` 设 `verbose=true`，打印 `initSdk/getFeatureHash` 的真实 JNI 调用序列。对照它可精确定位我方差异（`build/jverbose/verbose.log` 是历史产物）。
- **反汇编**：`build/disasm.py` 用 capstone 反汇编 so 指定 vaddr（定位原生分支）。
- 崩溃定位：在测试里挂 `UC_HOOK_MEM_READ_UNMAPPED|WRITE_UNMAPPED` 打印出错地址（例如空指针+0x48）。

### CLI 机器模式（给桥接/自动化）

`SIGNER_KV=1 signer_cli.exe <config> <url>` → 仅输出 6 行 `Key=Value`；`SIGNER_BODY_HEX=..` 传 POST body。

### C# 调用

`build/cstest/` 有 `LibraryImport` + 强类型 `MetasecSigner`/`SignHeaders` 样例：
`dotnet run --project build/cstest -- tests/native-config.txt`。

### 联网验证

`D:\code\Go\openhongguo` 用 `OHG_SIGNER_URL` 把请求交给外部 signer。本项目加了 `cmd/signerbridge`（实现 `/feature-hash`，内部 exec `signer_cli`）和 `cmd/ohgprobe`（发一次只读搜索）。历史结果：`SUGGEST OK: 10 suggestions`（服务端接受）。
**风控：务必低频，只做少量验证请求。**

---

## 5. 验证基准（怎么判断"签名对"）

- 六神签名**含时间戳与真随机**，不能把两次输出逐字节比较。
- 正确验收：**① 联网被服务端接受（主）**；② 可选"确定性对齐"（两边固定 clock/urandom 后逐字节比）；③ 结构校验（`X-Khronos`≈当前秒、长度/编码正确）。
- 已通过 ①（openhongguo 搜索返回真实数据）。②③ 可后续补。

---

## 6. 架构现状与坑（重要）

| 目标                | 状态                     | 说明/建议                                                                                                                                                                                                                                                                                                                                                                                          |
| ------------------- | ------------------------ | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| win-x64             | ✅ 全通                  | 主力                                                                                                                                                                                                                                                                                                                                                                                               |
| win-x86             | ⛔ 不构建、不分发        | 32 位宿主 Unicorn 无法模拟 64 位 ARM64 guest：软 MMU 的 TLB `addend` 为宿主字长（32 位），64 位 guest 地址换算宿主指针时被截断，真实 so 必崩（139）。上游 QEMU 不支持宿主窄于 guest，`Memory.h` 下调地址亦无效。**已从构建与分发移除**；需 32 位宿主时用进程外置（64 位 helper）。                                                                                                                 |
| win-arm64           | ✅ 全通（本机输出 6 头） | 此前在 x64 主机用 `-A ARM64` 交叉配置时，`UnicornImport.cmake` 误判 `CMAKE_SYSTEM_PROCESSOR` 为 `AMD64` 导致链接了 `win-x64` 库而报 LNK2019；现已修复 `UnicornImport.cmake`（优先检查 `CMAKE_VS_PLATFORM_NAME` / `CMAKE_CXX_COMPILER_ARCHITECTURE_ID` / `CMAKE_GENERATOR_PLATFORM`），并在 Windows on ARM64 本机通过 `vcvarsarm64.bat` + Ninja 编译通过，全量测试与 `signer_cli` 均正常输出 6 头。 |
| linux-x64           | ✅ .so                   | zig 交叉；未本机运行。可在 Linux 跑 `signer_cli`/单元测试验证。                                                                                                                                                                                                                                                                                                                                    |
| linux-arm64         | ✅ .so                   | 同上。                                                                                                                                                                                                                                                                                                                                                                                             |
| osx-x64 / osx-arm64 | ✅ .dylib                | zig 交叉；未在 macOS 本机运行。此前链接报 `unknown cpu architecture` 系 Windows 下 CMake 默认用 MinGW `ar.exe`/`ranlib.exe` 打包 `libmetasec_assets.a` 所致，已在 `Toolchain-zig-osx-*.cmake` 中改为 `zig ar` / `zig ranlib` 后全部链接通过。                                                                                                                                                      |

> 通用经验：Windows 上使用 `zig` 交叉编译 macOS 目标时，务必确保静态库归档工具也是 `zig ar` / `zig ranlib`，不能混用 MinGW `ar.exe`。

---

## 7. 后续优化方向（建议优先级）

1. **线程调度（M5）**：当前未实现 clone/futex/wait4/sig64 longjmp。该 so 版本签名路径未强制多线程，故能过；但换 so/机型可能要补。参考 unidbg `Task`/`ThreadDispatcher`/`Arm64Svc`。这是最大潜在坑。
2. **性能（已完成 A1/B1，剩余瓶颈在 Unicorn）**：`profile_test` 剖析显示，单次 `sign` 耗时 >99% 在 **Unicorn 解释执行 so 的 ARM64 指令**（其中 `0x2000006` 约 95ms，`0x2000002/0x2000003` 各约 13ms），C++ 侧 JNI + syscall 合计 <0.3%。
   - **已做 A1**：`0x2000002/0x2000003`（设置 device_id/iid）仅在首签或参数变化时执行；`METASEC_SKIP_REDUNDANT_SET=0` 可回退为每轮都设。sign 从 ~121ms 降至 ~95ms（约 −20%）。
   - **已做 B1**：`JniRuntime::CollectTransient()` 每轮回收临时 JNI 对象（ByteArray/Object/Map/String），保留 Class/Method 稳定句柄；依据 unidbg `NewStringUTF` 不跨轮 intern，回收字符串不改变原生可见语义。修复了原先每轮约 2.5 个句柄只增不减的泄漏，存活对象实测恒定（48）。
   - **内存构成**：guest 映射 ~10MB（5 个 so 的 PT_LOAD，必需）+ Unicorn 引擎/TCG 翻译缓存 ~13MB 起、随预热涨到 ~40MB 稳定。可继续尝试 `uc_ctl_set_tcg_buffer_size` 调小、把栈预留 5MB 降到 ~1MB（收益有限，需实测内存/速度权衡）。
   - **剩余天花板**：`0x2000006` 是 so 核心签名算法（纯 ARM 计算，JNI 仅约 105 次/op），进一步提速只能减少模拟指令（hook 快进）或替换算法，风险与工作量陡增。
3. **确定性对齐**：把 `clock_gettime/gettimeofday` 与 `/dev/urandom` 做成可注入固定值，和 Java 版固定熵逐字节比对（回归用）。
4. **跨平台**：在 Linux 与 macOS 真机上运行测试/验证 `.so` 与 `.dylib`。
5. **清理**：`JniRuntime`/`SyscallHandler` 里为调试加的 `Log(...)` 已由 logger 门控（默认无输出），可保留；`m6_probe_test`/`jverbose` 属调试工具，可保留但注明。
6. **工程化**：加 `CMakePresets.json`、`scripts/build-all`（win-x64/linux-x64/linux-arm64）、CI；把 `build/cstest` 的 C# 封装正式落到主项目 `PhoenixReadApi` 的 Interop 目录；补 `EnablePackageValidation`/AOT 相关（对齐项目 AGENTS.md）。
7. **健壮性**：`ms_signer_sign_text` 已是最推荐的 P/Invoke 接口；可考虑 `SafeHandle` 包装 `ms_signer_t*`。

---

## 8. 绝对不要做的事

- 不要把"联网验证"做成高频压测（风控）。
- 不要提交任何 Cookie/Token/设备机密到仓库或日志（项目 AGENTS.md 有硬性要求）。
- 不要逐字翻译 unidbg Java 代码来"求稳"；本项目是**行为对齐 + 精简实现**，最终以"服务端接受 / 确定性对齐"为准。
- 不要假设预置 Unicorn 库在所有平台可用（见第 6 节）。

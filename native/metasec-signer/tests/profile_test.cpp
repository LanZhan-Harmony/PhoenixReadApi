// profile_test: 性能剖析探针。
// 直接静态链接 SignerEngine，跑 create + 若干次 Sign，并把总耗时拆分到：
//   - 纯 ARM 指令模拟（emu 总时间扣除其内部回调）
//   - JNI 回调（C++ 侧）
//   - syscall 分发（C++ 侧）
//   - memcpy code-hook（C++ 侧）
// 同时报告 guest 映射字节、JNI 对象句柄增长、各 opcode(k3.a) 的耗时。
// 用法: profile_test [config_path] [url]   （PROFILE_ROUNDS=N 控制签名轮数）

#include "core/Profile.h"
#include "signer/SignerEngine.h"

#include <chrono>
#include <cstdio>
#include <cstdlib>
#include <fstream>
#include <map>
#include <string>
#include <vector>

#ifdef _WIN32
#include <psapi.h>
#include <windows.h>
#pragma comment(lib, "psapi.lib")
#endif

namespace
{

    std::string ReadFile(const char *path)
    {
        std::ifstream in(path, std::ios::binary);
        if (!in)
        {
            return {};
        }
        return std::string((std::istreambuf_iterator<char>(in)), std::istreambuf_iterator<char>());
    }

    double Ms(std::chrono::steady_clock::time_point t0, std::chrono::steady_clock::time_point t1)
    {
        return std::chrono::duration<double, std::milli>(t1 - t0).count();
    }

    void ReportMem(const char *tag)
    {
#ifdef _WIN32
        PROCESS_MEMORY_COUNTERS_EX pmc = {};
        if (GetProcessMemoryInfo(GetCurrentProcess(), reinterpret_cast<PROCESS_MEMORY_COUNTERS *>(&pmc),
                                 sizeof(pmc)))
        {
            std::printf("[mem] %-14s WorkingSet=%.1fMB Private=%.1fMB PeakWS=%.1fMB\n", tag,
                        static_cast<double>(pmc.WorkingSetSize) / 1048576.0,
                        static_cast<double>(pmc.PrivateUsage) / 1048576.0,
                        static_cast<double>(pmc.PeakWorkingSetSize) / 1048576.0);
        }
#else
        (void)tag;
#endif
    }

} // namespace

int main(int argc, char **argv)
{
    const char *config_path = (argc > 1) ? argv[1] : "tests/native-config.txt";
    const char *url = (argc > 2) ? argv[2]
                                 : "https://api5-normal-lq.fqnovel.com/reading/bookapi/search/tab/v"
                                   "?device_id=1483721089221802&iid=1483721089225898"
                                   "&_rticket=1794887545022";
    std::string config = ReadFile(config_path);
    if (config.empty())
    {
        std::printf("[FAIL] could not read config: %s\n", config_path);
        return 1;
    }
    int rounds = 30;
    if (const char *r = std::getenv("PROFILE_ROUNDS"))
    {
        rounds = std::atoi(r);
        if (rounds < 1)
        {
            rounds = 1;
        }
    }
    const std::vector<uint8_t> body;

    metasec::core::profile::enabled = true;
    metasec::core::profile::ResetCounters();
    ReportMem("before-create");

    metasec::signer::SignerEngine engine;
    std::string error;
    const auto c0 = std::chrono::steady_clock::now();
    const bool inited = engine.Initialize(config, &error);
    const auto c1 = std::chrono::steady_clock::now();
    if (!inited)
    {
        std::printf("[FAIL] create: %s\n", error.c_str());
        return 1;
    }
    const double create_ms = Ms(c0, c1);
    const uint64_t create_mapped = metasec::core::profile::mapped_bytes;
    std::printf("=== CREATE ===\n");
    std::printf("create total = %.1f ms | emu=%.1fms jni=%.1fms sys=%.1fms hook=%.1fms | "
                "emu_calls=%llu jni_calls=%llu sys_calls=%llu | mapped=%.1fMB handles=%llu\n",
                create_ms, metasec::core::profile::emu_ns / 1e6,
                metasec::core::profile::jni_ns / 1e6, metasec::core::profile::sys_ns / 1e6,
                metasec::core::profile::hook_ns / 1e6,
                static_cast<unsigned long long>(metasec::core::profile::emu_calls),
                static_cast<unsigned long long>(metasec::core::profile::jni_calls),
                static_cast<unsigned long long>(metasec::core::profile::sys_calls),
                static_cast<double>(create_mapped) / 1048576.0,
                static_cast<unsigned long long>(metasec::core::profile::object_handles));
    ReportMem("after-create");

    // 只统计 sign 稳态。
    metasec::core::profile::ResetCounters();
    int failures = 0;
    const auto s0 = std::chrono::steady_clock::now();
    for (int i = 0; i < rounds; ++i)
    {
        std::map<std::string, std::string> headers;
        if (!engine.Sign(url, body, &headers, &error) || headers.empty())
        {
            ++failures;
        }
    }
    const auto s1 = std::chrono::steady_clock::now();
    ReportMem("after-signs");

    const double total_ms = Ms(s0, s1);
    const double per_op = total_ms / rounds;
    const double emu = metasec::core::profile::emu_ns / 1e6;
    const double jni = metasec::core::profile::jni_ns / 1e6;
    const double sys = metasec::core::profile::sys_ns / 1e6;
    const double hook = metasec::core::profile::hook_ns / 1e6;
    const double pure = emu - jni - sys - hook;
    const double pct = (total_ms > 0.0) ? 100.0 / total_ms : 0.0;

    std::printf("=== SIGN (%d rounds, failures=%d) ===\n", rounds, failures);
    std::printf("per-op total          = %8.3f ms\n", per_op);
    std::printf("  uc_emu_start total  = %8.3f ms/op (%5.1f%% of total)  calls/op=%.2f\n",
                emu / rounds, emu * pct / rounds,
                static_cast<double>(metasec::core::profile::emu_calls) / rounds);
    std::printf("    pure ARM simulate = %8.3f ms/op (%5.1f%%)\n", pure / rounds,
                pure * pct / rounds);
    std::printf("    JNI callbacks     = %8.3f ms/op (%5.1f%%)  calls/op=%.1f\n", jni / rounds,
                jni * pct / rounds,
                static_cast<double>(metasec::core::profile::jni_calls) / rounds);
    std::printf("    syscall dispatch  = %8.3f ms/op (%5.1f%%)  calls/op=%.1f\n", sys / rounds,
                sys * pct / rounds,
                static_cast<double>(metasec::core::profile::sys_calls) / rounds);
    std::printf("    memcpy hook       = %8.3f ms/op (%5.1f%%)  calls/op=%.1f\n", hook / rounds,
                hook * pct / rounds,
                static_cast<double>(metasec::core::profile::hook_calls) / rounds);
    std::printf("  host orchestration  = %8.3f ms/op (%5.1f%%)\n",
                per_op - emu / rounds, (per_op * rounds - emu) * pct / (rounds * per_op));
    std::printf("mapped guest bytes after signs = %.1f MB\n",
                static_cast<double>(metasec::core::profile::mapped_bytes) / 1048576.0);
    std::printf("JNI object handles created     = %llu (%.1f/op) | live now = %llu\n",
                static_cast<unsigned long long>(metasec::core::profile::object_handles),
                static_cast<double>(metasec::core::profile::object_handles) / rounds,
                static_cast<unsigned long long>(metasec::core::profile::object_live));
    {
        static const char *kNames[8] = {"Class", "String", "ByteArray", "ObjectArray",
                                        "Object", "Method", "Wrapper", "Map"};
        std::printf("live by kind: ");
        for (int i = 0; i < 8; ++i)
        {
            std::printf("%s=%llu ", kNames[i],
                        static_cast<unsigned long long>(metasec::core::profile::live_by_kind[i]));
        }
        std::printf("\n");
    }
    std::printf("--- per-opcode k3.a time (ms/op) ---\n");
    for (const std::pair<const uint32_t, std::pair<uint64_t, uint64_t>> &kv :
         metasec::core::profile::call_stats)
    {
        std::printf("  opcode 0x%08x : %8.3f ms/op  calls/op=%.2f\n", kv.first,
                    static_cast<double>(kv.second.first) / 1e6 / rounds,
                    static_cast<double>(kv.second.second) / rounds);
    }
    return failures == 0 ? 0 : 1;
}

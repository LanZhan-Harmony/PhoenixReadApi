#pragma once

#include <chrono>
#include <cstdint>
#include <map>
#include <utility>

// 轻量性能探针（仅诊断用，默认关闭）。
// enabled=false 时所有计时点只做一次分支判断，对正式运行零可测开销；
// 计数器为非原子普通变量（签名会话内部串行，无需原子）。
// 打开方式：测试程序或宿主设置 metasec::core::profile::enabled = true。
namespace metasec::core::profile
{

    inline bool enabled = false;

    inline uint64_t emu_ns = 0; // uc_emu_start 总耗时（含其内部 JNI/syscall/hook 回调）
    inline uint64_t emu_calls = 0;
    inline uint64_t jni_ns = 0; // JNI 回调（C++ 侧）总耗时
    inline uint64_t jni_calls = 0;
    inline uint64_t sys_ns = 0; // syscall 分发（C++ 侧）总耗时
    inline uint64_t sys_calls = 0;
    inline uint64_t hook_ns = 0; // memcpy code-hook 总耗时
    inline uint64_t hook_calls = 0;
    inline uint64_t mapped_bytes = 0;   // 当前累计映射的 guest 字节数（MapRegion-Unmap）
    inline uint64_t object_handles = 0; // JNI 对象句柄创建总数（诊断对象表增长）
    inline uint64_t object_live = 0;    // 当前存活的 JNI 对象数（NewHandle - 回收），衡量 B1 是否止住泄漏
    // 按对象类型统计存活数：下标对应 JniRuntime::Kind {Class,String,ByteArray,ObjectArray,Object,Method,Wrapper,Map}
    inline uint64_t live_by_kind[8] = {0, 0, 0, 0, 0, 0, 0, 0};
    inline std::map<uint32_t, std::pair<uint64_t, uint64_t>> call_stats; // opcode -> (ns, calls)

    inline uint64_t NowNs()
    {
        return static_cast<uint64_t>(std::chrono::duration_cast<std::chrono::nanoseconds>(
                                         std::chrono::steady_clock::now().time_since_epoch())
                                         .count());
    }

    inline void ResetCounters()
    {
        emu_ns = 0;
        emu_calls = 0;
        jni_ns = 0;
        jni_calls = 0;
        sys_ns = 0;
        sys_calls = 0;
        hook_ns = 0;
        hook_calls = 0;
        object_handles = 0;
        call_stats.clear();
    }

    inline void RecordCall(uint32_t opcode, uint64_t ns)
    {
        std::pair<uint64_t, uint64_t> &entry = call_stats[opcode];
        entry.first += ns;
        entry.second += 1;
    }

} // namespace metasec::core::profile

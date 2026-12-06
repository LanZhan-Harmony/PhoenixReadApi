#pragma once

#include <cstdint>
#include <functional>
#include <map>
#include <string>
#include <vector>

#include "core/Memory.h"
#include "core/UcBackend.h"

namespace metasec::core
{
    class SvcMemory;
}

namespace metasec::linux
{

    // ARM64 系统调用拦截：注册 UC_HOOK_INTR，读 X8=NR，分发至白名单实现，结果写回 X0。
    // 线程相关（clone/futex/wait4）与 SVC 跳板分发在 M5/M4 接入，本阶段先占位。
    class SyscallHandler final
    {
    public:
        SyscallHandler(core::UcBackend &backend, core::Memory &memory);

        [[nodiscard]] bool Install(std::string *error);

        // 直接按 NR 分发一次（读当前寄存器作为入参），结果写 X0。返回是否已处理。
        bool Dispatch(uint32_t nr);

        void set_pid(uint32_t pid) { pid_ = pid; }
        [[nodiscard]] uint32_t pid() const { return pid_; }
        void set_svc_memory(core::SvcMemory *svc) { svc_ = svc; }
        void SetLogger(std::function<void(uint32_t)> logger) { logger_ = logger; }

    private:
        enum class FdKind
        {
            Stdio,
            DriverRandom,
            DriverNull,
            ByteArray
        };

        struct VirtualFile
        {
            FdKind kind = FdKind::Stdio;
            std::string path;
            std::vector<uint8_t> data;
            uint64_t pos = 0;
        };

        static void IntrCallback(uc_engine *uc, uint32_t intno, void *user);
        void HandleIntr(uint32_t intno);

        [[nodiscard]] uint64_t Arg(int index);
        void SetResult(uint64_t value);
        void SetErrno(int value) { errno_ = value; }

        // 各 syscall 实现（返回写入 X0 的值）。
        uint64_t SysMmap();
        uint64_t SysMunmap();
        uint64_t SysMprotect();
        uint64_t SysBrk();
        uint64_t SysClockGettime();
        uint64_t SysGettimeofday();
        uint64_t SysSysinfo();
        uint64_t SysGetpid();
        uint64_t SysGetppid();
        uint64_t SysGetuid();
        uint64_t SysGettid();
        uint64_t SysPrctl();
        uint64_t SysSigaltstack();
        uint64_t SysSigaction();
        uint64_t SysSigprocmask();
        uint64_t SysSocket();
        uint64_t SysStatfs64();
        uint64_t SysOpenat();
        uint64_t SysClose();
        uint64_t SysRead();
        uint64_t SysWrite();
        uint64_t SysLseek();
        uint64_t SysFstat();
        uint64_t SysFstatat64();
        uint64_t SysFcntl();
        uint64_t SysFaccessat();
        uint64_t SysPipe2();
        // 线程相关（M5 完整实现；此处返回可接受的占位）。
        uint64_t SysFutex();
        uint64_t SysClone();
        uint64_t SysWait4();
        uint64_t SysMadvise();

        int AllocateFd(VirtualFile file);
        VirtualFile *FindFd(int fd);
        void WriteStat64(uint64_t addr, uint32_t mode, uint64_t size, uint32_t blksize);

        core::UcBackend &backend_;
        core::Memory &memory_;
        uint32_t pid_ = 0x1234;
        uint32_t tid_ = 0x1234;
        uint64_t brk_ = core::kHeapBase;
        int errno_ = 0;
        int next_fd_ = 3;
        std::map<int, VirtualFile> fds_;
        bool installed_ = false;
        core::SvcMemory *svc_ = nullptr;
        std::function<void(uint32_t)> logger_;
    };

} // namespace metasec::linux

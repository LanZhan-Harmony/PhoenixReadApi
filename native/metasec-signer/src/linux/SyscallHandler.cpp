#include "linux/SyscallHandler.h"

#include <chrono>
#include <cstring>
#include <random>

#include "core/Profile.h"
#include "core/SvcMemory.h"
#include "unicorn.h"

namespace metasec::linux
{
    namespace
    {

        // ARM64 异常号（unidbg ARM.java）。
        constexpr uint32_t kExcpSwi = 2;

        // syscall 编号。
        constexpr uint32_t kSysFcntl = 25;
        constexpr uint32_t kSysStatfs64 = 43;
        constexpr uint32_t kSysFaccessat = 48;
        constexpr uint32_t kSysOpenat = 56;
        constexpr uint32_t kSysClose = 57;
        constexpr uint32_t kSysPipe2 = 59;
        constexpr uint32_t kSysLseek = 62;
        constexpr uint32_t kSysRead = 63;
        constexpr uint32_t kSysWrite = 64;
        constexpr uint32_t kSysFstatat64 = 79;
        constexpr uint32_t kSysFstat = 80;
        constexpr uint32_t kSysFutex = 98;
        constexpr uint32_t kSysClockGettime = 113;
        constexpr uint32_t kSysSigaltstack = 132;
        constexpr uint32_t kSysSigaction = 134;
        constexpr uint32_t kSysSigprocmask = 135;
        constexpr uint32_t kSysPrctl = 167;
        constexpr uint32_t kSysGettimeofday = 169;
        constexpr uint32_t kSysGetpid = 172;
        constexpr uint32_t kSysGetppid = 173;
        constexpr uint32_t kSysGetuid = 174;
        constexpr uint32_t kSysGettid = 178;
        constexpr uint32_t kSysSysinfo = 179;
        constexpr uint32_t kSysSocket = 198;
        constexpr uint32_t kSysBrk = 214;
        constexpr uint32_t kSysMunmap = 215;
        constexpr uint32_t kSysClone = 220;
        constexpr uint32_t kSysMmap = 222;
        constexpr uint32_t kSysMprotect = 226;
        constexpr uint32_t kSysMadvise = 233;
        constexpr uint32_t kSysWait4 = 260;

        constexpr uint32_t kMapFixed = 0x10;
        constexpr uint32_t kMapAnonymous = 0x20;

        constexpr uint32_t kSIfReg = 0x8000;
        constexpr uint32_t kSIfChr = 0x2000;

        std::mt19937 &Rng()
        {
            static thread_local std::mt19937 engine(0x9e3779b9u);
            return engine;
        }

    } // namespace

    SyscallHandler::SyscallHandler(core::UcBackend &backend, core::Memory &memory)
        : backend_(backend), memory_(memory) {}

    void SyscallHandler::IntrCallback(uc_engine * /*uc*/, uint32_t intno, void *user)
    {
        static_cast<SyscallHandler *>(user)->HandleIntr(intno);
    }

    bool SyscallHandler::Install(std::string *error)
    {
        const uc_err err =
            backend_.HookAdd(UC_HOOK_INTR, reinterpret_cast<void *>(&SyscallHandler::IntrCallback),
                             this);
        if (err != UC_ERR_OK)
        {
            if (error != nullptr)
            {
                *error = std::string("hook_add(UC_HOOK_INTR) failed: ") +
                         core::UcBackend::ErrorName(err);
            }
            return false;
        }
        installed_ = true;
        return true;
    }

    void SyscallHandler::HandleIntr(uint32_t intno)
    {
        if (intno != kExcpSwi)
        {
            return;
        }
        // 从指令中解出 svc 立即数：svc #0 为系统调用；svc #N(n!=0) 为 SVC 跳板（M4）。
        uint64_t pc = 0;
        (void)backend_.RegRead(UC_ARM64_REG_PC, &pc);
        uint32_t insn = 0;
        if (pc >= 4)
        {
            (void)backend_.Read(pc - 4, &insn, sizeof(insn));
        }
        const uint32_t swi = (insn >> 5) & 0xffffu;
        if (swi != 0)
        {
            if (svc_ != nullptr)
            {
                (void)svc_->Invoke(swi, backend_);
            }
            return; // SVC 跳板（JNI 等）
        }
        const bool prof = core::profile::enabled;
        const uint64_t t0 = prof ? core::profile::NowNs() : 0;
        uint64_t nr = 0;
        (void)backend_.RegRead(UC_ARM64_REG_X8, &nr);
        (void)Dispatch(static_cast<uint32_t>(nr & 0xffffffffu));
        if (prof)
        {
            core::profile::sys_ns += core::profile::NowNs() - t0;
            ++core::profile::sys_calls;
        }
    }

    bool SyscallHandler::Dispatch(uint32_t nr)
    {
        errno_ = 0;
        if (logger_)
        {
            logger_(nr);
        }
        switch (nr)
        {
        case kSysMmap:
            SetResult(SysMmap());
            return true;
        case kSysMunmap:
            SetResult(SysMunmap());
            return true;
        case kSysMprotect:
            SetResult(SysMprotect());
            return true;
        case kSysBrk:
            SetResult(SysBrk());
            return true;
        case kSysClockGettime:
            SetResult(SysClockGettime());
            return true;
        case kSysGettimeofday:
            SetResult(SysGettimeofday());
            return true;
        case kSysSysinfo:
            SetResult(SysSysinfo());
            return true;
        case kSysGetpid:
            SetResult(SysGetpid());
            return true;
        case kSysGetppid:
            SetResult(SysGetppid());
            return true;
        case kSysGetuid:
            SetResult(SysGetuid());
            return true;
        case kSysGettid:
            SetResult(SysGettid());
            return true;
        case kSysPrctl:
            SetResult(SysPrctl());
            return true;
        case kSysSigaltstack:
            SetResult(SysSigaltstack());
            return true;
        case kSysSigaction:
            SetResult(SysSigaction());
            return true;
        case kSysSigprocmask:
            SetResult(SysSigprocmask());
            return true;
        case kSysSocket:
            SetResult(SysSocket());
            return true;
        case kSysStatfs64:
            SetResult(SysStatfs64());
            return true;
        case kSysOpenat:
            SetResult(SysOpenat());
            return true;
        case kSysClose:
            SetResult(SysClose());
            return true;
        case kSysRead:
            SetResult(SysRead());
            return true;
        case kSysWrite:
            SetResult(SysWrite());
            return true;
        case kSysLseek:
            SetResult(SysLseek());
            return true;
        case kSysFstat:
            SetResult(SysFstat());
            return true;
        case kSysFstatat64:
            SetResult(SysFstatat64());
            return true;
        case kSysFcntl:
            SetResult(SysFcntl());
            return true;
        case kSysFaccessat:
            SetResult(SysFaccessat());
            return true;
        case kSysPipe2:
            SetResult(SysPipe2());
            return true;
        case kSysFutex:
            SetResult(SysFutex());
            return true;
        case kSysClone:
            SetResult(SysClone());
            return true;
        case kSysWait4:
            SetResult(SysWait4());
            return true;
        case kSysMadvise:
            SetResult(SysMadvise());
            return true;
        default:
            return false;
        }
    }

    uint64_t SyscallHandler::Arg(int index)
    {
        uint64_t value = 0;
        (void)backend_.RegRead(UC_ARM64_REG_X0 + index, &value);
        return value;
    }

    void SyscallHandler::SetResult(uint64_t value)
    {
        (void)backend_.RegWrite(UC_ARM64_REG_X0, value);
    }

    int SyscallHandler::AllocateFd(VirtualFile file)
    {
        const int fd = next_fd_++;
        fds_[fd] = std::move(file);
        return fd;
    }

    SyscallHandler::VirtualFile *SyscallHandler::FindFd(int fd)
    {
        const auto it = fds_.find(fd);
        return it == fds_.end() ? nullptr : &it->second;
    }

    void SyscallHandler::WriteStat64(uint64_t addr, uint32_t mode, uint64_t size,
                                     uint32_t blksize)
    {
        uint8_t buffer[128] = {0};
        const uint32_t type_mode = mode;
        std::memcpy(buffer + 16, &type_mode, 4); // st_mode
        std::memcpy(buffer + 48, &size, 8);      // st_size
        std::memcpy(buffer + 56, &blksize, 4);   // st_blksize
        (void)backend_.Write(addr, buffer, sizeof(buffer));
    }

    uint64_t SyscallHandler::SysMmap()
    {
        const uint64_t request = Arg(0);
        const uint64_t length = Arg(1);
        const uint64_t prot = Arg(2);
        const uint64_t flags = Arg(3);
        const int64_t fd = static_cast<int64_t>(Arg(4));
        const uint64_t offset = Arg(5);
        if (offset % core::kPageSize != 0)
        {
            SetErrno(22);
            return static_cast<uint64_t>(static_cast<int64_t>(-22));
        }
        uint64_t aligned = core::AlignUp(length, core::kPageSize);
        if (aligned == 0)
        {
            aligned = core::kPageSize;
        }
        const bool anonymous =
            ((flags & kMapAnonymous) != 0) || (request == 0 && fd <= 0 && offset == 0);
        if (anonymous && (flags & kMapFixed) != 0)
        {
            (void)memory_.UnmapRegion(request, aligned);
            if (memory_.MapRegion(request, aligned, static_cast<uint32_t>(prot)) == UC_ERR_OK)
            {
                return request;
            }
            return static_cast<uint64_t>(static_cast<int64_t>(-1));
        }
        if (anonymous || fd > 0)
        {
            const uint64_t addr = memory_.AllocateMapAddress(0, aligned);
            if (memory_.MapRegion(addr, aligned, static_cast<uint32_t>(prot)) == UC_ERR_OK)
            {
                return addr;
            }
            return static_cast<uint64_t>(static_cast<int64_t>(-1));
        }
        SetErrno(22);
        return static_cast<uint64_t>(static_cast<int64_t>(-22));
    }

    uint64_t SyscallHandler::SysMunmap()
    {
        const uint64_t start = core::AlignDown(Arg(0), core::kPageSize);
        const uint64_t length = core::AlignUp(Arg(1), core::kPageSize);
        (void)memory_.UnmapRegion(start, length);
        return 0;
    }

    uint64_t SyscallHandler::SysMprotect()
    {
        const uint64_t start = core::AlignDown(Arg(0), core::kPageSize);
        const uint64_t length = core::AlignUp(Arg(1), core::kPageSize);
        const uint64_t prot = Arg(2);
        if (backend_.Protect(start, length, static_cast<uint32_t>(prot)) != UC_ERR_OK)
        {
            SetErrno(22);
            return static_cast<uint64_t>(static_cast<int64_t>(-1));
        }
        return 0;
    }

    uint64_t SyscallHandler::SysBrk()
    {
        const uint64_t requested = Arg(0);
        if (requested == 0)
        {
            return brk_;
        }
        if (requested > brk_)
        {
            (void)memory_.MapRegion(brk_, requested - brk_, UC_PROT_READ | UC_PROT_WRITE);
            brk_ = requested;
        }
        else if (requested < brk_)
        {
            (void)memory_.UnmapRegion(requested, brk_ - requested);
            brk_ = requested;
        }
        return brk_;
    }

    uint64_t SyscallHandler::SysClockGettime()
    {
        const int64_t clock_id = static_cast<int64_t>(Arg(0));
        const uint64_t tp = Arg(1);
        int64_t ns = 0;
        if (clock_id == 0)
        { // CLOCK_REALTIME
            ns = std::chrono::duration_cast<std::chrono::nanoseconds>(
                     std::chrono::system_clock::now().time_since_epoch())
                     .count();
        }
        else
        {
            ns = std::chrono::duration_cast<std::chrono::nanoseconds>(
                     std::chrono::steady_clock::now().time_since_epoch())
                     .count();
        }
        const uint64_t sec = static_cast<uint64_t>(ns / 1000000000LL);
        const uint64_t nsec = static_cast<uint64_t>(ns % 1000000000LL);
        (void)backend_.Write(tp, &sec, sizeof(sec));
        (void)backend_.Write(tp + 8, &nsec, sizeof(nsec));
        return 0;
    }

    uint64_t SyscallHandler::SysGettimeofday()
    {
        const uint64_t tv = Arg(0);
        const int64_t ms = std::chrono::duration_cast<std::chrono::milliseconds>(
                               std::chrono::system_clock::now().time_since_epoch())
                               .count();
        const uint64_t sec = static_cast<uint64_t>(ms / 1000);
        const uint64_t usec = static_cast<uint64_t>((ms % 1000) * 1000);
        (void)backend_.Write(tv, &sec, sizeof(sec));
        (void)backend_.Write(tv + 8, &usec, sizeof(usec));
        return 0;
    }

    uint64_t SyscallHandler::SysSysinfo()
    {
        const uint64_t ptr = Arg(0);
        uint8_t buffer[128] = {0};
        const uint64_t uptime = 3600;
        const uint64_t totalram = 2097152;
        const uint64_t freeram = 1048576;
        const uint32_t mem_unit = 4096;
        std::memcpy(buffer + 0, &uptime, 8);
        std::memcpy(buffer + 0x20, &totalram, 8);
        std::memcpy(buffer + 0x28, &freeram, 8);
        std::memcpy(buffer + 0x68, &mem_unit, 4);
        (void)backend_.Write(ptr, buffer, sizeof(buffer));
        return 0;
    }

    uint64_t SyscallHandler::SysGetpid() { return pid_; }
    uint64_t SyscallHandler::SysGetppid() { return pid_; }
    uint64_t SyscallHandler::SysGetuid() { return 0; }
    uint64_t SyscallHandler::SysGettid() { return tid_; }
    uint64_t SyscallHandler::SysPrctl() { return 0; }
    uint64_t SyscallHandler::SysSigaltstack() { return 0; }
    uint64_t SyscallHandler::SysSigaction() { return 0; }
    uint64_t SyscallHandler::SysSigprocmask() { return 0; }

    uint64_t SyscallHandler::SysSocket()
    {
        SetErrno(13); // EACCES
        return static_cast<uint64_t>(static_cast<int64_t>(-1));
    }

    uint64_t SyscallHandler::SysStatfs64()
    {
        const uint64_t buf = Arg(1);
        uint8_t data[120] = {0};
        const uint64_t f_type = 0xef53;
        const uint64_t f_bsize = 4096;
        const uint64_t f_blocks = 16777216;
        const uint64_t f_bfree = 8388608;
        const uint64_t f_bavail = 8388608;
        const uint64_t f_files = 4194304;
        const uint64_t f_ffree = 2097152;
        const uint64_t f_namelen = 255;
        const uint64_t f_frsize = 4096;
        std::memcpy(data + 0x00, &f_type, 8);
        std::memcpy(data + 0x08, &f_bsize, 8);
        std::memcpy(data + 0x10, &f_blocks, 8);
        std::memcpy(data + 0x18, &f_bfree, 8);
        std::memcpy(data + 0x20, &f_bavail, 8);
        std::memcpy(data + 0x28, &f_files, 8);
        std::memcpy(data + 0x30, &f_ffree, 8);
        std::memcpy(data + 0x40, &f_namelen, 8);
        std::memcpy(data + 0x48, &f_frsize, 8);
        (void)backend_.Write(buf, data, sizeof(data));
        return 0;
    }

    uint64_t SyscallHandler::SysOpenat()
    {
        const uint64_t path_ptr = Arg(1);
        std::string path;
        for (int i = 0; i < 1024; ++i)
        {
            uint8_t ch = 0;
            if (backend_.Read(path_ptr + i, &ch, 1) != UC_ERR_OK || ch == 0)
            {
                break;
            }
            path.push_back(static_cast<char>(ch));
        }
        const bool enoent_always =
            path.find("zoneinfo/current/tzdata") != std::string::npos ||
            path.find("pmsg0") != std::string::npos;
        if (path.empty() || enoent_always)
        {
            SetErrno(2); // ENOENT
            return static_cast<uint64_t>(static_cast<int64_t>(-2));
        }
        VirtualFile file;
        file.path = path;
        if (path == "/dev/urandom" || path == "/dev/random" || path == "/dev/srandom")
        {
            file.kind = FdKind::DriverRandom;
            return static_cast<uint64_t>(AllocateFd(std::move(file)));
        }
        if (path == "/dev/null" || path == "/dev/zero")
        {
            file.kind = FdKind::DriverNull;
            return static_cast<uint64_t>(AllocateFd(std::move(file)));
        }
        // 其余文件（Android 系统文件/apk 等）本地不存在：按 ENOENT 处理。
        SetErrno(2);
        return static_cast<uint64_t>(static_cast<int64_t>(-2));
    }

    uint64_t SyscallHandler::SysClose()
    {
        const int fd = static_cast<int>(Arg(0));
        if (fds_.erase(fd) > 0)
        {
            return 0;
        }
        SetErrno(9); // EBADF
        return static_cast<uint64_t>(static_cast<int64_t>(-1));
    }

    uint64_t SyscallHandler::SysRead()
    {
        const int fd = static_cast<int>(Arg(0));
        const uint64_t buf = Arg(1);
        const uint64_t count = Arg(2);
        if (fd <= 2)
        {
            return 0; // stdin: EOF
        }
        VirtualFile *file = FindFd(fd);
        if (file == nullptr)
        {
            SetErrno(9);
            return static_cast<uint64_t>(static_cast<int64_t>(-1));
        }
        if (file->kind == FdKind::DriverRandom)
        {
            std::vector<uint8_t> bytes(static_cast<std::size_t>(count));
            for (std::size_t i = 0; i < bytes.size(); ++i)
            {
                bytes[i] = static_cast<uint8_t>(Rng()() & 0xffu);
            }
            if (!bytes.empty())
            {
                (void)backend_.Write(buf, bytes.data(), bytes.size());
            }
            return count;
        }
        if (file->kind == FdKind::DriverNull)
        {
            return 0;
        }
        if (file->kind == FdKind::ByteArray)
        {
            const uint64_t remaining = file->data.size() - file->pos;
            const uint64_t n = count < remaining ? count : remaining;
            if (n > 0)
            {
                (void)backend_.Write(buf, file->data.data() + file->pos, n);
                file->pos += n;
            }
            return n;
        }
        return 0;
    }

    uint64_t SyscallHandler::SysWrite()
    {
        const int fd = static_cast<int>(Arg(0));
        const uint64_t count = Arg(2);
        if (fd == 1 || fd == 2)
        {
            return count; // stdout/stderr：丢弃
        }
        return count;
    }

    uint64_t SyscallHandler::SysLseek()
    {
        const int fd = static_cast<int>(Arg(0));
        const int64_t offset = static_cast<int64_t>(Arg(1));
        const int whence = static_cast<int>(Arg(2));
        VirtualFile *file = FindFd(fd);
        if (file == nullptr)
        {
            SetErrno(9);
            return static_cast<uint64_t>(static_cast<int64_t>(-1));
        }
        int64_t base = 0;
        if (whence == 1)
        {
            base = static_cast<int64_t>(file->pos);
        }
        else if (whence == 2)
        {
            base = static_cast<int64_t>(file->data.size());
        }
        const int64_t next = base + offset;
        if (next < 0)
        {
            SetErrno(22);
            return static_cast<uint64_t>(static_cast<int64_t>(-1));
        }
        file->pos = static_cast<uint64_t>(next);
        return static_cast<uint64_t>(next);
    }

    uint64_t SyscallHandler::SysFstat()
    {
        const int fd = static_cast<int>(Arg(0));
        const uint64_t statbuf = Arg(1);
        if (fd <= 2)
        {
            WriteStat64(statbuf, kSIfChr | 0600, 0, static_cast<uint32_t>(core::kPageSize));
            return 0;
        }
        VirtualFile *file = FindFd(fd);
        if (file == nullptr)
        {
            SetErrno(9);
            return static_cast<uint64_t>(static_cast<int64_t>(-1));
        }
        const uint32_t mode = (file->kind == FdKind::ByteArray) ? (kSIfReg | 0644) : (kSIfChr | 0600);
        WriteStat64(statbuf, mode, file->data.size(), static_cast<uint32_t>(core::kPageSize));
        return 0;
    }

    uint64_t SyscallHandler::SysFstatat64()
    {
        const uint64_t statbuf = Arg(2);
        WriteStat64(statbuf, kSIfReg | 0644, 0, static_cast<uint32_t>(core::kPageSize));
        return 0;
    }

    uint64_t SyscallHandler::SysFcntl() { return 0; }

    uint64_t SyscallHandler::SysFaccessat()
    {
        SetErrno(13); // EACCES
        return static_cast<uint64_t>(static_cast<int64_t>(-1));
    }

    uint64_t SyscallHandler::SysPipe2()
    {
        const uint64_t pipefd = Arg(0);
        VirtualFile read_end;
        read_end.kind = FdKind::DriverNull;
        VirtualFile write_end;
        write_end.kind = FdKind::DriverNull;
        const int read_fd = AllocateFd(std::move(read_end));
        const int write_fd = AllocateFd(std::move(write_end));
        const uint32_t pair[2] = {static_cast<uint32_t>(read_fd), static_cast<uint32_t>(write_fd)};
        (void)backend_.Write(pipefd, pair, sizeof(pair));
        return 0;
    }

    uint64_t SyscallHandler::SysFutex() { return 0; }

    uint64_t SyscallHandler::SysClone()
    {
        const uint64_t flags = Arg(0);
        if (flags == 0x4111ULL)
        { // vfork：伪造子进程 pid（配合 wait4）
            return 14399;
        }
        return 14399; // M5 接入真实线程调度
    }

    uint64_t SyscallHandler::SysWait4()
    {
        const uint64_t status_ptr = Arg(1);
        if (status_ptr != 0)
        {
            const uint32_t status = 0;
            (void)backend_.Write(status_ptr, &status, sizeof(status));
        }
        return 14399;
    }

    uint64_t SyscallHandler::SysMadvise() { return 0; }

} // namespace metasec::linux

#pragma once

#include <cstdint>
#include <functional>
#include <map>
#include <optional>
#include <string>
#include <string_view>
#include <utility>
#include <vector>

#include "core/Memory.h"
#include "core/SvcMemory.h"
#include "core/UcBackend.h"

namespace metasec::jni
{

    class VaListReader;

    // 精简 JNI 运行时：用 32-bit 句柄(peer)表示 jclass/jobject/jstring/...，
    // 按标准 JNINativeInterface 槽位(字节偏移=slot*8)填充 `svc #N; ret` 跳板，
    // 供 libmetasec_ml.so 通过 (*env)->Func(env, ...) 回调。
    class JniRuntime final
    {
    public:
        JniRuntime(core::UcBackend &backend, core::Memory &memory, core::SvcMemory &svc);

        [[nodiscard]] bool Initialize(std::string *error);

        [[nodiscard]] uint64_t java_vm() const { return java_vm_; }
        [[nodiscard]] uint64_t jni_env() const { return jni_env_; }

        void SetLogger(std::function<void(const std::string &)> logger)
        {
            logger_ = std::move(logger);
        }
        // 重置 JNI 临时分配游标（多次签名时复用 scratch 区），并回收上一轮产生的临时 JNI 对象。
        void ResetScratch();
        // 测试/调试：返回某槽位(字节偏移)的跳板地址。
        [[nodiscard]] std::optional<uint64_t> SlotStub(uint64_t byte_offset) const;

        struct NativeMethod
        {
            std::string class_name;
            std::string name;
            std::string signature;
            uint64_t fn = 0;
        };
        [[nodiscard]] const std::vector<NativeMethod> &registered_natives() const
        {
            return natives_;
        }
        [[nodiscard]] std::optional<uint64_t> FindNative(std::string_view class_name,
                                                         std::string_view name_sig) const;

        // 公开的高层操作（供宿主调用 so 场景直接复用）。
        [[nodiscard]] uint32_t GetOrCreateClass(std::string_view name);
        [[nodiscard]] uint32_t NewString(std::string_view text);
        [[nodiscard]] std::optional<std::string> StringValue(uint32_t handle) const;
        [[nodiscard]] uint32_t NewObjectOfClass(std::string_view class_name);
        [[nodiscard]] uint32_t NewByteArrayFrom(const void *data, int len);
        [[nodiscard]] std::optional<int64_t> NumberValue(uint32_t handle) const;
        // 从 k3.a 返回的 Map / Object[] 解出 header（key->value）。
        [[nodiscard]] std::map<std::string, std::string> Harvest(uint32_t handle) const;

    private:
        enum class Kind
        {
            Class,
            String,
            ByteArray,
            ObjectArray,
            Object,
            Method,
            Wrapper,
            Map
        };

        struct JniObject
        {
            Kind kind = Kind::Object;
            std::string str;                // String 内容 / Class 名 / Method 名+sig
            std::vector<uint8_t> bytes;     // ByteArray
            std::vector<uint32_t> elements; // ObjectArray
            uint32_t class_handle = 0;      // Object: 所属类; Method: 所属类
            std::string method_name;
            std::string method_sig;
            uint32_t superclass = 0;                 // Class 父类
            std::map<std::string, uint64_t> natives; // Class: "name+sig" -> fn
            std::map<std::string, uint32_t> methods; // Class: "name+sig" -> Method 句柄
            int64_t num = 0;                         // Wrapper(Boolean/Integer/Long) 值
            std::map<std::string, std::string> map;  // Map: key -> value(String)
        };

        uint32_t NewHandle(Kind kind);
        // 回收上一轮签名期间创建的临时对象（ByteArray/ObjectArray/Object/Wrapper/Map），
        // 保留 Class/String/Method 等稳定句柄（供 intern 表与后续轮次复用）。
        void CollectTransient();
        void Log(const std::string &message) const
        {
            if (logger_)
            {
                logger_(message);
            }
        }
        JniObject *Get(uint32_t handle);
        const JniObject *Get(uint32_t handle) const;
        uint32_t CreateMethod(uint32_t class_handle, std::string_view name, std::string_view sig);

        // 读参数 / 写返回值（寄存器）。
        static uint64_t Arg(core::UcBackend &backend, int index);
        static void SetResult(core::UcBackend &backend, uint64_t value);
        std::string ReadCString(core::UcBackend &backend, uint64_t addr);
        uint64_t ScratchAlloc(uint64_t size);

        void InstallAll();

        // 各 JNI 函数实现（从寄存器取参、写 X0）。
        void OnFindClass(core::UcBackend &b);
        void OnGetObjectClass(core::UcBackend &b);
        void OnGetSuperclass(core::UcBackend &b);
        void OnIsInstanceOf(core::UcBackend &b);
        void OnGetMethodID(core::UcBackend &b);
        void OnGetStaticMethodID(core::UcBackend &b);
        void OnNewStringUTF(core::UcBackend &b);
        void OnGetStringLength(core::UcBackend &b);
        void OnGetStringUTFLength(core::UcBackend &b);
        void OnGetStringUTFChars(core::UcBackend &b);
        void OnNewByteArray(core::UcBackend &b);
        void OnGetArrayLength(core::UcBackend &b);
        void OnGetByteArrayRegion(core::UcBackend &b);
        void OnSetByteArrayRegion(core::UcBackend &b);
        void OnNewObjectArray(core::UcBackend &b);
        void OnGetObjectArrayElement(core::UcBackend &b);
        void OnSetObjectArrayElement(core::UcBackend &b);
        void OnRegisterNatives(core::UcBackend &b);
        void OnGetJavaVM(core::UcBackend &b);
        void OnNewGlobalRef(core::UcBackend &b);
        void OnNewLocalRef(core::UcBackend &b);
        void OnAllocObject(core::UcBackend &b);
        void OnNewObject(core::UcBackend &b);
        void OnIsSameObject(core::UcBackend &b);
        void OnGetEnv(core::UcBackend &b);
        void OnReturnZero(core::UcBackend &b);
        void OnReturnTrue(core::UcBackend &b);
        void OnReturnNull(core::UcBackend &b);
        uint64_t active_slot_ = 0;

        // Java 侧回调（对应 unidbg VM.Jni 的 call*MethodV）。
        void OnCallStaticObjectMethodV(core::UcBackend &b);
        void OnCallObjectMethodV(core::UcBackend &b);
        void OnCallBooleanMethodV(core::UcBackend &b);
        void OnCallIntMethodV(core::UcBackend &b);
        void OnCallLongMethodV(core::UcBackend &b);
        void OnCallVoidMethodV(core::UcBackend &b);
        uint64_t HandleMSbCallback(int opcode, VaListReader &reader);

        [[nodiscard]] uint32_t MakeWrapper(const char *class_name, int64_t value);
        [[nodiscard]] uint32_t NewObjectOf(const char *class_name);
        [[nodiscard]] std::string ClassNameOf(uint32_t class_handle) const;
        [[nodiscard]] static const char *SystemProperty(std::string_view key);
        void HarvestInto(uint32_t handle, std::map<std::string, std::string> &out, int depth) const;

        void AddJni(uint64_t table_base, uint64_t byte_offset,
                    void (JniRuntime::*handler)(core::UcBackend &));

        core::UcBackend &backend_;
        core::Memory &memory_;
        core::SvcMemory &svc_;

        uint64_t default_stub_ = 0;
        uint64_t impl_ = 0;    // JNIEnv 函数表(JNINativeInterface) guest 地址
        uint64_t jni_env_ = 0; // JNIEnv* guest 地址（其内容为 impl_）
        uint64_t java_vm_ = 0; // JavaVM* guest 地址（其内容为 invoke 表地址）
        uint64_t invoke_ = 0;  // JNIInvokeInterface guest 地址

        uint64_t scratch_base_ = 0x70000000ULL;
        uint64_t scratch_cursor_ = 0;
        uint64_t scratch_end_ = 0;

        std::map<uint32_t, JniObject> objects_;
        uint32_t next_handle_ = 0x10000;
        // 本轮签名开始时的新句柄水位线：handle >= sign_watermark_ 且非稳定类型的对象在下一轮被回收。
        uint32_t sign_watermark_ = 0;
        std::map<std::string, uint32_t> classes_;
        std::map<std::string, uint32_t> method_intern_; // "class->name+sig" -> 稳定 methodID
        std::map<std::string, uint32_t> string_intern_; // 内容 -> 稳定 String 句柄
        std::map<uint64_t, uint64_t> slot_stubs_;
        std::vector<NativeMethod> natives_;
        std::function<void(const std::string &)> logger_;
        std::string package_name_ = "com.phoenix.read";
        std::string app_version_ = "7.3.9.32";
        int64_t sdk_handle_ = 0;
    };

} // namespace metasec::jni

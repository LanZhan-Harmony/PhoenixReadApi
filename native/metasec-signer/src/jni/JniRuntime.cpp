#include "jni/JniRuntime.h"

#include <cstring>
#include <utility>

#include "core/Profile.h"
#include "unicorn.h"

namespace metasec::jni
{

    // 解析 ARM64 AAPCS64 的 va_list（复刻 unidbg VaList 的取参算法）。
    // va_list 布局：[0]=base_p, [8]=base_integer, [24]=mask_integer(int)。
    class VaListReader
    {
    public:
        VaListReader(core::UcBackend &backend, uint64_t va_list, std::string_view sig)
        {
            uint64_t base_p = 0;
            uint64_t base_integer = 0;
            int32_t mask_integer = 0;
            (void)backend.Read(va_list + 0, &base_p, 8);
            (void)backend.Read(va_list + 8, &base_integer, 8);
            (void)backend.Read(va_list + 24, &mask_integer, 4);
            std::vector<char> shorties;
            DecodeShorties(sig, shorties);
            for (const char type : shorties)
            {
                uint64_t ptr = 0;
                const bool in_reg = (static_cast<uint32_t>(mask_integer) & 0x80000000u) != 0;
                if (in_reg)
                {
                    if (mask_integer + 8 <= 0)
                    {
                        ptr = base_integer + static_cast<int64_t>(mask_integer);
                        mask_integer += 8;
                    }
                    else
                    {
                        ptr = base_p;
                        mask_integer += 8;
                        base_p = Align(base_p, type);
                    }
                }
                else
                {
                    ptr = base_p;
                    base_p = Align(base_p, type);
                }
                if (type == 'J')
                {
                    uint64_t v = 0;
                    (void)backend.Read(ptr, &v, 8);
                    values_.push_back(static_cast<int64_t>(v));
                }
                else if (type == 'D')
                {
                    values_.push_back(0);
                }
                else
                {
                    uint32_t v = 0;
                    (void)backend.Read(ptr, &v, 4);
                    values_.push_back(static_cast<int32_t>(v));
                }
            }
        }

        [[nodiscard]] int64_t Int(int index) const
        {
            return index >= 0 && index < static_cast<int>(values_.size())
                       ? static_cast<int32_t>(values_[index])
                       : 0;
        }
        [[nodiscard]] int64_t Long(int index) const
        {
            return index >= 0 && index < static_cast<int>(values_.size()) ? values_[index] : 0;
        }
        [[nodiscard]] uint32_t Obj(int index) const
        {
            return static_cast<uint32_t>(Long(index));
        }

    private:
        static uint64_t Align(uint64_t v, char type)
        {
            if (type == 'J' || type == 'L' || type == 'D')
            {
                return (v + 15) & ~static_cast<uint64_t>(7);
            }
            return (v + 11) & ~static_cast<uint64_t>(7);
        }
        static void DecodeShorties(std::string_view sig, std::vector<char> &out)
        {
            const std::size_t l = sig.find('(');
            if (l == std::string_view::npos)
            {
                return;
            }
            std::size_t i = l + 1;
            while (i < sig.size() && sig[i] != ')')
            {
                const char c = sig[i];
                if (c == '[')
                {
                    out.push_back('L');
                    ++i;
                    while (i < sig.size() && sig[i] == '[')
                    {
                        ++i;
                    }
                    if (i < sig.size() && sig[i] == 'L')
                    {
                        while (i < sig.size() && sig[i] != ';')
                        {
                            ++i;
                        }
                        if (i < sig.size())
                        {
                            ++i;
                        }
                    }
                    else if (i < sig.size())
                    {
                        ++i;
                    }
                }
                else if (c == 'L')
                {
                    out.push_back('L');
                    while (i < sig.size() && sig[i] != ';')
                    {
                        ++i;
                    }
                    if (i < sig.size())
                    {
                        ++i;
                    }
                }
                else
                {
                    out.push_back(c);
                    ++i;
                }
            }
        }

        std::vector<int64_t> values_;
    };

    namespace
    {

        // 标准 JNINativeInterface 槽位（字节偏移 = slot * 8）。
        constexpr uint64_t kSlotFindClass = 0x30;
        constexpr uint64_t kSlotGetSuperclass = 0x50;
        constexpr uint64_t kSlotExceptionOccurred = 0x78;
        constexpr uint64_t kSlotExceptionClear = 0x80;
        constexpr uint64_t kSlotNewGlobalRef = 0xa8;
        constexpr uint64_t kSlotDeleteGlobalRef = 0xb0;
        constexpr uint64_t kSlotDeleteLocalRef = 0xb8;
        constexpr uint64_t kSlotIsSameObject = 0xc0;
        constexpr uint64_t kSlotNewLocalRef = 0xc8;
        constexpr uint64_t kSlotEnsureLocalCapacity = 0xd0;
        constexpr uint64_t kSlotAllocObject = 0xd8;
        constexpr uint64_t kSlotNewObject = 0xe0;
        constexpr uint64_t kSlotNewObjectV = 0xe8;
        constexpr uint64_t kSlotGetObjectClass = 0xf8;
        constexpr uint64_t kSlotIsInstanceOf = 0x100;
        constexpr uint64_t kSlotGetMethodID = 0x108;
        constexpr uint64_t kSlotCallObjectMethod = 0x110;
        constexpr uint64_t kSlotCallObjectMethodV = 0x118;
        constexpr uint64_t kSlotCallBooleanMethodV = 0x130;
        constexpr uint64_t kSlotCallIntMethodV = 0x190;
        constexpr uint64_t kSlotCallLongMethodV = 0x1a8;
        constexpr uint64_t kSlotCallVoidMethodV = 0x1f0;
        constexpr uint64_t kSlotGetFieldID = 0x2f0;
        constexpr uint64_t kSlotGetStaticMethodID = 0x388;
        constexpr uint64_t kSlotCallStaticObjectMethodV = 0x398;
        constexpr uint64_t kSlotCallStaticBooleanMethodV = 0x3b0;
        constexpr uint64_t kSlotCallStaticIntMethodV = 0x410;
        constexpr uint64_t kSlotCallStaticLongMethodV = 0x428;
        constexpr uint64_t kSlotCallStaticVoidMethodV = 0x470;
        constexpr uint64_t kSlotGetStringLength = 0x520;
        constexpr uint64_t kSlotNewStringUTF = 0x538;
        constexpr uint64_t kSlotGetStringUTFLength = 0x540;
        constexpr uint64_t kSlotGetStringUTFChars = 0x548;
        constexpr uint64_t kSlotReleaseStringUTFChars = 0x550;
        constexpr uint64_t kSlotGetArrayLength = 0x558;
        constexpr uint64_t kSlotNewObjectArray = 0x560;
        constexpr uint64_t kSlotGetObjectArrayElement = 0x568;
        constexpr uint64_t kSlotSetObjectArrayElement = 0x570;
        constexpr uint64_t kSlotNewByteArray = 0x580;
        constexpr uint64_t kSlotGetByteArrayRegion = 0x640;
        constexpr uint64_t kSlotSetByteArrayRegion = 0x680;
        constexpr uint64_t kSlotRegisterNatives = 0x6b8;
        constexpr uint64_t kSlotGetJavaVM = 0x6d8;
        constexpr uint64_t kSlotExceptionCheck = 0x720;
        constexpr uint64_t kSlotGetObjectRefType = 0x740;

    } // namespace

    JniRuntime::JniRuntime(core::UcBackend &backend, core::Memory &memory, core::SvcMemory &svc)
        : backend_(backend), memory_(memory), svc_(svc) {}

    uint64_t JniRuntime::Arg(core::UcBackend &backend, int index)
    {
        uint64_t value = 0;
        (void)backend.RegRead(UC_ARM64_REG_X0 + index, &value);
        return value;
    }

    void JniRuntime::SetResult(core::UcBackend &backend, uint64_t value)
    {
        (void)backend.RegWrite(UC_ARM64_REG_X0, value);
    }

    std::string JniRuntime::ReadCString(core::UcBackend &backend, uint64_t addr)
    {
        std::string text;
        if (addr == 0)
        {
            return text;
        }
        for (int i = 0; i < 4096; ++i)
        {
            uint8_t ch = 0;
            if (backend.Read(addr + i, &ch, 1) != UC_ERR_OK || ch == 0)
            {
                break;
            }
            text.push_back(static_cast<char>(ch));
        }
        return text;
    }

    uint64_t JniRuntime::ScratchAlloc(uint64_t size)
    {
        scratch_cursor_ = core::AlignUp(scratch_cursor_, 8);
        const uint64_t addr = scratch_cursor_;
        scratch_cursor_ += core::AlignUp(size, 8);
        if (scratch_cursor_ > scratch_end_)
        {
            return 0;
        }
        return addr;
    }

    uint32_t JniRuntime::NewHandle(Kind kind)
    {
        const uint32_t handle = next_handle_++;
        JniObject object;
        object.kind = kind;
        objects_[handle] = object;
        if (core::profile::enabled)
        {
            ++core::profile::object_handles;
            ++core::profile::object_live;
            ++core::profile::live_by_kind[static_cast<int>(kind)];
        }
        return handle;
    }

    JniRuntime::JniObject *JniRuntime::Get(uint32_t handle)
    {
        const auto it = objects_.find(handle);
        return it == objects_.end() ? nullptr : &it->second;
    }

    const JniRuntime::JniObject *JniRuntime::Get(uint32_t handle) const
    {
        const auto it = objects_.find(handle);
        return it == objects_.end() ? nullptr : &it->second;
    }

    uint32_t JniRuntime::GetOrCreateClass(std::string_view name)
    {
        const auto it = classes_.find(std::string(name));
        if (it != classes_.end())
        {
            return it->second;
        }
        const uint32_t handle = NewHandle(Kind::Class);
        JniObject &object = objects_[handle];
        object.str = std::string(name);
        object.class_handle = handle;
        object.superclass = 0;
        if (name != "java/lang/Object")
        {
            object.superclass = GetOrCreateClass("java/lang/Object");
        }
        classes_.emplace(std::string(name), handle);
        return handle;
    }

    void JniRuntime::ResetScratch()
    {
        CollectTransient();
        scratch_cursor_ = scratch_base_;
        sign_watermark_ = next_handle_;
    }

    void JniRuntime::CollectTransient()
    {
        for (std::map<uint32_t, JniObject>::iterator it = objects_.begin(); it != objects_.end();)
        {
            if (it->first < sign_watermark_)
            {
                ++it;
                continue;
            }
            const Kind kind = it->second.kind;
            // Class/Method 为跨轮稳定的元数据句柄（有界），保留。
            if (kind == Kind::Class || kind == Kind::Method)
            {
                ++it;
                continue;
            }
            // String：回收前同时移除 intern 映射，避免下次同内容返回已删除的句柄。
            // 依据：unidbg 参考实现的 NewStringUTF 每次都新建对象、不做跨轮 intern，
            // 故回收签名过程中产生的字符串不改变原生可见语义（内容读取不受影响）。
            if (kind == Kind::String)
            {
                const std::map<std::string, uint32_t>::iterator sit =
                    string_intern_.find(it->second.str);
                if (sit != string_intern_.end() && sit->second == it->first)
                {
                    string_intern_.erase(sit);
                }
            }
            const int kind_index = static_cast<int>(it->second.kind);
            it = objects_.erase(it);
            if (core::profile::enabled)
            {
                if (core::profile::object_live > 0)
                {
                    --core::profile::object_live;
                }
                if (core::profile::live_by_kind[kind_index] > 0)
                {
                    --core::profile::live_by_kind[kind_index];
                }
            }
        }
    }

    uint32_t JniRuntime::NewString(std::string_view text)
    {
        const std::string key(text);
        const auto it = string_intern_.find(key);
        if (it != string_intern_.end())
        {
            return it->second; // 同内容 -> 同一稳定句柄（对齐 JVM intern/hashCode 语义）
        }
        const uint32_t handle = NewHandle(Kind::String);
        objects_[handle].str = key;
        objects_[handle].class_handle = GetOrCreateClass("java/lang/String");
        string_intern_.emplace(key, handle);
        return handle;
    }

    std::optional<std::string> JniRuntime::StringValue(uint32_t handle) const
    {
        const JniObject *object = Get(handle);
        if (object == nullptr || object->kind != Kind::String)
        {
            return std::nullopt;
        }
        return object->str;
    }

    uint32_t JniRuntime::NewObjectOfClass(std::string_view class_name)
    {
        return NewObjectOf(std::string(class_name).c_str());
    }

    uint32_t JniRuntime::NewByteArrayFrom(const void *data, int len)
    {
        const uint32_t handle = NewHandle(Kind::ByteArray);
        objects_[handle].class_handle = GetOrCreateClass("[B");
        if (data != nullptr && len > 0)
        {
            const uint8_t *bytes = static_cast<const uint8_t *>(data);
            objects_[handle].bytes.assign(bytes, bytes + len);
        }
        return handle;
    }

    std::optional<int64_t> JniRuntime::NumberValue(uint32_t handle) const
    {
        const JniObject *object = Get(handle);
        if (object != nullptr && object->kind == Kind::Wrapper)
        {
            return object->num;
        }
        return std::nullopt;
    }

    uint32_t JniRuntime::CreateMethod(uint32_t class_handle, std::string_view name,
                                      std::string_view sig)
    {
        const std::string key = ClassNameOf(class_handle) + "->" + std::string(name) +
                                std::string(sig);
        const auto it = method_intern_.find(key);
        if (it != method_intern_.end())
        {
            return it->second; // 同一方法 -> 稳定 methodID（对齐 JVM methodID 稳定性）
        }
        const uint32_t handle = NewHandle(Kind::Method);
        JniObject &object = objects_[handle];
        object.class_handle = class_handle;
        object.method_name = std::string(name);
        object.method_sig = std::string(sig);
        object.str = std::string(name) + std::string(sig);
        JniObject *clazz = Get(class_handle);
        if (clazz != nullptr)
        {
            clazz->methods[object.str] = handle;
        }
        method_intern_.emplace(key, handle);
        return handle;
    }

    void JniRuntime::AddJni(uint64_t table_base, uint64_t byte_offset,
                            void (JniRuntime::*handler)(core::UcBackend &))
    {
        const uint64_t stub = svc_.Register([this, handler, byte_offset](core::UcBackend &backend)
                                            {
        active_slot_ = byte_offset;
        if (core::profile::enabled) {
            const uint64_t t0 = core::profile::NowNs();
            (this->*handler)(backend);
            core::profile::jni_ns += core::profile::NowNs() - t0;
            ++core::profile::jni_calls;
        } else {
            (this->*handler)(backend);
        } });
        (void)backend_.Write(table_base + byte_offset, &stub, sizeof(stub));
        if (table_base == impl_)
        {
            slot_stubs_[byte_offset] = stub;
        }
    }

    bool JniRuntime::Initialize(std::string *error)
    {
        // JNI 临时区（GetStringUTFChars 等返回的 guest 指针）。
        if (backend_.Map(scratch_base_, 0x100000, UC_PROT_READ | UC_PROT_WRITE) != UC_ERR_OK)
        {
            if (error != nullptr)
            {
                *error = "failed to map JNI scratch";
            }
            return false;
        }
        scratch_cursor_ = scratch_base_;
        scratch_end_ = scratch_base_ + 0x100000;

        default_stub_ = svc_.Register([this](core::UcBackend &backend)
                                      {
        Log("DEFAULT stub");
        const uint64_t zero = 0;
        (void)backend.RegWrite(UC_ARM64_REG_X0, zero); });

        impl_ = svc_.Allocate(0x750, 8);
        for (uint64_t off = 0; off <= 0x748; off += 8)
        {
            (void)backend_.Write(impl_ + off, &default_stub_, sizeof(default_stub_));
        }

        AddJni(impl_, kSlotFindClass, &JniRuntime::OnFindClass);
        AddJni(impl_, kSlotGetSuperclass, &JniRuntime::OnGetSuperclass);
        AddJni(impl_, kSlotExceptionOccurred, &JniRuntime::OnReturnNull);
        AddJni(impl_, kSlotExceptionClear, &JniRuntime::OnReturnZero);
        AddJni(impl_, 0x88, &JniRuntime::OnReturnZero);
        AddJni(impl_, kSlotNewGlobalRef, &JniRuntime::OnNewGlobalRef);
        AddJni(impl_, kSlotDeleteGlobalRef, &JniRuntime::OnReturnZero);
        AddJni(impl_, kSlotDeleteLocalRef, &JniRuntime::OnReturnZero);
        AddJni(impl_, kSlotIsSameObject, &JniRuntime::OnIsSameObject);
        AddJni(impl_, kSlotNewLocalRef, &JniRuntime::OnNewLocalRef);
        AddJni(impl_, kSlotEnsureLocalCapacity, &JniRuntime::OnReturnZero);
        AddJni(impl_, kSlotAllocObject, &JniRuntime::OnAllocObject);
        AddJni(impl_, kSlotNewObject, &JniRuntime::OnNewObject);
        AddJni(impl_, kSlotNewObjectV, &JniRuntime::OnNewObject);
        AddJni(impl_, kSlotGetObjectClass, &JniRuntime::OnGetObjectClass);
        AddJni(impl_, kSlotIsInstanceOf, &JniRuntime::OnIsInstanceOf);
        AddJni(impl_, kSlotGetMethodID, &JniRuntime::OnGetMethodID);
        AddJni(impl_, kSlotCallObjectMethod, &JniRuntime::OnCallObjectMethodV);
        AddJni(impl_, kSlotCallObjectMethodV, &JniRuntime::OnCallObjectMethodV);
        AddJni(impl_, kSlotCallBooleanMethodV, &JniRuntime::OnCallBooleanMethodV);
        AddJni(impl_, kSlotCallIntMethodV, &JniRuntime::OnCallIntMethodV);
        AddJni(impl_, kSlotCallLongMethodV, &JniRuntime::OnCallLongMethodV);
        AddJni(impl_, kSlotCallVoidMethodV, &JniRuntime::OnCallVoidMethodV);
        AddJni(impl_, kSlotGetFieldID, &JniRuntime::OnReturnZero);
        AddJni(impl_, kSlotGetStaticMethodID, &JniRuntime::OnGetStaticMethodID);
        AddJni(impl_, kSlotCallStaticObjectMethodV, &JniRuntime::OnCallStaticObjectMethodV);
        AddJni(impl_, kSlotCallStaticBooleanMethodV, &JniRuntime::OnReturnZero);
        AddJni(impl_, kSlotCallStaticIntMethodV, &JniRuntime::OnReturnZero);
        AddJni(impl_, kSlotCallStaticLongMethodV, &JniRuntime::OnReturnZero);
        AddJni(impl_, kSlotCallStaticVoidMethodV, &JniRuntime::OnReturnZero);
        AddJni(impl_, kSlotGetStringLength, &JniRuntime::OnGetStringLength);
        AddJni(impl_, kSlotNewStringUTF, &JniRuntime::OnNewStringUTF);
        AddJni(impl_, kSlotGetStringUTFLength, &JniRuntime::OnGetStringUTFLength);
        AddJni(impl_, kSlotGetStringUTFChars, &JniRuntime::OnGetStringUTFChars);
        AddJni(impl_, kSlotReleaseStringUTFChars, &JniRuntime::OnReturnZero);
        AddJni(impl_, kSlotGetArrayLength, &JniRuntime::OnGetArrayLength);
        AddJni(impl_, kSlotNewObjectArray, &JniRuntime::OnNewObjectArray);
        AddJni(impl_, kSlotGetObjectArrayElement, &JniRuntime::OnGetObjectArrayElement);
        AddJni(impl_, kSlotSetObjectArrayElement, &JniRuntime::OnSetObjectArrayElement);
        AddJni(impl_, kSlotNewByteArray, &JniRuntime::OnNewByteArray);
        AddJni(impl_, kSlotGetByteArrayRegion, &JniRuntime::OnGetByteArrayRegion);
        AddJni(impl_, kSlotSetByteArrayRegion, &JniRuntime::OnSetByteArrayRegion);
        AddJni(impl_, kSlotRegisterNatives, &JniRuntime::OnRegisterNatives);
        AddJni(impl_, kSlotGetJavaVM, &JniRuntime::OnGetJavaVM);
        AddJni(impl_, 0x710, &JniRuntime::OnNewLocalRef);
        AddJni(impl_, 0x718, &JniRuntime::OnReturnZero);
        AddJni(impl_, kSlotExceptionCheck, &JniRuntime::OnReturnZero);
        AddJni(impl_, kSlotGetObjectRefType, &JniRuntime::OnReturnTrue);

        jni_env_ = svc_.Allocate(8, 8);
        (void)backend_.Write(jni_env_, &impl_, sizeof(impl_));

        invoke_ = svc_.Allocate(64, 8);
        for (uint64_t off = 0; off < 64; off += 8)
        {
            (void)backend_.Write(invoke_ + off, &default_stub_, sizeof(default_stub_));
        }
        AddJni(invoke_, 0x30, &JniRuntime::OnGetEnv); // JNIInvokeInterface.GetEnv

        java_vm_ = svc_.Allocate(8, 8);
        (void)backend_.Write(java_vm_, &invoke_, sizeof(invoke_));

        // 建立与 MetasecEmulator 一致的类继承链（so 会沿 superclass 遍历校验）。
        const auto define = [this](const char *name, uint32_t super_handle) -> uint32_t
        {
            const uint32_t handle = GetOrCreateClass(name);
            objects_[handle].superclass = super_handle;
            return handle;
        };
        const uint32_t object = GetOrCreateClass("java/lang/Object");
        objects_[object].superclass = 0;
        (void)GetOrCreateClass("java/lang/String");
        (void)GetOrCreateClass("java/lang/Class");
        (void)GetOrCreateClass("java/lang/Boolean");
        (void)GetOrCreateClass("java/lang/Integer");
        (void)GetOrCreateClass("java/lang/Long");
        (void)GetOrCreateClass("java/lang/Float");
        (void)GetOrCreateClass("java/util/HashMap");
        (void)GetOrCreateClass("java/util/Map");
        const uint32_t context = define("android/content/Context", object);
        const uint32_t context_wrapper = define("android/content/ContextWrapper", context);
        (void)define("android/app/Application", context_wrapper);
        (void)define("android/content/Intent", object);
        (void)define("android/os/Bundle", object);
        (void)define("android/content/ContentResolver", object);
        (void)define("android/content/pm/PackageManager", object);
        const uint32_t k3 = define("ms/bd/c/k3", object);
        const uint32_t q2 = define("ms/bd/c/q2", k3);
        (void)define("com/bytedance/mobsec/metasec/ml/MS", q2);
        (void)define("ms/bd/c/f3", object);
        // 初始化阶段结束：把水位线设为当前 next_handle_，使初始化产生的对象全部保留，
        // 仅回收后续签名轮次产生的临时对象（B1：修复 JNI 对象表只增不删的泄漏）。
        sign_watermark_ = next_handle_;
        return true;
    }

    std::optional<uint64_t> JniRuntime::SlotStub(uint64_t byte_offset) const
    {
        const auto it = slot_stubs_.find(byte_offset);
        if (it == slot_stubs_.end())
        {
            return std::nullopt;
        }
        return it->second;
    }

    std::optional<uint64_t> JniRuntime::FindNative(std::string_view class_name,
                                                   std::string_view name_sig) const
    {
        for (const NativeMethod &method : natives_)
        {
            if (method.class_name == class_name &&
                (method.name + method.signature) == name_sig)
            {
                return method.fn;
            }
        }
        return std::nullopt;
    }

    // ---- JNI handlers ----

    void JniRuntime::OnFindClass(core::UcBackend &b)
    {
        const std::string name = ReadCString(b, Arg(b, 1));
        Log("FindClass " + name);
        SetResult(b, GetOrCreateClass(name));
    }
    void JniRuntime::OnGetObjectClass(core::UcBackend &b)
    {
        Log("getObjectClass");
        const JniObject *object = Get(static_cast<uint32_t>(Arg(b, 1)));
        if (object == nullptr)
        {
            SetResult(b, 0);
        }
        else if (object->kind == Kind::Class)
        {
            SetResult(b, GetOrCreateClass("java/lang/Class"));
        }
        else
        {
            SetResult(b, object->class_handle);
        }
    }
    void JniRuntime::OnGetSuperclass(core::UcBackend &b)
    {
        Log("getSuperclass");
        const JniObject *object = Get(static_cast<uint32_t>(Arg(b, 1)));
        SetResult(b, object != nullptr ? object->superclass : 0);
    }
    void JniRuntime::OnIsInstanceOf(core::UcBackend &b)
    {
        Log("isInstanceOf");
        const uint32_t object_handle = static_cast<uint32_t>(Arg(b, 1));
        const uint32_t class_handle = static_cast<uint32_t>(Arg(b, 2));
        const JniObject *object = Get(object_handle);
        const bool match = object != nullptr &&
                           (object->class_handle == class_handle || object_handle == class_handle);
        SetResult(b, match ? 1 : 0);
    }
    void JniRuntime::OnGetMethodID(core::UcBackend &b)
    {
        const std::string name = ReadCString(b, Arg(b, 2));
        const std::string sig = ReadCString(b, Arg(b, 3));
        Log("GetMethodID " + name + sig);
        SetResult(b, CreateMethod(static_cast<uint32_t>(Arg(b, 1)), name, sig));
    }
    void JniRuntime::OnGetStaticMethodID(core::UcBackend &b) { OnGetMethodID(b); }
    void JniRuntime::OnNewStringUTF(core::UcBackend &b)
    {
        Log("NewStringUTF");
        SetResult(b, NewString(ReadCString(b, Arg(b, 1))));
    }
    void JniRuntime::OnGetStringLength(core::UcBackend &b)
    {
        const JniObject *object = Get(static_cast<uint32_t>(Arg(b, 1)));
        SetResult(b, (object != nullptr && object->kind == Kind::String) ? object->str.size() : 0);
    }
    void JniRuntime::OnGetStringUTFLength(core::UcBackend &b)
    {
        const JniObject *object = Get(static_cast<uint32_t>(Arg(b, 1)));
        SetResult(b, (object != nullptr && object->kind == Kind::String) ? object->str.size() : 0);
    }
    void JniRuntime::OnGetStringUTFChars(core::UcBackend &b)
    {
        const JniObject *object = Get(static_cast<uint32_t>(Arg(b, 1)));
        const uint64_t is_copy_ptr = Arg(b, 2);
        if (object == nullptr || object->kind != Kind::String)
        {
            SetResult(b, 0);
            return;
        }
        const uint64_t ptr = ScratchAlloc(object->str.size() + 1);
        if (ptr == 0)
        {
            SetResult(b, 0);
            return;
        }
        (void)b.Write(ptr, object->str.data(), object->str.size());
        const uint8_t zero = 0;
        (void)b.Write(ptr + object->str.size(), &zero, 1);
        if (is_copy_ptr != 0)
        {
            const uint32_t one = 1;
            (void)b.Write(is_copy_ptr, &one, sizeof(one));
        }
        SetResult(b, ptr);
    }
    void JniRuntime::OnNewByteArray(core::UcBackend &b)
    {
        const uint32_t handle = NewHandle(Kind::ByteArray);
        objects_[handle].class_handle = GetOrCreateClass("[B");
        objects_[handle].bytes.assign(static_cast<std::size_t>(static_cast<int32_t>(Arg(b, 1))), 0);
        SetResult(b, handle);
    }
    void JniRuntime::OnGetArrayLength(core::UcBackend &b)
    {
        const JniObject *object = Get(static_cast<uint32_t>(Arg(b, 1)));
        uint64_t length = 0;
        if (object != nullptr)
        {
            if (object->kind == Kind::ByteArray)
            {
                length = object->bytes.size();
            }
            else if (object->kind == Kind::ObjectArray)
            {
                length = object->elements.size();
            }
        }
        SetResult(b, length);
    }
    void JniRuntime::OnGetByteArrayRegion(core::UcBackend &b)
    {
        JniObject *object = Get(static_cast<uint32_t>(Arg(b, 1)));
        const int64_t start = static_cast<int64_t>(Arg(b, 2));
        const int64_t length = static_cast<int64_t>(Arg(b, 3));
        const uint64_t buf = Arg(b, 4);
        if (object != nullptr && object->kind == Kind::ByteArray && start >= 0 && length >= 0 &&
            static_cast<uint64_t>(start + length) <= object->bytes.size())
        {
            (void)b.Write(buf, object->bytes.data() + start, static_cast<uint64_t>(length));
        }
        SetResult(b, 0);
    }
    void JniRuntime::OnSetByteArrayRegion(core::UcBackend &b)
    {
        JniObject *object = Get(static_cast<uint32_t>(Arg(b, 1)));
        const int64_t start = static_cast<int64_t>(Arg(b, 2));
        const int64_t length = static_cast<int64_t>(Arg(b, 3));
        const uint64_t buf = Arg(b, 4);
        if (object != nullptr && object->kind == Kind::ByteArray && start >= 0 && length >= 0 &&
            static_cast<uint64_t>(start + length) <= object->bytes.size())
        {
            (void)b.Read(buf, object->bytes.data() + start, static_cast<uint64_t>(length));
        }
        SetResult(b, 0);
    }
    void JniRuntime::OnNewObjectArray(core::UcBackend &b)
    {
        const uint32_t handle = NewHandle(Kind::ObjectArray);
        objects_[handle].class_handle = GetOrCreateClass("[Ljava/lang/Object;");
        objects_[handle].elements.assign(
            static_cast<std::size_t>(static_cast<int32_t>(Arg(b, 1))),
            static_cast<uint32_t>(Arg(b, 3)));
        SetResult(b, handle);
    }
    void JniRuntime::OnGetObjectArrayElement(core::UcBackend &b)
    {
        JniObject *object = Get(static_cast<uint32_t>(Arg(b, 1)));
        const uint64_t index = Arg(b, 2);
        uint64_t value = 0;
        if (object != nullptr && object->kind == Kind::ObjectArray && index < object->elements.size())
        {
            value = object->elements[index];
        }
        SetResult(b, value);
    }
    void JniRuntime::OnSetObjectArrayElement(core::UcBackend &b)
    {
        JniObject *object = Get(static_cast<uint32_t>(Arg(b, 1)));
        const uint64_t index = Arg(b, 2);
        if (object != nullptr && object->kind == Kind::ObjectArray && index < object->elements.size())
        {
            object->elements[index] = static_cast<uint32_t>(Arg(b, 3));
        }
        SetResult(b, 0);
    }
    void JniRuntime::OnRegisterNatives(core::UcBackend &b)
    {
        const uint32_t class_handle = static_cast<uint32_t>(Arg(b, 1));
        const uint64_t methods = Arg(b, 2);
        const int64_t count = static_cast<int64_t>(Arg(b, 3));
        Log("RegisterNatives class=" + std::to_string(class_handle) + " n=" + std::to_string(count));
        JniObject *clazz = Get(class_handle);
        const std::string class_name = clazz != nullptr ? clazz->str : std::string();
        for (int64_t i = 0; i < count; ++i)
        {
            const uint64_t base = methods + static_cast<uint64_t>(i) * 24;
            uint64_t name_ptr = 0;
            uint64_t sig_ptr = 0;
            uint64_t fn = 0;
            (void)b.Read(base, &name_ptr, 8);
            (void)b.Read(base + 8, &sig_ptr, 8);
            (void)b.Read(base + 16, &fn, 8);
            NativeMethod native;
            native.class_name = class_name;
            native.name = ReadCString(b, name_ptr);
            native.signature = ReadCString(b, sig_ptr);
            native.fn = fn;
            if (clazz != nullptr)
            {
                clazz->natives[native.name + native.signature] = fn;
            }
            natives_.push_back(std::move(native));
        }
        SetResult(b, 0);
    }
    void JniRuntime::OnGetJavaVM(core::UcBackend &b)
    {
        Log("GetJavaVM");
        const uint64_t out = Arg(b, 1);
        if (out != 0)
        {
            (void)b.Write(out, &java_vm_, sizeof(java_vm_));
        }
        SetResult(b, 0);
    }
    void JniRuntime::OnNewGlobalRef(core::UcBackend &b)
    {
        Log("newGlobalRef");
        SetResult(b, Arg(b, 1));
    }
    void JniRuntime::OnNewLocalRef(core::UcBackend &b) { SetResult(b, Arg(b, 1)); }
    void JniRuntime::OnAllocObject(core::UcBackend &b)
    {
        const uint32_t class_handle = static_cast<uint32_t>(Arg(b, 1));
        Log("newObject " + ClassNameOf(class_handle));
        const uint32_t handle = NewHandle(Kind::Object);
        objects_[handle].class_handle = class_handle;
        SetResult(b, handle);
    }
    void JniRuntime::OnNewObject(core::UcBackend &b)
    {
        const uint32_t class_handle = static_cast<uint32_t>(Arg(b, 1));
        const JniObject *method = Get(static_cast<uint32_t>(Arg(b, 2)));
        const std::string cn =
            method != nullptr ? ClassNameOf(method->class_handle) : ClassNameOf(class_handle);
        Log("newObject " + cn);
        uint32_t handle = 0;
        if (cn == "java/util/HashMap" || cn == "java/util/LinkedHashMap" || cn == "java/util/Map")
        {
            handle = NewHandle(Kind::Map);
            objects_[handle].class_handle = class_handle;
        }
        else
        {
            handle = NewHandle(Kind::Object);
            objects_[handle].class_handle = class_handle;
            if (method != nullptr)
            {
                VaListReader reader(b, Arg(b, 3), method->method_sig);
                if (cn == "java/lang/Long")
                {
                    objects_[handle].kind = Kind::Wrapper;
                    objects_[handle].num = reader.Long(0);
                }
                else if (cn == "java/lang/Integer")
                {
                    objects_[handle].kind = Kind::Wrapper;
                    objects_[handle].num = reader.Int(0);
                }
                else if (cn == "java/lang/Boolean")
                {
                    objects_[handle].kind = Kind::Wrapper;
                    objects_[handle].num = reader.Int(0) != 0 ? 1 : 0;
                }
            }
        }
        SetResult(b, handle);
    }
    void JniRuntime::OnIsSameObject(core::UcBackend &b)
    {
        SetResult(b, Arg(b, 1) == Arg(b, 2) ? 1 : 0);
    }
    void JniRuntime::OnGetEnv(core::UcBackend &b)
    {
        Log("JavaVM.GetEnv");
        const uint64_t out = Arg(b, 1);
        if (out != 0)
        {
            (void)b.Write(out, &jni_env_, sizeof(jni_env_));
        }
        SetResult(b, 0);
    }
    void JniRuntime::OnReturnZero(core::UcBackend &b)
    {
        Log("zero @" + std::to_string(active_slot_));
        SetResult(b, 0);
    }
    void JniRuntime::OnReturnTrue(core::UcBackend &b)
    {
        Log("true @" + std::to_string(active_slot_));
        SetResult(b, 1);
    }
    void JniRuntime::OnReturnNull(core::UcBackend &b)
    {
        Log("null @" + std::to_string(active_slot_));
        SetResult(b, 0);
    }

    std::string JniRuntime::ClassNameOf(uint32_t class_handle) const
    {
        const JniObject *object = Get(class_handle);
        return object != nullptr ? object->str : std::string();
    }

    uint32_t JniRuntime::MakeWrapper(const char *class_name, int64_t value)
    {
        const uint32_t handle = NewHandle(Kind::Wrapper);
        JniObject &object = objects_[handle];
        object.num = value;
        object.str = class_name;
        object.class_handle = GetOrCreateClass(class_name);
        return handle;
    }

    uint32_t JniRuntime::NewObjectOf(const char *class_name)
    {
        const uint32_t handle = NewHandle(Kind::Object);
        objects_[handle].class_handle = GetOrCreateClass(class_name);
        return handle;
    }

    const char *JniRuntime::SystemProperty(std::string_view key)
    {
        if (key == "http.agent")
        {
            return "Dalvik/2.1.0 (Linux; U; Android 17; WKL-AN20 Build/CP2A.260605.012)";
        }
        if (key == "java.vm.version")
            return "2.1.0";
        if (key == "java.vm.name")
            return "Dalvik";
        if (key == "os.arch")
            return "aarch64";
        if (key == "os.name")
            return "Linux";
        if (key == "os.version")
            return "6.6.30-android17-9-00001-g0c6b0b4c4e3f";
        if (key == "line.separator")
            return "\n";
        if (key == "file.separator")
            return "/";
        if (key == "path.separator")
            return ":";
        if (key == "user.home")
            return "";
        if (key == "java.io.tmpdir")
            return "/data/user/0/com.phoenix.read/cache";
        return nullptr;
    }

    uint64_t JniRuntime::HandleMSbCallback(int opcode, VaListReader &reader)
    {
        const int64_t handle = reader.Long(2);
        switch (opcode)
        {
        case 0x1000000e:
            return MakeWrapper("java/lang/Long", 2);
        case 0x10003:
            return NewString("/data/user/0/" + package_name_ + "/files/.msdata");
        case 0x10001:
            return NewString(app_version_);
        case 0x10002:
            return NewString(package_name_);
        case 0x1000001:
            return NewString("/data/app/" + package_name_ + "/base.apk");
        case 0x1000022:
            return 0; // 无持久化存储
        case 0x30004:
            return MakeWrapper("java/lang/Boolean", 1);
        case 0x2000001:
            if (handle != 0 && sdk_handle_ == 0)
            {
                sdk_handle_ = handle;
            }
            return MakeWrapper("java/lang/Boolean", 1);
        case 0x2000002:
            return MakeWrapper("java/lang/Boolean", 1);
        case 0x10008:
            return NewString("74332");
        case 0x20001:
        case 0x20002:
            return NewString("1");
        case 0x1000041:
        case 0x30005:
        case 0x200000d:
        case 0x200000e:
        case 0x200000f:
        case 0x9000001:
            return 0;
        default:
            Log("UNHANDLED opcode=" + std::to_string(opcode));
            return 0;
        }
    }

    void JniRuntime::OnCallStaticObjectMethodV(core::UcBackend &b)
    {
        const JniObject *method = Get(static_cast<uint32_t>(Arg(b, 2)));
        if (method == nullptr)
        {
            SetResult(b, 0);
            return;
        }
        const std::string cn = ClassNameOf(method->class_handle);
        const std::string &name = method->method_name;
        const std::string &sig = method->method_sig;
        Log("callStatic " + cn + "->" + name + sig);
        VaListReader reader(b, Arg(b, 3), sig);
        uint64_t result = 0;
        if (name == "b" && sig == "(IIJLjava/lang/String;Ljava/lang/Object;)Ljava/lang/Object;")
        {
            result = HandleMSbCallback(static_cast<int>(reader.Int(0)), reader);
        }
        else if (cn == "java/lang/Boolean" && name == "valueOf")
        {
            result = MakeWrapper("java/lang/Boolean", reader.Int(0) != 0 ? 1 : 0);
        }
        else if (cn == "java/lang/Integer" && name == "valueOf")
        {
            result = MakeWrapper("java/lang/Integer", static_cast<int32_t>(reader.Int(0)));
        }
        else if (cn == "java/lang/Long" && name == "valueOf")
        {
            result = MakeWrapper("java/lang/Long", reader.Long(0));
        }
        else if (cn == "java/lang/System" && name == "getProperty")
        {
            const JniObject *key_obj = Get(reader.Obj(0));
            const std::string key = key_obj != nullptr ? key_obj->str : std::string();
            const char *value = SystemProperty(key);
            result = value != nullptr ? NewString(value) : 0;
        }
        else
        {
            Log("jni-miss static " + cn + "->" + name + sig);
        }
        SetResult(b, result);
    }

    void JniRuntime::OnCallObjectMethodV(core::UcBackend &b)
    {
        const uint32_t object_handle = static_cast<uint32_t>(Arg(b, 1));
        const JniObject *method = Get(static_cast<uint32_t>(Arg(b, 2)));
        if (method == nullptr)
        {
            SetResult(b, 0);
            return;
        }
        const std::string cn = ClassNameOf(method->class_handle);
        const std::string &name = method->method_name;
        const std::string &sig = method->method_sig;
        Log("callObj " + cn + "->" + name + sig);
        VaListReader reader(b, Arg(b, 3), sig);
        uint64_t result = 0;
        if (name == "put" && cn.find("Map") != std::string::npos)
        {
            const JniObject *key_obj = Get(reader.Obj(0));
            const JniObject *val_obj = Get(reader.Obj(1));
            std::string key = key_obj != nullptr ? key_obj->str : std::string();
            std::string value;
            if (val_obj != nullptr)
            {
                if (val_obj->kind == Kind::String)
                {
                    value = val_obj->str;
                }
                else if (val_obj->kind == Kind::Wrapper)
                {
                    value = std::to_string(val_obj->num);
                }
            }
            JniObject *map_obj = Get(object_handle);
            if (map_obj != nullptr && map_obj->kind == Kind::Map)
            {
                map_obj->map[key] = value;
            }
            result = 0;
        }
        else if (name == "getPackageName")
        {
            result = NewString(package_name_);
        }
        else if (name == "getApplicationContext")
        {
            result = object_handle;
        }
        else if (name == "registerReceiver")
        {
            result = NewObjectOf("android/content/Intent");
        }
        else if (name == "getContentResolver")
        {
            result = NewObjectOf("android/content/ContentResolver");
        }
        else if (name == "getPackageManager")
        {
            result = NewObjectOf("android/content/pm/PackageManager");
        }
        else if (name == "getSystemService")
        {
            result = NewObjectOf("java/lang/Object");
        }
        else if (name == "getExtras")
        {
            result = NewObjectOf("android/os/Bundle");
        }
        else if (cn == "java/lang/String" && name == "getBytes")
        {
            const JniObject *str_obj = Get(object_handle);
            const std::string text =
                (str_obj != nullptr && str_obj->kind == Kind::String) ? str_obj->str : std::string();
            const uint32_t handle = NewHandle(Kind::ByteArray);
            objects_[handle].bytes.assign(text.begin(), text.end());
            result = handle;
        }
        else
        {
            Log("jni-miss " + cn + "->" + name + sig);
        }
        SetResult(b, result);
    }

    void JniRuntime::OnCallBooleanMethodV(core::UcBackend &b)
    {
        const uint32_t object_handle = static_cast<uint32_t>(Arg(b, 1));
        const JniObject *method = Get(static_cast<uint32_t>(Arg(b, 2)));
        const JniObject *object = Get(object_handle);
        if (method == nullptr)
        {
            SetResult(b, 0);
            return;
        }
        const std::string &name = method->method_name;
        VaListReader reader(b, Arg(b, 3), method->method_sig);
        int64_t result = 0;
        if (name == "booleanValue")
        {
            result = (object != nullptr && object->num != 0) ? 1 : 0;
        }
        else if (name == "getBoolean")
        {
            if (method->method_sig == "(Ljava/lang/String;Z)Z")
            {
                result = reader.Int(1) != 0 ? 1 : 0;
            }
        }
        SetResult(b, static_cast<uint64_t>(result));
    }

    void JniRuntime::OnCallIntMethodV(core::UcBackend &b)
    {
        const uint32_t object_handle = static_cast<uint32_t>(Arg(b, 1));
        const JniObject *method = Get(static_cast<uint32_t>(Arg(b, 2)));
        const JniObject *object = Get(object_handle);
        if (method == nullptr)
        {
            SetResult(b, 0);
            return;
        }
        const std::string &name = method->method_name;
        int64_t result = 0;
        if (name == "intValue")
        {
            result = object != nullptr ? object->num : 0;
        }
        (void)VaListReader(b, Arg(b, 3), method->method_sig);
        SetResult(b, static_cast<uint64_t>(result));
    }

    void JniRuntime::OnCallLongMethodV(core::UcBackend &b)
    {
        const uint32_t object_handle = static_cast<uint32_t>(Arg(b, 1));
        const JniObject *method = Get(static_cast<uint32_t>(Arg(b, 2)));
        const JniObject *object = Get(object_handle);
        if (method == nullptr)
        {
            SetResult(b, 0);
            return;
        }
        int64_t result = 0;
        if (method->method_name == "longValue")
        {
            result = object != nullptr ? object->num : 0;
        }
        (void)VaListReader(b, Arg(b, 3), method->method_sig);
        SetResult(b, static_cast<uint64_t>(result));
    }

    void JniRuntime::OnCallVoidMethodV(core::UcBackend &b)
    {
        const uint32_t object_handle = static_cast<uint32_t>(Arg(b, 1));
        const JniObject *method = Get(static_cast<uint32_t>(Arg(b, 2)));
        if (method != nullptr)
        {
            const std::string cn = ClassNameOf(method->class_handle);
            const std::string &name = method->method_name;
            const std::string &sig = method->method_sig;
            Log("callVoid " + cn + "->" + name + sig);
            VaListReader reader(b, Arg(b, 3), sig);
            if (name == "put" && cn.find("Map") != std::string::npos)
            {
                const JniObject *key_obj = Get(reader.Obj(0));
                const JniObject *val_obj = Get(reader.Obj(1));
                std::string key = key_obj != nullptr ? key_obj->str : std::string();
                std::string value;
                if (val_obj != nullptr)
                {
                    if (val_obj->kind == Kind::String)
                    {
                        value = val_obj->str;
                    }
                    else if (val_obj->kind == Kind::Wrapper)
                    {
                        value = std::to_string(val_obj->num);
                    }
                }
                JniObject *map_obj = Get(object_handle);
                if (map_obj != nullptr && map_obj->kind == Kind::Map)
                {
                    map_obj->map[key] = value;
                }
            }
        }
        SetResult(b, 0);
    }

    std::map<std::string, std::string> JniRuntime::Harvest(uint32_t handle) const
    {
        std::map<std::string, std::string> out;
        HarvestInto(handle, out, 0);
        return out;
    }

    void JniRuntime::HarvestInto(uint32_t handle, std::map<std::string, std::string> &out,
                                 int depth) const
    {
        const JniObject *object = Get(handle);
        if (object == nullptr || depth > 6)
        {
            return;
        }
        if (object->kind == Kind::Map)
        {
            for (const std::pair<const std::string, std::string> &kv : object->map)
            {
                out[kv.first] = kv.second;
            }
            return;
        }
        if (object->kind == Kind::ObjectArray)
        {
            std::vector<std::string> strings;
            bool all_strings = !object->elements.empty();
            for (const uint32_t element : object->elements)
            {
                const JniObject *element_obj = Get(element);
                if (element_obj != nullptr && element_obj->kind == Kind::String)
                {
                    strings.push_back(element_obj->str);
                }
                else
                {
                    all_strings = false;
                }
            }
            if (all_strings && strings.size() % 2 == 0)
            {
                for (std::size_t i = 0; i + 1 < strings.size(); i += 2)
                {
                    out[strings[i]] = strings[i + 1];
                }
            }
        }
    }

} // namespace metasec::jni

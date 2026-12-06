#pragma once

namespace metasec::core
{

    // 返回静态字符串形式的 Unicorn 版本，如 "2.1.4"。强制链接 uc_version。
    const char *UnicornVersion();

    // 打开一个 ARM64 引擎再关闭，验证 Unicorn 静态库链接与初始化可用。
    bool UnicornSelfTest();

} // namespace metasec::core

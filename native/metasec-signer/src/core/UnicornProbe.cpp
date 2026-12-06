#include "core/UnicornProbe.h"

#include <cstdio>
#include <mutex>

#include "unicorn.h"

namespace metasec::core
{

    const char *UnicornVersion()
    {
        static char buffer[32];
        static std::once_flag flag;
        std::call_once(flag, []
                       {
        unsigned int major = 0;
        unsigned int minor = 0;
        uc_version(&major, &minor);
        std::snprintf(buffer, sizeof(buffer), "%u.%u", major, minor); });
        return buffer;
    }

    bool UnicornSelfTest()
    {
        uc_engine *engine = nullptr;
        const uc_err err = uc_open(UC_ARCH_ARM64, UC_MODE_ARM, &engine);
        if (err != UC_ERR_OK)
        {
            return false;
        }
        uc_close(engine);
        return true;
    }

} // namespace metasec::core

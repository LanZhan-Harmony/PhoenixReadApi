#include "metasec_signer.h"

#include <cstring>
#include <map>
#include <memory>
#include <mutex>
#include <string>
#include <vector>

#include "signer/SignerEngine.h"

// 每个 ms_signer_t 持有一个独立 emulator 会话（SignerEngine），并用互斥量串行化，
// 保证同一实例的 Sign 线程安全。
struct ms_signer
{
    std::unique_ptr<metasec::signer::SignerEngine> engine;
    std::mutex mutex;
};

namespace
{

    void WriteError(char *err_buf, size_t err_cap, const char *message)
    {
        if (err_buf == nullptr || err_cap == 0)
        {
            return;
        }
        std::size_t len = std::strlen(message);
        if (len >= err_cap)
        {
            len = err_cap - 1;
        }
        std::memcpy(err_buf, message, len);
        err_buf[len] = '\0';
    }

    const char *DupHeader(const std::map<std::string, std::string> &headers, const char *key)
    {
        const auto it = headers.find(key);
        if (it == headers.end())
        {
            return nullptr;
        }
        char *copy = new char[it->second.size() + 1];
        std::memcpy(copy, it->second.data(), it->second.size());
        copy[it->second.size()] = '\0';
        return copy;
    }

} // namespace

extern "C"
{

    const char *ms_signer_version(void) { return "metasec_signer 0.3.0 (native signer)"; }

    int32_t ms_signer_create(const char *config, ms_signer_t **out_signer, char *err_buf,
                             size_t err_cap)
    {
        if (out_signer == nullptr)
        {
            WriteError(err_buf, err_cap, "out_signer is null");
            return -1;
        }
        *out_signer = nullptr;
        if (config == nullptr || config[0] == '\0')
        {
            WriteError(err_buf, err_cap, "config is null or empty");
            return -2;
        }

        auto signer = std::make_unique<ms_signer>();
        signer->engine = std::make_unique<metasec::signer::SignerEngine>();
        std::string error;
        if (!signer->engine->Initialize(config, &error))
        {
            WriteError(err_buf, err_cap, error.c_str());
            return -3;
        }
        *out_signer = signer.release();
        return 0;
    }

    int32_t ms_signer_sign(ms_signer_t *signer, const char *url, const uint8_t *body,
                           size_t body_len, ms_sign_headers_t *out_headers, char *err_buf,
                           size_t err_cap)
    {
        if (signer == nullptr || url == nullptr || out_headers == nullptr)
        {
            WriteError(err_buf, err_cap, "null argument");
            return -1;
        }
        std::memset(out_headers, 0, sizeof(*out_headers));

        std::vector<uint8_t> body_vec;
        if (body != nullptr && body_len > 0)
        {
            body_vec.assign(body, body + body_len);
        }

        std::map<std::string, std::string> headers;
        std::string error;
        {
            std::lock_guard<std::mutex> lock(signer->mutex);
            if (!signer->engine->Sign(url, body_vec, &headers, &error))
            {
                WriteError(err_buf, err_cap, error.c_str());
                return -4;
            }
        }
        out_headers->x_argus = DupHeader(headers, "X-Argus");
        out_headers->x_gorgon = DupHeader(headers, "X-Gorgon");
        out_headers->x_helios = DupHeader(headers, "X-Helios");
        out_headers->x_khronos = DupHeader(headers, "X-Khronos");
        out_headers->x_ladon = DupHeader(headers, "X-Ladon");
        out_headers->x_medusa = DupHeader(headers, "X-Medusa");
        return 0;
    }

    int32_t ms_signer_sign_text(ms_signer_t *signer, const char *url, const uint8_t *body,
                                size_t body_len, char *out_text, size_t out_cap, char *err_buf,
                                size_t err_cap)
    {
        if (signer == nullptr || url == nullptr || out_text == nullptr || out_cap == 0)
        {
            WriteError(err_buf, err_cap, "null argument");
            return -1;
        }
        out_text[0] = '\0';
        std::vector<uint8_t> body_vec;
        if (body != nullptr && body_len > 0)
        {
            body_vec.assign(body, body + body_len);
        }
        std::map<std::string, std::string> headers;
        std::string error;
        {
            std::lock_guard<std::mutex> lock(signer->mutex);
            if (!signer->engine->Sign(url, body_vec, &headers, &error))
            {
                WriteError(err_buf, err_cap, error.c_str());
                return -4;
            }
        }
        static const char *const keys[] = {"X-Khronos", "X-Gorgon", "X-Ladon",
                                           "X-Argus", "X-Helios", "X-Medusa"};
        std::string text;
        for (const char *key : keys)
        {
            const auto it = headers.find(key);
            if (it != headers.end())
            {
                text.append(key);
                text.push_back('=');
                text.append(it->second);
                text.push_back('\n');
            }
        }
        const std::size_t n = text.size() < out_cap - 1 ? text.size() : out_cap - 1;
        std::memcpy(out_text, text.data(), n);
        out_text[n] = '\0';
        return 0;
    }

    void ms_signer_free_headers(ms_sign_headers_t *headers)
    {
        if (headers == nullptr)
        {
            return;
        }
        delete[] const_cast<char *>(headers->x_argus);
        delete[] const_cast<char *>(headers->x_gorgon);
        delete[] const_cast<char *>(headers->x_helios);
        delete[] const_cast<char *>(headers->x_khronos);
        delete[] const_cast<char *>(headers->x_ladon);
        delete[] const_cast<char *>(headers->x_medusa);
        std::memset(headers, 0, sizeof(*headers));
    }

    void ms_signer_destroy(ms_signer_t *signer) { delete signer; }

} // extern "C"

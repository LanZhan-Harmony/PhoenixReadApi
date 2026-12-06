// signer_cli: 通过 C ABI 调用 metasec_signer.dll，产出 6 个六神签名头。
// 人类模式: signer_cli [config_path] [url]   （SIGN_ROUNDS=N 压测）
// 桥接模式: 设 SIGNER_KV=1 仅输出每行 "Key=Value"；设 SIGNER_BODY_HEX=.. 传 POST body。

#include "metasec_signer.h"

#include <chrono>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <fstream>
#include <string>
#include <vector>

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

    bool HasEnv(const char *name)
    {
        const char *v = std::getenv(name);
        return v != nullptr && v[0] != '\0';
    }

    std::vector<uint8_t> DecodeHex(const char *hex)
    {
        std::vector<uint8_t> out;
        if (hex == nullptr)
        {
            return out;
        }
        const auto nib = [](char c) -> int
        {
            if (c >= '0' && c <= '9')
                return c - '0';
            if (c >= 'a' && c <= 'f')
                return c - 'a' + 10;
            if (c >= 'A' && c <= 'F')
                return c - 'A' + 10;
            return -1;
        };
        int hi = -1;
        for (const char *p = hex; *p != '\0'; ++p)
        {
            const int v = nib(*p);
            if (v < 0)
            {
                continue;
            }
            if (hi < 0)
            {
                hi = v;
            }
            else
            {
                out.push_back(static_cast<uint8_t>((hi << 4) | v));
                hi = -1;
            }
        }
        return out;
    }

    double MsSince(std::chrono::steady_clock::time_point t0, std::chrono::steady_clock::time_point t1)
    {
        return std::chrono::duration<double, std::milli>(t1 - t0).count();
    }

    void PrintKv(const char *key, const char *value)
    {
        std::printf("%s=%s\n", key, value != nullptr ? value : "");
    }

    void PrintHeader(const char *name, const char *value)
    {
        std::printf("  %-10s %s\n", name, value != nullptr ? value : "(null)");
    }

} // namespace

int main(int argc, char **argv)
{
    const bool kv = HasEnv("SIGNER_KV");
    const char *config_path = (argc > 1) ? argv[1] : "tests/native-config.txt";
    const char *url = (argc > 2)
                          ? argv[2]
                          : "https://api5-normal-lq.fqnovel.com/reading/bookapi/search/tab/v"
                            "?device_id=1483721089221802&iid=1483721089225898&_rticket=1794887545022";

    std::string config = ReadFile(config_path);
    if (config.empty())
    {
        std::printf("[FAIL] could not read config: %s\n", config_path);
        return 1;
    }
    std::vector<uint8_t> body;
    if (const char *bh = std::getenv("SIGNER_BODY_HEX"))
    {
        body = DecodeHex(bh);
    }

    char err[512] = {0};
    ms_signer_t *signer = nullptr;
    const auto t_create0 = std::chrono::steady_clock::now();
    int32_t rc = ms_signer_create(config.c_str(), &signer, err, sizeof(err));
    const auto t_create1 = std::chrono::steady_clock::now();
    if (rc != 0)
    {
        std::printf("[FAIL] create rc=%d err=%s\n", rc, err);
        return 1;
    }

    if (kv)
    {
        // SIGNER_WARMUP=N：同一 signer 实例先签 N 次（沿用设备上下文），再输出第 N+1 次头。
        // 用于联网验收 A1（重复设置被跳过）与 B1（临时对象已回收）后的稳态签名。
        int warmup = 0;
        if (const char *w = std::getenv("SIGNER_WARMUP"))
        {
            warmup = std::atoi(w);
            if (warmup < 0)
            {
                warmup = 0;
            }
        }
        for (int i = 0; i < warmup; ++i)
        {
            ms_sign_headers_t hw = {};
            rc = ms_signer_sign(signer, url, body.empty() ? nullptr : body.data(), body.size(), &hw,
                                err, sizeof(err));
            ms_signer_free_headers(&hw);
            if (rc != 0)
            {
                std::printf("[FAIL] warmup %d rc=%d err=%s\n", i, rc, err);
                ms_signer_destroy(signer);
                return 1;
            }
        }
        ms_sign_headers_t h = {};
        rc = ms_signer_sign(signer, url, body.empty() ? nullptr : body.data(), body.size(), &h,
                            err, sizeof(err));
        if (rc != 0)
        {
            std::printf("[FAIL] sign rc=%d err=%s\n", rc, err);
            ms_signer_destroy(signer);
            return 1;
        }
        PrintKv("X-Khronos", h.x_khronos);
        PrintKv("X-Gorgon", h.x_gorgon);
        PrintKv("X-Ladon", h.x_ladon);
        PrintKv("X-Argus", h.x_argus);
        PrintKv("X-Helios", h.x_helios);
        PrintKv("X-Medusa", h.x_medusa);
        ms_signer_free_headers(&h);
        ms_signer_destroy(signer);
        return 0;
    }

    std::printf("metasec_signer version: %s\n", ms_signer_version());
    std::printf("create(init) took %.1f ms\n", MsSince(t_create0, t_create1));

    int rounds = 1;
    if (const char *r = std::getenv("SIGN_ROUNDS"))
    {
        rounds = std::atoi(r);
        if (rounds < 1)
        {
            rounds = 1;
        }
    }
    int failures = 0;
    double total = 0.0;
    for (int it = 0; it < rounds; ++it)
    {
        ms_sign_headers_t h = {};
        const auto t0 = std::chrono::steady_clock::now();
        rc = ms_signer_sign(signer, url, body.empty() ? nullptr : body.data(), body.size(), &h,
                            err, sizeof(err));
        const auto t1 = std::chrono::steady_clock::now();
        if (rc != 0)
        {
            std::printf("[FAIL] round %d sign rc=%d err=%s\n", it, rc, err);
            ++failures;
            break;
        }
        total += MsSince(t0, t1);
        if (rounds == 1)
        {
            std::printf("OK signatures:\n");
            PrintHeader("X-Khronos", h.x_khronos);
            PrintHeader("X-Gorgon", h.x_gorgon);
            PrintHeader("X-Ladon", h.x_ladon);
            PrintHeader("X-Argus", h.x_argus);
            PrintHeader("X-Helios", h.x_helios);
            PrintHeader("X-Medusa", h.x_medusa);
        }
        ms_signer_free_headers(&h);
    }
    ms_signer_destroy(signer);
    if (rounds > 1)
    {
        std::printf("sign avg over %d rounds: %.2f ms/op\n", rounds, total / rounds);
    }
    std::printf(failures == 0 ? "ALL OK\n" : "FAILURES=%d\n", failures);
    return failures == 0 ? 0 : 1;
}
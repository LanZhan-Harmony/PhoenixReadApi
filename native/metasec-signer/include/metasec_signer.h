#pragma once
#include <stddef.h>
#include <stdint.h>

#if defined(_WIN32)
#  if defined(METASEC_SIGNER_EXPORTS)
#    define METASEC_API __declspec(dllexport)
#  else
#    define METASEC_API __declspec(dllimport)
#  endif
#else
#  define METASEC_API __attribute__((visibility("default")))
#endif

#ifdef __cplusplus
extern "C" {
#endif

typedef struct ms_signer ms_signer_t;

typedef struct ms_sign_headers {
    const char* x_argus;
    const char* x_gorgon;
    const char* x_helios;
    const char* x_khronos;
    const char* x_ladon;
    const char* x_medusa;
} ms_sign_headers_t;

/* config 为调用方必需传入的 SDK 初始化 JSON 字符串（不能为 NULL 或空串）；
 * 返回 0 成功，非 0 失败。失败时错误信息写入 err_buf（若提供）。 */
METASEC_API int32_t ms_signer_create(const char* config, ms_signer_t** out_signer,
                                     char* err_buf, size_t err_cap);

/* 对 url（自动提取 query 中的 device_id / iid）和可选 body 签名。
 * 内部需加锁保证线程安全。返回 0 成功，非 0 失败。 */
METASEC_API int32_t ms_signer_sign(ms_signer_t* signer, const char* url,
                                   const uint8_t* body, size_t body_len,
                                   ms_sign_headers_t* out_headers, char* err_buf,
                                   size_t err_cap);

/* 对 P/Invoke 友好的版本：把 6 个头以每行 "Key=Value\n" 的 UTF-8 文本写入
 * 调用方提供的 out_text 缓冲区（库不分配内存，无需 free）。返回 0 成功。 */
METASEC_API int32_t ms_signer_sign_text(ms_signer_t* signer, const char* url,
                                        const uint8_t* body, size_t body_len,
                                        char* out_text, size_t out_cap, char* err_buf,
                                        size_t err_cap);

METASEC_API void ms_signer_free_headers(ms_sign_headers_t* headers);
METASEC_API void ms_signer_destroy(ms_signer_t* signer);

/* 构建信息（调试/CLI 用）：返回内部静态字符串，无需释放。 */
METASEC_API const char* ms_signer_version(void);

#ifdef __cplusplus
}
#endif

namespace PhoenixReadApi;

/// <summary>当服务返回业务错误码时抛出此异常。</summary>
public class PhoenixReadApiProviderException(
    string message,
    string? endpoint = null,
    string? providerCode = null,
    bool isTransient = true,
    Exception? innerException = null,
    TimeSpan? retryAfter = null
)
    : PhoenixReadApiException(
        message,
        endpoint ?? "provider",
        endpoint,
        null,
        null,
        providerCode,
        isTransient,
        innerException,
        retryAfter
    );

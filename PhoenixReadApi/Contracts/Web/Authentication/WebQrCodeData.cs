using System.Text.Json.Serialization;

namespace PhoenixReadApi.Internal.Contracts.Web.Authentication;

internal interface IWebPassportErrorData
{
    int ErrorCode { get; }
    string Description { get; }
}

internal sealed class WebQrCodeData : IWebPassportErrorData
{
    [JsonPropertyName("token")]
    public string Token { get; init; } = string.Empty;

    [JsonPropertyName("qrcode")]
    public string QrCode { get; init; } = string.Empty;

    [JsonPropertyName("expire_time")]
    public long ExpireTime { get; init; }

    [JsonPropertyName("error_code")]
    public int ErrorCode { get; init; }

    [JsonPropertyName("description")]
    public string Description { get; init; } = string.Empty;
}

internal sealed class WebQrStatusData : IWebPassportErrorData
{
    [JsonPropertyName("status")]
    public string Status { get; init; } = string.Empty;

    [JsonPropertyName("redirect_url")]
    public string RedirectUrl { get; init; } = string.Empty;

    [JsonPropertyName("error_code")]
    public int ErrorCode { get; init; }

    [JsonPropertyName("description")]
    public string Description { get; init; } = string.Empty;
}

internal sealed class WebPassportResponse<T>
{
    [JsonPropertyName("data")]
    public T? Data { get; init; }

    [JsonPropertyName("message")]
    public string Message { get; init; } = string.Empty;
}

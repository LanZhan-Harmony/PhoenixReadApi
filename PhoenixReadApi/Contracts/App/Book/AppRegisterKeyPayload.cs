using System.Text.Json.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Book;

/// <summary>书籍正文密钥协商（<c>/reading/crypt/registerkey</c>）请求体。</summary>
internal sealed class AppRegisterKeyPayload
{
    [JsonPropertyName("content")]
    public string Content { get; init; } = string.Empty;

    [JsonPropertyName("keyver")]
    public int KeyVersion { get; init; }
}

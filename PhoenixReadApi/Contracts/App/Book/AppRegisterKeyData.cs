using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Book;

/// <summary>书籍正文密钥协商（<c>/reading/crypt/registerkey</c>）响应 data。</summary>
internal sealed class AppRegisterKeyData
{
    [JsonPropertyName("key")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Key { get; init; } = string.Empty;

    [JsonPropertyName("kmskey")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string KmsKey { get; init; } = string.Empty;

    [JsonPropertyName("keyver")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int KeyVersion { get; init; }

    [JsonPropertyName("key_register_ts")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int KeyRegisterTimestamp { get; init; }
}

using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Audiobook;

/// <summary>有声听书音频加密元数据。</summary>
internal sealed class AppAudiobookEncryptInfoData
{
    [JsonPropertyName("encrypt")]
    public bool Encrypt { get; init; }

    [JsonPropertyName("kid")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string KeyId { get; init; } = string.Empty;

    [JsonPropertyName("spade_a")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SpadeA { get; init; } = string.Empty;

    [JsonPropertyName("encryption_method")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string EncryptionMethod { get; init; } = string.Empty;
}

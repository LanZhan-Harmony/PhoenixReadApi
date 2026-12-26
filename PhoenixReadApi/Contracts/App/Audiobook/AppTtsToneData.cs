using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Audiobook;

/// <summary>单个在线或离线 TTS 音色元数据。</summary>
internal sealed class AppTtsToneData
{
    [JsonPropertyName("id")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int Id { get; init; }

    [JsonPropertyName("title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Title { get; init; } = string.Empty;

    [JsonPropertyName("duration")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long Duration { get; init; }

    [JsonPropertyName("icon_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string IconUrl { get; init; } = string.Empty;

    [JsonPropertyName("parent_tone_id")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int ParentToneId { get; init; }

    [JsonPropertyName("tone_gender")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int ToneGender { get; init; }
}

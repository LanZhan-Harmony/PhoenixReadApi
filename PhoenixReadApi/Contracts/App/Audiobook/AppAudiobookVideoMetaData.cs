using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Audiobook;

/// <summary>有声听书音频流规格元数据。</summary>
internal sealed class AppAudiobookVideoMetaData
{
    [JsonPropertyName("quality")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Quality { get; init; } = string.Empty;

    [JsonPropertyName("vtype")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ContainerType { get; init; } = string.Empty;

    [JsonPropertyName("bitrate")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long Bitrate { get; init; }

    [JsonPropertyName("real_bitrate")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long RealBitrate { get; init; }

    [JsonPropertyName("codec_type")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CodecType { get; init; } = string.Empty;

    [JsonPropertyName("size")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long Size { get; init; }

    [JsonPropertyName("audio_sample_rate")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int AudioSampleRate { get; init; }
}

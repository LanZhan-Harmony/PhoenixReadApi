using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Audiobook;

/// <summary>有声听书字幕时间轴（<c>/reading/reader/audio/timepoint/</c>）响应 data。</summary>
internal sealed class AppAudiobookTimepointData
{
    [JsonPropertyName("vid")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Vid { get; init; } = string.Empty;

    [JsonPropertyName("content_md5")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ContentMd5 { get; init; } = string.Empty;

    [JsonPropertyName("time_points")]
    public IReadOnlyList<AppAudiobookTimepointItemData> TimePoints { get; init; } = [];
}

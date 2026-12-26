using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Audiobook;

/// <summary>有声听书 <c>video_model</c> 嵌套 JSON 模型。</summary>
internal sealed class AppAudiobookVideoModelData
{
    [JsonPropertyName("video_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string VideoId { get; init; } = string.Empty;

    [JsonPropertyName("video_duration")]
    public double VideoDuration { get; init; }

    [JsonPropertyName("url_expire")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long UrlExpire { get; init; }

    [JsonPropertyName("video_list")]
    public IReadOnlyList<AppAudiobookVideoItemData> VideoList { get; init; } = [];
}

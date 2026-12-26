using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Audiobook;

/// <summary>单条有声听书同步高亮时间轴条目。</summary>
internal sealed class AppAudiobookTimepointItemData
{
    [JsonPropertyName("start_time")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long StartTime { get; init; }

    [JsonPropertyName("end_time")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long EndTime { get; init; }

    [JsonPropertyName("is_title")]
    public bool IsTitle { get; init; }

    [JsonPropertyName("start_para")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int StartParagraph { get; init; }

    [JsonPropertyName("start_para_off")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int StartParagraphOffset { get; init; }

    [JsonPropertyName("end_para")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int EndParagraph { get; init; }

    [JsonPropertyName("end_para_off")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int EndParagraphOffset { get; init; }
}

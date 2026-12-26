using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Audiobook;

/// <summary>章节详情（<c>/reading/bookapi/directory/all_infos/v</c>）单章音色数据。</summary>
internal sealed class AppChapterToneInfoData
{
    [JsonPropertyName("item_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ItemId { get; init; } = string.Empty;

    [JsonPropertyName("tts_info")]
    public AppTtsInfoData? TtsInfo { get; init; }

    [JsonPropertyName("offline_tts_tones")]
    public IReadOnlyList<AppTtsToneData> OfflineTtsTones { get; init; } = [];

    [JsonPropertyName("chapter_thumb_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ChapterThumbUrl { get; init; } = string.Empty;
}

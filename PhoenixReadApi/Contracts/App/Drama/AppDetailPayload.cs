using System.Text.Json.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Drama;

internal sealed class AppDetailPayload
{
    [JsonPropertyName("series_id")]
    public string SeriesId { get; init; } = string.Empty;

    [JsonPropertyName("biz_param")]
    public AppDetailBizParam BizParam { get; init; } = new();
}

internal sealed class AppDetailBizParam
{
    [JsonPropertyName("detail_page_version")]
    public int DetailPageVersion { get; init; } = 1;

    [JsonPropertyName("source")]
    public int Source { get; init; } = 5;

    [JsonPropertyName("video_id_type")]
    public int VideoIdType { get; init; } = 1;
}

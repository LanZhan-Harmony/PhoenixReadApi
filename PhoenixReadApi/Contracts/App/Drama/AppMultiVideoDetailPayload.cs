using System.Text.Json.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Drama;

internal sealed class AppMultiVideoDetailPayload
{
    [JsonPropertyName("biz_param")]
    public AppMultiVideoDetailBizParam BizParam { get; init; } = new();

    [JsonPropertyName("dr_scene")]
    public string DrScene { get; init; } = "player";

    [JsonPropertyName("series_id")]
    public string SeriesId { get; init; } = string.Empty;
}

internal sealed class AppMultiVideoDetailBizParam
{
    [JsonPropertyName("caller_scene")]
    public string CallerScene { get; init; } = "search";

    [JsonPropertyName("detail_page_version")]
    public int DetailPageVersion { get; init; }

    [JsonPropertyName("disable_digg_stat")]
    public bool DisableDiggStat { get; init; }

    [JsonPropertyName("disable_video_relate_book")]
    public bool DisableVideoRelateBook { get; init; }

    [JsonPropertyName("from_video_id")]
    public string FromVideoId { get; init; } = string.Empty;

    [JsonPropertyName("need_all_video_definition")]
    public bool NeedAllVideoDefinition { get; init; }

    [JsonPropertyName("need_mp4_align")]
    public bool NeedMp4Align { get; init; }

    [JsonPropertyName("screen_width_px")]
    public string ScreenWidthPx { get; init; } = "1080";

    [JsonPropertyName("source")]
    public int Source { get; init; } = 4;

    [JsonPropertyName("use_os_player")]
    public bool UseOsPlayer { get; init; }

    [JsonPropertyName("use_server_dns")]
    public bool UseServerDns { get; init; }

    [JsonPropertyName("video_id_type")]
    public int VideoIdType { get; init; } = 1;
}

using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Contracts.Shared.Drama;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Drama;

/// <summary>合集详情接口响应数据结构。</summary>
internal sealed class AppAlbumData
{
    [JsonPropertyName("album_data")]
    [JsonConverter(typeof(FlexibleAlbumModelConverter))]
    public AppAlbumModel AlbumData { get; init; } = new();
}

internal sealed class AppAlbumModel
{
    [JsonPropertyName("album_id_str")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AlbumIdStr { get; init; } = string.Empty;

    [JsonPropertyName("album_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AlbumId { get; init; } = string.Empty;

    [JsonPropertyName("album_title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Title { get; init; } = string.Empty;

    [JsonPropertyName("title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string TitleAlias { get; init; } = string.Empty;

    [JsonPropertyName("album_cover")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Cover { get; init; } = string.Empty;

    [JsonPropertyName("cover")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CoverAlias { get; init; } = string.Empty;

    [JsonPropertyName("album_intro")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Intro { get; init; } = string.Empty;

    [JsonPropertyName("intro")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string IntroAlias { get; init; } = string.Empty;

    [JsonPropertyName("season_cnt")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int SeasonCount { get; init; }

    [JsonPropertyName("episode_cnt")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int EpisodeCount { get; init; }

    [JsonPropertyName("followed_cnt")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long FollowedCount { get; init; }

    [JsonPropertyName("play_cnt")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long PlayCount { get; init; }

    [JsonPropertyName("digg_cnt")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long DiggCount { get; init; }

    [JsonPropertyName("hot_score_text")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string HotScoreText { get; init; } = string.Empty;

    [JsonPropertyName("series_status")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesStatus { get; init; } = string.Empty;

    [JsonPropertyName("create_time")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long CreateTime { get; init; }

    [JsonPropertyName("ai_usage_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int AiUsageType { get; init; }

    [JsonPropertyName("ai_logo_image_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AiLogoImageUrl { get; init; } = string.Empty;

    [JsonPropertyName("ugc_user_info")]
    public DramaCreatorUserDto? UgcUserInfo { get; init; }

    [JsonPropertyName("series_list")]
    public IReadOnlyList<AppAlbumSeasonItemDto> SeriesList { get; init; } = [];

    [JsonPropertyName("video_list")]
    public IReadOnlyList<AppAlbumSeasonItemDto> VideoList { get; init; } = [];

    [JsonPropertyName("video_detail_list")]
    public IReadOnlyList<AppAlbumSeasonItemDto> VideoDetailList { get; init; } = [];

    [JsonIgnore]
    public string EffectiveId => !string.IsNullOrWhiteSpace(AlbumIdStr) ? AlbumIdStr : AlbumId;

    [JsonIgnore]
    public string EffectiveTitle => !string.IsNullOrWhiteSpace(Title) ? Title : TitleAlias;

    [JsonIgnore]
    public string EffectiveCover => !string.IsNullOrWhiteSpace(Cover) ? Cover : CoverAlias;

    [JsonIgnore]
    public string EffectiveIntro => !string.IsNullOrWhiteSpace(Intro) ? Intro : IntroAlias;

    [JsonIgnore]
    public IReadOnlyList<AppAlbumSeasonItemDto> EffectiveItems =>
        SeriesList.Count > 0 ? SeriesList
        : VideoList.Count > 0 ? VideoList
        : VideoDetailList;
}

internal sealed class AppAlbumSeasonItemDto
{
    [JsonPropertyName("series_id_str")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesIdStr { get; init; } = string.Empty;

    [JsonPropertyName("series_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesId { get; init; } = string.Empty;

    [JsonPropertyName("series_title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Title { get; init; } = string.Empty;

    [JsonPropertyName("season_index")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int SeasonIndex { get; init; }

    [JsonPropertyName("series_cover")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Cover { get; init; } = string.Empty;

    [JsonPropertyName("series_intro")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Intro { get; init; } = string.Empty;

    [JsonPropertyName("vid")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string VideoId { get; init; } = string.Empty;

    [JsonPropertyName("duration")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int Duration { get; init; }

    [JsonPropertyName("episode_cnt")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int EpisodeCount { get; init; }

    [JsonPropertyName("series_status")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int SeriesStatus { get; init; }

    [JsonPropertyName("status")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int Status { get; init; }

    [JsonPropertyName("ai_usage_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int AiUsageType { get; init; }

    [JsonPropertyName("ai_logo_image_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AiLogoImageUrl { get; init; } = string.Empty;

    [JsonIgnore]
    public string EffectiveSeriesId =>
        !string.IsNullOrWhiteSpace(SeriesIdStr) ? SeriesIdStr : SeriesId;

    [JsonIgnore]
    public int EffectiveSeriesStatus => SeriesStatus != 0 ? SeriesStatus : Status;
}

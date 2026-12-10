using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Contracts.App.Circle;
using PhoenixReadApi.Internal.Contracts.Shared.Drama;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Comment;

internal sealed class AppUserActionData
{
    [JsonPropertyName("mixed_data_list")]
    public IReadOnlyList<AppUserActionRecord> Items { get; init; } = [];

    [JsonPropertyName("has_more")]
    public bool HasMore { get; init; }

    [JsonPropertyName("next_offset")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int NextOffset { get; init; }

    [JsonPropertyName("count")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long Total { get; init; }
}

internal sealed class AppUserActionRecord
{
    [JsonPropertyName("data_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int DataType { get; init; }

    [JsonPropertyName("video_category_type")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string VideoCategoryType { get; init; } = string.Empty;

    [JsonPropertyName("video_data")]
    public AppUserActionVideoData? Video { get; init; }

    [JsonPropertyName("video_detail_info")]
    public AppUserActionVideoDetailContainer? VideoDetailContainer { get; init; }

    [JsonPropertyName("post_data")]
    public AppCirclePostItem? PostData { get; init; }

    [JsonPropertyName("post")]
    public AppCirclePostItem? Post { get; init; }
}

internal sealed class AppUserActionVideoDetailContainer
{
    [JsonPropertyName("video_detail_info")]
    public DramaDto? VideoDetail { get; init; }
}

internal sealed class AppUserActionVideoData
{
    [JsonPropertyName("vid")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string VideoId { get; init; } = string.Empty;

    [JsonPropertyName("cover")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CoverUrl { get; init; } = string.Empty;

    [JsonPropertyName("title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Title { get; init; } = string.Empty;

    [JsonPropertyName("video_desc")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Description { get; init; } = string.Empty;

    [JsonPropertyName("series_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesId { get; init; } = string.Empty;

    [JsonPropertyName("episode_cnt")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int EpisodeCount { get; init; }

    [JsonPropertyName("duration")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int DurationSeconds { get; init; }

    [JsonPropertyName("content_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int ContentType { get; init; }

    [JsonPropertyName("digged_count")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long DiggedCount { get; init; }

    [JsonPropertyName("vid_index")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int Episode { get; init; }

    [JsonPropertyName("user_digg")]
    public bool IsLiked { get; init; }

    [JsonPropertyName("user_digg_timestamp_ms")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long LikedAtMilliseconds { get; init; }

    [JsonPropertyName("video_detail")]
    public AppUserActionSeriesDetail Series { get; init; } = new();
}

internal sealed class AppUserActionSeriesDetail
{
    [JsonPropertyName("series_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesId { get; init; } = string.Empty;

    [JsonPropertyName("series_title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Title { get; init; } = string.Empty;

    [JsonPropertyName("series_intro")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Introduction { get; init; } = string.Empty;

    [JsonPropertyName("series_cover")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CoverUrl { get; init; } = string.Empty;

    [JsonPropertyName("episode_cnt")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int EpisodeCount { get; init; }

    [JsonPropertyName("series_status")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Status { get; init; } = string.Empty;

    [JsonPropertyName("series_play_cnt")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long SeriesPlayCount { get; init; }

    [JsonPropertyName("category_schema")]
    [JsonConverter(typeof(CategorySchemaConverter))]
    public IReadOnlyList<string> Tags { get; init; } = [];
}

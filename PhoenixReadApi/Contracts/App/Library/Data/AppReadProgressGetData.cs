using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Library;

internal sealed class AppReadProgressGetData
{
    [JsonPropertyName("code")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int Code { get; init; }

    [JsonPropertyName("message")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Message { get; init; } = string.Empty;

    [JsonPropertyName("data")]
    public IReadOnlyList<AppReadProgressBookItem> Data { get; init; } = [];

    [JsonPropertyName("video_data")]
    public IReadOnlyList<AppReadProgressVideoItem> VideoData { get; init; } = [];
}

internal sealed class AppReadProgressBookItem
{
    [JsonPropertyName("book_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string BookId { get; init; } = string.Empty;

    [JsonPropertyName("book_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int BookType { get; init; }

    [JsonPropertyName("genre_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int GenreType { get; init; }

    [JsonPropertyName("item_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ItemId { get; init; } = string.Empty;

    [JsonPropertyName("title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Title { get; init; } = string.Empty;

    [JsonPropertyName("real_chapter_order")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int RealChapterOrder { get; init; }

    [JsonPropertyName("progress_rate")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ProgressRate { get; init; } = string.Empty;

    [JsonPropertyName("page_progress_rate")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string PageProgressRate { get; init; } = string.Empty;

    [JsonPropertyName("paragraph_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ParagraphId { get; init; } = string.Empty;

    [JsonPropertyName("paragraph_offset")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int ParagraphOffset { get; init; }

    [JsonPropertyName("progress_pos_info_v2")]
    public AppReadProgressPosition? ProgressPosInfoV2 { get; init; }

    [JsonPropertyName("read_timestamp_ms")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long ReadTimestampMs { get; init; }

    [JsonPropertyName("read_timestamp")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long ReadTimestampSeconds { get; init; }
}

internal sealed class AppReadProgressVideoItem
{
    [JsonPropertyName("series_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesId { get; init; } = string.Empty;

    [JsonPropertyName("vid")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string VideoId { get; init; } = string.Empty;

    [JsonPropertyName("vid_index")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int VideoIndex { get; init; }

    [JsonPropertyName("book_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int BookType { get; init; }

    [JsonPropertyName("current_play_time")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long CurrentPlayTime { get; init; }

    [JsonPropertyName("current_total_time")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long CurrentTotalTime { get; init; }

    [JsonPropertyName("player_cumulative_total_duration")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long PlayerCumulativeTotalDuration { get; init; }

    [JsonPropertyName("last_watch_time")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long LastWatchTime { get; init; }
}

using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Contracts.App.Circle;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Comment;

internal sealed class AppUserProfileData
{
    [JsonPropertyName("common_list_info")]
    public AppUserListInfo ListInfo { get; init; } = new();

    [JsonPropertyName("data_list")]
    public IReadOnlyList<AppUserWorkRecord> Items { get; init; } = [];

    [JsonPropertyName("tabs")]
    public IReadOnlyList<AppUserProfileTab> Tabs { get; init; } = [];

    [JsonPropertyName("hightlight")]
    public AppUserProfileHighlight Highlight { get; init; } = new();

    [JsonPropertyName("user_info")]
    public AppCommentUserInfo UserInfo { get; init; } = new();

    [JsonPropertyName("video_content_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int VideoContentType { get; init; }

    [JsonPropertyName("duration")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int DurationSeconds { get; init; }
}

internal sealed class AppUserListInfo
{
    [JsonPropertyName("cursor")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Cursor { get; init; } = string.Empty;

    [JsonPropertyName("has_more")]
    public bool HasMore { get; init; }
}

internal sealed class AppUserProfileTab
{
    [JsonPropertyName("name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Name { get; init; } = string.Empty;

    [JsonPropertyName("tab_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int Type { get; init; }

    [JsonPropertyName("total")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long Total { get; init; }

    [JsonPropertyName("sub_tabs")]
    public IReadOnlyList<AppUserProfileSubTab> SubTabs { get; init; } = [];
}

internal sealed class AppUserProfileHighlight
{
    [JsonPropertyName("name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Name { get; init; } = string.Empty;

    [JsonPropertyName("tab_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int Type { get; init; }

    [JsonPropertyName("total")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long Total { get; init; }

    [JsonPropertyName("sub_tabs")]
    public IReadOnlyList<AppUserProfileSubTab> SubTabs { get; init; } = [];
}

internal sealed class AppUserProfileSubTab
{
    [JsonPropertyName("name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Name { get; init; } = string.Empty;

    [JsonPropertyName("tab_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int Type { get; init; }

    [JsonPropertyName("total")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long Total { get; init; }
}

internal sealed class AppUserWorkRecord
{
    [JsonPropertyName("data_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int DataType { get; init; }

    [JsonPropertyName("video")]
    public AppUserVideo Video { get; init; } = new();

    [JsonPropertyName("comment")]
    public AppComment Comment { get; init; } = new();

    [JsonPropertyName("subscribe_item")]
    public AppUserSubscribeItem SubscribeItem { get; init; } = new();

    [JsonPropertyName("post")]
    public AppCirclePostItem? Post { get; init; }

    [JsonPropertyName("album")]
    public AppUserAlbum? Album { get; init; }
}

internal sealed class AppUserAlbum
{
    [JsonPropertyName("album_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AlbumId { get; init; } = string.Empty;

    [JsonPropertyName("album_name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AlbumName { get; init; } = string.Empty;

    [JsonPropertyName("desc")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Description { get; init; } = string.Empty;

    [JsonPropertyName("thumb_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ThumbUrl { get; init; } = string.Empty;

    [JsonPropertyName("video_count")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int VideoCount { get; init; }

    [JsonPropertyName("publish_time")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long PublishTime { get; init; }

    [JsonPropertyName("series_status")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesStatus { get; init; } = string.Empty;

    [JsonPropertyName("consumer_info")]
    public AppUserAlbumConsumerInfo? ConsumerInfo { get; init; }

    [JsonPropertyName("album_video_list")]
    public IReadOnlyList<AppUserVideo> Videos { get; init; } = [];
}

internal sealed class AppUserAlbumConsumerInfo
{
    [JsonPropertyName("play_num")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long PlayCount { get; init; }

    [JsonPropertyName("hot_score")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string HotScore { get; init; } = string.Empty;

    [JsonPropertyName("digg_count")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long DiggCount { get; init; }

    [JsonPropertyName("followed_cnt")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long FollowedCount { get; init; }
}

internal sealed class AppUserSubscribeItem
{
    [JsonPropertyName("item_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ItemId { get; init; } = string.Empty;

    [JsonPropertyName("name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Name { get; init; } = string.Empty;

    [JsonPropertyName("cover")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CoverUrl { get; init; } = string.Empty;

    [JsonPropertyName("sub_info")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SubInfo { get; init; } = string.Empty;

    [JsonPropertyName("schedule_publish_time")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long SchedulePublishTime { get; init; }

    [JsonPropertyName("is_subscribed")]
    public bool IsSubscribed { get; init; }

    [JsonPropertyName("sub_title_list")]
    public IReadOnlyList<AppUserSubTitleItem> SubTitleList { get; init; } = [];

    [JsonPropertyName("schema")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Schema { get; init; } = string.Empty;
}

internal sealed class AppUserVideo
{
    [JsonPropertyName("video_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Id { get; init; } = string.Empty;

    [JsonPropertyName("common")]
    public AppUserVideoCommon Common { get; init; } = new();

    [JsonPropertyName("expand")]
    public AppUserVideoExpand Expand { get; init; } = new();

    [JsonPropertyName("stat")]
    public AppUserVideoStat Stat { get; init; } = new();
}

internal sealed class AppUserVideoCommon
{
    [JsonPropertyName("title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Title { get; init; } = string.Empty;

    [JsonPropertyName("intro")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Introduction { get; init; } = string.Empty;

    [JsonPropertyName("cover")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CoverUrl { get; init; } = string.Empty;

    [JsonPropertyName("create_timestamp")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long CreatedAt { get; init; }

    [JsonPropertyName("user_info")]
    public AppCommentUserInfo UserInfo { get; init; } = new();

    [JsonPropertyName("video_content_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int VideoContentType { get; init; }

    [JsonPropertyName("duration")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int DurationSeconds { get; init; }
}

internal sealed class AppUserVideoExpand
{
    [JsonPropertyName("episode_cnt")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int EpisodeCount { get; init; }

    [JsonPropertyName("sub_title_list")]
    public IReadOnlyList<AppUserSubTitleItem> SubTitleList { get; init; } = [];

    [JsonPropertyName("schema")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Schema { get; init; } = string.Empty;
}

internal sealed class AppUserSubTitleItem
{
    [JsonPropertyName("text")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Text { get; init; } = string.Empty;
}

internal sealed class AppUserVideoStat
{
    [JsonPropertyName("digg_cnt")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long LikeCount { get; init; }

    [JsonPropertyName("play_cnt")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long ViewCount { get; init; }

    [JsonPropertyName("hot")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long Hot { get; init; }

    [JsonPropertyName("followed_cnt")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long FollowedCount { get; init; }
}

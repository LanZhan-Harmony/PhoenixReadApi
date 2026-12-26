using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.Shared.Drama;

/// <summary>App、网页和搜索联想共用的剧集记录。</summary>
internal sealed class DramaDto
{
    [JsonPropertyName("series_id_str")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesId { get; init; } = string.Empty;

    [JsonPropertyName("series_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesIdNumber { get; init; } = string.Empty;

    [JsonPropertyName("book_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string BookId { get; init; } = string.Empty;

    [JsonPropertyName("keyword")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Keyword { get; init; } = string.Empty;

    [JsonPropertyName("series_title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesTitle { get; init; } = string.Empty;

    [JsonPropertyName("series_name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesName { get; init; } = string.Empty;

    [JsonPropertyName("name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Name { get; init; } = string.Empty;

    [JsonPropertyName("title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Title { get; init; } = string.Empty;

    [JsonPropertyName("content_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int ContentType { get; init; }

    [JsonPropertyName("duration")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int DurationSeconds { get; init; }

    [JsonPropertyName("series_intro")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesIntro { get; init; } = string.Empty;

    [JsonPropertyName("video_desc")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string VideoDescription { get; init; } = string.Empty;

    [JsonPropertyName("abstract")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Abstract { get; init; } = string.Empty;

    [JsonPropertyName("intro")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Intro { get; init; } = string.Empty;

    [JsonPropertyName("description")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Description { get; init; } = string.Empty;

    [JsonPropertyName("series_cover")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesCover { get; init; } = string.Empty;

    [JsonPropertyName("cover")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Cover { get; init; } = string.Empty;

    [JsonPropertyName("cover_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CoverUrl { get; init; } = string.Empty;

    [JsonPropertyName("thumb_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ThumbUrl { get; init; } = string.Empty;

    [JsonPropertyName("expand_thumb_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ExpandThumbUrl { get; init; } = string.Empty;

    [JsonPropertyName("episode_cnt")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int EpisodeCount { get; init; }

    [JsonPropertyName("episode_count")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int EpisodeCountAlias { get; init; }

    [JsonPropertyName("drama_chapter_number")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int DramaChapterNumber { get; init; }

    [JsonPropertyName("chapter_number")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int ChapterNumber { get; init; }

    [JsonPropertyName("episode_right_text")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string EpisodeRemark { get; init; } = string.Empty;

    [JsonPropertyName("category_name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CategoryName { get; init; } = string.Empty;

    [JsonPropertyName("categoryName")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CategoryNameCamel { get; init; } = string.Empty;

    [JsonPropertyName("category")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Category { get; init; } = string.Empty;

    [JsonPropertyName("series_status")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesStatus { get; init; } = string.Empty;

    [JsonPropertyName("status")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Status { get; init; } = string.Empty;

    [JsonPropertyName("online_time")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long OnlineTime { get; init; }

    [JsonPropertyName("online_subscribed")]
    public bool? OnlineSubscribed { get; init; }

    [JsonPropertyName("score")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Score { get; init; } = string.Empty;

    [JsonPropertyName("final_score_v2")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string FinalScoreV2 { get; init; } = string.Empty;

    [JsonPropertyName("final_score")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string FinalScore { get; init; } = string.Empty;

    [JsonPropertyName("author")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Author { get; init; } = string.Empty;

    [JsonPropertyName("series_play_cnt")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesPlayCount { get; init; } = string.Empty;

    [JsonPropertyName("play_cnt")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string PlayCount { get; init; } = string.Empty;

    [JsonPropertyName("hot_score")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string HotScore { get; init; } = string.Empty;

    [JsonPropertyName("hot_score_data")]
    public DramaHotScoreDto HotScoreData { get; init; } = new();

    [JsonPropertyName("first_visible_time")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string FirstVisibleTime { get; init; } = string.Empty;

    [JsonPropertyName("create_time")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CreateTime { get; init; } = string.Empty;

    [JsonPropertyName("ugc_user_info")]
    public DramaCreatorUserDto? UgcUserInfo { get; init; }

    [JsonPropertyName("rec_text")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string RecText { get; init; } = string.Empty;

    [JsonPropertyName("rec_text_item")]
    public DramaRecTextItemDto? RecTextItem { get; init; }

    [JsonPropertyName("rec_tags")]
    public IReadOnlyList<DramaRecTagDto> RecTags { get; init; } = [];

    [JsonPropertyName("tag_info")]
    public DramaTagInfoDto TagInfo { get; init; } = new();

    [JsonPropertyName("tags")]
    [JsonConverter(typeof(DramaTagListConverter))]
    public IReadOnlyList<DramaTagDto> Tags { get; init; } = [];

    [JsonPropertyName("category_list")]
    public IReadOnlyList<DramaCategoryDto> CategoryList { get; init; } = [];

    [JsonPropertyName("category_schema")]
    [JsonConverter(typeof(CategorySchemaConverter))]
    public IReadOnlyList<string> CategorySchema { get; init; } = [];

    [JsonPropertyName("sub_title_list")]
    public IReadOnlyList<DramaSubtitleDto> Subtitles { get; init; } = [];

    [JsonPropertyName("vid_list")]
    [JsonConverter(typeof(FlexibleStringListConverter))]
    public IReadOnlyList<string> VideoIds { get; init; } = [];

    [JsonPropertyName("vid")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string VideoId { get; init; } = string.Empty;

    [JsonPropertyName("pay_info")]
    public DramaPayInfoDto PayInfo { get; init; } = new();

    [JsonPropertyName("video_list")]
    [JsonConverter(typeof(FlexibleVideoListConverter))]
    public IReadOnlyList<DramaEpisodeDto> VideoList { get; init; } = [];

    [JsonPropertyName("celebrities")]
    public IReadOnlyList<DramaCelebrityDto> Celebrities { get; init; } = [];

    [JsonPropertyName("main_creator_users")]
    public IReadOnlyList<DramaCreatorUserDto> MainCreatorUsers { get; init; } = [];

    [JsonPropertyName("followed_cnt")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long FollowedCount { get; init; }

    [JsonPropertyName("digg_cnt")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long DiggCount { get; init; }

    [JsonPropertyName("digged_count")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long DiggedCount { get; init; }

    [JsonPropertyName("has_digg")]
    [JsonConverter(typeof(FlexibleBoolConverter))]
    public bool HasDigg { get; init; }

    [JsonPropertyName("followed")]
    [JsonConverter(typeof(FlexibleBoolConverter))]
    public bool Followed { get; init; }

    [JsonPropertyName("is_multi_season")]
    public bool IsMultiSeason { get; init; }

    [JsonPropertyName("season_index")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int SeasonIndex { get; init; }

    [JsonPropertyName("related_album_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string RelatedAlbumId { get; init; } = string.Empty;

    [JsonPropertyName("album_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AlbumId { get; init; } = string.Empty;

    [JsonPropertyName("secondary_infos")]
    public IReadOnlyList<DramaSecondaryInfoDto> SecondaryInfos { get; init; } = [];

    [JsonPropertyName("secondary_info_list")]
    public IReadOnlyList<DramaSecondaryInfoDto> SecondaryInfoList { get; init; } = [];

    [JsonPropertyName("video_relate_book")]
    public DramaRelateBookContainerDto RelateBook { get; init; } = new();

    [JsonPropertyName("video_detail")]
    public DramaVideoDetailDto? VideoDetail { get; init; }

    [JsonPropertyName("album_info")]
    public DramaAlbumInfoDto? AlbumInfo { get; init; }

    [JsonPropertyName("subscribe_item")]
    public DramaSubscribeItemDto? SubscribeItem { get; init; }

    [JsonPropertyName("ai_usage_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int AiUsageType { get; init; }

    [JsonPropertyName("ai_logo_image_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AiLogoImageUrl { get; init; } = string.Empty;

    [JsonPropertyName("video_category_type")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string VideoCategoryType { get; init; } = string.Empty;

    [JsonIgnore]
    public string EffectiveAlbumId =>
        !string.IsNullOrWhiteSpace(RelatedAlbumId) && RelatedAlbumId != "0" ? RelatedAlbumId
        : !string.IsNullOrWhiteSpace(AlbumId) && AlbumId != "0" ? AlbumId
        : string.Empty;
}

internal sealed class DramaAlbumInfoDto
{
    [JsonPropertyName("album_id_str")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AlbumIdStr { get; init; } = string.Empty;

    [JsonPropertyName("album_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AlbumId { get; init; } = string.Empty;

    [JsonPropertyName("title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Title { get; init; } = string.Empty;

    [JsonPropertyName("content_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int ContentType { get; init; }

    [JsonPropertyName("duration")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int DurationSeconds { get; init; }

    [JsonPropertyName("intro")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Intro { get; init; } = string.Empty;

    [JsonPropertyName("cover")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Cover { get; init; } = string.Empty;

    [JsonPropertyName("episode_cnt")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int EpisodeCount { get; init; }

    [JsonPropertyName("series_status")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesStatus { get; init; } = string.Empty;

    [JsonPropertyName("followed_cnt")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long FollowedCount { get; init; }

    [JsonPropertyName("hot_score_text")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string HotScoreText { get; init; } = string.Empty;

    [JsonPropertyName("create_time")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CreateTime { get; init; } = string.Empty;

    [JsonPropertyName("ugc_user_info")]
    public DramaCreatorUserDto? UgcUserInfo { get; init; }

    [JsonPropertyName("sub_title_list")]
    [JsonConverter(typeof(FlexibleStringListConverter))]
    public IReadOnlyList<string> SubTitles { get; init; } = [];

    [JsonPropertyName("play_cnt")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long PlayCount { get; init; }

    [JsonPropertyName("digg_cnt")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long DiggCount { get; init; }

    [JsonPropertyName("digged_count")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long DiggedCount { get; init; }

    [JsonPropertyName("has_digg")]
    [JsonConverter(typeof(FlexibleBoolConverter))]
    public bool HasDigg { get; init; }

    [JsonPropertyName("followed")]
    [JsonConverter(typeof(FlexibleBoolConverter))]
    public bool Followed { get; init; }

    [JsonPropertyName("video_detail_list")]
    [JsonConverter(typeof(FlexibleDramaListConverter))]
    public IReadOnlyList<DramaDto> VideoDetailList { get; init; } = [];

    [JsonPropertyName("ai_usage_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int AiUsageType { get; init; }

    [JsonPropertyName("ai_logo_image_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AiLogoImageUrl { get; init; } = string.Empty;

    [JsonIgnore]
    public string EffectiveAlbumId =>
        !string.IsNullOrWhiteSpace(AlbumIdStr) && AlbumIdStr != "0" ? AlbumIdStr
        : !string.IsNullOrWhiteSpace(AlbumId) && AlbumId != "0" ? AlbumId
        : string.Empty;
}

internal sealed class DramaVideoDetailDto
{
    [JsonPropertyName("series_id_str")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesIdStr { get; init; } = string.Empty;

    [JsonPropertyName("series_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesId { get; init; } = string.Empty;

    [JsonPropertyName("series_title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesTitle { get; init; } = string.Empty;

    [JsonPropertyName("series_name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesName { get; init; } = string.Empty;

    [JsonPropertyName("name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Name { get; init; } = string.Empty;

    [JsonPropertyName("title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Title { get; init; } = string.Empty;

    [JsonPropertyName("content_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int ContentType { get; init; }

    [JsonPropertyName("duration")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int DurationSeconds { get; init; }

    [JsonPropertyName("series_intro")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesIntro { get; init; } = string.Empty;

    [JsonPropertyName("video_desc")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string VideoDescription { get; init; } = string.Empty;

    [JsonPropertyName("abstract")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Abstract { get; init; } = string.Empty;

    [JsonPropertyName("intro")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Intro { get; init; } = string.Empty;

    [JsonPropertyName("description")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Description { get; init; } = string.Empty;

    [JsonPropertyName("series_cover")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesCover { get; init; } = string.Empty;

    [JsonPropertyName("cover")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Cover { get; init; } = string.Empty;

    [JsonPropertyName("cover_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CoverUrl { get; init; } = string.Empty;

    [JsonPropertyName("thumb_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ThumbUrl { get; init; } = string.Empty;

    [JsonPropertyName("expand_thumb_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ExpandThumbUrl { get; init; } = string.Empty;

    [JsonPropertyName("episode_cnt")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int EpisodeCount { get; init; }

    [JsonPropertyName("episode_count")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int EpisodeCountAlias { get; init; }

    [JsonPropertyName("episode_right_text")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string EpisodeRemark { get; init; } = string.Empty;

    [JsonPropertyName("category_name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CategoryName { get; init; } = string.Empty;

    [JsonPropertyName("categoryName")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CategoryNameCamel { get; init; } = string.Empty;

    [JsonPropertyName("category")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Category { get; init; } = string.Empty;

    [JsonPropertyName("series_status")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesStatus { get; init; } = string.Empty;

    [JsonPropertyName("status")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Status { get; init; } = string.Empty;

    [JsonPropertyName("online_time")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long OnlineTime { get; init; }

    [JsonPropertyName("online_subscribed")]
    public bool? OnlineSubscribed { get; init; }

    [JsonPropertyName("score")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Score { get; init; } = string.Empty;

    [JsonPropertyName("final_score_v2")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string FinalScoreV2 { get; init; } = string.Empty;

    [JsonPropertyName("final_score")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string FinalScore { get; init; } = string.Empty;

    [JsonPropertyName("author")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Author { get; init; } = string.Empty;

    [JsonPropertyName("series_play_cnt")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string SeriesPlayCount { get; init; } = string.Empty;

    [JsonPropertyName("play_cnt")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string PlayCount { get; init; } = string.Empty;

    [JsonPropertyName("hot_score")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string HotScore { get; init; } = string.Empty;

    [JsonPropertyName("hot_score_data")]
    public DramaHotScoreDto HotScoreData { get; init; } = new();

    [JsonPropertyName("first_visible_time")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string FirstVisibleTime { get; init; } = string.Empty;

    [JsonPropertyName("create_time")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CreateTime { get; init; } = string.Empty;

    [JsonPropertyName("ugc_user_info")]
    public DramaCreatorUserDto? UgcUserInfo { get; init; }

    [JsonPropertyName("rec_text")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string RecText { get; init; } = string.Empty;

    [JsonPropertyName("rec_text_item")]
    public DramaRecTextItemDto? RecTextItem { get; init; }

    [JsonPropertyName("rec_tags")]
    public IReadOnlyList<DramaRecTagDto> RecTags { get; init; } = [];

    [JsonPropertyName("tag_info")]
    public DramaTagInfoDto TagInfo { get; init; } = new();

    [JsonPropertyName("tags")]
    [JsonConverter(typeof(DramaTagListConverter))]
    public IReadOnlyList<DramaTagDto> Tags { get; init; } = [];

    [JsonPropertyName("category_list")]
    public IReadOnlyList<DramaCategoryDto> CategoryList { get; init; } = [];

    [JsonPropertyName("category_schema")]
    [JsonConverter(typeof(CategorySchemaConverter))]
    public IReadOnlyList<string> CategorySchema { get; init; } = [];

    [JsonPropertyName("sub_title_list")]
    public IReadOnlyList<DramaSubtitleDto> Subtitles { get; init; } = [];

    [JsonPropertyName("abstract_tags")]
    public IReadOnlyList<DramaSubtitleDto> AbstractTags { get; init; } = [];

    [JsonPropertyName("celebrities")]
    public IReadOnlyList<DramaCelebrityDto> Celebrities { get; init; } = [];

    [JsonPropertyName("main_creator_users")]
    public IReadOnlyList<DramaCreatorUserDto> MainCreatorUsers { get; init; } = [];

    [JsonPropertyName("followed_cnt")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long FollowedCount { get; init; }

    [JsonPropertyName("digg_cnt")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long DiggCount { get; init; }

    [JsonPropertyName("digged_count")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long DiggedCount { get; init; }

    [JsonPropertyName("has_digg")]
    [JsonConverter(typeof(FlexibleBoolConverter))]
    public bool HasDigg { get; init; }

    [JsonPropertyName("followed")]
    [JsonConverter(typeof(FlexibleBoolConverter))]
    public bool Followed { get; init; }

    [JsonPropertyName("is_multi_season")]
    public bool IsMultiSeason { get; init; }

    [JsonPropertyName("season_index")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int SeasonIndex { get; init; }

    [JsonPropertyName("related_album_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string RelatedAlbumId { get; init; } = string.Empty;

    [JsonPropertyName("album_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AlbumId { get; init; } = string.Empty;

    [JsonPropertyName("secondary_infos")]
    public IReadOnlyList<DramaSecondaryInfoDto> SecondaryInfos { get; init; } = [];

    [JsonPropertyName("secondary_info_list")]
    public IReadOnlyList<DramaSecondaryInfoDto> SecondaryInfoList { get; init; } = [];

    [JsonPropertyName("video_relate_book")]
    public DramaRelateBookContainerDto RelateBook { get; init; } = new();

    [JsonPropertyName("video_detail_list")]
    public IReadOnlyList<DramaVideoDetailDto> VideoDetailList { get; init; } = [];

    [JsonPropertyName("video_list")]
    [JsonConverter(typeof(FlexibleDramaListConverter))]
    public IReadOnlyList<DramaDto> VideoList { get; init; } = [];

    [JsonPropertyName("ai_usage_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int AiUsageType { get; init; }

    [JsonPropertyName("ai_logo_image_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AiLogoImageUrl { get; init; } = string.Empty;

    [JsonPropertyName("video_category_type")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string VideoCategoryType { get; init; } = string.Empty;

    [JsonIgnore]
    public string EffectiveAlbumId =>
        !string.IsNullOrWhiteSpace(RelatedAlbumId) && RelatedAlbumId != "0" ? RelatedAlbumId
        : !string.IsNullOrWhiteSpace(AlbumId) && AlbumId != "0" ? AlbumId
        : string.Empty;
}

internal sealed class DramaSecondaryInfoDto
{
    [JsonPropertyName("content")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Content { get; init; } = string.Empty;

    [JsonPropertyName("data_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int DataType { get; init; }

    [JsonPropertyName("rec_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int RecType { get; init; }

    [JsonPropertyName("schema")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Schema { get; init; } = string.Empty;
}

internal sealed class DramaRecTextItemDto
{
    [JsonPropertyName("RecommendText")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string RecommendText { get; init; } = string.Empty;
}

internal sealed class DramaRelateBookContainerDto
{
    [JsonPropertyName("book_info")]
    public DramaRelateBookInfoDto BookInfo { get; init; } = new();
}

internal sealed class DramaRelateBookInfoDto
{
    [JsonPropertyName("book_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string BookId { get; init; } = string.Empty;

    [JsonPropertyName("book_name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string BookName { get; init; } = string.Empty;

    [JsonPropertyName("book_short_name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string BookShortName { get; init; } = string.Empty;

    [JsonPropertyName("creation_status")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CreationStatus { get; init; } = string.Empty;

    [JsonPropertyName("read_count")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long ReadCount { get; init; }

    [JsonPropertyName("thumb_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ThumbUrl { get; init; } = string.Empty;

    [JsonPropertyName("tags")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Tags { get; init; } = string.Empty;
}

internal sealed class DramaSubscribeItemDto
{
    [JsonPropertyName("item_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ItemId { get; init; } = string.Empty;

    [JsonPropertyName("schema")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Schema { get; init; } = string.Empty;
}

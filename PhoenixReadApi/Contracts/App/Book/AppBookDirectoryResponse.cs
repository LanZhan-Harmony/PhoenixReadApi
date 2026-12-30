using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Book;

internal sealed class AppBookDirectoryData
{
    [JsonPropertyName("book_info")]
    public AppBookDetailInfoDto? BookInfo { get; init; }

    [JsonPropertyName("item_data_list")]
    public IReadOnlyList<AppBookChapterDto> ItemDataList { get; init; } = [];

    [JsonPropertyName("catalog_data")]
    public IReadOnlyList<AppBookCatalogItemDto> CatalogData { get; init; } = [];
}

internal sealed class AppComicDetailData
{
    [JsonPropertyName("comic_data")]
    public AppBookDetailInfoDto? ComicData { get; init; }

    [JsonPropertyName("rec_data")]
    public AppComicRecData? RecData { get; init; }
}

internal sealed class AppBookDetailInfoDto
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

    [JsonPropertyName("author")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Author { get; init; } = string.Empty;

    [JsonPropertyName("original_author")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string OriginalAuthor { get; init; } = string.Empty;

    [JsonPropertyName("author_info")]
    public AppBookAuthorInfoDto? AuthorInfo { get; init; }

    [JsonPropertyName("source")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Source { get; init; } = string.Empty;

    [JsonPropertyName("publishing_house")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string PublishingHouse { get; init; } = string.Empty;

    [JsonPropertyName("isbn")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Isbn { get; init; } = string.Empty;

    [JsonPropertyName("publish_time")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long PublishTime { get; init; }

    [JsonPropertyName("create_time")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CreateTime { get; init; } = string.Empty;

    [JsonPropertyName("last_chapter_update_time")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long LastChapterUpdateTime { get; init; }

    [JsonPropertyName("last_publish_time")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long LastPublishTime { get; init; }

    [JsonPropertyName("last_chapter_title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string LastChapterTitle { get; init; } = string.Empty;

    [JsonPropertyName("abstract")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Abstract { get; init; } = string.Empty;

    [JsonPropertyName("book_abstract_v2")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string BookAbstractV2 { get; init; } = string.Empty;

    [JsonPropertyName("category")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Category { get; init; } = string.Empty;

    [JsonPropertyName("creation_status")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CreationStatus { get; init; } = string.Empty;

    [JsonPropertyName("thumb_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ThumbUrl { get; init; } = string.Empty;

    [JsonPropertyName("detail_page_thumb_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string DetailPageThumbUrl { get; init; } = string.Empty;

    [JsonPropertyName("audio_thumb_uri")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AudioThumbUri { get; init; } = string.Empty;

    [JsonPropertyName("audio_thumb_url_hd")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string AudioThumbUrlHd { get; init; } = string.Empty;

    [JsonPropertyName("score")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Score { get; init; } = string.Empty;

    [JsonPropertyName("final_score_v2")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string FinalScoreV2 { get; init; } = string.Empty;

    [JsonPropertyName("read_count")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long ReadCount { get; init; }

    [JsonPropertyName("read_count_all")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long ReadCountAll { get; init; }

    [JsonPropertyName("shelf_cnt_history")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long ShelfCntHistory { get; init; }

    [JsonPropertyName("listen_count")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long ListenCount { get; init; }

    [JsonPropertyName("serial_count")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int SerialCount { get; init; }

    [JsonPropertyName("word_number")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long WordNumber { get; init; }

    [JsonPropertyName("duration")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int DurationSeconds { get; init; }

    [JsonPropertyName("tags")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Tags { get; init; } = string.Empty;

    [JsonPropertyName("genre_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int GenreType { get; init; }

    [JsonPropertyName("genre")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Genre { get; init; } = string.Empty;

    [JsonPropertyName("book_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int BookType { get; init; }

    [JsonPropertyName("related_novel_bookid")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string RelatedNovelBookId { get; init; } = string.Empty;

    [JsonPropertyName("tones")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Tones { get; init; } = string.Empty;

    [JsonPropertyName("tts_status")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string TtsStatus { get; init; } = string.Empty;
}

internal sealed class AppBookAuthorInfoDto
{
    [JsonPropertyName("user_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string UserId { get; init; } = string.Empty;

    [JsonPropertyName("user_name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string UserName { get; init; } = string.Empty;

    [JsonPropertyName("user_avatar")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string UserAvatar { get; init; } = string.Empty;

    [JsonPropertyName("description")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Description { get; init; } = string.Empty;
}

internal sealed class AppBookChapterDto
{
    [JsonPropertyName("item_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ItemId { get; init; } = string.Empty;

    [JsonPropertyName("title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Title { get; init; } = string.Empty;

    [JsonPropertyName("volume_name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string VolumeName { get; init; } = string.Empty;

    [JsonPropertyName("chapter_word_number")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int ChapterWordNumber { get; init; }

    [JsonPropertyName("first_pass_time")]
    [JsonConverter(typeof(FlexibleLongConverter))]
    public long FirstPassTime { get; init; }
}

internal sealed class AppBookCatalogItemDto
{
    [JsonPropertyName("item_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string ItemId { get; init; } = string.Empty;

    [JsonPropertyName("catalog_title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CatalogTitle { get; init; } = string.Empty;
}

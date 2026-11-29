namespace PhoenixReadApi;

/// <summary>查询细粒度阅读或播放进度时的目标描述符（对应 read_progress/get/v）。</summary>
public sealed class ProgressQuery
{
    /// <summary>内容类型（对应服务端 <c>book_type</c>）。</summary>
    public required HistoryContentType ContentType { get; init; }

    /// <summary>目标作品 ID（书籍 ID、听书资源 ID 或剧集/合集 ID）。</summary>
    public required string TargetId { get; init; }

    /// <summary>构造小说细粒度进度查询项。</summary>
    /// <param name="bookId">小说 ID。</param>
    /// <returns>进度查询描述符。</returns>
    public static ProgressQuery FromNovel(string bookId) =>
        new() { ContentType = HistoryContentType.Novel, TargetId = bookId };

    /// <summary>构造漫画细粒度进度查询项。</summary>
    /// <param name="comicId">漫画 ID。</param>
    /// <returns>进度查询描述符。</returns>
    public static ProgressQuery FromComic(string comicId) =>
        new() { ContentType = HistoryContentType.Novel, TargetId = comicId };

    /// <summary>构造有声书细粒度进度查询项。</summary>
    /// <param name="bookId">书籍 ID 或听书资源 ID。</param>
    /// <returns>进度查询描述符。</returns>
    public static ProgressQuery FromAudiobook(string bookId) =>
        new() { ContentType = HistoryContentType.Audiobook, TargetId = bookId };

    /// <summary>构造短剧细粒度进度查询项。</summary>
    /// <param name="dramaId">短剧 ID。</param>
    /// <returns>进度查询描述符。</returns>
    public static ProgressQuery FromDrama(string dramaId) =>
        new() { ContentType = HistoryContentType.Drama, TargetId = dramaId };

    /// <summary>构造视频合集细粒度进度查询项。</summary>
    /// <param name="albumId">合集 ID。</param>
    /// <returns>进度查询描述符。</returns>
    public static ProgressQuery FromVideoAlbum(string albumId) =>
        new() { ContentType = HistoryContentType.VideoAlbum, TargetId = albumId };

    /// <summary>构造独立短视频细粒度进度查询项。</summary>
    /// <param name="videoId">短视频 ID。</param>
    /// <returns>进度查询描述符。</returns>
    public static ProgressQuery FromShortVideo(string videoId) =>
        new() { ContentType = HistoryContentType.ShortVideo, TargetId = videoId };
}

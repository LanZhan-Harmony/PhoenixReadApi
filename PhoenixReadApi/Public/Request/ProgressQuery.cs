namespace PhoenixReadApi;

/// <summary>查询细粒度阅读或播放进度时的目标描述符。</summary>
public sealed class ProgressQuery
{
    /// <summary>内容类型。</summary>
    public required PhoenixContentType ContentType { get; init; }

    /// <summary>目标作品或内容的唯一标识。</summary>
    public required string TargetId { get; init; }

    /// <summary>构造小说细粒度进度查询项。</summary>
    /// <param name="novelId">小说 ID。</param>
    /// <returns>进度查询描述符。</returns>
    public static ProgressQuery FromNovel(string novelId) =>
        new() { ContentType = PhoenixContentType.Book, TargetId = novelId };

    /// <summary>构造漫画细粒度进度查询项。</summary>
    /// <param name="comicId">漫画 ID。</param>
    /// <returns>进度查询描述符。</returns>
    public static ProgressQuery FromComic(string comicId) =>
        new() { ContentType = PhoenixContentType.Book, TargetId = comicId };

    /// <summary>构造有声书细粒度进度查询项。</summary>
    /// <param name="audiobookId">有声书 ID 或原著小说 ID。</param>
    /// <returns>进度查询描述符。</returns>
    public static ProgressQuery FromAudiobook(string audiobookId) =>
        new() { ContentType = PhoenixContentType.Audiobook, TargetId = audiobookId };

    /// <summary>构造短剧细粒度进度查询项。</summary>
    /// <param name="dramaId">短剧 ID。</param>
    /// <returns>进度查询描述符。</returns>
    public static ProgressQuery FromDrama(string dramaId) =>
        new() { ContentType = PhoenixContentType.Drama, TargetId = dramaId };

    /// <summary>构造视频合集细粒度进度查询项。</summary>
    /// <param name="albumId">合集 ID。</param>
    /// <returns>进度查询描述符。</returns>
    public static ProgressQuery FromVideoAlbum(string albumId) =>
        new() { ContentType = PhoenixContentType.VideoAlbum, TargetId = albumId };

    /// <summary>构造独立短视频细粒度进度查询项。</summary>
    /// <param name="videoId">短视频 ID。</param>
    /// <returns>进度查询描述符。</returns>
    public static ProgressQuery FromShortVideo(string videoId) =>
        new() { ContentType = PhoenixContentType.ShortVideo, TargetId = videoId };
}

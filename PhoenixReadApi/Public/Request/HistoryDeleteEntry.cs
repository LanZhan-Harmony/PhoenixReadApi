namespace PhoenixReadApi;

/// <summary>用于批量删除历史记录的条目描述符（支持混合删除多种类型）。</summary>
public sealed class HistoryDeleteEntry
{
    /// <summary>历史记录类型。</summary>
    public required PhoenixContentType ContentType { get; init; }

    /// <summary>目标作品或内容的唯一标识。</summary>
    public required string TargetId { get; init; }

    /// <summary>集数或子视频序号（视频类默认为 1，其他为 0）。</summary>
    public int EpisodeNumber { get; init; }

    /// <summary>构造删除短剧历史的条目。</summary>
    public static HistoryDeleteEntry FromDrama(string dramaId, int episodeNumber = 1) =>
        new()
        {
            ContentType = PhoenixContentType.Drama,
            TargetId = dramaId,
            EpisodeNumber = episodeNumber > 0 ? episodeNumber : 1,
        };

    /// <summary>构造删除合集历史的条目。</summary>
    public static HistoryDeleteEntry FromVideoAlbum(string albumId, int episodeNumber = 1) =>
        new()
        {
            ContentType = PhoenixContentType.VideoAlbum,
            TargetId = albumId,
            EpisodeNumber = episodeNumber > 0 ? episodeNumber : 1,
        };

    /// <summary>构造删除独立短视频历史的条目。</summary>
    public static HistoryDeleteEntry FromShortVideo(string videoId) =>
        new()
        {
            ContentType = PhoenixContentType.ShortVideo,
            TargetId = videoId,
            EpisodeNumber = 1,
        };

    /// <summary>构造删除图文帖子历史的条目。</summary>
    public static HistoryDeleteEntry FromPost(string postId) =>
        new() { ContentType = PhoenixContentType.Post, TargetId = postId };

    /// <summary>构造删除小说历史的条目。</summary>
    public static HistoryDeleteEntry FromNovel(string novelId) =>
        new() { ContentType = PhoenixContentType.Book, TargetId = novelId };

    /// <summary>构造删除漫画历史的条目。</summary>
    public static HistoryDeleteEntry FromComic(string comicId) =>
        new() { ContentType = PhoenixContentType.Book, TargetId = comicId };

    /// <summary>构造删除有声听书历史的条目。</summary>
    public static HistoryDeleteEntry FromAudiobook(string audiobookId) =>
        new() { ContentType = PhoenixContentType.Audiobook, TargetId = audiobookId };

    /// <summary>从强类型历史记录项直接构造删除条目。</summary>
    public static HistoryDeleteEntry FromItem<T>(HistoryItem<T> item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Target switch
        {
            Drama d => FromDrama(d.Id, item.EpisodeNumber),
            VideoAlbum a => FromVideoAlbum(a.Id, item.EpisodeNumber),
            ShortVideo s => FromShortVideo(s.Id),
            Post p => FromPost(p.Id),
            Novel n => FromNovel(n.Id),
            Comic c => FromComic(c.Id),
            BookHistoryItem book => book.Value switch
            {
                Novel n => FromNovel(n.Id),
                Comic c => FromComic(c.Id),
                _ => throw new NotSupportedException($"不支持的书籍历史记录类型: {typeof(T).Name}"),
            },
            Audiobook ab => FromAudiobook(ab.Id),
            _ => throw new NotSupportedException($"不支持的历史记录目标类型: {typeof(T).Name}"),
        };
    }
}

namespace PhoenixReadApi;

/// <summary>阅读或观看历史中的一条记录。</summary>
/// <typeparam name="T">目标内容实体类型（如 <see cref="Drama"/>、<see cref="VideoAlbum"/>、<see cref="ShortVideo"/>、<see cref="Post"/>、<see cref="BookHistoryItem"/> 或 <see cref="Audiobook"/>）。</typeparam>
public sealed class HistoryItem<T>
{
    /// <summary>服务端记录 ID。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>关联的内容实体。</summary>
    public required T Target { get; init; }

    /// <summary>最近观看的视频 ID（剧集分集、合集子视频或短视频；书籍等非视频类型为空）。</summary>
    public string VideoId { get; init; } = string.Empty;

    /// <summary>从 1 开始的集数或子视频序号（仅短剧、合集或短视频有值；书籍、听书与图文为 0）。</summary>
    public int EpisodeNumber { get; init; }

    /// <summary>从 0 开始的章节序号（仅小说、漫画或听书有值；视频类与图文为 0）。</summary>
    public int ChapterIndex { get; init; }

    /// <summary>最近播放位置（毫秒）。</summary>
    public long CurrentPositionMs { get; init; }

    /// <summary>累计播放时长（毫秒）。</summary>
    public long AccumulatedPlayTimeMs { get; init; }

    /// <summary>视频时长（毫秒）。</summary>
    public long DurationMs { get; init; }

    /// <summary>最近阅读或观看时间（Unix 毫秒）。</summary>
    public long UpdatedAtUnixMilliseconds { get; init; }
}

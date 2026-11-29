namespace PhoenixReadApi;

/// <summary>从服务端拉取的细粒度阅读或播放进度记录（对应 read_progress/get/v）。</summary>
public sealed class ProgressRecord
{
    /// <summary>内容类型（对应服务端 <c>book_type</c>）。</summary>
    public HistoryContentType ContentType { get; init; }

    /// <summary>目标作品 ID（书籍 ID 或短剧/合集 ID）。</summary>
    public string TargetId { get; init; } = string.Empty;

    /// <summary>子条目 ID（小说/漫画/有声书章节 ID，或短剧/合集分集视频 ID）。</summary>
    public string ItemId { get; init; } = string.Empty;

    /// <summary>章节或分集标题（若有）。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>章节顺序号或视频集数索引（<c>real_chapter_order</c> / <c>vid_index</c>）。</summary>
    public int ChapterOrder { get; init; }

    /// <summary>体裁类型（如小说为 0、有声书为 1、漫画为 110）。</summary>
    public int GenreType { get; init; }

    /// <summary>全书或整部作品进度比例字符串。</summary>
    public string ProgressRate { get; init; } = string.Empty;

    /// <summary>页内阅读进度比例字符串。</summary>
    public string PageProgressRate { get; init; } = string.Empty;

    /// <summary>段落 ID。</summary>
    public string ParagraphId { get; init; } = string.Empty;

    /// <summary>段落内偏移量。</summary>
    public int ParagraphOffset { get; init; }

    /// <summary>精细段落定位信息（<c>progress_pos_info_v2</c>）。</summary>
    public ReadingPosition? Position { get; init; }

    /// <summary>当前播放时长（毫秒，视频类使用）。</summary>
    public long CurrentPlayTimeMs { get; init; }

    /// <summary>当前总播放时长（毫秒，视频类使用）。</summary>
    public long CurrentTotalTimeMs { get; init; }

    /// <summary>播放器累计总时长（毫秒，视频类使用）。</summary>
    public long CumulativeTotalDurationMs { get; init; }

    /// <summary>最近阅读或观看时间（Unix 毫秒）。</summary>
    public long UpdatedAtUnixMilliseconds { get; init; }
}

namespace PhoenixReadApi;

/// <summary>细粒度阅读或播放进度记录。</summary>
public sealed class ProgressRecord
{
    /// <summary>内容类型。</summary>
    public PhoenixContentType ContentType { get; init; }

    /// <summary>目标作品或内容的唯一标识（有声听书在真人版下为有声书 ID，AI 朗读下为原著小说 ID）。</summary>
    public string TargetId { get; init; } = string.Empty;

    /// <summary>章节或话次 ID（书籍或有声书使用；视频类为空）。</summary>
    public string ChapterId { get; init; } = string.Empty;

    /// <summary>分集或子视频 ID（视频类使用；书籍或有声书为空）。</summary>
    public string VideoId { get; init; } = string.Empty;

    /// <summary>章节或分集标题（若有）。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>从 1 开始的章节序号（书籍或有声书使用；视频类为 0）。</summary>
    public int ChapterNumber { get; init; }

    /// <summary>从 1 开始的集数或子视频序号（视频类使用；书籍或有声书为 0）。</summary>
    public int EpisodeNumber { get; init; }

    /// <summary>体裁类型（如小说为 0、有声书为 1、漫画为 110）。</summary>
    public int GenreType { get; init; }

    /// <summary>整部作品的总体进度字符串（通常为 0～1 比例字符串；部分有声书场景可能为 0～100 百分比）。</summary>
    public string OverallProgressRate { get; init; } = string.Empty;

    /// <summary>页内阅读进度比例（0.0 到 1.0）。</summary>
    public float PageProgressRate { get; init; }

    /// <summary>段落 ID。</summary>
    public string ParagraphId { get; init; } = string.Empty;

    /// <summary>段落内偏移量。</summary>
    public int ParagraphOffset { get; init; }

    /// <summary>精细段落定位信息。</summary>
    public ReadingPosition? Position { get; init; }

    /// <summary>当前播放位置（毫秒，视频类使用）。</summary>
    public long CurrentPositionMs { get; init; }

    /// <summary>当前集总时长（毫秒，视频类使用）。</summary>
    public long DurationMs { get; init; }

    /// <summary>累计播放时长（毫秒，视频类使用）。</summary>
    public long AccumulatedPlayTimeMs { get; init; }

    /// <summary>最近阅读或观看时间（Unix 毫秒）。</summary>
    public long UpdatedAtUnixMilliseconds { get; init; }
}

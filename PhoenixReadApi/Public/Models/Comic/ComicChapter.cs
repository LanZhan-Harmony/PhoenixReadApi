namespace PhoenixReadApi;

/// <summary>漫画章节/话次目录条目。</summary>
public sealed class ComicChapter
{
    /// <summary>话次 ID（<c>item_id</c>）。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>话次标题。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>所属分卷名称。</summary>
    public string VolumeName { get; init; } = string.Empty;

    /// <summary>从 1 开始的话次序号。</summary>
    public int ChapterNumber { get; init; }

    /// <summary>首次过审/发布时间的 Unix 时间戳（秒）。</summary>
    public long PublishedAtUnixSeconds { get; init; }
}

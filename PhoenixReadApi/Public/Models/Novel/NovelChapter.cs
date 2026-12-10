namespace PhoenixReadApi;

/// <summary>小说章节目录条目。</summary>
public sealed class NovelChapter
{
    /// <summary>章节 ID（<c>item_id</c>）。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>章节标题。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>所属分卷名称。</summary>
    public string VolumeName { get; init; } = string.Empty;

    /// <summary>从 1 开始的章节序号。</summary>
    public int ChapterNumber { get; init; }

    /// <summary>本章字数。</summary>
    public int WordCount { get; init; }

    /// <summary>首次过审/发布时间的 Unix 时间戳（秒）。</summary>
    public long PublishedAtUnixSeconds { get; init; }
}

namespace PhoenixReadApi;

/// <summary>漫画作品信息。</summary>
public sealed class Comic
{
    /// <summary>漫画 ID。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>漫画标题。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>漫画简称/短标题。</summary>
    public string ShortTitle { get; init; } = string.Empty;

    /// <summary>漫画作者。</summary>
    public string Author { get; init; } = string.Empty;

    /// <summary>漫画简介/摘要内容。</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>漫画创作与连载状态枚举。</summary>
    public NovelCreationStatus Status { get; init; } = NovelCreationStatus.Unknown;

    /// <summary>连载状态描述文本（如“连载中”、“已完结”）。</summary>
    public string StatusText { get; init; } = string.Empty;

    /// <summary>漫画封面图直链。</summary>
    public string CoverUrl { get; init; } = string.Empty;

    /// <summary>全网累计阅读量或在读人数。</summary>
    public long ReadCount { get; init; }

    /// <summary>总话数或连载回数。</summary>
    public int SerialCount { get; init; }

    /// <summary>漫画分类与特征标签。</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];
}

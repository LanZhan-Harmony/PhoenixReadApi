namespace PhoenixReadApi;

/// <summary>漫画作品信息。</summary>
public sealed class Comic
{
    /// <summary>漫画 ID。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>原著小说 ID（若由原著小说改编）。</summary>
    public string SourceNovelId { get; init; } = string.Empty;

    /// <summary>漫画标题。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>漫画简称/短标题。</summary>
    public string ShortTitle { get; init; } = string.Empty;

    /// <summary>漫画简介/摘要内容。</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>漫画封面图直链。</summary>
    public string CoverUrl { get; init; } = string.Empty;

    /// <summary>漫画作者信息。</summary>
    public User Author { get; init; } = new();

    /// <summary>数字版权方 / 出品方名称。</summary>
    public string CopyrightOwner { get; init; } = string.Empty;

    /// <summary>平台建书时间戳（Unix 秒；未提供时为 0）。</summary>
    public long CreatedAtUnixSeconds { get; init; }

    /// <summary>最近话次更新时间戳（Unix 秒；未提供时为 0）。</summary>
    public long UpdatedAtUnixSeconds { get; init; }

    /// <summary>最新话次标题。</summary>
    public string LatestChapterTitle { get; init; } = string.Empty;

    /// <summary>所属主分类名称。</summary>
    public string Category { get; init; } = string.Empty;

    /// <summary>漫画分类与特征标签。</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>漫画创作与连载状态枚举。</summary>
    public ReleaseStatus Status { get; init; } = ReleaseStatus.Unknown;

    /// <summary>连载状态描述文本（如“连载中”、“已完结”）。</summary>
    public string StatusText { get; init; } = string.Empty;

    /// <summary>总话数。</summary>
    public int ChapterCount { get; init; }

    /// <summary>作品总字数或内容规模计数。</summary>
    public long WordCount { get; init; }

    /// <summary>作品评分（无评分时为 0）。</summary>
    public double Score { get; init; }

    /// <summary>当前在读人数（近 14 日 UV）。</summary>
    public long ActiveReaderCount { get; init; }

    /// <summary>历史累计总阅读量或人气（列表接口未返回时为 0）。</summary>
    public long TotalReadCount { get; init; }

    /// <summary>累计收藏 / 加入书架人数（列表接口未返回时为 0）。</summary>
    public long FavoriteCount { get; init; }
}

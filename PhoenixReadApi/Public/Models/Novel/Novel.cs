namespace PhoenixReadApi;

/// <summary>原著小说信息。</summary>
public sealed class Novel
{
    /// <summary>小说书籍 ID。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>小说标题。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>小说简称/短标题。</summary>
    public string ShortTitle { get; init; } = string.Empty;

    /// <summary>小说简介/摘要内容。</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>小说封面图直链。</summary>
    public string CoverUrl { get; init; } = string.Empty;

    /// <summary>小说作者信息。</summary>
    public User Author { get; init; } = new();

    /// <summary>所属主分类名称。</summary>
    public string Category { get; init; } = string.Empty;

    /// <summary>小说分类与特征标签。</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>小说创作与连载状态枚举。</summary>
    public ReleaseStatus Status { get; init; } = ReleaseStatus.Unknown;

    /// <summary>连载状态描述文本（如“连载中”、“已完结”）。</summary>
    public string StatusText { get; init; } = string.Empty;

    /// <summary>总章节或连载回数。</summary>
    public int SerialCount { get; init; }

    /// <summary>作品总字数。</summary>
    public long WordCount { get; init; }

    /// <summary>作品评分（无评分时为 0）。</summary>
    public double Score { get; init; }

    /// <summary>当前在读人数（近 14 日 UV，对应 <c>read_count</c>）。</summary>
    public long ReadCount { get; init; }

    /// <summary>历史累计总阅读量（对应 <c>read_count_all</c>；列表接口未返回时为 0）。</summary>
    public long TotalReadCount { get; init; }

    /// <summary>累计收藏 / 加入书架人数（对应 <c>shelf_cnt_history</c>；列表接口未返回时为 0）。</summary>
    public long FavoriteCount { get; init; }
}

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

    /// <summary>数字版权方 / 出品方名称（如“名田文化”；与同版权方作品接口对应）。</summary>
    public string CopyrightOwner { get; init; } = string.Empty;

    /// <summary>实体书出版社名称（如“湖南文艺出版社”；仅详情与批量详情接口返回）。</summary>
    public string Publisher { get; init; } = string.Empty;

    /// <summary>图书 ISBN 编号（仅详情与批量详情接口返回）。</summary>
    public string Isbn { get; init; } = string.Empty;

    /// <summary>出版时间戳（Unix 秒；未提供时为 0）。</summary>
    public long PublishedAtUnixSeconds { get; init; }

    /// <summary>平台建书时间戳（Unix 秒；未提供时为 0）。</summary>
    public long CreatedAtUnixSeconds { get; init; }

    /// <summary>最近章节更新时间戳（Unix 秒；未提供时为 0）。</summary>
    public long UpdatedAtUnixSeconds { get; init; }

    /// <summary>最新章节标题。</summary>
    public string LatestChapterTitle { get; init; } = string.Empty;

    /// <summary>所属主分类名称。</summary>
    public string Category { get; init; } = string.Empty;

    /// <summary>小说分类与特征标签。</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>小说创作与连载状态枚举。</summary>
    public ReleaseStatus Status { get; init; } = ReleaseStatus.Unknown;

    /// <summary>连载状态描述文本（如“连载中”、“已完结”）。</summary>
    public string StatusText { get; init; } = string.Empty;

    /// <summary>总章节数。</summary>
    public int ChapterCount { get; init; }

    /// <summary>作品总字数。</summary>
    public long WordCount { get; init; }

    /// <summary>作品评分（无评分时为 0）。</summary>
    public double Score { get; init; }

    /// <summary>当前在读人数（近 14 日 UV）。</summary>
    public long ActiveReaderCount { get; init; }

    /// <summary>历史累计总阅读量（列表接口未返回时为 0）。</summary>
    public long TotalReadCount { get; init; }

    /// <summary>累计收藏 / 加入书架人数（列表接口未返回时为 0）。</summary>
    public long FavoriteCount { get; init; }
}

namespace PhoenixReadApi;

/// <summary>有声听书信息。</summary>
public sealed class Audiobook
{
    /// <summary>听书作品 ID。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>原著小说 ID（若由原著小说改编）。</summary>
    public string SourceNovelId { get; init; } = string.Empty;

    /// <summary>作品标题。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>作品简介。</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>封面图片 URL（含方形有声封面优先兜底）。</summary>
    public string CoverUrl { get; init; } = string.Empty;

    /// <summary>作者及主播署名信息。</summary>
    public User Author { get; init; } = new();

    /// <summary>原著作者名称（AI 听书未单独提供时回退 <see cref="Author"/>.<see cref="User.Name"/>）。</summary>
    public string OriginalAuthorName { get; init; } = string.Empty;

    /// <summary>数字版权方 / 出品方名称。</summary>
    public string CopyrightOwner { get; init; } = string.Empty;

    /// <summary>平台建书时间戳（Unix 秒；未提供时为 0）。</summary>
    public long CreatedAtUnixSeconds { get; init; }

    /// <summary>最近章节更新时间戳（Unix 秒；未提供时为 0）。</summary>
    public long UpdatedAtUnixSeconds { get; init; }

    /// <summary>最新章节标题。</summary>
    public string LatestChapterTitle { get; init; } = string.Empty;

    /// <summary>所属分类名称。</summary>
    public string Category { get; init; } = string.Empty;

    /// <summary>作品标签列表。</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>作品连载状态枚举。</summary>
    public ReleaseStatus Status { get; init; } = ReleaseStatus.Unknown;

    /// <summary>连载状态描述文本。</summary>
    public string StatusText { get; init; } = string.Empty;

    /// <summary>总集数或章节数。</summary>
    public int ChapterCount { get; init; }

    /// <summary>关联文本总字数。</summary>
    public long WordCount { get; init; }

    /// <summary>有声总时长。</summary>
    public TimeSpan Duration { get; init; } = TimeSpan.Zero;

    /// <summary>作品评分（无评分时为 0）。</summary>
    public double Score { get; init; }

    /// <summary>当前在听人数（若接口未单独提供听书人数，AI 听书等场景可能回退至原著在读人数）。</summary>
    public long ActiveListenerCount { get; init; }

    /// <summary>历史累计总收听量（对于 AI 听书，该值为原著小说的总阅读量；列表接口未返回时为 0）。</summary>
    public long TotalListenCount { get; init; }

    /// <summary>累计收藏 / 加入书架人数（对于 AI 听书，该值为原著小说的累计收藏人数；列表接口未返回时为 0）。</summary>
    public long FavoriteCount { get; init; }

    /// <summary>该作品支持的 AI 智能朗读音色 ID 列表。</summary>
    public IReadOnlyList<int> ToneIds { get; init; } = [];

    /// <summary>是否支持 AI 智能朗读。</summary>
    public bool SupportsTextToSpeech { get; init; }
}

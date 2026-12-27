namespace PhoenixReadApi;

/// <summary>有声听书信息。</summary>
public sealed class Audiobook
{
    /// <summary>听书作品 ID。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>关联原著小说 ID（若由原著小说改编）。</summary>
    public string RelatedNovelId { get; init; } = string.Empty;

    /// <summary>作品标题。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>作品简介。</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>封面图片 URL（含方形有声封面优先兜底）。</summary>
    public string CoverUrl { get; init; } = string.Empty;

    /// <summary>作者及主播署名信息。</summary>
    public User Author { get; init; } = new();

    /// <summary>所属分类名称。</summary>
    public string Category { get; init; } = string.Empty;

    /// <summary>作品标签列表。</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>作品连载状态枚举。</summary>
    public ReleaseStatus Status { get; init; } = ReleaseStatus.Unknown;

    /// <summary>连载状态描述文本。</summary>
    public string StatusText { get; init; } = string.Empty;

    /// <summary>总集数或章节数。</summary>
    public int SerialCount { get; init; }

    /// <summary>关联文本总字数。</summary>
    public long WordCount { get; init; }

    /// <summary>有声总时长（秒）。</summary>
    public int DurationSeconds { get; init; }

    /// <summary>作品评分（无评分时为 0）。</summary>
    public double Score { get; init; }

    /// <summary>当前在听人数。</summary>
    public long ListenCount { get; init; }

    /// <summary>历史累计总收听量（对于 AI 听书，该值为原著小说的总阅读量；列表接口未返回时为 0）。</summary>
    public long TotalListenCount { get; init; }

    /// <summary>累计收藏 / 加入书架人数（对于 AI 听书，该值为原著小说的累计收藏人数；列表接口未返回时为 0）。</summary>
    public long FavoriteCount { get; init; }

    /// <summary>该作品支持的 AI 智能朗读音色 ID 列表（来自 <c>tones</c> 字段）。</summary>
    public IReadOnlyList<int> ToneIds { get; init; } = [];

    /// <summary>是否支持 AI 智能朗读（对应 <c>tts_status == "1"</c>）。</summary>
    public bool SupportsTextToSpeech { get; init; }
}

namespace PhoenixReadApi;

/// <summary>剧库或搜索接口返回的剧集信息。</summary>
public sealed class Drama
{
    /// <summary>剧集 ID。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>剧集标题。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>剧集简介。</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>封面图片 URL。</summary>
    public string CoverUrl { get; init; } = string.Empty;

    /// <summary>剧集分类。</summary>
    public string Category { get; init; } = string.Empty;

    /// <summary>剧集备注。</summary>
    public string Remark { get; init; } = string.Empty;

    /// <summary>剧集评分（无评分时为 0）。</summary>
    public double Score { get; init; }

    /// <summary>热度数值（例如 40110000；无数据时为 0）。</summary>
    public long Heat { get; init; }

    /// <summary>上架日期（预约剧使用）。</summary>
    public string OnlineDate { get; init; } = string.Empty;

    /// <summary>创建或首次上线时间戳（Unix 秒数；未提供时为 0）。</summary>
    public long CreatedAtUnixSeconds { get; init; }

    /// <summary>分集数量。</summary>
    public int EpisodeCount { get; init; }

    /// <summary>更新状态。</summary>
    public DramaReleaseStatus ReleaseStatus { get; init; } = DramaReleaseStatus.Unknown;

    /// <summary>剧集标签。</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>与本剧有关的账号及其署名关系。</summary>
    /// <remarks>
    /// 列表可能包含演员、导演、编剧、出品方等账号；出演角色和其他关系见
    /// <see cref="DramaCredit.Roles"/>。
    /// </remarks>
    public IReadOnlyList<DramaCredit> Credits { get; init; } = [];

    /// <summary>总播放量数值。</summary>
    public long PlayCount { get; init; }

    /// <summary>收藏/追剧人数。</summary>
    public long FavoriteCount { get; init; }

    /// <summary>点赞数量。</summary>
    public long LikeCount { get; init; }

    /// <summary>是否为 AI 生成内容。</summary>
    public bool IsAiGenerated { get; init; }

    /// <summary>关联的预告短视频 ID 列表（仅部分预约/待播剧集提供）。</summary>
    public IReadOnlyList<string> TrailerVideoIds { get; init; } = [];
}

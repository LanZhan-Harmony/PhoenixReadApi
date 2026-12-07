namespace PhoenixReadApi;

/// <summary>视频合集基础元数据。</summary>
public sealed class VideoAlbum
{
    /// <summary>合集 ID。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>合集标题。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>合集简介。</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>合集封面图直链。</summary>
    public string CoverUrl { get; init; } = string.Empty;

    /// <summary>合集收录的视频数量。</summary>
    public int VideoCount { get; init; }

    /// <summary>总播放量数值。</summary>
    public long PlayCount { get; init; }

    /// <summary>热度数值（例如由 "4106万热度" 解析得到的 41060000）。</summary>
    public long Heat { get; init; }

    /// <summary>点赞数量（部分列表接口仅提供代表分集点赞数）。</summary>
    public long LikeCount { get; init; }

    /// <summary>收藏/追剧人数。</summary>
    public long FavoriteCount { get; init; }

    /// <summary>更新状态。</summary>
    public DramaReleaseStatus ReleaseStatus { get; init; } = DramaReleaseStatus.Unknown;

    /// <summary>合集更新备注（例如 "更新至76集"）。</summary>
    public string Remark { get; init; } = string.Empty;

    /// <summary>创建时间戳（Unix 秒数）。</summary>
    public long CreatedAtUnixSeconds { get; init; }

    /// <summary>是否为 AI 生成内容。</summary>
    public bool IsAiGenerated { get; init; }

    /// <summary>合集发布者信息（仅部分接口返回；未返回时为空 <see cref="User"/>）。</summary>
    public User Author { get; init; } = new();
}

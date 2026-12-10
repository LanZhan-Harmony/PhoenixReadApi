namespace PhoenixReadApi;

/// <summary>一条预约记录。</summary>
public sealed class ReservationItem
{
    /// <summary>预约记录 ID。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>剧集 ID。</summary>
    public string DramaId { get; init; } = string.Empty;

    /// <summary>视频 ID。</summary>
    public string VideoId { get; init; } = string.Empty;

    /// <summary>剧集标题。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>封面 URL。</summary>
    public string CoverUrl { get; init; } = string.Empty;

    /// <summary>剧集分类。</summary>
    public string Category { get; init; } = string.Empty;

    /// <summary>标签列表。</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>预约时间（Unix 秒）。</summary>
    public long ReservedAtUnixSeconds { get; init; }

    /// <summary>预计更新时间（Unix 秒）。</summary>
    public long ReleaseAtUnixSeconds { get; init; }

    /// <summary>是否已上线。</summary>
    public bool IsAvailable { get; init; }

    /// <summary>关联的预告短视频 ID 列表（若服务端有提供）。</summary>
    public IReadOnlyList<string> TrailerVideoIds { get; init; } = [];
}

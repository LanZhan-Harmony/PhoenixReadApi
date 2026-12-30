namespace PhoenixReadApi;

/// <summary>短剧排行榜二级榜单定义。</summary>
public sealed class ShortDramaLeaderboardBoard
{
    /// <summary>榜单 ID（如 <c>"ranklist_hot_sc"</c>、<c>"human_hot_play"</c>）。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>榜单显示名称（如“推荐榜”、“热播榜”、“臻果榜”）。</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>榜单副标题或更新说明（可能为空）。</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>该榜单支持的三级互斥筛选面板分组（不支持筛选时为空列表）。</summary>
    public IReadOnlyList<ShortDramaFilterGroup> Filters { get; init; } = [];

    /// <summary>该榜单支持的历史期数筛选分组（如“综合/总榜”、“2026年/12月”；不支持时为空列表）。</summary>
    public IReadOnlyList<ShortDramaFilterGroup> HistoryFilters { get; init; } = [];
}

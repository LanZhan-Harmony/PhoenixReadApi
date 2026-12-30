namespace PhoenixReadApi;

/// <summary>短剧排行榜一级顶部分类及该分类下支持的二级榜单列表。</summary>
public sealed class ShortDramaLeaderboardCategory
{
    /// <summary>分类 ID（如 <c>"all"</c>、<c>"series_album"</c>、<c>"comic_series_rank"</c>、<c>"human"</c>、<c>"ai_playlet"</c>）。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>分类显示名称（如“全部”、“系列剧”、“漫剧”、“真人剧”、“AI剧”）。</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>该分类下支持的二级榜单列表。</summary>
    public IReadOnlyList<ShortDramaLeaderboardBoard> Boards { get; init; } = [];
}

namespace PhoenixReadApi;

/// <summary>小说排行榜一级顶部分类及该分类下支持的二级榜单列表。</summary>
public sealed class NovelLeaderboardCategory
{
    /// <summary>分类 ID（<c>"0"</c> 表示“全部”）。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>分类显示名称（如“全部”、“系统”、“都市”、“现代言情”）。</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>分类图标 URL（可能为空）。</summary>
    public string IconUrl { get; init; } = string.Empty;

    /// <summary>该分类下支持的二级榜单列表。</summary>
    public IReadOnlyList<NovelLeaderboardBoard> Boards { get; init; } = [];
}

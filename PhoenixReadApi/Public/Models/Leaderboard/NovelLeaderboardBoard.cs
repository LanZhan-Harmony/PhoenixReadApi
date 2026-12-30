namespace PhoenixReadApi;

/// <summary>小说排行榜二级榜单定义。</summary>
public sealed class NovelLeaderboardBoard
{
    /// <summary>榜单 ID（如 <c>"101"</c>、<c>"135"</c>）。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>榜单显示名称（如“推荐榜”、“口碑榜”、“故事榜”）。</summary>
    public string Name { get; init; } = string.Empty;
}

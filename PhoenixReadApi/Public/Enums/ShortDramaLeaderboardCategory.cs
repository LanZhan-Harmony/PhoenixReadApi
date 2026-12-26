namespace PhoenixReadApi;

/// <summary>新版短剧排行榜一级分类（对应服务端 <c>selected_items</c>）。</summary>
/// <remarks>
/// 排行榜选择器层级为：一级分类（<see cref="ShortDramaLeaderboardCategory"/>）→ 二级榜单（<see cref="ShortDramaLeaderboardType"/>）→ 三级互斥筛选（<c>filterItemId</c>）。
/// 不支持的（分类，榜单）组合会在调用时抛出 <see cref="ArgumentException"/>。
/// </remarks>
public enum ShortDramaLeaderboardCategory
{
    /// <summary>全部（支持推荐榜、热播榜、臻果榜、预约榜、新剧榜、热搜榜、追更榜、必看榜、收藏榜）。</summary>
    All = 0,

    /// <summary>系列剧（支持推荐榜、新季榜；均无筛选面板）。</summary>
    SeriesAlbum = 1,

    /// <summary>漫剧（支持推荐榜、热播榜、臻果榜、新剧榜、预约榜、热搜榜）。</summary>
    MotionComic = 2,

    /// <summary>真人剧（支持推荐榜、热播榜、臻果榜、新剧榜、预约榜、热搜榜、必看榜、收藏榜）。</summary>
    LiveDrama = 3,

    /// <summary>AI 剧（支持推荐榜、热播榜、臻果榜、新剧榜、预约榜、热搜榜、必看榜、收藏榜；均无筛选面板）。</summary>
    AiDrama = 4,
}

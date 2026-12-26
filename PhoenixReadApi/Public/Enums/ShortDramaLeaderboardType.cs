namespace PhoenixReadApi;

/// <summary>新版红果短剧排行榜二级榜单类型（对应服务端 <c>sub_selected_items</c>）。</summary>
/// <remarks>
/// 可选三级筛选（<c>filterItemId</c>）仅在部分分类与榜单组合下生效，详见各成员注释，或运行时调用
/// <see cref="PhoenixReadApiClient.GetShortDramaLeaderboardFiltersAsync"/> 查询当前可用的筛选分组。
/// </remarks>
public enum ShortDramaLeaderboardType
{
    /// <summary>推荐榜（观看/互动量及个人兴趣排名）。全部分类均支持；“全部”、“真人剧”、“漫剧”支持筛选（漫剧额外含“画风”）。</summary>
    Recommend = 0,

    /// <summary>热播榜（全局观看/互动综合热度排名）。除“系列剧”外均支持；“全部”、“真人剧”、“漫剧”支持筛选（漫剧额外含“画风”）。</summary>
    HotPlay = 1,

    /// <summary>新剧榜（上架 5 天内剧集热度值排名）。除“系列剧”外均支持；“全部”、“真人剧”、“漫剧”支持筛选（漫剧额外含“画风”）。</summary>
    NewRelease = 2,

    /// <summary>热搜榜（与前一日搜索热度值排序）。除“系列剧”外均支持；不支持筛选。</summary>
    HotSearch = 3,

    /// <summary>臻果榜（根据已开分剧集评分排序）。除“系列剧”外均支持；实测服务端忽略筛选面板，视为不支持筛选。</summary>
    Prestige = 4,

    /// <summary>预约榜（基于预约/预告片播放等综合期待值排序）。除“系列剧”外均支持；不支持筛选。</summary>
    Reservation = 5,

    /// <summary>追更榜（近七天追更人数排序）。仅“全部”分类支持；不支持筛选。</summary>
    ChaseUpdate = 6,

    /// <summary>必看榜（2025 年后上线剧集按新版热度标准峰值回溯排名）。支持“全部”、“真人剧”、“AI 剧”；“全部”、“真人剧”实测支持筛选（UI 隐藏筛选按钮但服务端生效）。</summary>
    MustWatch = 7,

    /// <summary>收藏榜（实时累计收藏人数排名）。支持“全部”、“真人剧”、“AI 剧”；“全部”、“真人剧”实测支持筛选（UI 隐藏筛选按钮但服务端生效）。</summary>
    MostFavorited = 8,

    /// <summary>新季榜（系列剧新季热度排序）。仅“系列剧”分类支持；不支持筛选。</summary>
    NewSeason = 9,
}

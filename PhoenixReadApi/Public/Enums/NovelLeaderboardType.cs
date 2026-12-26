namespace PhoenixReadApi;

/// <summary>小说排行榜类型（内部自动根据分类映射到主榜或子榜 <c>algo_type</c>）。</summary>
public enum NovelLeaderboardType
{
    /// <summary>推荐榜（主榜 101 / 子分类榜 135，支持“换一换”）。</summary>
    Recommend = 0,

    /// <summary>完本榜（主榜 100 / 子分类榜 116，支持“换一换”）。</summary>
    Completed = 1,

    /// <summary>口碑榜（104，全部与子分类均支持男女切换）。</summary>
    Reputation = 2,

    /// <summary>阅读榜（111，全部支持男女切换）。</summary>
    Read = 3,

    /// <summary>高分榜（115，全部支持男女切换）。</summary>
    HighScore = 4,

    /// <summary>追更榜（109，仅“全部”分类支持）。</summary>
    Following = 5,

    /// <summary>黑马榜（102，仅“全部”分类支持）。</summary>
    DarkHorse = 6,

    /// <summary>热搜榜（103，仅“全部”分类支持）。</summary>
    HotSearch = 7,
}

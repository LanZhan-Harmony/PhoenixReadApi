namespace PhoenixReadApi;

public sealed partial class PhoenixReadApiClient
{
    /// <summary>获取红果短剧演员排行榜分页数据。</summary>
    /// <param name="offset">分页偏移量，初次调用传入 0。</param>
    /// <param name="sessionId">上一页返回的会话 ID；初次请求可为 null。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>包含演员名次、人气、代表作及排名变动信息的 <see cref="ActorLeaderboardPage"/>。</returns>
    public Task<ActorLeaderboardPage> GetActorLeaderboardAsync(
        int offset = 0,
        string? sessionId = null,
        CancellationToken cancellationToken = default
    ) => _catalog.GetActorLeaderboardAsync(offset, sessionId, cancellationToken);

    /// <summary>获取指定短剧排行榜分类与榜单类型下可用的互斥筛选面板分组。</summary>
    /// <remarks>
    /// <para>层级结构：一级分类（<see cref="ShortDramaLeaderboardCategory"/>）→ 二级榜单（<see cref="ShortDramaLeaderboardType"/>）→ 三级互斥筛选（<c>filterItemId</c>）。</para>
    /// <para>所有分组内的筛选选项全局互斥（例如选了“女频”就不能同时选“乡村”），可直接将 <see cref="ShortDramaFilterItem.Value"/> 传入 <see cref="GetShortDramaLeaderboardAsync"/> 的 <c>filterItemId</c> 参数。</para>
    /// <para>
    /// 实测支持筛选的组合：
    /// <list type="bullet">
    /// <item><description><see cref="ShortDramaLeaderboardCategory.All"/> / <see cref="ShortDramaLeaderboardCategory.LiveDrama"/>：<see cref="ShortDramaLeaderboardType.Recommend"/>、<see cref="ShortDramaLeaderboardType.HotPlay"/>、<see cref="ShortDramaLeaderboardType.NewRelease"/>、<see cref="ShortDramaLeaderboardType.MustWatch"/>、<see cref="ShortDramaLeaderboardType.MostFavorited"/>（必看榜与收藏榜在客户端 UI 中隐藏了筛选按钮，但服务端实测生效）。</description></item>
    /// <item><description><see cref="ShortDramaLeaderboardCategory.MotionComic"/>：<see cref="ShortDramaLeaderboardType.Recommend"/>、<see cref="ShortDramaLeaderboardType.HotPlay"/>、<see cref="ShortDramaLeaderboardType.NewRelease"/>（额外包含“画风”分组）。</description></item>
    /// </list>
    /// 其余组合（含 <see cref="ShortDramaLeaderboardType.Prestige"/>、<see cref="ShortDramaLeaderboardType.Reservation"/>、<see cref="ShortDramaLeaderboardType.HotSearch"/>、<see cref="ShortDramaLeaderboardType.ChaseUpdate"/>、<see cref="ShortDramaLeaderboardCategory.SeriesAlbum"/> 及 <see cref="ShortDramaLeaderboardCategory.AiDrama"/>）返回空列表。
    /// </para>
    /// </remarks>
    /// <param name="category">一级顶层分类，默认为 <see cref="ShortDramaLeaderboardCategory.All"/>。</param>
    /// <param name="type">二级排行榜类型，默认为 <see cref="ShortDramaLeaderboardType.Recommend"/>。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>筛选分组列表。</returns>
    public Task<IReadOnlyList<ShortDramaFilterGroup>> GetShortDramaLeaderboardFiltersAsync(
        ShortDramaLeaderboardCategory category = ShortDramaLeaderboardCategory.All,
        ShortDramaLeaderboardType type = ShortDramaLeaderboardType.Recommend,
        CancellationToken cancellationToken = default
    ) => _leaderboard.GetShortDramaLeaderboardFiltersAsync(category, type, cancellationToken);

    /// <summary>获取新版红果短剧排行榜分页数据。</summary>
    /// <remarks>
    /// <para>层级结构：一级分类（<see cref="ShortDramaLeaderboardCategory"/>）→ 二级榜单（<see cref="ShortDramaLeaderboardType"/>）→ 三级互斥筛选（<paramref name="filterItemId"/>）。</para>
    /// <para>
    /// 各一级分类支持的二级榜单组合（传入不支持的组合将抛出 <see cref="ArgumentException"/>）：
    /// <list type="bullet">
    /// <item><description><see cref="ShortDramaLeaderboardCategory.All"/>（9 个）：推荐榜、热播榜、臻果榜、预约榜、新剧榜、热搜榜、追更榜、必看榜、收藏榜。</description></item>
    /// <item><description><see cref="ShortDramaLeaderboardCategory.SeriesAlbum"/>（2 个）：推荐榜、新季榜。</description></item>
    /// <item><description><see cref="ShortDramaLeaderboardCategory.MotionComic"/>（6 个）：推荐榜、热播榜、臻果榜、新剧榜、预约榜、热搜榜。</description></item>
    /// <item><description><see cref="ShortDramaLeaderboardCategory.LiveDrama"/>（8 个）：推荐榜、热播榜、臻果榜、新剧榜、预约榜、热搜榜、必看榜、收藏榜。</description></item>
    /// <item><description><see cref="ShortDramaLeaderboardCategory.AiDrama"/>（8 个）：推荐榜、热播榜、臻果榜、新剧榜、预约榜、热搜榜、必看榜、收藏榜。</description></item>
    /// </list>
    /// </para>
    /// </remarks>
    /// <param name="category">一级顶层分类（全部、系列剧、漫剧、真人剧、AI 剧），默认为 <see cref="ShortDramaLeaderboardCategory.All"/>。</param>
    /// <param name="type">二级排行榜类型，默认为 <see cref="ShortDramaLeaderboardType.Recommend"/>。</param>
    /// <param name="filterItemId">可选的三级互斥筛选选项 ID（可从 <see cref="GetShortDramaLeaderboardFiltersAsync"/> 获取，如 <c>"gender_female"</c>、<c>"cate_11"</c>、<c>"style_1685"</c>）；传 <see langword="null"/> 或空字符串表示总榜。</param>
    /// <param name="offset">分页偏移量，初次调用传入 0。</param>
    /// <param name="sessionId">上一页返回的会话 ID；初次请求可为 null。</param>
    /// <param name="seenIds">已展示过的剧集 ID 集合，用于服务端跳过去重。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>短剧排行榜分页数据。</returns>
    public Task<ShortDramaLeaderboardPage> GetShortDramaLeaderboardAsync(
        ShortDramaLeaderboardCategory category = ShortDramaLeaderboardCategory.All,
        ShortDramaLeaderboardType type = ShortDramaLeaderboardType.Recommend,
        string? filterItemId = null,
        int offset = 0,
        string? sessionId = null,
        IEnumerable<string>? seenIds = null,
        CancellationToken cancellationToken = default
    ) =>
        _leaderboard.GetShortDramaLeaderboardAsync(
            category,
            type,
            filterItemId,
            offset,
            sessionId,
            seenIds,
            cancellationToken
        );

    /// <summary>获取小说排行榜数据（自动根据分类映射到主榜或子榜，传入 <paramref name="sessionId"/> 可触发“换一换”）。</summary>
    /// <param name="type">榜单类型，默认 <see cref="NovelLeaderboardType.Recommend"/>（推荐榜）。</param>
    /// <param name="category">顶部分类筛选，默认 <see cref="NovelLeaderboardCategory.All"/>（全部）。</param>
    /// <param name="audience">可选男生/女生筛选（仅支持 <see cref="AudienceChannel.Male"/>、<see cref="AudienceChannel.Female"/> 或 <see langword="null"/>）。</param>
    /// <param name="sessionId">上一页返回的会话标识；传入时触发“换一换”（仅推荐榜与完本榜支持）。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>小说排行榜页面结果。</returns>
    public Task<NovelLeaderboardPage> GetNovelLeaderboardAsync(
        NovelLeaderboardType type = NovelLeaderboardType.Recommend,
        NovelLeaderboardCategory category = NovelLeaderboardCategory.All,
        AudienceChannel? audience = null,
        string? sessionId = null,
        CancellationToken cancellationToken = default
    ) =>
        _leaderboard.GetNovelLeaderboardAsync(
            type,
            category,
            audience,
            sessionId,
            cancellationToken
        );

    /// <summary>获取漫画排行榜数据（推荐榜、男生榜、女生榜，固定 Top 30）。</summary>
    /// <param name="type">榜单类型，默认 <see cref="ComicLeaderboardType.Recommend"/>（推荐榜）。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>上榜漫画列表。</returns>
    public Task<IReadOnlyList<Comic>> GetComicLeaderboardAsync(
        ComicLeaderboardType type = ComicLeaderboardType.Recommend,
        CancellationToken cancellationToken = default
    ) => _leaderboard.GetComicLeaderboardAsync(type, cancellationToken);
}

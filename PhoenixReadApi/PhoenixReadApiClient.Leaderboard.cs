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

    /// <summary>获取短剧排行榜动态一级分类列表，以及每个分类下支持的二级榜单、筛选面板与历史期数。</summary>
    /// <remarks>
    /// 层级结构：一级分类（<see cref="ShortDramaLeaderboardCategory.Id"/>）→ 二级榜单（<see cref="ShortDramaLeaderboardBoard.Id"/>）→ 三级互斥筛选（<see cref="ShortDramaLeaderboardBoard.Filters"/>）或历史期数（<see cref="ShortDramaLeaderboardBoard.HistoryFilters"/>）。
    /// </remarks>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>短剧排行榜一级分类列表（内嵌各自支持的二级榜单与筛选定义）。</returns>
    public Task<
        IReadOnlyList<ShortDramaLeaderboardCategory>
    > GetShortDramaLeaderboardCategoriesAsync(CancellationToken cancellationToken = default) =>
        _leaderboard.GetShortDramaLeaderboardCategoriesAsync(cancellationToken);

    /// <summary>获取新版红果短剧排行榜分页数据。</summary>
    /// <remarks>
    /// <para>层级结构：一级分类（<paramref name="categoryId"/>）→ 二级榜单（<paramref name="boardId"/>）→ 三级互斥筛选（<paramref name="filterItemId"/>）或历史期数（<paramref name="historyPeriodId"/>），可通过 <see cref="GetShortDramaLeaderboardCategoriesAsync"/> 动态获取。</para>
    /// <para>传入当前分类下不存在的榜单 ID 时将抛出 <see cref="ArgumentException"/>。</para>
    /// </remarks>
    /// <param name="categoryId">一级分类 ID（如 <c>"all"</c>、<c>"human"</c>、<c>"comic_series_rank"</c>、<c>"ai_playlet"</c>、<c>"series_album"</c>）；传 <see langword="null"/> 或空字符串默认为 <c>"all"</c>。</param>
    /// <param name="boardId">二级榜单 ID（如 <c>"ranklist_hot_sc"</c>、<c>"human_hot_play"</c>）；传 <see langword="null"/> 或空字符串默认为当前分类下的首个榜单。</param>
    /// <param name="filterItemId">可选的三级互斥筛选选项 ID（来自 <see cref="ShortDramaLeaderboardBoard.Filters"/>，如 <c>"gender_female"</c>、<c>"cate_11"</c>、<c>"style_1685"</c>）；传 <see langword="null"/> 或空字符串表示不筛选。</param>
    /// <param name="historyPeriodId">可选的历史期数 ID（来自 <see cref="ShortDramaLeaderboardBoard.HistoryFilters"/>，如 <c>"date_all"</c>、<c>"date_202612"</c>）；传 <see langword="null"/> 或空字符串表示默认最新期。</param>
    /// <param name="offset">分页偏移量，初次调用传入 0。</param>
    /// <param name="sessionId">上一页返回的会话 ID；初次请求可为 null。</param>
    /// <param name="seenIds">已展示过的剧集 ID 集合，用于服务端跳过去重。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>短剧排行榜分页数据。</returns>
    public Task<ShortDramaLeaderboardPage> GetShortDramaLeaderboardAsync(
        string? categoryId = null,
        string? boardId = null,
        string? filterItemId = null,
        string? historyPeriodId = null,
        int offset = 0,
        string? sessionId = null,
        IEnumerable<string>? seenIds = null,
        CancellationToken cancellationToken = default
    ) =>
        _leaderboard.GetShortDramaLeaderboardAsync(
            categoryId,
            boardId,
            filterItemId,
            historyPeriodId,
            offset,
            sessionId,
            seenIds,
            cancellationToken
        );

    /// <summary>获取小说排行榜动态一级分类列表及每个分类下支持的二级榜单列表。</summary>
    /// <remarks>
    /// <para>层级结构：一级顶部分类（<see cref="NovelLeaderboardCategory.Id"/>，<c>"0"</c> 表示“全部”）→ 二级榜单（<see cref="NovelLeaderboardBoard.Id"/>）。</para>
    /// <para>服务端元数据不提前返回各榜单是否支持男女频切换，需通过 <see cref="GetNovelLeaderboardAsync"/> 返回的 <see cref="NovelLeaderboardPage.SupportsAudienceFilter"/> 判断。</para>
    /// </remarks>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>小说排行榜一级分类列表（内嵌各自支持的二级榜单）。</returns>
    public Task<IReadOnlyList<NovelLeaderboardCategory>> GetNovelLeaderboardCategoriesAsync(
        CancellationToken cancellationToken = default
    ) => _leaderboard.GetNovelLeaderboardCategoriesAsync(cancellationToken);

    /// <summary>获取小说排行榜数据（支持动态分类与榜单 ID，传入 <paramref name="sessionId"/> 可触发“换一换”）。</summary>
    /// <remarks>层级结构：一级分类（<paramref name="categoryId"/>）→ 二级榜单（<paramref name="boardId"/>），可通过 <see cref="GetNovelLeaderboardCategoriesAsync"/> 动态获取。</remarks>
    /// <param name="categoryId">一级顶部分类 ID（传 <see langword="null"/>、空字符串或 <c>"0"</c> 表示“全部”）。</param>
    /// <param name="boardId">二级榜单 ID（传 <see langword="null"/> 或空字符串时默认为当前分类的推荐榜：<c>"101"</c> / <c>"135"</c>）。</param>
    /// <param name="audience">可选男生/女生筛选（仅支持 <see cref="AudienceChannel.Male"/>、<see cref="AudienceChannel.Female"/> 或 <see langword="null"/>）。</param>
    /// <param name="sessionId">上一页返回的会话标识；传入时触发“换一换”（仅推荐榜与完本榜支持）。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>小说排行榜页面结果。</returns>
    public Task<NovelLeaderboardPage> GetNovelLeaderboardAsync(
        string? categoryId = null,
        string? boardId = null,
        AudienceChannel? audience = null,
        string? sessionId = null,
        CancellationToken cancellationToken = default
    ) =>
        _leaderboard.GetNovelLeaderboardAsync(
            categoryId,
            boardId,
            audience,
            sessionId,
            cancellationToken
        );

    /// <summary>获取经典排行榜动态一级分类列表及每个分类下支持的二级榜单列表。</summary>
    /// <remarks>层级结构：一级顶部分类（<see cref="NovelLeaderboardCategory.Id"/>，<c>"0"</c> 表示“全部”）→ 二级榜单（<see cref="NovelLeaderboardBoard.Id"/>）；经典排行榜不分男女频。</remarks>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>经典排行榜一级分类列表（内嵌各自支持的二级榜单）。</returns>
    public Task<IReadOnlyList<NovelLeaderboardCategory>> GetClassicLeaderboardCategoriesAsync(
        CancellationToken cancellationToken = default
    ) => _leaderboard.GetClassicLeaderboardCategoriesAsync(cancellationToken);

    /// <summary>获取经典排行榜数据（支持动态分类与榜单 ID，不分男女频，传入 <paramref name="sessionId"/> 可触发“换一换”）。</summary>
    /// <remarks>层级结构：一级分类（<paramref name="categoryId"/>）→ 二级榜单（<paramref name="boardId"/>），可通过 <see cref="GetClassicLeaderboardCategoriesAsync"/> 动态获取。</remarks>
    /// <param name="categoryId">一级顶部分类 ID（传 <see langword="null"/>、空字符串或 <c>"0"</c> 表示“全部”）。</param>
    /// <param name="boardId">二级榜单 ID（传 <see langword="null"/> 或空字符串时默认为推荐榜 <c>"179"</c>）。</param>
    /// <param name="sessionId">上一页返回的会话标识；传入时触发“换一换”（推荐榜支持）。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>经典排行榜页面结果（返回 <see cref="Novel"/> 实体）。</returns>
    public Task<NovelLeaderboardPage> GetClassicLeaderboardAsync(
        string? categoryId = null,
        string? boardId = null,
        string? sessionId = null,
        CancellationToken cancellationToken = default
    ) => _leaderboard.GetClassicLeaderboardAsync(categoryId, boardId, sessionId, cancellationToken);

    /// <summary>获取知识排行榜动态一级分类列表及每个分类下支持的二级榜单列表。</summary>
    /// <remarks>层级结构：一级顶部分类（<see cref="NovelLeaderboardCategory.Id"/>，<c>"0"</c> 表示“全部”）→ 二级榜单（<see cref="NovelLeaderboardBoard.Id"/>）；知识排行榜不分男女频。</remarks>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>知识排行榜一级分类列表（内嵌各自支持的二级榜单）。</returns>
    public Task<IReadOnlyList<NovelLeaderboardCategory>> GetKnowledgeLeaderboardCategoriesAsync(
        CancellationToken cancellationToken = default
    ) => _leaderboard.GetKnowledgeLeaderboardCategoriesAsync(cancellationToken);

    /// <summary>获取知识排行榜数据（支持动态分类与榜单 ID，不分男女频，传入 <paramref name="sessionId"/> 可触发“换一换”）。</summary>
    /// <remarks>层级结构：一级分类（<paramref name="categoryId"/>）→ 二级榜单（<paramref name="boardId"/>），可通过 <see cref="GetKnowledgeLeaderboardCategoriesAsync"/> 动态获取。</remarks>
    /// <param name="categoryId">一级顶部分类 ID（传 <see langword="null"/>、空字符串或 <c>"0"</c> 表示“全部”）。</param>
    /// <param name="boardId">二级榜单 ID（传 <see langword="null"/> 或空字符串时默认为推荐榜 <c>"185"</c>）。</param>
    /// <param name="sessionId">上一页返回的会话标识；传入时触发“换一换”（推荐榜支持）。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>知识排行榜页面结果（返回 <see cref="Novel"/> 实体）。</returns>
    public Task<NovelLeaderboardPage> GetKnowledgeLeaderboardAsync(
        string? categoryId = null,
        string? boardId = null,
        string? sessionId = null,
        CancellationToken cancellationToken = default
    ) =>
        _leaderboard.GetKnowledgeLeaderboardAsync(
            categoryId,
            boardId,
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

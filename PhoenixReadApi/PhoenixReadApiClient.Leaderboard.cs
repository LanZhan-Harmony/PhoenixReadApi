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

    /// <summary>获取红果短剧排行榜分页数据。</summary>
    /// <param name="type">排行榜类型（推荐榜、热播榜、新剧榜、热搜榜），默认为 <see cref="ShortDramaLeaderboardType.Recommend"/>。</param>
    /// <param name="channel">频道受众（总榜、女频、男频），默认为 <see cref="AudienceChannel.All"/>。</param>
    /// <param name="genreTag">可选的题材标签 ID（例如 "cate_1051" 表示打脸虐渣，"cate_739" 表示逆袭）；非空时优先作为细分筛选条件。</param>
    /// <param name="offset">分页偏移量，初次调用传入 0。</param>
    /// <param name="sessionId">上一页返回的会话 ID；初次请求可为 null。推荐榜（Recommend）内部已自动维持该会话。</param>
    /// <param name="seenIds">已展示过的剧集 ID 集合，用于服务端跳过去重。推荐榜未显式传入时，客户端内部会自动累积历史已曝光 ID 进行排重。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>短剧排行榜分页数据。</returns>
    /// <remarks>
    /// 热播榜、新剧榜和热搜榜为指标排序榜单，支持常规 offset 偏移分页；
    /// 推荐榜（Recommend）为个性化算法流，跨页依赖会话与已看过滤（可通过 <paramref name="sessionId"/> 与 <paramref name="seenIds"/> 显式传递）。
    /// </remarks>
    public Task<ShortDramaLeaderboardPage> GetShortDramaLeaderboardAsync(
        ShortDramaLeaderboardType type = ShortDramaLeaderboardType.Recommend,
        AudienceChannel channel = AudienceChannel.All,
        string? genreTag = null,
        int offset = 0,
        string? sessionId = null,
        IEnumerable<string>? seenIds = null,
        CancellationToken cancellationToken = default
    ) =>
        _catalog.GetShortDramaLeaderboardAsync(
            type,
            channel,
            genreTag,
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

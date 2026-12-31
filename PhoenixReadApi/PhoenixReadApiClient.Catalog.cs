namespace PhoenixReadApi;

public sealed partial class PhoenixReadApiClient
{
    /// <summary>获取指定分类的一组剧集。</summary>
    /// <param name="category">
    /// 要获取的分类。使用 <see cref="CatalogCategory.All"/> 获取全部分类，或使用真人剧、漫剧、
    /// AI 剧对应的枚举值获取单一分类。
    /// </param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>按接口返回顺序排列的剧集列表；列表中的 ID 可传给 <see cref="GetDramaDetailsAsync"/>。</returns>
    /// <remarks>
    /// 分类接口可能需要多个分页请求，分页由客户端内部处理。结果是当前请求时刻可取得的列表，
    /// 不代表服务端全部剧集总数。
    /// </remarks>
    public Task<IReadOnlyList<Drama>> GetCatalogAsync(
        CatalogCategory category = CatalogCategory.All,
        CancellationToken cancellationToken = default
    ) => _catalog.GetAsync(category, cancellationToken);

    /// <summary>获取剧库的题材标签分类树（如热门、情节、主题、背景、角色等标签组）。</summary>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>题材标签分类分组列表。</returns>
    public Task<IReadOnlyList<TagCategoryGroup>> GetTagCategoriesAsync(
        CancellationToken cancellationToken = default
    ) => _catalog.GetTagCategoriesAsync(cancellationToken);

    /// <summary>按题材标签分页获取短剧列表。</summary>
    /// <param name="tagItemId">标签项标识（例如 "cate_261" 表示都市日常），可从 <see cref="GetTagCategoriesAsync"/> 获取，传空时获取全部。</param>
    /// <param name="sort">排序方式枚举，默认 <see cref="SortOrder.Hot"/>（最热）。</param>
    /// <param name="offset">分页偏移量，初次获取传 0。</param>
    /// <param name="count">每页条数，范围 1 到 30，默认 12。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>当前页短剧列表及分页游标状态。</returns>
    public Task<TagDramaPage> GetTagDramaPageAsync(
        string tagItemId = "",
        SortOrder sort = SortOrder.Hot,
        int offset = 0,
        int count = 12,
        CancellationToken cancellationToken = default
    ) => _catalog.GetTagDramaPageAsync(tagItemId, sort, offset, count, cancellationToken);

    /// <summary>获取新剧推荐的一页（对应应用新剧专区，包含“今日上新”与首发短剧，支持总榜、女频与男频筛选）。</summary>
    /// <param name="channel">受众频道（总榜、女频、男频），默认为 <see cref="AudienceChannel.All"/>。</param>
    /// <param name="offset">分页偏移量，首次请求传 0，后续传入上一页的 <see cref="NewDramaRecommendationPage.NextOffset"/>。</param>
    /// <param name="count">每页请求条数，默认为 18，范围为 1 到 50。</param>
    /// <param name="sessionId">上一页返回的会话 ID，有助于保持推荐流连续性；首次请求可传 null。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>新剧推荐分页结果。</returns>
    public Task<NewDramaRecommendationPage> GetNewDramaRecommendationsAsync(
        AudienceChannel channel = AudienceChannel.All,
        int offset = 0,
        int count = 18,
        string? sessionId = null,
        CancellationToken cancellationToken = default
    ) =>
        _catalog.GetNewDramaRecommendationsAsync(
            channel,
            offset,
            count,
            sessionId,
            cancellationToken
        );

    /// <summary>获取短剧多维筛选面板选项列表（题材、角色、状态、排序等）。</summary>
    /// <param name="type">短剧内容大类（真人剧、漫剧、AI 剧），默认为 <see cref="DramaType.LiveDrama"/>。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>筛选维度分组及其可选选项列表。</returns>
    public Task<IReadOnlyList<ShortDramaFilterGroup>> GetShortDramaFilterPanelAsync(
        DramaType type = DramaType.LiveDrama,
        CancellationToken cancellationToken = default
    ) => _shortDramaFilter.GetFilterPanelAsync(type, cancellationToken);

    /// <summary>按多维筛选条件矩阵分页筛选短剧。</summary>
    /// <param name="query">多维筛选查询参数。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>筛选结果短剧页。</returns>
    public Task<ShortDramaFilterPage> FilterShortDramasAsync(
        ShortDramaFilterQuery query,
        CancellationToken cancellationToken = default
    ) => _shortDramaFilter.FilterShortDramasAsync(query, cancellationToken);

    /// <summary>按指定日期查询短剧上新日历及预告排期剧集。</summary>
    /// <param name="targetDate">目标日期（如 2026-11-04），为 null 时查询今天。</param>
    /// <param name="offset">分页偏移量，初次请求传 0。</param>
    /// <param name="sessionId">上一页返回的会话 ID，初次传 null。</param>
    /// <param name="type">可选体裁筛选（仅支持 <see cref="DramaType.LiveDrama"/> 真人剧与 <see cref="DramaType.MotionComic"/> 漫剧；为 null 时返回全部）。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>当天上新及排期预告短剧结果页。</returns>
    public Task<DailyReleasePage> GetDailyReleasesAsync(
        DateOnly? targetDate = null,
        int offset = 0,
        string? sessionId = null,
        DramaType? type = null,
        CancellationToken cancellationToken = default
    ) =>
        _dailyRelease.GetDailyReleasesAsync(targetDate, offset, sessionId, type, cancellationToken);

    /// <summary>获取原著小说/书籍分类落地页信息。</summary>
    /// <param name="categoryId">分类 ID。</param>
    /// <param name="offset">分页偏移量，默认 0。</param>
    /// <param name="count">返回条数，默认 20。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>原著小说落地页及书籍列表。</returns>
    public Task<NovelCategoryPage> GetNovelCategoryFrontAsync(
        string categoryId,
        int offset = 0,
        int count = 20,
        CancellationToken cancellationToken = default
    ) => _novelCategory.GetCategoryFrontAsync(categoryId, offset, count, cancellationToken);

    /// <summary>使用题材和分页参数获取一页推荐结果。</summary>
    /// <param name="type">短剧内容大类，例如 <see cref="DramaType.LiveDrama"/>。</param>
    /// <param name="offset">分页偏移量；首次请求使用 0，后续使用上一页的 NextOffset。</param>
    /// <param name="sessionId">上一页返回的会话 ID；首次请求可为 null。</param>
    /// <param name="seenIds">已经展示过的剧集 ID；可为 null，客户端会去重。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>包含当前页剧集和下一页状态的 <see cref="RecommendationPage"/>。</returns>
    public Task<RecommendationPage> GetRecommendationsAsync(
        DramaType type,
        int offset = 0,
        string? sessionId = null,
        IEnumerable<string>? seenIds = null,
        CancellationToken cancellationToken = default
    ) => _catalog.GetRecommendationsAsync(type, offset, sessionId, seenIds, cancellationToken);
}

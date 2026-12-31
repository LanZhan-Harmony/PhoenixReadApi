namespace PhoenixReadApi;

public sealed partial class PhoenixReadApiClient
{
    /// <summary>获取“找剧”（综合）发现频道的流式内容列表。</summary>
    /// <param name="type">可选短剧子筛选类型（传 <see langword="null"/> 表示全部，或指定真人剧、漫剧、AI 剧）。</param>
    /// <param name="cursor">分页游标（初次传 <see langword="null"/>，后续传上一页的 <see cref="DiscoverPage{T}.Cursor"/>）。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>包含短剧、短视频或视频合集的发现页结果。</returns>
    public Task<DiscoverPage<ComprehensiveDiscoverItem>> GetComprehensiveDiscoverPageAsync(
        DramaType? type = null,
        string? cursor = null,
        CancellationToken cancellationToken = default
    ) => _discover.GetComprehensivePageAsync(type, cursor, cancellationToken);

    /// <summary>获取“真人剧”发现频道的动态筛选分组（全部主题、全部设定、全部背景）。</summary>
    /// <remarks>
    /// 服务端 UI 规则为大类内互斥、大类间可组合；协议层允许最多同时传入 10 项（不做客户端硬拦截）。
    /// 可将各选项的 <see cref="ShortDramaFilterItem.Value"/> 传入 <see cref="GetLiveDramaDiscoverPageAsync"/> 的 <c>filterItemIds</c> 参数。
    /// 注意：部分同名标签（如“脑洞”、“奇幻”、“玄幻”）在真人剧与漫剧频道下的 ID 不同，请勿混用。
    /// </remarks>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>真人剧发现频道筛选分组列表。</returns>
    public Task<IReadOnlyList<ShortDramaFilterGroup>> GetLiveDramaDiscoverFiltersAsync(
        CancellationToken cancellationToken = default
    ) => _discover.GetLiveDramaFiltersAsync(cancellationToken);

    /// <summary>获取“真人剧”发现频道的流式内容列表。</summary>
    /// <param name="filterItemIds">可选的筛选选项 ID 列表（来自 <see cref="GetLiveDramaDiscoverFiltersAsync"/>，如 <c>"cate_165"</c>）；为空或 <see langword="null"/> 表示不筛选。</param>
    /// <param name="cursor">分页游标（续传时沿用游标内的筛选条件）。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>真人短剧发现页结果。</returns>
    public Task<DiscoverPage<Drama>> GetLiveDramaDiscoverPageAsync(
        IEnumerable<string>? filterItemIds = null,
        string? cursor = null,
        CancellationToken cancellationToken = default
    ) => _discover.GetLiveDramaPageAsync(filterItemIds, cursor, cancellationToken);

    /// <summary>获取“漫剧”发现频道的动态筛选分组（全部主题、全部设定、全部背景）。</summary>
    /// <remarks>
    /// 服务端 UI 规则为大类内互斥、大类间可组合；协议层允许最多同时传入 10 项（不做客户端硬拦截）。
    /// 可将各选项的 <see cref="ShortDramaFilterItem.Value"/> 传入 <see cref="GetMotionComicDiscoverPageAsync"/> 的 <c>filterItemIds</c> 参数。
    /// 注意：部分同名标签（如“脑洞”、“奇幻”、“玄幻”）在漫剧与真人剧频道下的 ID 不同，请勿混用。
    /// </remarks>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>漫剧发现频道筛选分组列表。</returns>
    public Task<IReadOnlyList<ShortDramaFilterGroup>> GetMotionComicDiscoverFiltersAsync(
        CancellationToken cancellationToken = default
    ) => _discover.GetMotionComicFiltersAsync(cancellationToken);

    /// <summary>获取“漫剧”发现频道的流式内容列表。</summary>
    /// <param name="filterItemIds">可选的筛选选项 ID 列表（来自 <see cref="GetMotionComicDiscoverFiltersAsync"/>，如 <c>"cate_598"</c>、<c>"cate_452"</c>）；为空或 <see langword="null"/> 表示不筛选。</param>
    /// <param name="cursor">分页游标（续传时沿用游标内的筛选条件）。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>漫剧发现页结果。</returns>
    public Task<DiscoverPage<Drama>> GetMotionComicDiscoverPageAsync(
        IEnumerable<string>? filterItemIds = null,
        string? cursor = null,
        CancellationToken cancellationToken = default
    ) => _discover.GetMotionComicPageAsync(filterItemIds, cursor, cancellationToken);

    /// <summary>获取“社区”发现频道的流式内容列表（图文帖子与短视频）。</summary>
    /// <param name="cursor">分页游标。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>社区发现页结果。</returns>
    public Task<DiscoverPage<CommunityDiscoverItem>> GetCommunityDiscoverPageAsync(
        string? cursor = null,
        CancellationToken cancellationToken = default
    ) => _discover.GetCommunityPageAsync(cursor, cancellationToken);

    /// <summary>获取“听书”发现频道的流式内容列表。</summary>
    /// <param name="cursor">分页游标。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>有声听书发现页结果。</returns>
    public Task<DiscoverPage<Audiobook>> GetAudiobookDiscoverPageAsync(
        string? cursor = null,
        CancellationToken cancellationToken = default
    ) => _discover.GetAudiobookPageAsync(cursor, cancellationToken);

    /// <summary>获取“小说”发现频道的“猜你喜欢”流式内容列表。</summary>
    /// <param name="cursor">分页游标。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>小说发现页结果。</returns>
    public Task<DiscoverPage<Novel>> GetNovelDiscoverPageAsync(
        string? cursor = null,
        CancellationToken cancellationToken = default
    ) => _discover.GetNovelPageAsync(cursor, cancellationToken);

    /// <summary>获取“漫画”发现频道“热门推荐”动态分类列表。</summary>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>漫画热门推荐分类列表。</returns>
    public Task<IReadOnlyList<ComicHotCategory>> GetComicDiscoverCategoriesAsync(
        CancellationToken cancellationToken = default
    ) => _discover.GetComicCategoriesAsync(cancellationToken);

    /// <summary>获取“漫画”发现频道“热门推荐”指定分类的内容列表。</summary>
    /// <param name="categoryId">分类 ID（来自 <see cref="GetComicDiscoverCategoriesAsync"/>）；传 <see langword="null"/> 或空字符串默认为服务端首个分类（通常为“都市”）。</param>
    /// <param name="cursor">分页游标。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>漫画发现页结果。</returns>
    public Task<DiscoverPage<Comic>> GetComicDiscoverPageAsync(
        string? categoryId = null,
        string? cursor = null,
        CancellationToken cancellationToken = default
    ) => _discover.GetComicPageAsync(categoryId, cursor, cancellationToken);

    /// <summary>获取“电影”发现频道的流式内容列表。</summary>
    /// <param name="cursor">分页游标。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>电影发现页结果（以单集 <see cref="Drama"/> 表示）。</returns>
    public Task<DiscoverPage<Drama>> GetMovieDiscoverPageAsync(
        string? cursor = null,
        CancellationToken cancellationToken = default
    ) => _discover.GetMoviePageAsync(cursor, cancellationToken);

    /// <summary>获取“大视听”发现频道的流式内容列表。</summary>
    /// <param name="cursor">分页游标。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>大视听发现页结果。</returns>
    public Task<DiscoverPage<Drama>> GetAudioVisualDiscoverPageAsync(
        string? cursor = null,
        CancellationToken cancellationToken = default
    ) => _discover.GetAudioVisualPageAsync(cursor, cancellationToken);

    /// <summary>获取“经典”发现频道的“猜你喜欢”流式内容列表。</summary>
    /// <param name="cursor">分页游标。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>经典书籍发现页结果（映射为 <see cref="Novel"/>）。</returns>
    public Task<DiscoverPage<Novel>> GetClassicDiscoverPageAsync(
        string? cursor = null,
        CancellationToken cancellationToken = default
    ) => _discover.GetClassicPageAsync(cursor, cancellationToken);

    /// <summary>获取“知识”发现频道的“猜你喜欢”流式内容列表。</summary>
    /// <param name="cursor">分页游标。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>知识书籍发现页结果（映射为 <see cref="Novel"/>）。</returns>
    public Task<DiscoverPage<Novel>> GetKnowledgeDiscoverPageAsync(
        string? cursor = null,
        CancellationToken cancellationToken = default
    ) => _discover.GetKnowledgePageAsync(cursor, cancellationToken);
}

namespace PhoenixReadApi;

public sealed partial class PhoenixReadApiClient
{
    /// <summary>获取当前客户端账号的短剧观看历史。</summary>
    /// <param name="offset">偏移量；首次请求使用 0，后续使用上一页的 NextOffset。</param>
    /// <param name="querySoftDeleted">是否包含已软删除的历史记录。</param>
    /// <param name="minReadAtUnixMilliseconds">只读取该时间之后的记录，0 表示不限制。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>短剧观看历史和分页状态。</returns>
    public Task<HistoryPage<Drama>> GetDramaHistoryAsync(
        int offset = 0,
        bool querySoftDeleted = false,
        long minReadAtUnixMilliseconds = 0,
        CancellationToken cancellationToken = default
    ) =>
        _history.GetDramaHistoryAsync(
            offset,
            querySoftDeleted,
            minReadAtUnixMilliseconds,
            cancellationToken
        );

    /// <summary>获取当前客户端账号的合集观看历史。</summary>
    /// <param name="offset">偏移量；首次请求使用 0，后续使用上一页的 NextOffset。</param>
    /// <param name="querySoftDeleted">是否包含已软删除的历史记录。</param>
    /// <param name="minReadAtUnixMilliseconds">只读取该时间之后的记录，0 表示不限制。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>合集观看历史和分页状态。</returns>
    public Task<HistoryPage<VideoAlbum>> GetVideoAlbumHistoryAsync(
        int offset = 0,
        bool querySoftDeleted = false,
        long minReadAtUnixMilliseconds = 0,
        CancellationToken cancellationToken = default
    ) =>
        _history.GetVideoAlbumHistoryAsync(
            offset,
            querySoftDeleted,
            minReadAtUnixMilliseconds,
            cancellationToken
        );

    /// <summary>获取当前客户端账号的独立短视频观看历史。</summary>
    /// <param name="offset">偏移量；首次请求使用 0，后续使用上一页的 NextOffset。</param>
    /// <param name="querySoftDeleted">是否包含已软删除的历史记录。</param>
    /// <param name="minReadAtUnixMilliseconds">只读取该时间之后的记录，0 表示不限制。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>独立短视频观看历史和分页状态。</returns>
    public Task<HistoryPage<ShortVideo>> GetShortVideoHistoryAsync(
        int offset = 0,
        bool querySoftDeleted = false,
        long minReadAtUnixMilliseconds = 0,
        CancellationToken cancellationToken = default
    ) =>
        _history.GetShortVideoHistoryAsync(
            offset,
            querySoftDeleted,
            minReadAtUnixMilliseconds,
            cancellationToken
        );

    /// <summary>获取当前客户端账号的图文帖子浏览历史。</summary>
    /// <param name="offset">偏移量；首次请求使用 0，后续使用上一页的 NextOffset。</param>
    /// <param name="querySoftDeleted">是否包含已软删除的历史记录。</param>
    /// <param name="minReadAtUnixMilliseconds">只读取该时间之后的记录，0 表示不限制。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>图文帖子浏览历史和分页状态。</returns>
    public Task<HistoryPage<Post>> GetPostHistoryAsync(
        int offset = 0,
        bool querySoftDeleted = false,
        long minReadAtUnixMilliseconds = 0,
        CancellationToken cancellationToken = default
    ) =>
        _history.GetPostHistoryAsync(
            offset,
            querySoftDeleted,
            minReadAtUnixMilliseconds,
            cancellationToken
        );

    /// <summary>获取当前客户端账号的小说与漫画阅读历史（返回 <see cref="BookHistoryItem"/> 联合类型）。</summary>
    /// <param name="offset">偏移量；首次请求使用 0，后续使用上一页的 NextOffset。</param>
    /// <param name="querySoftDeleted">是否包含已软删除的历史记录。</param>
    /// <param name="minReadAtUnixMilliseconds">只读取该时间之后的记录，0 表示不限制。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>小说或漫画阅读历史和分页状态。</returns>
    public Task<HistoryPage<BookHistoryItem>> GetBookHistoryAsync(
        int offset = 0,
        bool querySoftDeleted = false,
        long minReadAtUnixMilliseconds = 0,
        CancellationToken cancellationToken = default
    ) =>
        _history.GetBookHistoryAsync(
            offset,
            querySoftDeleted,
            minReadAtUnixMilliseconds,
            cancellationToken
        );

    /// <summary>获取当前客户端账号的有声听书历史。</summary>
    /// <param name="offset">偏移量；首次请求使用 0，后续使用上一页的 NextOffset。</param>
    /// <param name="querySoftDeleted">是否包含已软删除的历史记录。</param>
    /// <param name="minReadAtUnixMilliseconds">只读取该时间之后的记录，0 表示不限制。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>有声听书历史和分页状态。</returns>
    public Task<HistoryPage<Audiobook>> GetAudiobookHistoryAsync(
        int offset = 0,
        bool querySoftDeleted = false,
        long minReadAtUnixMilliseconds = 0,
        CancellationToken cancellationToken = default
    ) =>
        _history.GetAudiobookHistoryAsync(
            offset,
            querySoftDeleted,
            minReadAtUnixMilliseconds,
            cancellationToken
        );

    /// <summary>上报单条粗粒度阅读/观看历史记录（支持全部 6 种内容类型）。</summary>
    /// <param name="update">历史记录更新描述符（可通过 <see cref="HistoryUpdate"/> 的静态工厂方法构造）。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>服务端操作结果。</returns>
    public Task<PhoenixOperationResult> ReportHistoryAsync(
        HistoryUpdate update,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(update);
        return _history.ReportHistoryAsync([update], cancellationToken);
    }

    /// <summary>批量上报一条或多条粗粒度阅读/观看历史记录（支持在同一次请求中混合多种类型）。</summary>
    /// <param name="updates">待上报的历史记录更新集合。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>服务端操作结果。</returns>
    public Task<PhoenixOperationResult> ReportHistoryAsync(
        IEnumerable<HistoryUpdate> updates,
        CancellationToken cancellationToken = default
    ) => _history.ReportHistoryAsync(updates, cancellationToken);

    /// <summary>上报单条细粒度阅读/播放进度（支持小说、漫画、有声书、短剧、合集与短视频）。</summary>
    /// <param name="update">精细进度更新描述符（可通过 <see cref="ProgressUpdate"/> 的静态工厂方法构造）。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>服务端操作结果。</returns>
    public Task<PhoenixOperationResult> ReportProgressAsync(
        ProgressUpdate update,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(update);
        return _history.ReportProgressAsync([update], cancellationToken);
    }

    /// <summary>批量上报一条或多条细粒度阅读/播放进度。</summary>
    /// <param name="updates">待上报的精细进度更新集合。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>服务端操作结果。</returns>
    public Task<PhoenixOperationResult> ReportProgressAsync(
        IEnumerable<ProgressUpdate> updates,
        CancellationToken cancellationToken = default
    ) => _history.ReportProgressAsync(updates, cancellationToken);

    /// <summary>查询单个作品的细粒度阅读或播放进度。</summary>
    /// <param name="query">查询目标描述符（可通过 <see cref="ProgressQuery"/> 的静态工厂方法构造）。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>匹配到的精细进度记录；若服务端无记录则返回 null。</returns>
    public Task<ProgressRecord?> GetProgressAsync(
        ProgressQuery query,
        CancellationToken cancellationToken = default
    ) => _history.GetProgressAsync(query, cancellationToken);

    /// <summary>批量查询多个作品的细粒度阅读或播放进度（支持混合多种内容类型）。</summary>
    /// <param name="queries">待查询的目标描述符集合。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>服务端返回的精细进度记录列表。</returns>
    public Task<IReadOnlyList<ProgressRecord>> GetProgressAsync(
        IEnumerable<ProgressQuery> queries,
        CancellationToken cancellationToken = default
    ) => _history.GetProgressAsync(queries, cancellationToken);

    /// <summary>批量删除一条或多条阅读/观看历史（支持在同一次请求中混合多种类型）。</summary>
    /// <param name="entries">待删除的历史条目集合（可通过 <see cref="HistoryDeleteEntry"/> 的静态工厂方法构造）。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>服务端操作结果。</returns>
    public Task<PhoenixOperationResult> DeleteHistoryAsync(
        IEnumerable<HistoryDeleteEntry> entries,
        CancellationToken cancellationToken = default
    ) => _history.DeleteHistoryAsync(entries, cancellationToken);

    /// <summary>直接根据强类型历史记录项删除对应历史记录。</summary>
    /// <typeparam name="T">历史记录内容类型。</typeparam>
    /// <param name="item">由任意 <c>Get*HistoryAsync</c> 接口返回的记录项。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>服务端操作结果。</returns>
    public Task<PhoenixOperationResult> DeleteHistoryAsync<T>(
        HistoryItem<T> item,
        CancellationToken cancellationToken = default
    ) => _history.DeleteHistoryAsync([HistoryDeleteEntry.FromItem(item)], cancellationToken);
}

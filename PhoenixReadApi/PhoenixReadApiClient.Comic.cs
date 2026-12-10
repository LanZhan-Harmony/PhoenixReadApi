namespace PhoenixReadApi;

public sealed partial class PhoenixReadApiClient
{
    /// <summary>获取指定漫画作品的完整详情（含作者信息、评分、连载状态）及全量话次目录。</summary>
    /// <param name="comicId">漫画 ID。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>包含漫画元数据与话次目录的详情对象。</returns>
    public Task<ComicDetails> GetComicDetailsAsync(
        string comicId,
        CancellationToken cancellationToken = default
    ) => _book.GetComicDetailsAsync(comicId, cancellationToken);

    /// <summary>批量获取多部漫画的基础元数据信息（单次最多 50 部，适用于补全收藏/历史列表）。</summary>
    /// <param name="comicIds">漫画 ID 列表。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>漫画元数据列表。</returns>
    public Task<IReadOnlyList<Comic>> GetBatchComicDetailsAsync(
        IEnumerable<string> comicIds,
        CancellationToken cancellationToken = default
    ) => _book.GetBatchComicsAsync(comicIds, cancellationToken);
}

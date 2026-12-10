namespace PhoenixReadApi;

public sealed partial class PhoenixReadApiClient
{
    /// <summary>获取指定原著小说的完整详情（含作者信息、评分、字数）及全量章节目录。</summary>
    /// <param name="novelId">小说书籍 ID。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>包含小说元数据与章节目录的详情对象。</returns>
    public Task<NovelDetails> GetNovelDetailsAsync(
        string novelId,
        CancellationToken cancellationToken = default
    ) => _book.GetNovelDetailsAsync(novelId, cancellationToken);

    /// <summary>批量获取多部小说的基础元数据信息（单次最多 50 部，适用于补全收藏/历史列表）。</summary>
    /// <param name="novelIds">小说书籍 ID 列表。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>小说元数据列表。</returns>
    public Task<IReadOnlyList<Novel>> GetBatchNovelDetailsAsync(
        IEnumerable<string> novelIds,
        CancellationToken cancellationToken = default
    ) => _book.GetBatchNovelsAsync(novelIds, cancellationToken);
}

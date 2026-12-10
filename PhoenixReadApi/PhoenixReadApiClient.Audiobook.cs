namespace PhoenixReadApi;

public sealed partial class PhoenixReadApiClient
{
    /// <summary>获取指定有声听书的完整详情（含作者/主播信息、关联原著 ID、时长）及音频章节目录。</summary>
    /// <param name="audiobookId">有声书 ID。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>包含有声书元数据与音频章节目录的详情对象。</returns>
    public Task<AudiobookDetails> GetAudiobookDetailsAsync(
        string audiobookId,
        CancellationToken cancellationToken = default
    ) => _book.GetAudiobookDetailsAsync(audiobookId, cancellationToken);

    /// <summary>批量获取多部有声听书的基础元数据信息（单次最多 50 部，适用于补全收藏/历史列表）。</summary>
    /// <param name="audiobookIds">有声书 ID 列表。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>有声书元数据列表。</returns>
    public Task<IReadOnlyList<Audiobook>> GetBatchAudiobookDetailsAsync(
        IEnumerable<string> audiobookIds,
        CancellationToken cancellationToken = default
    ) => _book.GetBatchAudiobooksAsync(audiobookIds, cancellationToken);
}

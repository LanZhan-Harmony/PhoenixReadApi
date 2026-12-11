namespace PhoenixReadApi;

public sealed partial class PhoenixReadApiClient
{
    /// <summary>根据合集 ID 获取视频合集详情及收录的短视频列表。</summary>
    /// <param name="albumId">视频合集 ID。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>包含合集元数据与短视频列表的 <see cref="VideoAlbumDetails"/> 对象。</returns>
    public Task<VideoAlbumDetails> GetVideoAlbumDetailsAsync(
        string albumId,
        CancellationToken cancellationToken = default
    ) => _videoAlbum.GetDetailsAsync(albumId, cancellationToken);

    /// <summary>批量获取多个视频合集的基础元数据信息（不含子视频列表与作者信息）。</summary>
    /// <param name="albumIds">要获取的合集 ID 列表。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>按请求顺序返回的成功匹配的视频合集列表；如需子视频列表与作者信息请调用 <see cref="GetVideoAlbumDetailsAsync"/>。</returns>
    public Task<IReadOnlyList<VideoAlbum>> GetBatchVideoAlbumDetailsAsync(
        IEnumerable<string> albumIds,
        CancellationToken cancellationToken = default
    ) => _videoAlbum.GetBatchDetailsAsync(albumIds, cancellationToken);
}

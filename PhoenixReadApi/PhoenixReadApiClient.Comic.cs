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

    /// <summary>获取并解密指定漫画单个话次的图片列表与加密元数据。</summary>
    /// <param name="comicId">所属漫画 ID。</param>
    /// <param name="chapterId">话次 ID（<c>item_id</c>）。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>解密后的话次内容对象。</returns>
    public Task<ComicChapterContent> GetComicChapterContentAsync(
        string comicId,
        string chapterId,
        CancellationToken cancellationToken = default
    ) => _bookChapterContent.GetComicChapterContentAsync(comicId, chapterId, cancellationToken);

    /// <summary>根据话次目录实体获取并解密单个话次的图片列表与加密元数据。</summary>
    /// <param name="comicId">所属漫画 ID。</param>
    /// <param name="chapter">话次目录实体。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>解密后的话次内容对象。</returns>
    public Task<ComicChapterContent> GetComicChapterContentAsync(
        string comicId,
        ComicChapter chapter,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(chapter);
        return _bookChapterContent.GetComicChapterContentAsync(
            comicId,
            chapter.Id,
            cancellationToken
        );
    }

    /// <summary>批量获取并解密指定漫画多个话次的图片列表（内部自动分批，跳过缺失或业务失败项并保持输入顺序）。</summary>
    /// <remarks>服务端对紧贴连发的批量正文请求可能静默截断返回条数，建议调用方适当节流或合并批次（单批最多 20 话）。</remarks>
    /// <param name="comicId">所属漫画 ID。</param>
    /// <param name="chapterIds">话次 ID 列表。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>成功获取并解密的话次内容列表。</returns>
    public Task<IReadOnlyList<ComicChapterContent>> GetBatchComicChapterContentsAsync(
        string comicId,
        IEnumerable<string> chapterIds,
        CancellationToken cancellationToken = default
    ) =>
        _bookChapterContent.GetBatchComicChapterContentsAsync(
            comicId,
            chapterIds,
            cancellationToken
        );

    /// <summary>根据话次目录实体集合批量获取并解密图片列表（跳过缺失或业务失败项并保持输入顺序）。</summary>
    /// <param name="comicId">所属漫画 ID。</param>
    /// <param name="chapters">话次目录实体集合。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>成功获取并解密的话次内容列表。</returns>
    public Task<IReadOnlyList<ComicChapterContent>> GetBatchComicChapterContentsAsync(
        string comicId,
        IEnumerable<ComicChapter> chapters,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(chapters);
        return _bookChapterContent.GetBatchComicChapterContentsAsync(
            comicId,
            chapters.Select(static chapter => chapter.Id),
            cancellationToken
        );
    }

    /// <summary>下载漫画图片并在 <see cref="ComicChapterContent.IsEncrypted"/> 为 <see langword="true"/> 时自动使用 <c>AES-256-GCM</c> 解密。</summary>
    /// <remarks>请求不会向图片 CDN 发送 App Cookie 或登录认证头。</remarks>
    /// <param name="chapter">图片所属的话次内容对象（提供加密标识与密钥）。</param>
    /// <param name="image">要下载的图片条目。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>解密后的原始图片字节（如 JPEG）。</returns>
    public Task<byte[]> DownloadComicImageAsync(
        ComicChapterContent chapter,
        ComicImage image,
        CancellationToken cancellationToken = default
    ) => _bookChapterContent.DownloadComicImageAsync(chapter, image, cancellationToken);

    /// <summary>批量获取漫画各话次的缩略图 URL（内部按每批 100 话分批请求）。</summary>
    /// <param name="chapterIds">话次 ID 列表。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>以话次 ID 为键、缩略图 URL 为值的只读字典。</returns>
    public Task<IReadOnlyDictionary<string, string>> GetComicChapterThumbnailsAsync(
        IEnumerable<string> chapterIds,
        CancellationToken cancellationToken = default
    ) => _book.GetComicChapterThumbnailsAsync(chapterIds, cancellationToken);

    /// <summary>根据话次目录实体集合批量获取漫画各话次的缩略图 URL（内部按每批 100 话分批请求）。</summary>
    /// <param name="chapters">话次目录实体集合。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>以话次 ID 为键、缩略图 URL 为值的只读字典。</returns>
    public Task<IReadOnlyDictionary<string, string>> GetComicChapterThumbnailsAsync(
        IEnumerable<ComicChapter> chapters,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(chapters);
        return _book.GetComicChapterThumbnailsAsync(
            chapters.Select(static chapter => chapter.Id),
            cancellationToken
        );
    }
}

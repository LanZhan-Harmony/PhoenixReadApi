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

    /// <summary>获取指定小说同作者的其他小说作品列表（支持分页）。</summary>
    /// <param name="novelId">小说书籍 ID。</param>
    /// <param name="offset">分页偏移量，从 0 开始。</param>
    /// <param name="count">每页返回数量（1～50）。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>同作者小说分页结果。</returns>
    public Task<NovelPage> GetNovelSameAuthorNovelsAsync(
        string novelId,
        int offset = 0,
        int count = 31,
        CancellationToken cancellationToken = default
    ) => _book.GetNovelSameAuthorNovelsAsync(novelId, offset, count, cancellationToken);

    /// <summary>获取指定小说同版权方 / 数字出品方（对应 <see cref="Novel.CopyrightOwner"/>）的其他小说作品列表（支持分页）。</summary>
    /// <param name="novelId">小说书籍 ID。</param>
    /// <param name="offset">分页偏移量，从 0 开始。</param>
    /// <param name="count">每页返回数量（1～50）。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>同版权方小说分页结果。</returns>
    public Task<NovelPage> GetNovelSameCopyrightOwnerNovelsAsync(
        string novelId,
        int offset = 0,
        int count = 31,
        CancellationToken cancellationToken = default
    ) => _book.GetNovelSameCopyrightOwnerNovelsAsync(novelId, offset, count, cancellationToken);

    /// <summary>获取指定小说详情页的“读这本书的人还在读”推荐小说列表。</summary>
    /// <param name="novelId">小说书籍 ID。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>推荐小说列表。</returns>
    public Task<IReadOnlyList<Novel>> GetNovelRelatedNovelsAsync(
        string novelId,
        CancellationToken cancellationToken = default
    ) => _book.GetNovelRelatedNovelsAsync(novelId, cancellationToken);

    /// <summary>获取指定小说的改编作品列表（短剧或有声听书）。</summary>
    /// <param name="novelId">小说书籍 ID。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>改编作品联合类型列表。</returns>
    public Task<IReadOnlyList<NovelAdaptationItem>> GetNovelAdaptationsAsync(
        string novelId,
        CancellationToken cancellationToken = default
    ) => _book.GetNovelAdaptationsAsync(novelId, cancellationToken);

    /// <summary>获取并解密指定小说单个章节的正文内容。</summary>
    /// <param name="novelId">所属小说 ID。</param>
    /// <param name="chapterId">章节 ID（<c>item_id</c>）。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>解密后的章节正文对象。</returns>
    public Task<NovelChapterContent> GetNovelChapterContentAsync(
        string novelId,
        string chapterId,
        CancellationToken cancellationToken = default
    ) => _bookChapterContent.GetNovelChapterContentAsync(novelId, chapterId, cancellationToken);

    /// <summary>根据章节目录实体获取并解密单个章节的正文内容。</summary>
    /// <param name="novelId">所属小说 ID。</param>
    /// <param name="chapter">章节目录实体。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>解密后的章节正文对象。</returns>
    public Task<NovelChapterContent> GetNovelChapterContentAsync(
        string novelId,
        NovelChapter chapter,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(chapter);
        return _bookChapterContent.GetNovelChapterContentAsync(
            novelId,
            chapter.Id,
            cancellationToken
        );
    }

    /// <summary>批量获取并解密指定小说多个章节的正文内容（内部自动分批，跳过缺失或业务失败项并保持输入顺序）。</summary>
    /// <remarks>服务端对紧贴连发的批量正文请求可能静默截断返回条数，建议调用方适当节流或合并批次（单批最多 20 章）。</remarks>
    /// <param name="novelId">所属小说 ID。</param>
    /// <param name="chapterIds">章节 ID 列表。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>成功获取并解密的章节正文列表。</returns>
    public Task<IReadOnlyList<NovelChapterContent>> GetBatchNovelChapterContentsAsync(
        string novelId,
        IEnumerable<string> chapterIds,
        CancellationToken cancellationToken = default
    ) =>
        _bookChapterContent.GetBatchNovelChapterContentsAsync(
            novelId,
            chapterIds,
            cancellationToken
        );

    /// <summary>根据章节目录实体集合批量获取并解密正文内容（跳过缺失或业务失败项并保持输入顺序）。</summary>
    /// <param name="novelId">所属小说 ID。</param>
    /// <param name="chapters">章节目录实体集合。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>成功获取并解密的章节正文列表。</returns>
    public Task<IReadOnlyList<NovelChapterContent>> GetBatchNovelChapterContentsAsync(
        string novelId,
        IEnumerable<NovelChapter> chapters,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(chapters);
        return _bookChapterContent.GetBatchNovelChapterContentsAsync(
            novelId,
            chapters.Select(static chapter => chapter.Id),
            cancellationToken
        );
    }
}

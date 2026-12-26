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

    /// <summary>获取指定有声听书详情页的主播其他书籍与“大家在听”推荐列表。</summary>
    /// <remarks>如需获取关联的原著小说详情，请使用 <see cref="Audiobook.RelatedNovelId"/> 调用 <see cref="GetNovelDetailsAsync"/> 或 <see cref="GetBatchNovelDetailsAsync"/>。</remarks>
    /// <param name="audiobookId">有声书 ID。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>包含主播其他书籍与推荐有声书的结果对象。</returns>
    public Task<AudiobookRecommendations> GetAudiobookRecommendationsAsync(
        string audiobookId,
        CancellationToken cancellationToken = default
    ) => _book.GetAudiobookRecommendationsAsync(audiobookId, cancellationToken);

    /// <summary>解析单章有声听书播放地址与 CENC AES-128 内容解密密钥。</summary>
    /// <remarks>真人讲书传有声书 ID 与 <c>toneId = 0</c>；AI 智能朗读传原著小说 ID（可从 <see cref="Audiobook.RelatedNovelId"/> 获取）及对应正整数音色 ID。</remarks>
    /// <param name="audiobookId">作品 ID（真人讲书为有声书 ID，AI 朗读为原著小说 ID）。</param>
    /// <param name="chapterId">章节 ID（<c>item_id</c>）。</param>
    /// <param name="toneId">音色 ID，真人讲书传 <c>0</c>。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>音频播放地址、规格及 CENC 解密信息。</returns>
    public Task<AudiobookMedia> ResolveAudiobookMediaAsync(
        string audiobookId,
        string chapterId,
        int toneId = 0,
        CancellationToken cancellationToken = default
    ) => _audiobook.ResolveMediaAsync(audiobookId, chapterId, toneId, cancellationToken);

    /// <summary>根据有声章节目录实体解析播放地址与 CENC AES-128 内容解密密钥。</summary>
    /// <param name="audiobookId">作品 ID。</param>
    /// <param name="chapter">有声章节目录实体。</param>
    /// <param name="toneId">音色 ID，真人讲书传 <c>0</c>。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>音频播放地址、规格及 CENC 解密信息。</returns>
    public Task<AudiobookMedia> ResolveAudiobookMediaAsync(
        string audiobookId,
        AudiobookChapter chapter,
        int toneId = 0,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(chapter);
        return _audiobook.ResolveMediaAsync(audiobookId, chapter.Id, toneId, cancellationToken);
    }

    /// <summary>批量解析多章有声听书播放地址与 CENC 解密密钥（单批最多 20 章，跳过缺失项并保持输入顺序）。</summary>
    /// <param name="audiobookId">作品 ID。</param>
    /// <param name="chapterIds">章节 ID 列表。</param>
    /// <param name="toneId">音色 ID，真人讲书传 <c>0</c>。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>成功解析的音频播放信息列表。</returns>
    public Task<IReadOnlyList<AudiobookMedia>> ResolveBatchAudiobookMediaAsync(
        string audiobookId,
        IEnumerable<string> chapterIds,
        int toneId = 0,
        CancellationToken cancellationToken = default
    ) => _audiobook.ResolveBatchMediaAsync(audiobookId, chapterIds, toneId, cancellationToken);

    /// <summary>获取单章 AI 朗读的原文高亮时间轴（真人讲书无时间轴时返回空列表）。</summary>
    /// <param name="audiobookId">作品 ID。</param>
    /// <param name="chapterId">章节 ID（<c>item_id</c>）。</param>
    /// <param name="toneId">音色 ID，真人讲书传 <c>0</c>。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>时间轴条目列表；无时间轴数据时为空列表。</returns>
    public Task<IReadOnlyList<AudiobookTimepoint>> GetAudiobookTimepointsAsync(
        string audiobookId,
        string chapterId,
        int toneId = 0,
        CancellationToken cancellationToken = default
    ) => _audiobook.GetTimepointsAsync(audiobookId, chapterId, toneId, cancellationToken);

    /// <summary>根据有声章节目录实体获取原文高亮时间轴（真人讲书无时间轴时返回空列表）。</summary>
    /// <param name="audiobookId">作品 ID。</param>
    /// <param name="chapter">有声章节目录实体。</param>
    /// <param name="toneId">音色 ID，真人讲书传 <c>0</c>。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>时间轴条目列表；无时间轴数据时为空列表。</returns>
    public Task<IReadOnlyList<AudiobookTimepoint>> GetAudiobookTimepointsAsync(
        string audiobookId,
        AudiobookChapter chapter,
        int toneId = 0,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(chapter);
        return _audiobook.GetTimepointsAsync(audiobookId, chapter.Id, toneId, cancellationToken);
    }

    /// <summary>批量获取章节级在线与离线 TTS 音色详情（含音色名称、性别倾向、时长与图标）。</summary>
    /// <param name="chapterIds">章节 ID 列表。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>章节级音色集合列表。</returns>
    public Task<IReadOnlyList<AudiobookChapterTones>> GetBatchAudiobookTonesAsync(
        IEnumerable<string> chapterIds,
        CancellationToken cancellationToken = default
    ) => _audiobook.GetBatchTonesAsync(chapterIds, cancellationToken);
}

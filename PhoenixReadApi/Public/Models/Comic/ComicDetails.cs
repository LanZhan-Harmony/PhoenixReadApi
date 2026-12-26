namespace PhoenixReadApi;

/// <summary>漫画详情及其章节目录。</summary>
public sealed class ComicDetails
{
    /// <summary>漫画基础元数据与作者信息。</summary>
    public Comic Comic { get; init; } = new();

    /// <summary>按顺序排列的话次目录列表。</summary>
    public IReadOnlyList<ComicChapter> Chapters { get; init; } = [];

    /// <summary>相关推荐漫画列表。</summary>
    public IReadOnlyList<Comic> RecommendedComics { get; init; } = [];

    /// <summary>同类原著小说列表。</summary>
    public IReadOnlyList<Novel> RelatedNovels { get; init; } = [];
}

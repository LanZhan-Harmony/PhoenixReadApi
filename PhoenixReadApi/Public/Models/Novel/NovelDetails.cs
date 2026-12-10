namespace PhoenixReadApi;

/// <summary>小说详情及其全量章节目录。</summary>
public sealed class NovelDetails
{
    /// <summary>小说基础元数据与作者信息。</summary>
    public Novel Novel { get; init; } = new();

    /// <summary>按顺序排列的章节目录列表。</summary>
    public IReadOnlyList<NovelChapter> Chapters { get; init; } = [];
}

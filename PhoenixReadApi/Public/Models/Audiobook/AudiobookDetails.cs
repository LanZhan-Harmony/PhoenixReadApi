namespace PhoenixReadApi;

/// <summary>有声听书详情及其音频章节目录。</summary>
public sealed class AudiobookDetails
{
    /// <summary>有声书基础元数据与作者信息。</summary>
    public Audiobook Audiobook { get; init; } = new();

    /// <summary>按顺序排列的音频章节目录列表。</summary>
    public IReadOnlyList<AudiobookChapter> Chapters { get; init; } = [];
}

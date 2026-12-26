namespace PhoenixReadApi;

/// <summary>有声听书单条同步高亮时间轴条目。</summary>
public sealed class AudiobookTimepoint
{
    /// <summary>起始时间偏移（毫秒）。</summary>
    public long StartOffsetMs { get; init; }

    /// <summary>结束时间偏移（毫秒）。</summary>
    public long EndOffsetMs { get; init; }

    /// <summary>是否为章节标题条目（服务端 <c>start_para == 10000</c> 为标题哨兵索引）。</summary>
    public bool IsTitle { get; init; }

    /// <summary>起始段落索引（标题哨兵值为 <c>10000</c>）。</summary>
    public int StartParagraphIndex { get; init; }

    /// <summary>起始段落内字符偏移。</summary>
    public int StartParagraphOffset { get; init; }

    /// <summary>结束段落索引（标题哨兵值为 <c>10000</c>）。</summary>
    public int EndParagraphIndex { get; init; }

    /// <summary>结束段落内字符偏移。</summary>
    public int EndParagraphOffset { get; init; }
}

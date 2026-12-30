namespace PhoenixReadApi;

/// <summary>小说列表分页结果（如同作者作品、同版权方作品）。</summary>
public sealed class NovelPage
{
    /// <summary>模块显示名称（如“名田文化”、““马伯庸”其他作品”）。</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>本页小说列表。</summary>
    public IReadOnlyList<Novel> Items { get; init; } = [];

    /// <summary>下一页起始偏移量。</summary>
    public int NextOffset { get; init; }

    /// <summary>是否还有更多小说。</summary>
    public bool HasMore { get; init; }
}

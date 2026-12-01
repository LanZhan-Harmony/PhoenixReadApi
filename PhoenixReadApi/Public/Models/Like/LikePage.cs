namespace PhoenixReadApi;

/// <summary>分页返回点赞记录列表。</summary>
public sealed class LikePage
{
    /// <summary>当前页点赞记录列表。</summary>
    public IReadOnlyList<LikeItem> Items { get; init; } = [];

    /// <summary>总点赞数（服务端未提供时可能为 0）。</summary>
    public long Total { get; init; }

    /// <summary>下一页偏移量。</summary>
    public int NextOffset { get; init; }

    /// <summary>是否还有更多数据。</summary>
    public bool HasMore { get; init; }
}

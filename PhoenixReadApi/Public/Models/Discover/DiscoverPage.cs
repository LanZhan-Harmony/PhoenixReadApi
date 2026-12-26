namespace PhoenixReadApi;

/// <summary>App 首页发现频道流式分页结果。</summary>
/// <typeparam name="T">当前频道返回的内容条目类型。</typeparam>
public sealed class DiscoverPage<T>
{
    /// <summary>当前页内容条目列表（按服务端原始顺序返回）。</summary>
    public IReadOnlyList<T> Items { get; init; } = [];

    /// <summary>获取下一批数据所需的流式分页游标；若无更多则为空字符串。</summary>
    public string Cursor { get; init; } = string.Empty;

    /// <summary>是否还有更多内容。</summary>
    public bool HasMore { get; init; }
}

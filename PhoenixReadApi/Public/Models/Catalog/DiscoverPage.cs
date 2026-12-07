namespace PhoenixReadApi;

/// <summary>App 首页频道发现流结果页面。</summary>
/// <remarks>
/// 对应红果 App 底层频道流式 Feed（接口为 bookmall/tab 及 cell/change）。
/// 根据请求的频道与子筛选不同，可能包含短剧、小说、漫画、有声书、图文帖子、短视频或视频合集。
/// </remarks>
public sealed class DiscoverPage
{
    /// <summary>当前页内容条目列表（按服务端原始顺序保留多类型混排结果）。</summary>
    public IReadOnlyList<DiscoverItem> Items { get; init; } = [];

    /// <summary>获取下一批数据所需的流式分页游标；若无更多则为空字符串。</summary>
    public string Cursor { get; init; } = string.Empty;

    /// <summary>是否还有更多内容。</summary>
    public bool HasMore { get; init; }
}

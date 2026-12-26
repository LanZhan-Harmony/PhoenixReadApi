namespace PhoenixReadApi;

/// <summary>小说排行榜返回结果（含是否支持“换一换”与男女切换）。</summary>
public sealed class NovelLeaderboardPage
{
    /// <summary>上榜小说列表。</summary>
    public IReadOnlyList<Novel> Items { get; init; } = [];

    /// <summary>是否支持“换一换”刷新（对应服务端 <c>has_more</c>）。</summary>
    public bool CanRefresh { get; init; }

    /// <summary>该榜单是否支持男生/女生切换（对应服务端 <c>show_gender_type</c>）。</summary>
    public bool SupportsAudienceFilter { get; init; }

    /// <summary>当前榜单会话标识（传入下次请求可触发“换一换”）。</summary>
    public string SessionId { get; init; } = string.Empty;
}

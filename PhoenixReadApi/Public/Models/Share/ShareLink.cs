namespace PhoenixReadApi;

/// <summary>生成的分享链接结果。</summary>
public sealed class ShareLink
{
    /// <summary>完整分享长链接。</summary>
    public string Url { get; init; } = string.Empty;

    /// <summary>短链接。</summary>
    public string ShortUrl { get; init; } = string.Empty;

    /// <summary>分享标题。</summary>
    public string Title { get; init; } = string.Empty;
}

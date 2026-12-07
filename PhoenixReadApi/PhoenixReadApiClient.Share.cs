using PhoenixReadApi.Internal.Features.Share;

namespace PhoenixReadApi;

public sealed partial class PhoenixReadApiClient
{
    /// <summary>创建分享链接（支持短剧、短视频/合集分集或社区图文帖）。</summary>
    /// <param name="target">分享目标描述符，可通过 <see cref="ShareTarget"/> 的静态工厂方法创建。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>服务端返回的分享短链接、长链接与标题。</returns>
    public Task<ShareLink> CreateShareLinkAsync(
        ShareTarget target,
        CancellationToken cancellationToken = default
    ) => _share.CreateShareLinkAsync(target, cancellationToken);

    /// <summary>从分享 URL 或短链中解析剧集、短视频或社区帖子目标。</summary>
    /// <param name="url">完整分享 URL 或短链接（如 <c>https://novelquickapp.com/s/...</c>）。</param>
    /// <param name="cancellationToken">用于取消请求的令牌。</param>
    /// <returns>解析出的分享目标联合类型；链接不含任何可识别目标 ID 时返回 <see langword="null"/>。</returns>
    public Task<ShareLinkTarget?> ResolveShareLinkAsync(
        string url,
        CancellationToken cancellationToken = default
    ) => _share.ResolveShareLinkAsync(url, cancellationToken);
}

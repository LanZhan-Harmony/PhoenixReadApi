namespace PhoenixReadApi;

/// <summary>解密后的漫画话次图片列表及加密元数据。</summary>
public sealed class ComicChapterContent
{
    /// <summary>话次 ID（<c>item_id</c>）。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>所属漫画 ID。</summary>
    public string ComicId { get; init; } = string.Empty;

    /// <summary>话次标题。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>图片字节是否使用 <c>AES-256-GCM</c> 加密。</summary>
    public bool IsEncrypted { get; init; }

    /// <summary>图片 <c>AES-256-GCM</c> 解密密钥（64 位十六进制字符串，敏感信息，请勿写入日志）。</summary>
    public string EncryptionKey { get; init; } = string.Empty;

    /// <summary>原图列表（对应 <c>picInfos</c>）。</summary>
    public IReadOnlyList<ComicImage> Images { get; init; } = [];

    /// <summary>缩略图列表（对应 <c>lowPicInfos</c>）。</summary>
    public IReadOnlyList<ComicImage> ThumbnailImages { get; init; } = [];
}

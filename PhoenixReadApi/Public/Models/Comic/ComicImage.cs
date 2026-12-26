namespace PhoenixReadApi;

/// <summary>漫画话次中的单张图片元数据。</summary>
public sealed class ComicImage
{
    /// <summary>图片 CDN 直链（若所属话次 <see cref="ComicChapterContent.IsEncrypted"/> 为 <see langword="true"/>，下载结果需解密）。</summary>
    public string Url { get; init; } = string.Empty;

    /// <summary>图片宽度（像素）。</summary>
    public int Width { get; init; }

    /// <summary>图片高度（像素）。</summary>
    public int Height { get; init; }

    /// <summary>服务端下发的图片 MD5 校验值。</summary>
    public string Md5 { get; init; } = string.Empty;
}

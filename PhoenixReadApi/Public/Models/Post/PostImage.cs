namespace PhoenixReadApi;

/// <summary>图文帖子图片信息。</summary>
public sealed class PostImage
{
    /// <summary>图片 URL。</summary>
    public string Url { get; init; } = string.Empty;

    /// <summary>图片宽度（像素）。</summary>
    public int Width { get; init; }

    /// <summary>图片高度（像素）。</summary>
    public int Height { get; init; }
}

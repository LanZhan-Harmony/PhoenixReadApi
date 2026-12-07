namespace PhoenixReadApi;

internal enum ShareTargetKind
{
    Drama = 0,
    ShortVideo = 1,
    Post = 2,
}

/// <summary>表示要创建分享链接的目标对象（短剧、短视频/合集分集或社区图文帖）。</summary>
public sealed class ShareTarget
{
    private ShareTarget() { }

    internal ShareTargetKind Kind { get; private init; }
    internal string DramaId { get; private init; } = string.Empty;
    internal string VideoId { get; private init; } = string.Empty;
    internal string PostId { get; private init; } = string.Empty;
    internal string Title { get; private init; } = string.Empty;
    internal string Description { get; private init; } = string.Empty;
    internal string CoverUrl { get; private init; } = string.Empty;
    internal string Author { get; private init; } = string.Empty;

    /// <summary>创建一个短剧分享目标。</summary>
    /// <param name="dramaId">短剧 ID。</param>
    /// <param name="videoId">可选分集视频 ID；不传时分享剧集本身。</param>
    /// <param name="title">可选剧集标题（用于生成海报或长链展示信息）。</param>
    /// <param name="description">可选剧集简介。</param>
    /// <param name="coverUrl">可选封面 URL。</param>
    /// <returns>短剧分享目标描述符。</returns>
    public static ShareTarget FromDrama(
        string dramaId,
        string? videoId = null,
        string? title = null,
        string? description = null,
        string? coverUrl = null
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dramaId);
        return new ShareTarget
        {
            Kind = ShareTargetKind.Drama,
            DramaId = dramaId.Trim(),
            VideoId = videoId?.Trim() ?? string.Empty,
            Title = title?.Trim() ?? string.Empty,
            Description = description?.Trim() ?? string.Empty,
            CoverUrl = coverUrl?.Trim() ?? string.Empty,
        };
    }

    /// <summary>创建一个短视频或合集分集分享目标。</summary>
    /// <param name="videoId">短视频 ID 或合集内分集视频 ID。</param>
    /// <param name="title">可选视频标题。</param>
    /// <param name="description">可选视频描述。</param>
    /// <param name="coverUrl">可选封面 URL。</param>
    /// <param name="author">可选作者名称。</param>
    /// <returns>短视频分享目标描述符。</returns>
    public static ShareTarget FromShortVideo(
        string videoId,
        string? title = null,
        string? description = null,
        string? coverUrl = null,
        string? author = null
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(videoId);
        return new ShareTarget
        {
            Kind = ShareTargetKind.ShortVideo,
            VideoId = videoId.Trim(),
            Title = title?.Trim() ?? string.Empty,
            Description = description?.Trim() ?? string.Empty,
            CoverUrl = coverUrl?.Trim() ?? string.Empty,
            Author = author?.Trim() ?? string.Empty,
        };
    }

    /// <summary>创建一个社区图文帖子分享目标。</summary>
    /// <param name="postId">帖子 ID。</param>
    /// <param name="title">可选帖子标题。</param>
    /// <param name="coverUrl">可选封面 URL。</param>
    /// <returns>社区图文分享目标描述符。</returns>
    public static ShareTarget FromPost(
        string postId,
        string? title = null,
        string? coverUrl = null
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(postId);
        return new ShareTarget
        {
            Kind = ShareTargetKind.Post,
            PostId = postId.Trim(),
            Title = title?.Trim() ?? string.Empty,
            CoverUrl = coverUrl?.Trim() ?? string.Empty,
        };
    }
}

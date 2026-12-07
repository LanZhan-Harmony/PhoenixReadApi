namespace PhoenixReadApi;

/// <summary>分享链接解析出的短剧目标。</summary>
/// <param name="DramaId">短剧 ID。</param>
/// <param name="VideoId">可选分集视频 ID。</param>
public sealed record DramaShareTarget(string DramaId, string VideoId = "");

/// <summary>分享链接解析出的短视频（或合集内分集）目标。</summary>
/// <param name="VideoId">短视频 ID。</param>
public sealed record ShortVideoShareTarget(string VideoId);

/// <summary>分享链接解析出的社区图文帖子目标。</summary>
/// <param name="PostId">帖子 ID。</param>
public sealed record PostShareTarget(string PostId);

/// <summary>分享链接解析出的目标实体（短剧、短视频或社区图文帖）。</summary>
public readonly union ShareLinkTarget(DramaShareTarget, ShortVideoShareTarget, PostShareTarget);

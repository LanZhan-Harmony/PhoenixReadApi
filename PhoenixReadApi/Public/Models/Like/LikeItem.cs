namespace PhoenixReadApi;

/// <summary>单条点赞记录（支持短剧按集、视频合集按集、独立短视频与图文帖子）。</summary>
public sealed class LikeItem
{
    /// <summary>被点赞的关联内容实体。</summary>
    public required LikeTarget Target { get; init; }

    /// <summary>具体被点赞的分集视频 ID 或短视频 ID；图文帖子为空。</summary>
    public string VideoId { get; init; } = string.Empty;

    /// <summary>具体被点赞的分集编号（仅短剧或合集按集点赞时有值）。</summary>
    public int Episode { get; init; }

    /// <summary>点赞时间戳（Unix 毫秒）。</summary>
    public long LikedAtUnixMilliseconds { get; init; }
}

namespace PhoenixReadApi;

/// <summary>发现页流式瀑布流中的单个内容条目。</summary>
public readonly union DiscoverItem(
    Drama,
    Novel,
    Comic,
    Audiobook,
    Post,
    ShortVideo,
    VideoAlbum
);

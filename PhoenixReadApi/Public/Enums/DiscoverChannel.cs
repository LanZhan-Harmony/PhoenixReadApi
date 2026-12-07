namespace PhoenixReadApi;

/// <summary>红果 App 首页发现频道类型。</summary>
public enum DiscoverChannel
{
    /// <summary>综合频道（支持按 <see cref="DramaType"/> 筛选全部、真人剧、漫剧、AI 剧）。</summary>
    Comprehensive = 8,

    /// <summary>真人剧频道。</summary>
    LiveDrama = 38,

    /// <summary>漫剧频道。</summary>
    MotionComic = 32,

    /// <summary>社区频道（图文帖子与短视频）。</summary>
    Community = 21,

    /// <summary>有声听书频道。</summary>
    Audiobook = 5,

    /// <summary>原著小说频道。</summary>
    Novel = 2,

    /// <summary>漫画频道。</summary>
    Comic = 9,

    /// <summary>旧版推荐频道（兼容保留，推荐使用 <see cref="Comprehensive"/>）。</summary>
    Recommend = 16,
}

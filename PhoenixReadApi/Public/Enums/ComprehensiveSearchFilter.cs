namespace PhoenixReadApi;

/// <summary>综合搜索内容类型筛选条件（支持按位组合多选）。</summary>
[Flags]
public enum ComprehensiveSearchFilter
{
    /// <summary>全部内容（默认，不筛选）。</summary>
    All = 0,

    /// <summary>真人剧。</summary>
    LiveDrama = 1 << 0,

    /// <summary>漫剧。</summary>
    MotionComic = 1 << 1,

    /// <summary>AI 剧。</summary>
    AiDrama = 1 << 2,

    /// <summary>影视剧（含电影与长视频剧集）。</summary>
    FilmAndTv = 1 << 3,

    /// <summary>独立短视频。</summary>
    ShortVideo = 1 << 4,

    /// <summary>图文帖子。</summary>
    Post = 1 << 5,
}

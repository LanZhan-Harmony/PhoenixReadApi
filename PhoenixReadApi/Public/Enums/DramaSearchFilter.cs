namespace PhoenixReadApi;

/// <summary>剧集搜索类型筛选条件（支持按位组合多选）。</summary>
[Flags]
public enum DramaSearchFilter
{
    /// <summary>全部剧集类型（默认，不筛选）。</summary>
    All = 0,

    /// <summary>真人剧。</summary>
    LiveDrama = 1 << 0,

    /// <summary>漫剧。</summary>
    MotionComic = 1 << 1,

    /// <summary>AI 剧。</summary>
    AiDrama = 1 << 2,

    /// <summary>影视剧（含电影与长视频剧集）。</summary>
    FilmAndTv = 1 << 3,
}

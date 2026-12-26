namespace PhoenixReadApi;

/// <summary>小说排行榜顶部横向分类（对应服务端 <c>category_id</c>）。</summary>
public enum NovelLeaderboardCategory
{
    /// <summary>全部（主榜，含 8 个榜单）。</summary>
    All = 0,

    /// <summary>都市。</summary>
    Urban = 1,

    /// <summary>现代言情。</summary>
    ModernRomance = 3,

    /// <summary>古代言情。</summary>
    AncientRomance = 5,

    /// <summary>玄幻。</summary>
    Fantasy = 7,

    /// <summary>科幻末世。</summary>
    SciFiApocalypse = 8,

    /// <summary>悬疑。</summary>
    Suspense = 10,

    /// <summary>系统。</summary>
    System = 19,

    /// <summary>玄幻脑洞。</summary>
    FantasyBrainhole = 257,

    /// <summary>奇幻仙侠。</summary>
    Xianxia = 259,

    /// <summary>都市脑洞。</summary>
    UrbanBrainhole = 262,

    /// <summary>架空。</summary>
    AlternateHistory = 452,

    /// <summary>东方玄幻。</summary>
    EasternFantasy = 511,

    /// <summary>打脸。</summary>
    FaceSlapping = 522,

    /// <summary>同人。</summary>
    FanFiction = 538,

    /// <summary>衍生。</summary>
    Derivative = 1079,
}

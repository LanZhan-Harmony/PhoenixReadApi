namespace PhoenixReadApi;

/// <summary>漫画发现频道“热门推荐”分类。</summary>
public sealed class ComicHotCategory
{
    /// <summary>分类 ID（如 <c>"1"</c> 表示“都市”）。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>分类显示名称（如“都市”、“古代言情”、“妖怪”）。</summary>
    public string Name { get; init; } = string.Empty;
}

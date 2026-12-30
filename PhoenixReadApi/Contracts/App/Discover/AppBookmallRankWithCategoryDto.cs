using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Discover;

/// <summary>小说排行榜卡片中的动态分类与榜单元数据。</summary>
internal sealed class AppBookmallRankWithCategoryDto
{
    [JsonPropertyName("category_list")]
    public IReadOnlyList<AppBookmallRankCategoryDto> CategoryList { get; init; } = [];

    [JsonPropertyName("rank_algo_list")]
    public IReadOnlyList<AppBookmallRankAlgoDto> RankAlgoList { get; init; } = [];
}

/// <summary>小说排行榜单个顶部分类项。</summary>
internal sealed class AppBookmallRankCategoryDto
{
    [JsonPropertyName("category_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CategoryId { get; init; } = string.Empty;

    [JsonPropertyName("category_name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CategoryName { get; init; } = string.Empty;

    [JsonPropertyName("pic_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string PicUrl { get; init; } = string.Empty;
}

/// <summary>小说排行榜单个榜单算法项。</summary>
internal sealed class AppBookmallRankAlgoDto
{
    [JsonPropertyName("rank_algo")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string RankAlgo { get; init; } = string.Empty;

    [JsonPropertyName("rank_name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string RankName { get; init; } = string.Empty;
}

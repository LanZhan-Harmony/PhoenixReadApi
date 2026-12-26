using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Contracts.App.Search;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Discover;

/// <summary>漫画发现频道“热门推荐”分类卡片及其内联作品列表。</summary>
internal sealed class AppBookmallPictureData
{
    [JsonPropertyName("title")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Title { get; init; } = string.Empty;

    [JsonPropertyName("category_id")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int CategoryId { get; init; }

    [JsonPropertyName("book_List")]
    [JsonConverter(typeof(FlexibleSearchBookListConverter))]
    public IReadOnlyList<AppSearchBookDto> BookList { get; init; } = [];
}

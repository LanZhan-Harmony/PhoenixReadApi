using System.Text.Json.Serialization;
using PhoenixReadApi.Internal.Contracts.Shared.Drama;
using PhoenixReadApi.Internal.Serialization;

namespace PhoenixReadApi.Internal.Contracts.App.Book;

/// <summary>书籍推荐计划或播客推荐中的单个模块单元格。</summary>
internal sealed class AppRecommendCellData
{
    [JsonPropertyName("cell_id_str")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CellId { get; init; } = string.Empty;

    [JsonPropertyName("cell_name")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CellName { get; init; } = string.Empty;

    [JsonPropertyName("cell_url")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string CellUrl { get; init; } = string.Empty;

    [JsonPropertyName("show_type")]
    [JsonConverter(typeof(FlexibleIntConverter))]
    public int ShowType { get; init; }

    [JsonPropertyName("video_data")]
    public IReadOnlyList<DramaDto> VideoData { get; init; } = [];

    [JsonPropertyName("book_data")]
    public IReadOnlyList<AppBookDetailInfoDto> BookData { get; init; } = [];
}
